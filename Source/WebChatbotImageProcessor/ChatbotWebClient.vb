Imports System
Imports System.Collections.Generic
Imports System.Linq
Imports System.Threading.Tasks
Imports System.IO
Imports System.Text.RegularExpressions
Imports System.Diagnostics
Imports System.Threading
Imports System.Text.Json
Imports Microsoft.Playwright

''' <summary>Carries the classified generation outcome, diagnostic detail and locator of the associated assistant response.</summary>
Friend Class GenerationResult
    ''' <summary>Initializes a new instance of the <see cref="GenerationResult"/> class.</summary>
    ''' <remarks>Initializes an empty generation result.</remarks>
    Public Sub New()
    End Sub

    ''' <summary>Gets or sets the classified outcome of the generation.</summary>
    Public Property State As JobStatus
    ''' <summary>Gets or sets the diagnostic details of the outcome.</summary>
    Public Property Detail As String = ""
    ''' <summary>Gets or sets the locator for the identified assistant response.</summary>
    Public Property Response As ILocator
    ''' <summary>Indicates that response monitoring reached its deadline without identifying a definitive result.</summary>
    Public Property ResponseTimedOut As Boolean

    ''' <summary>Determines why an automatic follow-up is not eligible for this outcome.</summary>
    ''' <param name="settings">The active provider's follow-up preferences.</param>
    ''' <returns>The reason to skip the follow-up, or an empty string when eligible.</returns>
    Friend Function FollowUpSkipReason(settings As AppSettings) As String
        If Me.State <> JobStatus.Rejected Then Return "the result is not a rejection."
        If Not settings.FollowUpDraftEnabled Then Return "disabled."
        If String.IsNullOrWhiteSpace(settings.ManualFollowUpDraft) Then Return "the follow-up prompt is empty."

        ' Skip the text-only follow-up when the chatbot cannot access the image (without access to the image, extra text cannot fix anything.)
        If Not settings.FollowUpReattachImage AndAlso ResponseClassifier.IsContentUnavailable(Me.Detail) Then
            Return "the chatbot cannot access the image and image reattachment is disabled."
        End If
        Return ""
    End Function

    ''' <summary>Identifies response failures that can be handled without stopping the queue.</summary>
    ''' <returns>True for a classified temporary chatbot error or an explicit response timeout; otherwise, False.</returns>
    Friend Function IsRecoverableResponseFailure() As Boolean
        Return Me.State = JobStatus.TemporaryError OrElse (Me.State = JobStatus.Failed AndAlso Me.ResponseTimedOut)
    End Function

    ''' <summary>Determines whether a recoverable response failure can consume another retry from the shared per-image budget.</summary>
    ''' <param name="retriesUsed">The number of retries already consumed by temporary errors and response timeouts for this image.</param>
    ''' <param name="maximumRetries">The configured maximum number of temporary error and timeout retries.</param>
    ''' <param name="followUpUsed">Whether the optional follow-up has already been attempted; the original request is not resubmitted after a refusal.</param>
    ''' <returns>True when the failure is recoverable, the shared retry budget has capacity and no follow-up has been attempted.</returns>
    Friend Function CanRetryResponseFailure(retriesUsed As Integer, maximumRetries As Integer, followUpUsed As Boolean) As Boolean
        Return Me.IsRecoverableResponseFailure() AndAlso retriesUsed < maximumRetries AndAlso Not followUpUsed
    End Function
End Class

''' <summary>Identifies the available download route for the current Gemini response.</summary>
Friend Enum GeminiDownloadRoute
    ''' <summary>No supported download control is available.</summary>
    None
    ''' <summary>Use the direct image download control.</summary>
    Direct
    ''' <summary>Open the image options menu and select its download action.</summary>
    Menu
    ''' <summary>More than one plausible download route or control was identified.</summary>
    Ambiguous
End Enum

''' <summary>Owns the Playwright browser session and coordinates provider-specific composer, response and download operations.</summary>
Partial Friend Class ChatbotWebClient
    ''' <summary>The Playwright instance that owns the browser automation infrastructure.</summary>
    Private _playwright As IPlaywright
    ''' <summary>The persistent browser context associated with the selected provider's Chrome profile.</summary>
    Private _context As IBrowserContext
    ''' <summary>The active page used for chatbot operations and download events.</summary>
    Private _page As IPage
    ''' <summary>Indicates that automatic download handling owns incoming browser download events, preventing duplicate manual saves.</summary>
    Private _autoDownloading As Boolean
    ''' <summary>Tracks outstanding tasks that save downloads initiated manually in the browser.</summary>
    Private ReadOnly _manualDownloads As New List(Of Task)
    ''' <summary>Receives browser operation diagnostics for the application's activity log.</summary>
    Private ReadOnly _report As Action(Of String)
    ''' <summary>The active provider settings used to resolve selectors, timeouts and output paths.</summary>
    Private _settings As AppSettings
    ''' <summary>Expected Meta AI draft text, retained until the final submission check.</summary>
    Private _metaAIPreparedPrompt As String = Nothing
    ''' <summary>Text already present in the editor due to the inline attachment, if any.</summary>
    Private _metaAIInitialEditorText As String = ""
    ''' <summary>The ordinary Chrome process launched for interactive sign-in.</summary>
    Private _manualChrome As Process
    ''' <summary>Protects access to the tracked interactive Chrome process across threads.</summary>
    Private ReadOnly _manualChromeLock As New Object()
    ''' <summary>Prevents repeated diagnostics when the Chrome window state cannot be inspected or restored.</summary>
    Private _windowCheckWarning As Boolean
    ''' <summary>Default browser arguments excluded from the automated launch to preserve the profile's extension configuration.</summary>
    Private Shared ReadOnly IgnoredExtensionDisablingArguments As String() = {"--disable-extensions", "--disable-component-extensions-with-background-pages"}
    ''' <summary>Diagnostic prefix for a text-only response that does not match a recognized refusal.</summary>
    Private Const NoImageDetail As String = "No image generated (text-only reply, not a recognized refusal). Response: "
    ''' <summary>Scrolls the mounted conversation viewport to its end without focusing an element or sending input.</summary>
    Friend Const ConversationScrollScript As String = "elements => {
    // Resolve the conversation viewport from mounted turns, not from sidebars,
    // editors or hard-coded scroll container class names.
    const candidates = elements.filter(el => el.isConnected && el.getClientRects().length > 0);
    for (let index = candidates.length - 1; index >= 0; index--) {
        let parent = candidates[index].parentElement;
        while (parent && parent !== document.body && parent !== document.documentElement) {
            const overflow = getComputedStyle(parent).overflowY;
            if ((overflow === 'auto' || overflow === 'scroll' || overflow === 'overlay') &&
                parent.clientHeight > 0 && parent.scrollHeight > parent.clientHeight + 1) {
                parent.scrollTo({top: parent.scrollHeight, behavior: 'instant'});
                return true;
            }
            parent = parent.parentElement;
        }
        const root = document.scrollingElement;
        if (root && root.clientHeight > 0 && root.scrollHeight > root.clientHeight + 1) {
            root.scrollTo({top: root.scrollHeight, behavior: 'instant'});
            return true;
        }
    }
    return false;
}"

    ''' <summary>Initializes a new instance of the <see cref="ChatbotWebClient"/> class.</summary>
    ''' <param name="report">The callback that receives diagnostic messages.</param>
    ''' <remarks>Initializes the browser client with a diagnostic callback.</remarks>
    Public Sub New(report As Action(Of String))
        Me._report = report
    End Sub

    ''' <summary>Gets whether the client has an open browser page.</summary>
    Public ReadOnly Property IsOpen As Boolean
        Get
            Return Me._page IsNot Nothing AndAlso Not Me._page.IsClosed
        End Get
    End Property

    ''' <summary>Gets whether the controlled browser still has any open pages.</summary>
    Public ReadOnly Property HasAutomatedChrome As Boolean
        Get
            Dim context As IBrowserContext = Me._context
            Return context IsNot Nothing AndAlso context.Pages.Any(Function(page As IPage) Not page.IsClosed)
        End Get
    End Property

    ''' <summary>Gets whether the dedicated interactive sign-in process is still running.</summary>
    Public ReadOnly Property HasManualChrome As Boolean
        Get
            SyncLock Me._manualChromeLock
                Return Me._manualChrome IsNot Nothing AndAlso Not Me._manualChrome.HasExited
            End SyncLock
        End Get
    End Property

    ''' <summary>Requests a graceful close of the tracked sign-in Chrome window.</summary>
    ''' <returns>True when a close request was delivered or the process has already exited.</returns>
    Public Function RequestManualChromeClose() As Boolean
        SyncLock Me._manualChromeLock
            If Me._manualChrome Is Nothing OrElse Me._manualChrome.HasExited Then Return True
            Me._manualChrome.Refresh()
            Return Me._manualChrome.CloseMainWindow()
        End SyncLock
    End Function

    ''' <summary>Gets the current page URL, or an empty string when closed.</summary>
    Public ReadOnly Property CurrentUrl As String
        Get
            Return If(Me.IsOpen, Me._page.Url, "")
        End Get
    End Property

    ' Interactive sign-in is performed in an ordinary, non-automated Chrome window.
    ' The dedicated profile is retained; no credentials or cookies are exported.
    ' Both launch paths select the same on-disk Chrome profile. The user-data
    ' directory can contain several Chrome profiles (Default, Profile 1, etc.).
    ''' <summary>Reads the last-used Chrome profile from Local State, falling back to Default when necessary.</summary>
    ''' <param name="root">The provider's dedicated Chrome user data directory containing Local State.</param>
    ''' <returns>The profile directory name relative to the provider's user data directory.</returns>
    '''
    ''' <exception cref="InvalidOperationException">The Chrome profile metadata cannot be read or parsed.</exception>
    Private Function ResolveProfileDirectory(root As String) As String
        Dim statePath As String = Path.Combine(root, "Local State")
        Dim profileName As String = "Default"
        If File.Exists(statePath) Then
            Try
                Using state As JsonDocument = JsonDocument.Parse(File.ReadAllText(statePath, New Text.UTF8Encoding(encoderShouldEmitUTF8Identifier:=False)))
                    Dim profile As JsonElement
                    Dim lastUsed As JsonElement
                    If state.RootElement.TryGetProperty("profile", profile) AndAlso
                       profile.ValueKind = JsonValueKind.Object AndAlso
                       profile.TryGetProperty("last_used", lastUsed) AndAlso lastUsed.ValueKind = JsonValueKind.String Then
                        Dim candidate As String = lastUsed.GetString()
                        If Not String.IsNullOrWhiteSpace(candidate) AndAlso candidate <> "." AndAlso candidate <> ".." AndAlso
                           candidate.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 AndAlso
                           String.Equals(candidate, Path.GetFileName(candidate), StringComparison.Ordinal) AndAlso
                           Directory.Exists(Path.Combine(root, candidate)) Then
                            profileName = candidate
                        End If
                    End If
                End Using
            Catch ex As IOException
                Throw New InvalidOperationException("Could not read Chrome profile information. Close all windows using this profile and retry.", ex)
            Catch ex As JsonException
                Throw New InvalidOperationException("Chrome profile information could not be read. Open normal Chrome and check the profile before retrying.", ex)
            End Try
        End If
        Me._report("Chrome profile directory: " & Path.Combine(root, profileName))
        Try
            Dim extensionsPath As String = Path.Combine(root, profileName, "Extensions")
            Dim count As Integer = If(Directory.Exists(extensionsPath), Directory.EnumerateDirectories(extensionsPath).Count(), 0)
            Me._report($"Extension directories on disk: {DisplayFormatting.Number(count)} (not a confirmation that extensions are enabled). Check chrome://extensions in this window.")
        Catch ex As IOException
            Me._report("WARNING: Could not inspect extension directories: " & ex.Message)
        Catch ex As UnauthorizedAccessException
            Me._report("WARNING: Could not inspect extension directories: " & ex.Message)
        End Try
        Return profileName
    End Function

    ''' <summary>Opens ordinary Chrome for interactive sign-in and waits for it to close.</summary>
    ''' <param name="settings">The settings for the selected provider.</param>
    ''' <param name="token">The cancellation token for the operation.</param>
    ''' <returns>A task that represents completion of the asynchronous operation.</returns>
    '''
    ''' <exception cref="InvalidOperationException">Chrome cannot be located or started for interactive sign-in, or another managed session prevents the operation.</exception>
    ''' <exception cref="OperationCanceledException">Cancellation has been requested.</exception>
    Public Async Function SignInNormallyAsync(settings As AppSettings, token As CancellationToken) As Task
        token.ThrowIfCancellationRequested()
        Me.EnsureManualChromeClosed()
        Await Me.CloseAsync().ConfigureAwait(False)
        Directory.CreateDirectory(AppPaths.ProfileFor(settings.Provider))
        Dim chromeExe As String = ChromeLocator.ResolveChrome(settings.ChromePath)
        If chromeExe Is Nothing Then Throw New InvalidOperationException("Chrome was not found. Use Browse to choose the Chrome executable.")
        Me._report("Using Chrome: " & chromeExe)
        Dim startInfo As New ProcessStartInfo With {.FileName = chromeExe, .UseShellExecute = False}
        startInfo.ArgumentList.Add("--user-data-dir=" & AppPaths.ProfileFor(settings.Provider))
        startInfo.ArgumentList.Add("--profile-directory=" & Me.ResolveProfileDirectory(AppPaths.ProfileFor(settings.Provider)))
        startInfo.ArgumentList.Add(settings.HomeUrl)
        Dim manualChrome As Process = Process.Start(startInfo)
        If manualChrome Is Nothing Then Throw New InvalidOperationException("Could not open normal Chrome.")
        SyncLock Me._manualChromeLock
            Me._manualChrome = manualChrome
        End SyncLock
        Me._report("Normal Chrome opened. Sign in to the selected chatbot manually. You can also install Chrome Web Store extensions here. Close all windows of this dedicated profile when finished.")
        Await manualChrome.WaitForExitAsync(token).ConfigureAwait(False)
        Me.EnsureManualChromeClosed()
        Me._report("Normal Chrome closed. The dedicated profile remains on disk.")
    End Function

    ''' <summary>Prevents the automated browser from opening while the interactive Chrome process still owns the dedicated profile.</summary>
    '''
    ''' <exception cref="InvalidOperationException">The ordinary sign-in Chrome process is still running.</exception>
    Private Sub EnsureManualChromeClosed()
        SyncLock Me._manualChromeLock
            If Me._manualChrome Is Nothing Then Return
            If Not Me._manualChrome.HasExited Then
                Throw New InvalidOperationException("Close all Chrome windows opened using Sign in (normal Chrome) before opening the automated browser.")
            End If
            Me._manualChrome.Dispose()
            Me._manualChrome = Nothing
        End SyncLock
    End Sub

    ''' <summary>Rejects a browser page that indicates authentication has been denied.</summary>
    '''
    ''' <exception cref="InvalidOperationException">The active page reports an authentication rejection.</exception>
    Private Sub CheckAuthenticationRejected()
        If Not Me.IsOpen OrElse Me._context Is Nothing Then Return
        ' Google sign-in can open a separate tab or popup, especially for ChatGPT.
        For Each tab As IPage In Me._context.Pages
            If tab.IsClosed Then Continue For
            Dim uri As Uri = Nothing
            If Uri.TryCreate(tab.Url, UriKind.Absolute, uri) AndAlso
               String.Equals(uri.Host, "accounts.google.com", StringComparison.OrdinalIgnoreCase) AndAlso
               uri.AbsolutePath.Contains("/signin/rejected", StringComparison.OrdinalIgnoreCase) Then
                Throw New InvalidOperationException("Google rejected the sign-in. Close the automated Chrome window, select the correct chatbot, and use Sign in (normal Chrome) with your original sign-in method. If normal Chrome is also rejected, check Google or ChatGPT support. No authentication protection will be bypassed.")
            End If
        Next
    End Sub

    ''' <summary>Opens or reuses the provider browser with its persistent profile.</summary>
    ''' <param name="settings">The settings for the selected provider.</param>
    ''' <param name="token">The cancellation token for the operation.</param>
    ''' <param name="activateExisting">Whether to bring an existing page to the foreground.</param>
    ''' <returns>A task that represents completion of the asynchronous operation.</returns>
    '''
    ''' <exception cref="InvalidOperationException">The required Chrome installation or browser profile cannot be opened for automation.</exception>
    ''' <exception cref="OperationCanceledException">Cancellation has been requested.</exception>
    Public Async Function OpenAsync(settings As AppSettings, token As CancellationToken, Optional activateExisting As Boolean = False) As Task
        token.ThrowIfCancellationRequested()
        Me.EnsureManualChromeClosed()
        Me._settings = settings
        If Me.IsOpen Then
            Me._page.SetDefaultTimeout(AppSettings.Milliseconds(settings.ActionTimeoutSeconds))
            Me._page.SetDefaultNavigationTimeout(AppSettings.Milliseconds(settings.ActionTimeoutSeconds))
            If activateExisting Then Await Me._page.BringToFrontAsync().ConfigureAwait(False)
            token.ThrowIfCancellationRequested()
            Await Me.CheckVerificationAsync().ConfigureAwait(False)
            token.ThrowIfCancellationRequested()
            Return
        End If
        Await Me.CloseAsync().ConfigureAwait(False)
        token.ThrowIfCancellationRequested()
        Directory.CreateDirectory(AppPaths.ProfileFor(settings.Provider))
        Dim chromeExe As String = ChromeLocator.ResolveChrome(settings.ChromePath)
        If chromeExe Is Nothing Then Throw New InvalidOperationException("Chrome was not found. Use Browse next to Chrome executable to select chrome.exe or GoogleChromePortable.exe.")
        Me._report("Using Chrome: " & chromeExe)
        Dim profileName As String = Me.ResolveProfileDirectory(AppPaths.ProfileFor(settings.Provider))
        Me._playwright = Await Microsoft.Playwright.Playwright.CreateAsync().ConfigureAwait(False)
        Try
            Me._context = Await Me._playwright.Chromium.LaunchPersistentContextAsync(AppPaths.ProfileFor(settings.Provider),
                New BrowserTypeLaunchPersistentContextOptions With {
                    .ExecutablePath = chromeExe, .Headless = False, .AcceptDownloads = True,
                    .ChromiumSandbox = True,
                    .Args = New String() {"--profile-directory=" & profileName},
                    .IgnoreDefaultArgs = IgnoredExtensionDisablingArguments,
                    .ViewportSize = ViewportSize.NoViewport, .Timeout = AppSettings.Milliseconds(settings.BrowserStartupTimeoutSeconds)}).ConfigureAwait(False)
            Me._page = Me._context.Pages.FirstOrDefault(Function(p As IPage) settings.IsProviderUrl(p.Url))
            If Me._page Is Nothing AndAlso Me._context.Pages.Count > 0 Then Me._page = Me._context.Pages(0)
            If Me._page Is Nothing Then Me._page = Await Me._context.NewPageAsync().ConfigureAwait(False)
            Me._windowCheckWarning = False
            Me._page.SetDefaultTimeout(AppSettings.Milliseconds(settings.ActionTimeoutSeconds))
            Me._page.SetDefaultNavigationTimeout(AppSettings.Milliseconds(settings.ActionTimeoutSeconds))
            AddHandler Me._page.Download, AddressOf Me.OnDownload
            If Not Me._settings.IsProviderUrl(Me._page.Url) Then
                Await Me._page.GotoAsync(settings.HomeUrl, New PageGotoOptions With {.WaitUntil = WaitUntilState.DOMContentLoaded}).ConfigureAwait(False)
            End If
            Me._report("Chrome opened with persistent profile and Chromium sandbox enabled. Extension-disabling arguments excluded; extension availability depends on Chrome and the selected profile.")
        Catch ex As Exception
            Me._report("Chrome startup technical details: " & ex.ToString())
            Throw New InvalidOperationException("Could not open Chrome. Check the executable path and close windows using this profile. See Activity Log for technical details.", ex)
        End Try
        token.ThrowIfCancellationRequested()
        Await Me.ReportExtensionFlagsAsync().ConfigureAwait(False)
        token.ThrowIfCancellationRequested()
        Await Me.CheckVerificationAsync().ConfigureAwait(False)
        token.ThrowIfCancellationRequested()
    End Function

    ''' <summary>Waits for tracked downloads and closes the browser context.</summary>
    ''' <returns>A task that represents completion of the asynchronous operation.</returns>
    Public Async Function CloseAsync() As Task
        If Me._page IsNot Nothing Then RemoveHandler Me._page.Download, AddressOf Me.OnDownload
        Dim pending As Task()
        SyncLock Me._manualDownloads
            pending = Me._manualDownloads.ToArray()
        End SyncLock
        If pending.Length > 0 Then Await Task.WhenAll(pending).ConfigureAwait(False)
        Try
            If Me._context IsNot Nothing Then Await Me._context.CloseAsync().ConfigureAwait(False)
        Finally
            Me._page = Nothing
            Me._context = Nothing
            If Me._playwright IsNot Nothing Then Me._playwright.Dispose()
            Me._playwright = Nothing
        End Try
    End Function

    ''' <summary>Inspects the Chrome launch arguments and reports the status of extension-disabling flags.</summary>
    ''' <returns>A task that represents completion of the asynchronous operation.</returns>
    Private Async Function ReportExtensionFlagsAsync() As Task
        Dim session As ICDPSession = Nothing
        Try
            session = Await Me._context.NewCDPSessionAsync(Me._page).ConfigureAwait(False)
            Dim options As New CDPSessionSendOptions With {.Timeout = AppSettings.Milliseconds(Me._settings.WindowCheckTimeoutSeconds)}
            Dim result As JsonElement? = Await session.SendAsync("Browser.getBrowserCommandLine", options:=options).ConfigureAwait(False)
            If result.HasValue Then
                Dim arguments As JsonElement
                If result.Value.TryGetProperty("arguments", arguments) AndAlso arguments.ValueKind = JsonValueKind.Array Then
                    Dim blocked As Boolean = False
                    For Each argument As JsonElement In arguments.EnumerateArray()
                        If argument.ValueKind <> JsonValueKind.String Then Continue For
                        Dim value As String = argument.GetString()
                        If String.Equals(value, "--disable-extensions", StringComparison.OrdinalIgnoreCase) OrElse
                           String.Equals(value, "--disable-component-extensions-with-background-pages", StringComparison.OrdinalIgnoreCase) OrElse
                           value.StartsWith("--disable-extensions-except=", StringComparison.OrdinalIgnoreCase) Then
                            blocked = True
                            Me._report("WARNING: Chrome reports an extension-restricting startup argument: " & value.Split("="c)(0))
                        End If
                    Next
                    If Not blocked Then Me._report("Chrome reports no extension-disabling startup switches of the types checked. Check chrome://extensions for actual status.")
                End If
            End If
        Catch ex As Exception
            Me._report("WARNING: Could not verify Chrome extension startup arguments. Check chrome://version in the browser.")
        End Try
        If session IsNot Nothing Then
            Try
                Await session.DetachAsync().ConfigureAwait(False)
            Catch ex As Exception
                ' The browser can close before detaching.
            End Try
        End If
    End Function

    ''' <summary>Detects a visible browser verification challenge and stops the operation instead of automating the verification.</summary>
    ''' <returns>A task that represents completion of the asynchronous operation.</returns>
    '''
    ''' <exception cref="InvalidOperationException">The active page requires manual verification before automation can continue.</exception>
    Private Async Function CheckVerificationAsync() As Task
        Me.RequirePage()
        If Me._settings.Definition.Workflow <> ProviderWorkflow.ChatGPT Then Return
        Dim challenge As ILocator = Me._page.Locator("iframe[src*='challenges.cloudflare.com']")
        If Await VisibleAsync(challenge).ConfigureAwait(False) OrElse
           Await VisibleAsync(Me._page.GetByText(New Regex("^(?:Verify you are human|Verifique que es un ser humano|Checking your browser|Just a moment[. …]*)$", RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1)))).ConfigureAwait(False) Then
            Throw New InvalidOperationException("ChatGPT requires browser verification. The queue is stopped. Complete verification manually if the site permits it; if it loops in the controlled browser, use ChatGPT normally or contact support. No verification will be automated.")
        End If
    End Function

    ''' <summary>Enforces that an active, open browser page is available before performing an operation.</summary>
    '''
    ''' <exception cref="InvalidOperationException">There is no open browser page.</exception>
    Private Sub RequirePage()
        If Not Me.IsOpen Then Throw New InvalidOperationException("Chrome is closed. Open Chrome and sign in first.")
        Me.CheckAuthenticationRejected()
    End Sub

    ' Inspect the window that actually contains our page, not another Chrome instance.
    ' Restore only when minimized. No BringToFront, no unconditional resize.
    ''' <summary>Restores a minimized Chrome window through the browser protocol without unnecessarily activating an already visible window.</summary>
    ''' <returns>A task whose result is True if the window was restored; otherwise, False.</returns>
    Private Async Function RestoreMinimizedChromeAsync() As Task(Of Boolean)
        Me.RequirePage()
        Dim session As ICDPSession = Nothing
        Dim restored As Boolean = False
        Try
            session = Await Me._context.NewCDPSessionAsync(Me._page).ConfigureAwait(False)
            Dim options As New CDPSessionSendOptions With {.Timeout = AppSettings.Milliseconds(Me._settings.WindowCheckTimeoutSeconds)}
            Dim info As JsonElement? = Await session.SendAsync("Browser.getWindowForTarget", options:=options).ConfigureAwait(False)
            If info.HasValue Then
                Dim bounds As JsonElement = info.Value.GetProperty("bounds")
                Dim state As System.Text.Json.JsonElement
                If bounds.TryGetProperty("windowState", state) AndAlso state.GetString() = "minimized" Then
                    Dim id As Integer = info.Value.GetProperty("windowId").GetInt32()
                    Await session.SendAsync("Browser.setWindowBounds", New Dictionary(Of String, Object) From {
                        {"windowId", id},
                        {"bounds", New Dictionary(Of String, Object) From {{"windowState", "normal"}}}
                    }, options).ConfigureAwait(False)
                    restored = True
                    Me._report("Chrome was minimized. Restored its window before continuing.")
                End If
            End If
        Catch ex As Exception
            If Not Me._windowCheckWarning Then
                Me._report("WARNING: Could not inspect or restore the Chrome window: " & ex.Message)
                Me._windowCheckWarning = True
            End If
        End Try
        If session IsNot Nothing Then
            Try
                Await session.DetachAsync().ConfigureAwait(False)
            Catch ex As Exception
                ' Chrome can close while the check is underway.
            End Try
        End If
        Return restored
    End Function

    ''' <summary>Waits for a matching element to be attached and requires exactly one match before it can be used.</summary>
    ''' <param name="locator">The Playwright locator to inspect.</param>
    ''' <param name="description">The human-readable name of the expected element for diagnostic messages.</param>
    ''' <param name="timeout">The optional wait timeout in milliseconds; Nothing uses the configured action timeout.</param>
    ''' <returns>A task whose result is the original, uniquely matching locator.</returns>
    '''
    ''' <exception cref="InvalidOperationException">The required control is absent or does not match exactly one element.</exception>
    Private Async Function UniqueAsync(locator As ILocator, description As String, Optional timeout As Single? = Nothing) As Task(Of ILocator)
        ' A strict match is intentional: never click an ambiguous control.
        Try
            Await locator.First.WaitForAsync(New LocatorWaitForOptions With {.State = WaitForSelectorState.Attached, .Timeout = If(timeout, AppSettings.Milliseconds(Me._settings.ActionTimeoutSeconds))}).ConfigureAwait(False)
        Catch ex As System.TimeoutException
            Throw New InvalidOperationException($"Could not find {description} in the selected chatbot. Check that the page is open and signed in; use Codegen to verify its selector.", ex)
        End Try
        Dim count As Integer = Await locator.CountAsync().ConfigureAwait(False)
        If count <> 1 Then Throw New InvalidOperationException($"{description}: {DisplayFormatting.Number(count)} matches; calibrate selector in Settings.")
        Return locator
    End Function

    ''' <summary>Checks whether at least one of the elements matched by a locator is visible.</summary>
    ''' <param name="locator">The Playwright locator to inspect.</param>
    ''' <returns>A task whose result is True if any matching element is visible; otherwise, False.</returns>
    Private Shared Async Function VisibleAsync(locator As ILocator) As Task(Of Boolean)
        For Each item As ILocator In Await locator.AllAsync().ConfigureAwait(False)
            If Await item.IsVisibleAsync().ConfigureAwait(False) Then Return True
        Next
        Return False
    End Function


    ''' <summary>Collects text from the configured notification elements, or returns an empty string when no selector is configured.</summary>
    ''' <returns>A task whose result is the notification text joined by line breaks.</returns>
    Private Async Function NotificationsAsync() As Task(Of String)
        If Not AppSettings.SelectorConfigured(Me._settings.NotificationSelector) Then Return ""
        Dim items As IReadOnlyList(Of String) = Await Me._page.Locator(Me._settings.NotificationSelector).AllInnerTextsAsync().ConfigureAwait(False)
        Return String.Join(Environment.NewLine, items)
    End Function

    ''' <summary>Checks visible notifications for an exhausted usage quota.</summary>
    ''' <returns>A task whose result is True when a recognized quota notification is present; otherwise, False.</returns>
    Public Async Function CheckQuotaAsync() As Task(Of Boolean)
        Me._settings.Definition.EnsureQueueSupported()
        Await Me.CheckVerificationAsync().ConfigureAwait(False)
        Me.RequirePage()
        Dim notice As String = Await Me.NotificationsAsync().ConfigureAwait(False)
        If ResponseClassifier.IsQuota(notice) Then Return True
        Return False
    End Function

    ''' <summary>Opens the Playwright inspector for manual selector recording.</summary>
    ''' <returns>A task that represents completion of the asynchronous operation.</returns>
    Public Async Function InspectAsync() As Task
        Await Me.CheckVerificationAsync().ConfigureAwait(False)
        Me.RequirePage()
        Await Me._page.BringToFrontAsync().ConfigureAwait(False)
        Await Me._page.PauseAsync().ConfigureAwait(False)
    End Function

    ''' <summary>Navigates the active page to a URL for the selected provider.</summary>
    ''' <param name="url">The destination URL.</param>
    ''' <returns>A task that represents completion of the asynchronous operation.</returns>
    '''
    ''' <exception cref="InvalidOperationException">The destination URL does not belong to the selected chatbot.</exception>
    Public Async Function NavigateAsync(url As String) As Task
        Me.RequirePage()
        If Not Me._settings.IsProviderUrl(url) Then Throw New InvalidOperationException("Invalid chatbot URL.")
        Await Me._page.GotoAsync(url, New PageGotoOptions With {.WaitUntil = WaitUntilState.DOMContentLoaded}).ConfigureAwait(False)
        Await Me._page.BringToFrontAsync().ConfigureAwait(False)
    End Function

    ''' <summary>Starts a new conversation and verifies that the composer is ready.</summary>
    ''' <param name="token">The cancellation token for the operation.</param>
    ''' <returns>A task that represents completion of the asynchronous operation.</returns>
    '''
    ''' <exception cref="InvalidOperationException">The provider is unavailable, rejects navigation or does not expose a fresh ready composer.</exception>
    ''' <exception cref="OperationCanceledException">Cancellation has been requested.</exception>
    Public Async Function StartConversationAsync(token As CancellationToken) As Task
        Me._settings.Definition.EnsureQueueSupported()
        token.ThrowIfCancellationRequested()
        Await Me.CheckVerificationAsync().ConfigureAwait(False)
        Me.RequirePage()
        token.ThrowIfCancellationRequested()
        Await Me.RestoreMinimizedChromeAsync().ConfigureAwait(False)
        token.ThrowIfCancellationRequested()
        Me.CheckAuthenticationRejected()
        If Not Me._settings.IsProviderUrl(Me._page.Url) Then
            Throw New InvalidOperationException("The selected chatbot is not available. Sign in before starting the queue.")
        End If
        ' Direct navigation is preferred over localized or responsive sidebar controls.
        Me._report("Opening a new " & Me._settings.Provider.ToString() & " conversation at " & Me._settings.HomeUrl)
        Dim navigationResponse As IResponse = Nothing
        Try
            navigationResponse = Await Me._page.GotoAsync(Me._settings.HomeUrl,
                New PageGotoOptions With {
                    .WaitUntil = WaitUntilState.DOMContentLoaded,
                    .Timeout = AppSettings.Milliseconds(Me._settings.NewConversationTimeoutSeconds)}).ConfigureAwait(False)
        Catch ex As System.TimeoutException
            Me._report($"New conversation navigation timed out: {ex.Message}")
        End Try
        token.ThrowIfCancellationRequested()
        Await Me.CheckVerificationAsync().ConfigureAwait(False)
        If navigationResponse IsNot Nothing AndAlso navigationResponse.Status >= 400 Then
            Throw New InvalidOperationException($"{Me._settings.Provider} returned HTTP {navigationResponse.Status} while opening a new conversation. No request was sent. Check the browser.")
        End If
        Dim isChatGPT As Boolean = Me._settings.Definition.Workflow = ProviderWorkflow.ChatGPT
        Dim lastState As String = Await Me.WaitForFreshConversationAsync(token).ConfigureAwait(False)
        If Not String.Equals(lastState, "ready", StringComparison.Ordinal) Then
            Me._report($"Direct navigation did not confirm a new conversation: {lastState}. Checking the sidebar fallback.")
            If Await Me.TryOpenNewChatFromSidebarAsync(token).ConfigureAwait(False) Then
                lastState = Await Me.WaitForFreshConversationAsync(token).ConfigureAwait(False)
            End If
        End If
        If Not String.Equals(lastState, "ready", StringComparison.Ordinal) Then
            Throw New InvalidOperationException($"Could not confirm an empty new conversation. No image was submitted. Last state: {lastState}.")
        End If
        token.ThrowIfCancellationRequested()
        If Not isChatGPT Then Await Me.UniqueAsync(Me._page.Locator(Me._settings.EditorSelector), "Prompt editor").ConfigureAwait(False)
        token.ThrowIfCancellationRequested()
        If AppSettings.SelectorConfigured(Me._settings.ImageModeSelector) Then
            Dim mode As ILocator = Await Me.UniqueAsync(Me._page.Locator(Me._settings.ImageModeSelector), "Image creation control").ConfigureAwait(False)
            Await mode.ClickAsync().ConfigureAwait(False)
            If isChatGPT Then Await Me.WaitForChatGPTComposerAsync(requireUpload:=True, token:=token).ConfigureAwait(False)
        End If
        token.ThrowIfCancellationRequested()
        Me._chatGPTResponseBaseline = Array.Empty(Of String)()
        Me._chatGPTPreparedFileName = ""
        Me._geminiDownloadResponseCount = -1
        Me._geminiDownloadUserCount = -1
        Me._geminiDownloadResponseId = ""
        Me.ResetDirectImageState()
        Me._report("New conversation opened.")
    End Function

    ''' <summary>Waits for the provider's normal empty-conversation readiness evidence after either navigation or a sidebar action.</summary>
    ''' <param name="token">The operation cancellation token.</param>
    ''' <returns>Ready, or the last diagnostic state on timeout.</returns>
    Private Async Function WaitForFreshConversationAsync(token As CancellationToken) As Task(Of String)
        Dim timer As Stopwatch = Stopwatch.StartNew()
        Dim isChatGPT As Boolean = Me._settings.Definition.Workflow = ProviderWorkflow.ChatGPT
        Dim stable As New Stopwatch()
        Dim lastState As String = ""
        While timer.Elapsed < TimeSpan.FromSeconds(Me._settings.NewConversationTimeoutSeconds)
            token.ThrowIfCancellationRequested()
            Me.CheckAuthenticationRejected()
            If isChatGPT Then Await Me.CheckVerificationAsync().ConfigureAwait(False)
            If isChatGPT Then
                Dim emptyHome As Boolean = Me._settings.IsProviderUrl(Me._page.Url) AndAlso String.Equals(New Uri(Me._page.Url).AbsolutePath.TrimEnd("/"c), New Uri(Me._settings.HomeUrl).AbsolutePath.TrimEnd("/"c), StringComparison.OrdinalIgnoreCase) AndAlso
                   Await Me._page.Locator(Me._settings.UserTurnSelector).CountAsync().ConfigureAwait(False) = 0 AndAlso
                   Await Me._page.Locator(Me._settings.ResponseSelector).CountAsync().ConfigureAwait(False) = 0 AndAlso
                   Await Me._page.Locator("[data-turn-key]").CountAsync().ConfigureAwait(False) = 0
                Dim state As String = "waiting for empty conversation"
                If emptyHome Then
                    Dim editor As ILocator = Me.ChatGPTEditorLocator()
                    Dim composer As ILocator = Await Me.ChatGPTComposerAsync(editor).ConfigureAwait(False)
                    state = Await Me.ChatGPTComposerReadinessAsync(editor, composer, requireUpload:=True).ConfigureAwait(False)
                End If
                If state <> lastState Then
                    Me._report("ChatGPT new conversation: " & state)
                    lastState = state
                End If
                If state = "ready" Then
                    If Not stable.IsRunning Then stable.Start()
                    If stable.ElapsedMilliseconds >= ChatGPTComposerStableMilliseconds Then
                        Return "ready"
                    End If
                Else
                    stable.Reset()
                End If
            Else
                Dim state As String = If(Me._settings.Definition.Workflow = ProviderWorkflow.DirectImage, Await Me.DirectConversationReadinessAsync().ConfigureAwait(False), Await Me.GeminiConversationReadinessAsync().ConfigureAwait(False))
                If state <> lastState Then
                    Me._report($"{Me._settings.Definition.DisplayName} new conversation: {state}")
                    lastState = state
                End If
                If state = "ready" Then
                    If Me._settings.Definition.Workflow <> ProviderWorkflow.DirectImage Then Return "ready"
                    If Not stable.IsRunning Then stable.Start()
                    If stable.ElapsedMilliseconds >= DirectReadinessStableMilliseconds Then Return "ready"
                Else
                    stable.Reset()
                End If
            End If
            Await Task.Delay(Me._settings.ConversationPollMilliseconds, token).ConfigureAwait(False)
        End While
        Return If(lastState.Length = 0 OrElse String.Equals(lastState, "ready", StringComparison.Ordinal), "waiting for stable conversation readiness", lastState)
    End Function

    ''' <summary>Attempts the optional configured new-chat control without interacting with ambiguous controls or another provider.</summary>
    ''' <param name="token">The operation cancellation token.</param>
    ''' <returns>True when the new-chat control was clicked.</returns>
    Private Async Function TryOpenNewChatFromSidebarAsync(token As CancellationToken) As Task(Of Boolean)
        token.ThrowIfCancellationRequested()
        Me.RequirePage()
        Await Me.CheckVerificationAsync().ConfigureAwait(False)
        If Not Me._settings.IsProviderUrl(Me._page.Url) OrElse Not AppSettings.SelectorConfigured(Me._settings.NewChatSelector) Then Return False
        If Await VisibleAsync(Me._page.Locator(Me._settings.BusySelector)).ConfigureAwait(False) Then Return False
        Dim newChat As ILocator = Me._page.Locator(Me._settings.NewChatSelector).And(Me._page.Locator(":visible"))
        Try
            Dim matches As Integer = Await newChat.CountAsync().ConfigureAwait(False)
            If matches = 0 AndAlso AppSettings.SelectorConfigured(Me._settings.SidebarMenuSelector) Then
                Dim sidebar As ILocator = Me._page.Locator(Me._settings.SidebarMenuSelector).And(Me._page.Locator(":visible"))
                If Await sidebar.CountAsync().ConfigureAwait(False) <> 1 Then
                    Me._report("Sidebar fallback unavailable: sidebar control missing or ambiguous.")
                    Return False
                End If
                token.ThrowIfCancellationRequested()
                Await sidebar.ClickAsync(New LocatorClickOptions With {.Timeout = AppSettings.Milliseconds(Me._settings.ActionTimeoutSeconds)}).ConfigureAwait(False)
            End If
            Await newChat.First.WaitForAsync(New LocatorWaitForOptions With {.State = WaitForSelectorState.Visible, .Timeout = AppSettings.Milliseconds(Me._settings.ActionTimeoutSeconds)}).ConfigureAwait(False)
            If Await newChat.CountAsync().ConfigureAwait(False) <> 1 Then
                Me._report("Sidebar fallback unavailable: new conversation control is ambiguous.")
                Return False
            End If
            token.ThrowIfCancellationRequested()
            If Not Me._settings.IsProviderUrl(Me._page.Url) OrElse Await VisibleAsync(Me._page.Locator(Me._settings.BusySelector)).ConfigureAwait(False) Then Return False
            Me._report("Opening a new conversation using the sidebar fallback.")
            Await newChat.ClickAsync(New LocatorClickOptions With {.Timeout = AppSettings.Milliseconds(Me._settings.ActionTimeoutSeconds)}).ConfigureAwait(False)
            Return True
        Catch ex As PlaywrightException
            Me._report($"Sidebar fallback failed: {ex.Message}")
            Return False
        Catch ex As System.TimeoutException
            Me._report($"Sidebar fallback timed out: {ex.Message}")
            Return False
        End Try
    End Function

    ' Only interact with the visible upload menu. Its button is a toggle, so
    ' clicking unconditionally can close a menu that is already open.
    ''' <summary>Opens the attachment menu as needed and waits for a unique visible file upload action, reporting menu diagnostics on failure.</summary>
    ''' <param name="token">The cancellation token used to observe a request to stop the operation.</param>
    ''' <returns>A task whose result is the visible file upload action locator.</returns>
    '''
    ''' <exception cref="OperationCanceledException">Cancellation has been requested.</exception>
    ''' <exception cref="InvalidOperationException">The upload action is missing, ambiguous or does not become available within the configured attempts.</exception>
    Private Async Function FindUploadActionAsync(token As CancellationToken) As Task(Of ILocator)
        Dim action As ILocator = Me._page.Locator(Me._settings.UploadActionSelector).And(Me._page.Locator(":visible"))
        Dim menuButtons As ILocator = Me._page.Locator(Me._settings.AttachmentMenuSelector).And(Me._page.Locator(":visible"))
        Dim menuItems As ILocator = Me._page.GetByRole(AriaRole.Menuitem).And(Me._page.Locator(":visible"))
        For attempt As Integer = 1 To Me._settings.UploadMenuAttempts
            token.ThrowIfCancellationRequested()
            Dim matches As Integer = Await action.CountAsync().ConfigureAwait(False)
            If matches = 1 Then
                Me._report("Upload menu already open. Files action found.")
                Return action
            End If
            If matches > 1 Then Throw New InvalidOperationException("More than one visible Files action. No request sent.")

            Dim menu As ILocator = Await Me.UniqueAsync(menuButtons, "attachment menu button").ConfigureAwait(False)
            Dim expanded As String = Await menu.GetAttributeAsync("aria-expanded").ConfigureAwait(False)
            Dim itemsVisible As Integer = Await menuItems.CountAsync().ConfigureAwait(False)
            Me._report($"Attachment menu attempt {DisplayFormatting.Number(attempt)}/{DisplayFormatting.Number(Me._settings.UploadMenuAttempts)}: aria-expanded={If(expanded, "not present")}; visible menu items={DisplayFormatting.Number(itemsVisible)}.")
            If Not String.Equals(expanded, "true", StringComparison.OrdinalIgnoreCase) AndAlso itemsVisible = 0 Then
                token.ThrowIfCancellationRequested()
                Await menu.ClickAsync().ConfigureAwait(False)
            End If

            ' Poll the actual visible action; do not rely on the menu's animation
            ' or the previous response being stable enough to open the menu.
            Dim timer As Stopwatch = Stopwatch.StartNew()
            While timer.Elapsed < TimeSpan.FromSeconds(Me._settings.UploadMenuTimeoutSeconds)
                token.ThrowIfCancellationRequested()
                matches = Await action.CountAsync().ConfigureAwait(False)
                If matches = 1 Then
                    Me._report("Files action is visible.")
                    Return action
                End If
                If matches > 1 Then Throw New InvalidOperationException("More than one visible Files action. No request sent.")
                Await Task.Delay(Me._settings.UploadMenuPollMilliseconds, token).ConfigureAwait(False)
            End While
            ' A second attempt is safe only while preparing an unsent job.
            ' Do not toggle a visibly open menu or retry the Send action.
        Next

        ' Diagnose the actual menu controls without logging conversation content.
        For Each item As ILocator In Await menuItems.AllAsync().ConfigureAwait(False)
            token.ThrowIfCancellationRequested()
            Dim itemText As String = Await item.InnerTextAsync(New LocatorInnerTextOptions With {.Timeout = AppSettings.Milliseconds(Me._settings.MenuDiagnosticTimeoutSeconds)}).ConfigureAwait(False)
            Dim label As String = Await item.GetAttributeAsync("aria-label", New LocatorGetAttributeOptions With {.Timeout = AppSettings.Milliseconds(Me._settings.MenuDiagnosticTimeoutSeconds)}).ConfigureAwait(False)
            Me._report("Visible menu item: " & If(String.IsNullOrWhiteSpace(label), itemText, label))
        Next
        Me._report("Upload action was not found. No image has been submitted for this job.")
        Throw New InvalidOperationException("The chatbot did not display the Files option in the attachment menu. The image remains pending; no request was sent. See the menu diagnostics in Activity Log.")
    End Function

    ''' <summary>Counts attachments using the configured preview selector and provider-specific composer evidence.</summary>
    ''' <param name="preview">The configured attachment preview locator.</param>
    ''' <param name="composer">The locator for the form containing the current prompt editor and its attachment controls.</param>
    ''' <param name="fileName">The expected attachment file name, used to correlate preview evidence with the current request.</param>
    ''' <param name="requireReady">True to count only attachment evidence that confirms readiness of the expected image.</param>
    ''' <returns>A task whose result is the number of matching attachments.</returns>
    Private Async Function AttachmentCountAsync(preview As ILocator, composer As ILocator, fileName As String, Optional requireReady As Boolean = False) As Task(Of Integer)
        If Me._settings.Definition.Workflow = ProviderWorkflow.ChatGPT Then
            Dim modernCount As Integer = Await ChatGPTModernAttachmentEvidenceAsync(composer, fileName, requireReady).ConfigureAwait(False)
            If modernCount >= 0 Then Return modernCount
        End If
        Dim count As Integer = 0
        For Each item As ILocator In Await preview.AllAsync().ConfigureAwait(False)
            If Await item.IsVisibleAsync().ConfigureAwait(False) Then count += 1
        Next
        If Me._settings.Definition.Workflow = ProviderWorkflow.ChatGPT Then
            Dim evidence As Integer = Await ChatGPTAttachmentEvidenceAsync(composer, fileName, requireReady).ConfigureAwait(False)
            If requireReady AndAlso count <= 1 Then Return evidence
            count = Math.Max(count, evidence)
        End If
        Return count
    End Function


    ''' <summary>Determines whether the intended attachment is present and ready, optionally checking that the send control is actionable.</summary>
    ''' <param name="preview">The configured attachment preview locator.</param>
    ''' <param name="composer">The locator for the form containing the current prompt editor and its attachment controls.</param>
    ''' <param name="fileName">The expected attachment file name, used to correlate preview evidence with the current request.</param>
    ''' <param name="requireSend">True to require an actionable send control as part of attachment readiness.</param>
    ''' <returns>A task whose result describes attachment readiness.</returns>
    '''
    ''' <exception cref="InvalidOperationException">The attachment or send control is ambiguous, or the provider reports an attachment upload error.</exception>
    Private Async Function AttachmentReadinessAsync(preview As ILocator, composer As ILocator, fileName As String, requireSend As Boolean) As Task(Of String)
        If Me._settings.Definition.Workflow = ProviderWorkflow.DirectImage Then Return Await Me.DirectAttachmentReadinessAsync(preview, fileName, requireSend).ConfigureAwait(False)
        Dim count As Integer = Await Me.AttachmentCountAsync(preview, composer, fileName, requireReady:=True).ConfigureAwait(False)
        If count > 1 Then Throw New InvalidOperationException("More than one attachment was found. No request was sent.")
        If Me._settings.Definition.Workflow <> ProviderWorkflow.ChatGPT Then Return If(count = 1, "ready", "waiting for preview")
        ' Check status even before the thumbnail exists, to catch upload errors.
        Dim state As String = Await ChatGPTAttachmentStateAsync(composer).ConfigureAwait(False)
        If state = "upload error" Then Throw New InvalidOperationException($"ChatGPT reported an attachment upload error for '{fileName}'. No request was sent.")
        If state <> "idle" Then Return state
        If count <> 1 Then Return "waiting for loaded named preview"
        If requireSend Then
            Dim send As ILocator = Me._page.Locator(Me._settings.SendSelector).And(Me._page.Locator(":visible"))
            Dim matches As Integer = Await send.CountAsync().ConfigureAwait(False)
            If matches > 1 Then Throw New InvalidOperationException("More than one visible Send button. No request was sent.")
            If matches <> 1 OrElse Not Await send.IsEnabledAsync().ConfigureAwait(False) Then Return "waiting for enabled Send button"
        End If
        Return "ready"
    End Function

    ''' <summary>Waits for stable confirmation of the intended attachment before allowing a request to be sent.</summary>
    ''' <param name="preview">The configured attachment preview locator.</param>
    ''' <param name="composer">The locator for the form containing the current prompt editor and its attachment controls.</param>
    ''' <param name="fileName">The expected attachment file name, used to correlate preview evidence with the current request.</param>
    ''' <param name="token">The cancellation token used to observe a request to stop the operation.</param>
    ''' <param name="requireSend">True to require an actionable send control as part of attachment readiness.</param>
    ''' <returns>A task that represents completion of the asynchronous operation.</returns>
    '''
    ''' <exception cref="OperationCanceledException">Cancellation has been requested.</exception>
    ''' <exception cref="InvalidOperationException">The expected attachment is not confirmed ready within the configured timeout.</exception>
    Private Async Function WaitForAttachmentAsync(preview As ILocator, composer As ILocator, fileName As String, token As CancellationToken, Optional requireSend As Boolean = False) As Task
        Dim timer As Stopwatch = Stopwatch.StartNew()
        Dim readySince As New Stopwatch()
        Dim isChatGPT As Boolean = Me._settings.Definition.Workflow = ProviderWorkflow.ChatGPT
        Dim timeoutSeconds As Integer = If(requireSend, Me._settings.SendEnabledTimeoutSeconds, Me._settings.AttachmentPreviewTimeoutSeconds)
        Dim lastState As String = ""
        While timer.Elapsed < TimeSpan.FromSeconds(timeoutSeconds)
            token.ThrowIfCancellationRequested()
            Await Me.CheckVerificationAsync().ConfigureAwait(False)
            Dim state As String = Await Me.AttachmentReadinessAsync(preview, composer, fileName, requireSend).ConfigureAwait(False)
            token.ThrowIfCancellationRequested()
            If (isChatGPT OrElse Me._settings.Definition.Workflow = ProviderWorkflow.DirectImage) AndAlso Not String.Equals(state, lastState, StringComparison.Ordinal) Then
                Me._report($"{Me._settings.Definition.DisplayName} attachment: {state} — {fileName}")
            End If
            lastState = state
            If state = "ready" Then
                If Not isChatGPT AndAlso Me._settings.Definition.Workflow <> ProviderWorkflow.DirectImage Then Return
                If Not readySince.IsRunning Then readySince.Start()
                If readySince.ElapsedMilliseconds >= If(isChatGPT, ChatGPTAttachmentStableMilliseconds, DirectReadinessStableMilliseconds) Then Return
            Else
                readySince.Reset()
            End If
            Await Task.Delay(Me._settings.UploadMenuPollMilliseconds, token).ConfigureAwait(False)
        End While
        token.ThrowIfCancellationRequested()
        If isChatGPT AndAlso composer IsNot Nothing Then
            ' Report only accessible control names from the composer, not the prompt or page content.
            Dim labels As String() = Await composer.EvaluateAllAsync(Of String())("roots => roots.length === 1 ? [...roots[0].querySelectorAll('button,[role=button]')].filter(el => el.getClientRects().length).map(el => el.getAttribute('aria-label') || el.getAttribute('title') || el.getAttribute('data-testid') || '').filter(Boolean) : []").ConfigureAwait(False)
            Me._report("Visible ChatGPT composer controls: " & String.Join(" | ", labels))
        End If
        token.ThrowIfCancellationRequested()
        If isChatGPT Then
            Throw New InvalidOperationException($"ChatGPT attachment '{fileName}' did not become ready in {DisplayFormatting.Number(timeoutSeconds)} s (last state: {lastState}). No request was sent.")
        End If
        Throw New InvalidOperationException($"The file was supplied to the browser, but its attachment preview could not be confirmed. No request was sent. Last state: {lastState}. Check the attachment preview selector in Settings.")
    End Function

    ''' <summary>Removes unsent image request content from the composer and verifies that the editor is clear.</summary>
    ''' <param name="editor">The locator identifying the current prompt editor.</param>
    ''' <param name="token">The cancellation token used to observe a request to stop the operation.</param>
    ''' <returns>A task that represents completion of the asynchronous operation.</returns>
    '''
    ''' <exception cref="OperationCanceledException">Cancellation has been requested.</exception>
    ''' <exception cref="InvalidOperationException">The unsent draft cannot be cleared safely.</exception>
    Private Async Function ClearImageRequestDraftAsync(editor As ILocator, token As CancellationToken) As Task
        Const readTextScript As String = "el => typeof el.value === 'string' ? el.value : (el.innerText || '')"
        token.ThrowIfCancellationRequested()
        Dim draft As String = Await editor.EvaluateAsync(Of String)(readTextScript).ConfigureAwait(False)
        token.ThrowIfCancellationRequested()
        If String.IsNullOrWhiteSpace(draft) Then Return

        ' Clear only the unsent text in the selected editor using normal input events.
        Me._report("Composer contains unsent text. Clearing the draft automatically.")
        Dim timeout As Single = AppSettings.Milliseconds(Me._settings.ActionTimeoutSeconds)
        Await editor.FillAsync(String.Empty, New LocatorFillOptions With {.Timeout = timeout}).ConfigureAwait(False)
        token.ThrowIfCancellationRequested()
        draft = Await editor.EvaluateAsync(Of String)(readTextScript).ConfigureAwait(False)
        token.ThrowIfCancellationRequested()
        If Not String.IsNullOrWhiteSpace(draft) Then
            ' Some contenteditable editors restore their internal text after Fill.
            ' Use keyboard editing as a fallback, scoped to the same editor.
            Await editor.PressAsync("Control+a", New LocatorPressOptions With {.Timeout = timeout}).ConfigureAwait(False)
            token.ThrowIfCancellationRequested()
            Await editor.PressAsync("Backspace", New LocatorPressOptions With {.Timeout = timeout}).ConfigureAwait(False)
            token.ThrowIfCancellationRequested()
        End If

        ' Give the editor a short opportunity to synchronize its draft state.
        Await Task.Delay(250, token).ConfigureAwait(False)
        draft = Await editor.EvaluateAsync(Of String)(readTextScript).ConfigureAwait(False)
        token.ThrowIfCancellationRequested()
        If Not String.IsNullOrWhiteSpace(draft) Then
            Throw New InvalidOperationException("Could not clear the unsent composer text. No request was sent.")
        End If
        Me._report("Unsent composer text cleared.")
    End Function

    ''' <summary>Normalizes browser line endings and non-breaking spaces for draft verification.</summary>
    ''' <param name="value">The prompt or rendered editor text.</param>
    ''' <returns>The comparable text, preserving internal line breaks and blank lines.</returns>
    Private Shared Function NormalizeMetaAIPrompt(value As String) As String
        Return value.Replace(vbCrLf, vbLf, StringComparison.Ordinal).Replace(vbCr, vbLf, StringComparison.Ordinal).Replace(ChrW(&HA0), " "c).Trim()
    End Function

    ''' <summary>Inserts a multiline Meta AI prompt without replacing inline attachments.</summary>
    ''' <param name="editor">The active Lexical editor.</param>
    ''' <param name="prompt">The complete prompt text.</param>
    ''' <param name="token">The cancellation token for the operation.</param>
    ''' <returns>A task representing the preparation operation.</returns>
    '''
    ''' <exception cref="InvalidOperationException"></exception>
    Private Async Function InsertMetaAIPromptAsync(editor As ILocator, prompt As String, token As CancellationToken) As Task
        Me._metaAIPreparedPrompt = Nothing
        Me._metaAIInitialEditorText = NormalizeMetaAIPrompt(Await editor.EvaluateAsync(Of String)("el => el.innerText || ''").ConfigureAwait(False))
        Dim lines As String() = prompt.Replace(vbCrLf, vbLf, StringComparison.Ordinal).Replace(vbCr, vbLf, StringComparison.Ordinal).Split(ChrW(10))
        Me._report($"Inserting Meta AI prompt ({DisplayFormatting.Number(lines.Length)} lines; {DisplayFormatting.Number(prompt.Length)} characters) without replacing composer contents.")
        Dim timeout As Single = AppSettings.Milliseconds(Me._settings.ActionTimeoutSeconds)
        Await editor.PressAsync("Control+End", New LocatorPressOptions With {.Timeout = timeout}).ConfigureAwait(False)
        For index As Integer = 0 To lines.Length - 1
            token.ThrowIfCancellationRequested()
            If Not Await editor.EvaluateAsync(Of Boolean)("el => el === document.activeElement || el.contains(document.activeElement)").ConfigureAwait(False) Then
                Throw New InvalidOperationException("Meta AI prompt editor lost focus during text insertion. No Send click was attempted.")
            End If
            ' InsertText handles one line at a time; Shift+Enter creates a soft line break.
            If index > 0 Then Await editor.PressAsync("Shift+Enter", New LocatorPressOptions With {.Timeout = timeout}).ConfigureAwait(False)
            token.ThrowIfCancellationRequested()
            If lines(index).Length > 0 Then
                If Not Await editor.EvaluateAsync(Of Boolean)("el => el === document.activeElement || el.contains(document.activeElement)").ConfigureAwait(False) Then
                    Throw New InvalidOperationException("Meta AI prompt editor lost focus during text insertion. No Send click was attempted.")
                End If
                Await Me._page.Keyboard.InsertTextAsync(lines(index)).ConfigureAwait(False)
            End If
        Next
        Me._metaAIPreparedPrompt = NormalizeMetaAIPrompt(prompt)
        Try
            Await Me.VerifyMetaAIPromptAsync(token).ConfigureAwait(False)
        Catch
            Me._metaAIPreparedPrompt = Nothing
            Throw
        End Try
        Me._report($"Meta AI complete prompt verified ({DisplayFormatting.Number(lines.Length)} lines).")
    End Function

    ''' <summary>Verifies the full prepared prompt before allowing Meta AI to submit it.</summary>
    ''' <param name="token">The cancellation token for the operation.</param>
    ''' <returns>A task representing the verification operation.</returns>
    '''
    ''' <exception cref="InvalidOperationException"></exception>
    Private Async Function VerifyMetaAIPromptAsync(token As CancellationToken) As Task
        If Me._metaAIPreparedPrompt Is Nothing Then Throw New InvalidOperationException("No verified Meta AI prompt. No Send click was attempted.")
        Dim editor As ILocator = Await Me.UniqueAsync(Me._page.Locator(Me._settings.EditorSelector), "Meta AI prompt editor").ConfigureAwait(False)
        Dim timer As Stopwatch = Stopwatch.StartNew()
        Dim actual As String = ""
        Do
            token.ThrowIfCancellationRequested()
            actual = NormalizeMetaAIPrompt(Await editor.EvaluateAsync(Of String)("el => el.innerText || ''").ConfigureAwait(False))
            If Me._metaAIInitialEditorText.Length > 0 AndAlso actual.StartsWith(Me._metaAIInitialEditorText, StringComparison.Ordinal) Then
                actual = actual.Substring(Me._metaAIInitialEditorText.Length).Trim()
            End If
            If String.Equals(actual, Me._metaAIPreparedPrompt, StringComparison.Ordinal) Then Return
            If timer.ElapsedMilliseconds >= 1000 Then Exit Do
            Await Task.Delay(100, token).ConfigureAwait(False)
        Loop
        Throw New InvalidOperationException($"Meta AI prompt is incomplete or changed (expected {DisplayFormatting.Number(Me._metaAIPreparedPrompt.Length)} characters; found {DisplayFormatting.Number(actual.Length)}). No Send click was attempted.")
    End Function

    ''' <summary>Attaches the source image and fills the composer without sending it.</summary>
    ''' <param name="imagePath">The path of the local source image.</param>
    ''' <param name="prompt">The text to place in the composer.</param>
    ''' <param name="token">The cancellation token for the operation.</param>
    ''' <param name="requireEmptyDraft">Whether to reject unsent text instead of clearing it, as required for follow-ups.</param>
    ''' <returns>A task that represents completion of the asynchronous operation.</returns>
    '''
    ''' <exception cref="InvalidOperationException">The page, composer, attachment or upload controls are not in a state that permits preparing a new request safely.</exception>
    ''' <exception cref="FileNotFoundException">The source image file no longer exists.</exception>
    ''' <exception cref="OperationCanceledException">Cancellation has been requested.</exception>
    Public Async Function PrepareAsync(imagePath As String, prompt As String, token As CancellationToken, Optional requireEmptyDraft As Boolean = False) As Task
        Me._settings.Definition.EnsureQueueSupported()
        Me._chatGPTPreparedFileName = ""
        Me._directPreparedFile = ""
        Me._metaAIPreparedPrompt = Nothing
        Await Me.CheckVerificationAsync().ConfigureAwait(False)
        Me.RequirePage()
        token.ThrowIfCancellationRequested()
        Await Me.RestoreMinimizedChromeAsync().ConfigureAwait(False)
        token.ThrowIfCancellationRequested()
        If Await VisibleAsync(Me._page.Locator(Me._settings.BusySelector)).ConfigureAwait(False) Then Throw New InvalidOperationException("The chatbot is still generating.")
        If Me._settings.Provider = ChatProvider.MetaAI Then Await Me.CaptureMetaAIHistoryAsync(token).ConfigureAwait(False)
        If Me._settings.Definition.Workflow = ProviderWorkflow.ChatGPT AndAlso AppSettings.SelectorConfigured(Me._settings.DownloadDialogSelector) Then
            If Await VisibleAsync(Me._page.Locator(Me._settings.DownloadDialogSelector)).ConfigureAwait(False) Then Throw New InvalidOperationException("Close the open ChatGPT dialog before continuing. No request was sent.")
        End If
        Dim editor As ILocator
        Dim composer As ILocator = Nothing
        If Me._settings.Definition.Workflow = ProviderWorkflow.ChatGPT Then
            editor = Me.ChatGPTEditorLocator()
            composer = Await Me.WaitForChatGPTComposerAsync(requireUpload:=True, token:=token).ConfigureAwait(False)
        Else
            editor = Await Me.UniqueAsync(Me._page.Locator(Me._settings.EditorSelector), "Prompt editor").ConfigureAwait(False)
        End If
        Dim preview As ILocator = If(composer Is Nothing, Me._page.Locator(Me._settings.AttachmentPreviewSelector), composer.Locator(Me._settings.AttachmentPreviewSelector))
        If Await Me.AttachmentCountAsync(preview, composer, Path.GetFileName(imagePath)).ConfigureAwait(False) <> 0 Then Throw New InvalidOperationException("Composer already contains an attachment. Remove it before starting.")
        If requireEmptyDraft Then
            If Not String.IsNullOrWhiteSpace(Await editor.EvaluateAsync(Of String)("el => typeof el.value === 'string' ? el.value : (el.innerText || '')").ConfigureAwait(False)) Then Throw New InvalidOperationException("Composer already contains text. The follow-up was not sent.")
        Else
            Await Me.ClearImageRequestDraftAsync(editor, token).ConfigureAwait(False)
        End If
        token.ThrowIfCancellationRequested()
        ' Follow the sequence captured by Codegen in the user's Spanish Gemini UI.
        Me._report("Checking attachment controls.")
        ' Use the exact input associated with the chooser raised by the Files action.
        ' No global input selector, index, or guess is needed.
        Dim absolutePath As String = Path.GetFullPath(imagePath)
        If Not File.Exists(absolutePath) Then Throw New FileNotFoundException("The source image to attach was not found.", absolutePath)
        If AppSettings.SelectorConfigured(Me._settings.DirectFileInputSelector) Then
            Dim input As ILocator = Await Me.UniqueAsync(Me._page.Locator(Me._settings.DirectFileInputSelector), "File input").ConfigureAwait(False)
            Await input.SetInputFilesAsync(absolutePath, New LocatorSetInputFilesOptions With {.Timeout = AppSettings.Milliseconds(Me._settings.FileUploadTimeoutSeconds)}).ConfigureAwait(False)
        Else
            Dim action As ILocator = Await Me.FindUploadActionAsync(token).ConfigureAwait(False)
            Dim chooser As IFileChooser
            Me._report($"Waiting for the file chooser (timeout: {DisplayFormatting.Number(Me._settings.FileChooserTimeoutSeconds)} s).")
            Try
                chooser = Await Me._page.RunAndWaitForFileChooserAsync(Function() action.ClickAsync(),
                    New PageRunAndWaitForFileChooserOptions With {.Timeout = AppSettings.Milliseconds(Me._settings.FileChooserTimeoutSeconds)}).ConfigureAwait(False)
            Catch ex As System.TimeoutException
                Throw New InvalidOperationException("The file chooser did not open. No request was sent. Check the upload selector in Settings.", ex)
            End Try
            token.ThrowIfCancellationRequested()
            Await chooser.SetFilesAsync(absolutePath, New FileChooserSetFilesOptions With {.Timeout = AppSettings.Milliseconds(Me._settings.FileUploadTimeoutSeconds)}).ConfigureAwait(False)
        End If
        Me._report("File supplied to browser: " & Path.GetFileName(absolutePath))
        Me._report($"Waiting for the attachment preview (timeout: {DisplayFormatting.Number(Me._settings.AttachmentPreviewTimeoutSeconds)} s).")
        Await Me.WaitForAttachmentAsync(preview, composer, Path.GetFileName(absolutePath), token).ConfigureAwait(False)
        token.ThrowIfCancellationRequested()
        Me._report(If(Me._settings.Definition.Workflow = ProviderWorkflow.ChatGPT, "Attachment processed and preview confirmed: ", "Attachment preview confirmed: ") & Path.GetFileName(absolutePath))
        token.ThrowIfCancellationRequested()
        If Me._settings.Provider = ChatProvider.MetaAI Then
            Await Me.InsertMetaAIPromptAsync(editor, prompt, token).ConfigureAwait(False)
        Else
            Await editor.FillAsync(prompt).ConfigureAwait(False)
        End If
        token.ThrowIfCancellationRequested()
        If Me._settings.Definition.Workflow = ProviderWorkflow.ChatGPT Then
            Await Me.WaitForAttachmentAsync(preview, composer, Path.GetFileName(absolutePath), token, requireSend:=True).ConfigureAwait(False)
            Me._chatGPTPreparedFileName = Path.GetFileName(absolutePath)
        ElseIf Me._settings.Definition.Workflow = ProviderWorkflow.DirectImage Then
            Await Me.WaitForAttachmentAsync(preview, Nothing, Path.GetFileName(absolutePath), token, requireSend:=True).ConfigureAwait(False)
            Me._directPreparedFile = Path.GetFileName(absolutePath)
        End If
        token.ThrowIfCancellationRequested()
        If Me._settings.Provider = ChatProvider.MetaAI Then Await Me.VerifyMetaAIPromptAsync(token).ConfigureAwait(False)
        Me._report("Attachment and prompt ready.")
    End Function

    ' Text-only message in the CURRENT conversation (no attachment). The previous
    ' image and the previous answer are already part of the chat context, so the
    ' follow-up only needs to carry the user's additional instructions.
    ''' <summary>Fills an empty composer with the supplied follow-up text without sending it.</summary>
    ''' <param name="text">The text to place in the composer.</param>
    ''' <param name="token">The cancellation token for the operation.</param>
    ''' <returns>A task that represents completion of the asynchronous operation.</returns>
    '''
    ''' <exception cref="InvalidOperationException">The page or composer is not in a state that permits preparing the follow-up safely.</exception>
    ''' <exception cref="OperationCanceledException">Cancellation has been requested.</exception>
    Public Async Function PrepareFollowUpAsync(text As String, token As CancellationToken) As Task
        Me._settings.Definition.EnsureQueueSupported()
        Me._chatGPTPreparedFileName = ""
        Me._metaAIPreparedPrompt = Nothing
        Await Me.CheckVerificationAsync().ConfigureAwait(False)
        Me.RequirePage()
        token.ThrowIfCancellationRequested()
        Await Me.RestoreMinimizedChromeAsync().ConfigureAwait(False)
        token.ThrowIfCancellationRequested()
        If Await VisibleAsync(Me._page.Locator(Me._settings.BusySelector)).ConfigureAwait(False) Then Throw New InvalidOperationException("The chatbot is still generating. The follow-up was not sent.")
        If Me._settings.Definition.Workflow = ProviderWorkflow.ChatGPT AndAlso AppSettings.SelectorConfigured(Me._settings.DownloadDialogSelector) Then
            If Await VisibleAsync(Me._page.Locator(Me._settings.DownloadDialogSelector)).ConfigureAwait(False) Then Throw New InvalidOperationException("Close the open ChatGPT dialog before continuing. The follow-up was not sent.")
        End If
        Dim editor As ILocator
        Dim composer As ILocator = Nothing
        If Me._settings.Definition.Workflow = ProviderWorkflow.ChatGPT Then
            editor = Me.ChatGPTEditorLocator()
            composer = Await Me.WaitForChatGPTComposerAsync(requireUpload:=False, token:=token).ConfigureAwait(False)
        Else
            editor = Await Me.UniqueAsync(Me._page.Locator(Me._settings.EditorSelector), "Prompt editor").ConfigureAwait(False)
        End If
        Dim preview As ILocator = If(composer Is Nothing, Me._page.Locator(Me._settings.AttachmentPreviewSelector), composer.Locator(Me._settings.AttachmentPreviewSelector))
        If Await Me.AttachmentCountAsync(preview, composer, "").ConfigureAwait(False) <> 0 Then Throw New InvalidOperationException("Composer contains an attachment. The follow-up was not sent.")
        If Not String.IsNullOrWhiteSpace(Await editor.EvaluateAsync(Of String)("el => typeof el.value === 'string' ? el.value : (el.innerText || '')").ConfigureAwait(False)) Then Throw New InvalidOperationException("Composer already contains text. The follow-up was not sent.")
        If Me._settings.Provider = ChatProvider.MetaAI Then
            Await Me.InsertMetaAIPromptAsync(editor, text, token).ConfigureAwait(False)
        Else
            Await editor.FillAsync(text).ConfigureAwait(False)
        End If
        Me._report("Follow-up text ready.")
    End Function

    ''' <summary>Submits the prepared composer after checking its readiness.</summary>
    ''' <param name="token">The cancellation token for the operation.</param>
    ''' <param name="textOnlyFollowUp">Whether this submission is a follow-up without an attachment.</param>
    ''' <param name="expectedImagePath">The original path for a follow-up with an attachment; enables a final Gemini preview check.</param>
    ''' <returns>A task that represents completion of the asynchronous operation.</returns>
    '''
    ''' <exception cref="InvalidOperationException">The prepared attachment or composer is no longer ready for submission.</exception>
    ''' <exception cref="OperationCanceledException">Cancellation has been requested.</exception>
    Public Async Function SendAsync(token As CancellationToken, Optional textOnlyFollowUp As Boolean = False, Optional expectedImagePath As String = Nothing) As Task
        Me._settings.Definition.EnsureQueueSupported()
        Await Me.CheckVerificationAsync().ConfigureAwait(False)
        token.ThrowIfCancellationRequested()
        Dim send As ILocator = Await Me.UniqueAsync(Me._page.Locator(Me._settings.SendSelector), "Send button").ConfigureAwait(False)
        Await Assertions.Expect(send).ToBeEnabledAsync(New LocatorAssertionsToBeEnabledOptions With {.Timeout = AppSettings.Milliseconds(Me._settings.SendEnabledTimeoutSeconds)}).ConfigureAwait(False)
        token.ThrowIfCancellationRequested()
        If Me._settings.Definition.Workflow = ProviderWorkflow.DirectImage Then
            If Me._settings.Provider = ChatProvider.MetaAI Then Await Me.CaptureMetaAISubmissionAsync(token).ConfigureAwait(False)
            Await Me.ValidateDirectSubmissionAsync(textOnlyFollowUp, token).ConfigureAwait(False)
        ElseIf textOnlyFollowUp Then
            ' No attachment is involved. Only recheck composer and response identity.
            If Me._settings.Definition.Workflow = ProviderWorkflow.ChatGPT Then
                Await Me.WaitForChatGPTComposerAsync(requireUpload:=False, token:=token).ConfigureAwait(False)
                Await Me.ConfirmChatGPTBaselineAsync().ConfigureAwait(False)
            End If
        ElseIf Me._settings.Definition.Workflow = ProviderWorkflow.ChatGPT Then
            If String.IsNullOrEmpty(Me._chatGPTPreparedFileName) Then Throw New InvalidOperationException("No confirmed ChatGPT attachment. No request was sent.")
            Dim composer As ILocator = Await Me.WaitForChatGPTComposerAsync(requireUpload:=False, token:=token).ConfigureAwait(False)
            Dim preview As ILocator = composer.Locator(Me._settings.AttachmentPreviewSelector)
            ' Recheck the attachment immediately before the single Send click.
            If Await Me.AttachmentReadinessAsync(preview, composer, Me._chatGPTPreparedFileName, requireSend:=True).ConfigureAwait(False) <> "ready" Then
                Await Me.WaitForAttachmentAsync(preview, composer, Me._chatGPTPreparedFileName, token, requireSend:=True).ConfigureAwait(False)
            End If
            Await Me.ConfirmChatGPTBaselineAsync().ConfigureAwait(False)
            token.ThrowIfCancellationRequested()
            If Await Me.AttachmentReadinessAsync(preview, composer, Me._chatGPTPreparedFileName, requireSend:=True).ConfigureAwait(False) <> "ready" Then
                Throw New InvalidOperationException("ChatGPT attachment readiness changed before submission. No request was sent.")
            End If
            Me._chatGPTPreparedFileName = ""
        ElseIf Not String.IsNullOrEmpty(expectedImagePath) Then
            Dim preview As ILocator = Me._page.Locator(Me._settings.AttachmentPreviewSelector)
            If Not String.Equals(Await Me.AttachmentReadinessAsync(preview, Nothing, Path.GetFileName(expectedImagePath), requireSend:=True).ConfigureAwait(False), "ready", StringComparison.Ordinal) Then
                Throw New InvalidOperationException("Gemini follow-up attachment is no longer ready. No follow-up was sent.")
            End If
        End If
        If Me._settings.Provider = ChatProvider.MetaAI Then Await Me.VerifyMetaAIPromptAsync(token).ConfigureAwait(False)
        token.ThrowIfCancellationRequested()
        Await send.ClickAsync().ConfigureAwait(False)
        If Me._settings.Provider = ChatProvider.MetaAI Then Me._metaAIPreparedPrompt = Nothing
    End Function

    ''' <summary>Counts assistant responses; for ChatGPT, confirms and uses the logical response baseline rather than the number of currently rendered turns.</summary>
    ''' <returns>A task whose result is the logical baseline count for ChatGPT, or the number of matching response elements for Gemini.</returns>
    Public Async Function ResponseCountAsync() As Task(Of Integer)
        Me._settings.Definition.EnsureQueueSupported()
        If Me._settings.Definition.Workflow = ProviderWorkflow.DirectImage Then Return Await Me.CaptureDirectCountAsync(False).ConfigureAwait(False)
        If Me._settings.Definition.Workflow = ProviderWorkflow.ChatGPT Then
            Await Me.ConfirmChatGPTBaselineAsync().ConfigureAwait(False)
            ' The logical completed-turn count must not decrease when ChatGPT
            ' virtualizes its DOM. MainForm still checks it against its send count.
            Return Me._chatGPTResponseBaseline.Length
        End If
        Return Await Me._page.Locator(Me._settings.ResponseSelector).CountAsync().ConfigureAwait(False)
    End Function

    ''' <summary>Counts user turns in the active conversation.</summary>
    ''' <returns>A task whose result is the number of matching user turns.</returns>
    Public Async Function UserTurnCountAsync() As Task(Of Integer)
        Me._settings.Definition.EnsureQueueSupported()
        If Me._settings.Definition.Workflow = ProviderWorkflow.DirectImage Then Return Await Me.CaptureDirectCountAsync(True).ConfigureAwait(False)
        Return Await Me._page.Locator(Me._settings.UserTurnSelector).CountAsync().ConfigureAwait(False)
    End Function

    ''' <summary>Monitors the new assistant response until an outcome is confirmed or a timeout occurs.</summary>
    ''' <param name="previousResponses">The assistant-response count before submission.</param>
    ''' <param name="previousUsers">The user-turn count before submission.</param>
    ''' <param name="token">The cancellation token for the operation.</param>
    ''' <returns>A task whose result contains the classified generation state, diagnostic detail and identified response locator.</returns>
    '''
    ''' <exception cref="OperationCanceledException">Cancellation has been requested.</exception>
    Public Async Function WaitForResultAsync(previousResponses As Integer, previousUsers As Integer, token As CancellationToken) As Task(Of GenerationResult)
        Me._settings.Definition.EnsureQueueSupported()
        If Me._settings.Definition.Workflow = ProviderWorkflow.DirectImage Then Return Await Me.WaitForDirectResultAsync(previousResponses, previousUsers, token).ConfigureAwait(False)
        Dim timer As Stopwatch = Stopwatch.StartNew()
        Dim stable As Integer = 0
        Dim lastSignature As String = ""
        Dim lastDiagnostic As String = ""
        Dim observedNewKey As String = ""
        Dim choiceGate As New ChatGPTChoiceGate()
        Dim preferenceImageCount As Integer = 0
        Me._chatGPTExpectedDownloadCount = 0
        Dim lastChoiceNotice As String = ""
        Dim isChatGPT As Boolean = (Me._settings.Definition.Workflow = ProviderWorkflow.ChatGPT)
        Dim scrollPending As Boolean = Me._settings.AutoScrollAfterSubmit
        Me._geminiDownloadResponseCount = -1
        Me._geminiDownloadUserCount = -1
        Me._geminiDownloadResponseId = ""
        While timer.Elapsed < TimeSpan.FromSeconds(Me._settings.ResponseTimeoutSeconds)
            token.ThrowIfCancellationRequested()
            Await Me.CheckVerificationAsync().ConfigureAwait(False)
            If Await Me.RestoreMinimizedChromeAsync().ConfigureAwait(False) Then
                stable = 0
                lastSignature = ""
                Await Task.Delay(Me._settings.WindowRestoreDelayMilliseconds, token).ConfigureAwait(False)
            End If
            token.ThrowIfCancellationRequested()
            If scrollPending AndAlso timer.ElapsedMilliseconds >= Me._settings.PostSubmitScrollDelayMilliseconds Then
                scrollPending = Not Await Me.TryScrollConversationAsync(token).ConfigureAwait(False)
            End If
            Dim notice As String = ResponseClassifier.CleanResponseText(Await Me.NotificationsAsync().ConfigureAwait(False))
            If ResponseClassifier.IsQuota(notice) Then Return New GenerationResult With {.State = JobStatus.QuotaExceeded, .Detail = notice}
            Dim responses As ILocator = Me._page.Locator(Me._settings.ResponseSelector)
            Dim responseCount As Integer = Await responses.CountAsync().ConfigureAwait(False)
            Dim users As Integer = Await Me.UserTurnCountAsync().ConfigureAwait(False)
            Dim latest As ILocator = Nothing
            Dim currentTurnKey As String = ""
            Dim turnDiagnostic As String = ""
            If isChatGPT Then
                Dim snapshot As String()() = Await ReadChatGPTResponseSnapshotAsync(responses).ConfigureAwait(False)
                Dim keys As String() = snapshot(0)
                Dim outerKeys As String() = snapshot(1)
                Dim newKeys As String() = keys.Except(Me._chatGPTResponseBaseline, StringComparer.Ordinal).ToArray()
                Dim expectedKeys As String() = Me._chatGPTResponseBaseline.Concat(newKeys).ToArray()
                Dim matchedPrevious As Integer = Me._chatGPTResponseBaseline.Count(Function(key As String) outerKeys.Contains(key, StringComparer.Ordinal))
                turnDiagnostic = $"previous response keys={DisplayFormatting.Number(previousResponses)}; current={DisplayFormatting.Number(keys.Length)}; new={DisplayFormatting.Number(newKeys.Length)}; previous outer turns present={DisplayFormatting.Number(matchedPrevious)}/{DisplayFormatting.Number(previousResponses)}; user matches={DisplayFormatting.Number(users)}."
                If Me._chatGPTResponseBaseline.Length <> previousResponses OrElse
                   newKeys.Length > 1 OrElse users > previousUsers + 1 Then
                    Return New GenerationResult With {.State = JobStatus.Failed, .Detail = "Unexpected ChatGPT conversation changes. Queue stopped to avoid using the wrong response. " & turnDiagnostic}
                End If
                Dim hasAnchor As Boolean = previousResponses = 0 OrElse matchedPrevious > 0
                If Not hasAnchor OrElse Not ChatGPTTurnOrderConfirmed(keys, outerKeys, expectedKeys) Then
                    ' Do not classify a response without a continuity anchor or
                    ' with ambiguous identities. Missing older turns alone are OK.
                    stable = 0
                    lastSignature = ""
                    choiceGate.ResetReadiness()
                    Me.ReportResponseProgress("ChatGPT response monitor: waiting for consistent turn identities; " & turnDiagnostic, lastDiagnostic)
                    Await Task.Delay(Me._settings.ResponsePollMilliseconds, token).ConfigureAwait(False)
                    Continue While
                End If
                If newKeys.Length = 1 Then
                    ' The key has been validated as a safe ASCII attribute value.
                    currentTurnKey = newKeys(0)
                    If observedNewKey.Length > 0 AndAlso Not String.Equals(observedNewKey, currentTurnKey, StringComparison.Ordinal) Then
                        Return New GenerationResult With {.State = JobStatus.Failed, .Detail = "The new ChatGPT response key changed during monitoring. Queue stopped to avoid using the wrong response. " & turnDiagnostic}
                    End If
                    observedNewKey = currentTurnKey
                    latest = responses.And(Me._page.Locator("[data-turn-key='" & currentTurnKey & "']"))
                Else
                    stable = 0
                    lastSignature = ""
                    choiceGate.ResetReadiness()
                    Me.ReportResponseProgress("ChatGPT response monitor: " & turnDiagnostic, lastDiagnostic)
                End If
            Else
                If responseCount > previousResponses + 1 OrElse users > previousUsers + 1 Then
                    Return New GenerationResult With {.State = JobStatus.Failed, .Detail = "Unexpected number of conversation turns. Do not interact with the chat during automation."}
                End If
                If responseCount = previousResponses + 1 Then
                    latest = responses.Last
                Else
                    stable = 0
                    lastSignature = ""
                End If
            End If
            If latest IsNot Nothing Then
                Dim text As String
                If isChatGPT Then
                    ' A turn can contain both the user prompt and the assistant reply.
                    ' Read only the observed assistant response-body elements.
                    Dim bodies As ILocator = latest.Locator("[data-turn-transcript] [data-response-body]")
                    Dim parts As IReadOnlyList(Of String) = Await bodies.AllInnerTextsAsync().ConfigureAwait(False)
                    text = ResponseClassifier.CleanChatGPTResponseBody(String.Join(Environment.NewLine, parts))
                    If String.IsNullOrWhiteSpace(text) Then
                        ' Text-only turns may expose a combined transcript rather than a response body.
                        ' Accept it only when the explicit user/assistant headings separate the reply.
                        If Await latest.CountAsync().ConfigureAwait(False) = 1 Then
                            text = ResponseClassifier.CleanChatGPTCombinedTurn(Await latest.InnerTextAsync(New LocatorInnerTextOptions With {.Timeout = AppSettings.Milliseconds(Me._settings.ActionTimeoutSeconds)}).ConfigureAwait(False))
                        End If
                    End If
                Else
                    text = ResponseClassifier.CleanResponseText(Await latest.InnerTextAsync().ConfigureAwait(False))
                End If
                If ResponseClassifier.IsQuota(text) Then Return New GenerationResult With {.State = JobStatus.QuotaExceeded, .Detail = text, .Response = latest}
                Dim busy As Boolean = Await VisibleAsync(Me._page.Locator(Me._settings.BusySelector)).ConfigureAwait(False)
                Dim downloads As Integer = Await Me.DownloadButtons(latest).CountAsync().ConfigureAwait(False)
                Dim imageCount As Integer = Await latest.Locator(Me._settings.GeneratedImageSelector).CountAsync().ConfigureAwait(False)
                Dim done As Boolean = Await VisibleAsync(latest.Locator(Me._settings.CompletionSelector)).ConfigureAwait(False)
                Dim sendAvailable As Boolean = Await VisibleAsync(Me._page.Locator(Me._settings.SendSelector)).ConfigureAwait(False)
                Dim signature As String = text & "|" & downloads.ToString() & "|" & imageCount.ToString() & "|" & done.ToString()
                Dim geminiRoute As GeminiDownloadRoute = GeminiDownloadRoute.None
                If isChatGPT Then
                    signature = currentTurnKey & "|" & signature
                Else
                    Dim visibleDownloads As Integer = Await Me.DownloadButtons(latest).And(Me._page.Locator(":visible")).CountAsync().ConfigureAwait(False)
                    Dim menuCount As Integer = Await Me.GeminiImageMenus(latest).CountAsync().ConfigureAwait(False)
                    geminiRoute = SelectGeminiDownloadRoute(downloads, visibleDownloads, menuCount, imageCount)
                    signature &= "|" & visibleDownloads.ToString() & "|" & menuCount.ToString() & "|" & geminiRoute.ToString()
                End If
                Dim ready As Boolean
                If isChatGPT Then
                    ' The observed ChatGPT markup has an explicit completed turn marker.
                    ' The user's turn markup is not yet verified, so it is supplementary
                    ' for a positively identified generated image, not a required count.
                    ready = Not busy AndAlso done
                    Me.ReportResponseProgress($"ChatGPT response monitor: new response identified; user matches={DisplayFormatting.Number(users)}; generating={busy}; complete={done}; images={DisplayFormatting.Number(imageCount)}; share controls={DisplayFormatting.Number(downloads)}; {turnDiagnostic}", lastDiagnostic)
                Else
                    ' Retain the proven Gemini completion logic.
                    ready = Not busy AndAlso (done OrElse geminiRoute <> GeminiDownloadRoute.None) AndAlso (sendAvailable OrElse done)
                End If
                If isChatGPT AndAlso AppSettings.SelectorConfigured(Me._settings.ImageChoiceSelector) Then
                    ' Resolve the choice in the validated new turn, not in older virtualized turns.
                    Dim choice As ILocator = latest.Locator(Me._settings.ImageChoiceSelector).And(Me._page.Locator(":visible"))
                    Dim secondChoice As ILocator = latest.Locator("role=button[name=/^(Elegir imagen 2|Choose image 2|Select image 2|Pick image 2|(?:I )?Prefer image 2)$/i]").And(Me._page.Locator(":visible"))
                    Dim choiceCount As Integer = Await choice.CountAsync().ConfigureAwait(False)
                    Dim panelVisible As Boolean = choiceCount > 0 OrElse Await VisibleAsync(secondChoice).ConfigureAwait(False)
                    If panelVisible Then preferenceImageCount = Math.Max(preferenceImageCount, imageCount)
                    Dim canSelect As Boolean = False
                    If ready AndAlso choiceCount = 1 AndAlso imageCount >= 2 Then
                        Dim loaded As Integer = Await latest.Locator(Me._settings.GeneratedImageSelector).EvaluateAllAsync(Of Integer)("images => images.filter(img => img.complete && img.naturalWidth > 0 && img.getClientRects().length > 0).length").ConfigureAwait(False)
                        canSelect = loaded >= 2 AndAlso Await choice.IsEnabledAsync().ConfigureAwait(False)
                    End If
                    Dim choiceAction As ChatGPTChoiceAction = choiceGate.Observe(timer.ElapsedMilliseconds, panelVisible, canSelect,
                        ready AndAlso downloads > 0, notice, Me._settings.ResponseStableSamples,
                        Math.Max(30000L, CLng(Me._settings.ActionTimeoutSeconds) * 1000L))
                    Select Case choiceAction
                        Case ChatGPTChoiceAction.SelectFirst
                            token.ThrowIfCancellationRequested()
                            Me._report($"ChatGPT image preference: selecting image 1 (attempt {DisplayFormatting.Number(choiceGate.Attempts)}/2) in the confirmed response.")
                            lastChoiceNotice = notice
                            Try
                                Await choice.ClickAsync(New LocatorClickOptions With {.Timeout = AppSettings.Milliseconds(Me._settings.ActionTimeoutSeconds)}).ConfigureAwait(False)
                            Catch ex As PlaywrightException
                                ' A DOM replacement or a click timeout does not establish whether the server received the preference.
                                Me._report("ChatGPT image preference click was not confirmed: " & ex.Message)
                            End Try
                        Case ChatGPTChoiceAction.Failed
                            Return New GenerationResult With {.State = JobStatus.Failed, .Detail = "ChatGPT image preference was not acknowledged. Choose an image manually and review the conversation; no prompt was resubmitted.", .Response = latest}
                    End Select
                    If choiceAction <> ChatGPTChoiceAction.Proceed Then
                        If choiceGate.Attempts > 0 AndAlso Not String.IsNullOrWhiteSpace(notice) AndAlso Not String.Equals(notice, lastChoiceNotice, StringComparison.Ordinal) Then
                            Me._report("ChatGPT image preference notification: " & notice)
                            lastChoiceNotice = notice
                        End If
                        stable = 0
                        lastSignature = ""
                        Await Task.Delay(Math.Min(250, Me._settings.ResponsePollMilliseconds), token).ConfigureAwait(False)
                        Continue While
                    End If
                End If
                If ready AndAlso (isChatGPT OrElse users = previousUsers + 1) Then
                    stable = If(signature = lastSignature, stable + 1, 1)
                    If stable >= Me._settings.ResponseStableSamples Then
                        If Not isChatGPT AndAlso (geminiRoute = GeminiDownloadRoute.Direct OrElse geminiRoute = GeminiDownloadRoute.Menu) Then
                            Me._geminiDownloadResponseId = Await ReadGeminiResponseIdAsync(latest).ConfigureAwait(False)
                            Me._geminiDownloadResponseCount = responseCount
                            Me._geminiDownloadUserCount = users
                            Return New GenerationResult With {.State = JobStatus.Completed, .Detail = "Generated image detected: Gemini " & geminiRoute.ToString() & " download control in the current response.", .Response = latest}
                        End If
                        If isChatGPT AndAlso downloads > 0 AndAlso imageCount > 0 Then
                            Me._chatGPTExpectedDownloadCount = Math.Max(imageCount, preferenceImageCount)
                            Return If(downloads <> 1 AndAlso Not Await Me.HasDistinctChatGPTImageControlsAsync(latest, imageCount, downloads).ConfigureAwait(False),
                                New GenerationResult With {.State = JobStatus.Failed, .Detail = $"Multiple image share controls ({DisplayFormatting.Number(downloads)}) found in the current response. Cannot identify a unique download; queue stopped.", .Response = latest},
                                Me.ConfirmChatGPTResult(New GenerationResult With {.State = JobStatus.Completed, .Detail = "Generated image detected: download control in the current response.", .Response = latest}, currentTurnKey))
                        End If
                        ' A detected image without its download control is an error, not a refusal.
                        If imageCount > 0 OrElse (Not isChatGPT AndAlso geminiRoute = GeminiDownloadRoute.Ambiguous) Then
                            ' Give the current response a short chance to render its controls.
                            ' This is not a new generation or a retry of the prompt.
                            If Await Me.RestoreMinimizedChromeAsync().ConfigureAwait(False) Then
                                stable = 0
                                lastSignature = ""
                                Await Task.Delay(Me._settings.WindowRestoreDelayMilliseconds, token).ConfigureAwait(False)
                                Continue While
                            End If
                            If stable < Me._settings.DownloadGraceSamples Then
                                lastSignature = signature
                                Await Task.Delay(Me._settings.ResponsePollMilliseconds, token).ConfigureAwait(False)
                                Continue While
                            End If
                            Try
                                ' Diagnostic only: accessible names of the controls in this response.
                                Dim labels As String() = Await latest.EvaluateAllAsync(Of String())("roots => roots.length ? [...roots[0].querySelectorAll('button,[role=button],a')].filter(el => el.getClientRects().length).map(el => (el.getAttribute('aria-label') || el.getAttribute('title') || el.getAttribute('data-testid') || el.textContent || '').trim().slice(0, 60)).filter(Boolean) : []").ConfigureAwait(False)
                                Me._report("Controls visible in the response: " & String.Join(" | ", labels))
                                Dim page As String() = Await Me._page.Locator("button:visible, [role=button]:visible").EvaluateAllAsync(Of String())("els => els.map(el => (el.getAttribute('aria-label') || el.getAttribute('data-testid') || el.textContent || '').trim().slice(0, 40)).filter(Boolean).slice(0, 60)").ConfigureAwait(False)
                                Me._report("Controls visible on the page: " & String.Join(" | ", page))
                            Catch ex As Exception
                                Me._report("Diagnostic failed: " & ex.Message)
                            End Try
                            Dim detail As String = "Image detected, but the full-size download button was not found. Review the conversation."
                            If Not isChatGPT Then
                                detail = If(geminiRoute = GeminiDownloadRoute.Ambiguous,
                                    "Gemini download controls are ambiguous. Queue stopped to avoid downloading the wrong image.",
                                    "Image detected, but neither a direct Gemini download button nor a unique image options menu was found. Review the conversation.")
                            End If
                            Return New GenerationResult With {.State = JobStatus.Failed, .Detail = detail, .Response = latest}
                        End If
                        ' The response identity and completion have already been verified above.
                        ' Missing user-turn markup must not turn a recognized technical failure into a refusal.
                        If ResponseClassifier.IsTemporaryError(text) Then
                            Return Me.ConfirmChatGPTResult(New GenerationResult With {.State = JobStatus.TemporaryError, .Detail = text, .Response = latest}, currentTurnKey)
                        End If
                        If ResponseClassifier.IsRefusal(text) Then
                            Return Me.ConfirmChatGPTResult(New GenerationResult With {.State = JobStatus.Rejected, .Detail = text, .Response = latest}, currentTurnKey)
                        End If
                        Return Me.ConfirmChatGPTResult(New GenerationResult With {.State = JobStatus.Rejected, .Detail = NoImageDetail & text, .Response = latest}, currentTurnKey)
                    End If
                Else
                    stable = 0
                End If
                lastSignature = signature
            End If
            Await Task.Delay(Me._settings.ResponsePollMilliseconds, token).ConfigureAwait(False)
        End While
        Dim timeoutDetail As String = "Response timed out before confirming an image download button or a definitive response."
        If isChatGPT AndAlso lastDiagnostic.Length > 0 Then timeoutDetail &= " Last observation: " & lastDiagnostic
        Return New GenerationResult With {.State = JobStatus.Failed, .Detail = timeoutDetail, .ResponseTimedOut = True}
    End Function

    ''' <summary>Attempts a presentation-only scroll of the active conversation using mounted user or assistant turns.</summary>
    ''' <param name="token">The cancellation token for the current response monitor.</param>
    ''' <returns>A task returning True when the scroll succeeded or cannot be attempted safely; False when the conversation viewport is not yet available.</returns>
    '''
    ''' <exception cref="OperationCanceledException">Cancellation has been requested.</exception>
    Private Async Function TryScrollConversationAsync(token As CancellationToken) As Task(Of Boolean)
        token.ThrowIfCancellationRequested()
        If Not Me.IsOpen OrElse Not Me._settings.IsProviderUrl(Me._page.Url) Then Return True
        Try
            Dim turns As ILocator = Me._page.Locator(Me._settings.ResponseSelector)
            If AppSettings.SelectorConfigured(Me._settings.UserTurnSelector) Then
                turns = turns.Or(Me._page.Locator(Me._settings.UserTurnSelector))
            End If
            token.ThrowIfCancellationRequested()
            Return Await turns.EvaluateAllAsync(Of Boolean)(ConversationScrollScript).ConfigureAwait(False)
        Catch ex As PlaywrightException
            ' A presentation-only scroll must never interrupt submission, classification or downloading.
            Me._report("WARNING: Could not scroll the conversation: " & ex.Message)
            Return True
        End Try
    End Function

    ''' <summary>Reports a response-monitor diagnostic only when it differs from the previously reported message.</summary>
    ''' <param name="message">The diagnostic or activity message text.</param>
    ''' <param name="previous">Holds the last reported progress message and receives the new message when it changes.</param>
    Private Sub ReportResponseProgress(message As String, ByRef previous As String)
        If String.Equals(message, previous, StringComparison.Ordinal) Then Return
        previous = message
        Me._report(message)
    End Sub

    ''' <summary>Routes a browser download to manual saving unless an automatic download operation owns it.</summary>
    ''' <param name="sender">The browser page that raised the download event.</param>
    ''' <param name="download">The browser download event containing the pending file transfer.</param>
    Private Sub OnDownload(sender As Object, download As IDownload)
        If Volatile.Read(Me._autoDownloading) Then Return
        Dim task As Task = Me.SaveManualAsync(download)
        SyncLock Me._manualDownloads
            Me._manualDownloads.RemoveAll(Function(t As Task) t.IsCompleted)
            Me._manualDownloads.Add(task)
        End SyncLock
    End Sub

    ''' <summary>Saves a manually initiated browser download and reports its outcome.</summary>
    ''' <param name="download">The browser download event containing the pending file transfer.</param>
    ''' <returns>A task that represents completion of the asynchronous operation.</returns>
    Private Async Function SaveManualAsync(download As IDownload) As Task
        Try
            Dim name As String = Path.GetFileNameWithoutExtension(download.SuggestedFilename)
            Dim saved As String = Await Me.SaveDownloadAsync(download, name).ConfigureAwait(False)
            Me._report("Manual download saved: " & saved)
        Catch ex As Exception
            Me._report("Manual download failed: " & ex.Message)
        End Try
    End Function

    ''' <summary>Builds the configured download or share control locator within the identified response.</summary>
    ''' <param name="response">The locator scoped to the identified assistant response for the current request.</param>
    ''' <returns>The response-scoped download control locator.</returns>
    Private Function DownloadButtons(response As ILocator) As ILocator
        ' Scope to the latest response, never to the entire conversation or a recorded fixed ID.
        Dim controls As ILocator = response.Locator(Me._settings.DownloadSelector)
        Return If(Me._settings.Definition.Workflow = ProviderWorkflow.ChatGPT, controls.And(Me._page.Locator(":visible")), controls)
    End Function

    ''' <summary>Downloads the full-size image or image series associated with the identified response.</summary>
    ''' <param name="response">The locator of the confirmed assistant response.</param>
    ''' <param name="sourcePath">The original image path used to derive the download name.</param>
    ''' <param name="token">The cancellation token for the operation.</param>
    ''' <returns>The first successfully saved image path; all other saved paths are reported to the activity log.</returns>
    '''
    ''' <exception cref="InvalidOperationException">A ChatGPT dialog is already open or the download controls are unavailable or ambiguous.</exception>
    ''' <exception cref="OperationCanceledException">Cancellation has been requested.</exception>
    Public Async Function DownloadFullSizeAsync(response As ILocator, sourcePath As String, token As CancellationToken) As Task(Of String)
        Me._settings.Definition.EnsureQueueSupported()
        Await Me.CheckVerificationAsync().ConfigureAwait(False)
        token.ThrowIfCancellationRequested()
        Await Me.RestoreMinimizedChromeAsync().ConfigureAwait(False)
        token.ThrowIfCancellationRequested()
        Select Case Me._settings.Definition.Workflow
            Case ProviderWorkflow.Gemini
                Volatile.Write(Me._autoDownloading, True)
                Try
                    Return Await Me.DownloadGeminiAsync(response, sourcePath, token).ConfigureAwait(False)
                Finally
                    Volatile.Write(Me._autoDownloading, False)
                End Try
            Case ProviderWorkflow.ChatGPT
                Return Await Me.DownloadChatGPTAsync(response, sourcePath, token).ConfigureAwait(False)
            Case ProviderWorkflow.DirectImage
                Return Await Me.DownloadDirectImageAsync(sourcePath, token).ConfigureAwait(False)
            Case Else
                Throw New InvalidOperationException(Me._settings.Definition.CalibrationMessage)
        End Select
    End Function

    ''' <summary>Saves a browser download to a staging file, verifies the transfer and moves it to a collision-safe destination.</summary>
    ''' <param name="download">The browser download event containing the pending file transfer.</param>
    ''' <param name="baseName">The base file name to use for the saved generated image, without its final extension.</param>
    ''' <returns>A task whose result is the final path of the saved download.</returns>
    '''
    ''' <exception cref="IOException">The saved staging file is empty.</exception>
    Private Async Function SaveDownloadAsync(download As IDownload, baseName As String) As Task(Of String)
        Dim outputDirectory As String = Me._settings.OutputDirectory
        Directory.CreateDirectory(outputDirectory)
        Dim ext As String = Path.GetExtension(download.SuggestedFilename)
        If String.IsNullOrWhiteSpace(ext) Then ext = ".bin"
        Dim safeName As String = String.Concat(baseName.Select(Function(c As Char) If(Path.GetInvalidFileNameChars().Contains(c), "_"c, c)))
        If safeName.Length > 110 Then safeName = safeName.Substring(0, 110)
        If String.IsNullOrWhiteSpace(safeName) Then safeName = Me._settings.Provider.ToString()
        ' Save to a staging file so a timeout can never leave a final-looking empty image.
        Dim createTarget As Func(Of String) = Function() Path.Combine(outputDirectory, $"{safeName}_{Guid.NewGuid().ToString("N").Substring(0, 10)}{ext}")
        Dim target As String = createTarget()
        Dim staging As String = target & "." & Guid.NewGuid().ToString("N") & ".partial"
        Dim saving As Task = download.SaveAsAsync(staging)
        Try
            Await saving.WaitAsync(TimeSpan.FromSeconds(Me._settings.DownloadSaveTimeoutSeconds)).ConfigureAwait(False)
            If New FileInfo(staging).Length = 0 Then Throw New IOException("The downloaded file is empty.")
            Return DownloadFileMover.MoveToUniquePath(staging, target, createTarget, Me._report)
        Catch
            If saving.IsCompleted Then
                DeleteStaging(staging)
            Else
                ' The underlying save can outlive WaitAsync. Clean it only after it stops.
                Dim cleanup As Task = saving.ContinueWith(Sub(completed As Task)
                                                      If completed.IsFaulted Then
                                                          Dim observed As AggregateException = completed.Exception
                                                      End If
                                                      DeleteStaging(staging)
                                                  End Sub, TaskScheduler.Default)
            End If
            Throw
        End Try
    End Function

    ''' <summary>Attempts to remove a temporary download file left by a failed or completed transfer.</summary>
    ''' <param name="filePath">The temporary download file path to remove.</param>
    Private Shared Sub DeleteStaging(filePath As String)
        Try
            File.Delete(filePath)
        Catch ex As IOException
        Catch ex As UnauthorizedAccessException
        End Try
    End Sub
End Class
