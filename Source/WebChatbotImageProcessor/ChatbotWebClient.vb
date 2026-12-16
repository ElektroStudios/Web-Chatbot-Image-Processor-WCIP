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
Friend Class ChatbotWebClient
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
    ''' <summary>The ordinary Chrome process launched for interactive sign-in.</summary>
    Private _manualChrome As Process
    ''' <summary>Protects access to the tracked interactive Chrome process across threads.</summary>
    Private ReadOnly _manualChromeLock As New Object()
    ''' <summary>Prevents repeated diagnostics when the Chrome window state cannot be inspected or restored.</summary>
    Private _windowCheckWarning As Boolean
    ' Confirmed assistant keys are retained for the whole conversation, even
    ' when ChatGPT removes an older turn from the live DOM.
    ''' <summary>The confirmed assistant turn keys retained for the conversation, including turns no longer mounted in the DOM.</summary>
    Private _chatGPTResponseBaseline As String() = Array.Empty(Of String)()
    ''' <summary>The file name of the attachment confirmed in the ChatGPT composer before submission.</summary>
    Private _chatGPTPreparedFileName As String = ""
    ''' <summary>The number of generated images observed before an image preference can replace the visible response.</summary>
    Private _chatGPTExpectedDownloadCount As Integer = 0
    ''' <summary>The assistant response count recorded when the Gemini image was identified; -1 denotes no captured count.</summary>
    Private _geminiDownloadResponseCount As Integer = -1
    ''' <summary>The user turn count recorded when the Gemini image was identified; -1 denotes no captured count.</summary>
    Private _geminiDownloadUserCount As Integer = -1
    ''' <summary>The real DOM identifier of the Gemini response, when one is available, used to verify download identity.</summary>
    Private _geminiDownloadResponseId As String = ""
    ''' <summary>Accessible names of the image options button within the current Gemini response.</summary>
    Friend Const GeminiMoreOptionsSelector As String = "role=button[name=/^(Más opciones|Más ajustes|Opciones de imagen|Más opciones de imagen|More options|More settings|Image options|More image options)$/i]"
    ''' <summary>Accessible names of the download action in the newly opened Gemini image menu.</summary>
    Friend Const GeminiDownloadMenuItemSelector As String = "role=menuitem[name=/^(Descargar|Descargar imagen|Download|Download image|Download full[-\s\u2010\u2011]size image|Download image (?:at|in) full[-\s\u2010\u2011]size)$/i]"
    ''' <summary>Default browser arguments excluded from the automated launch to preserve the profile's extension configuration.</summary>
    Private Shared ReadOnly IgnoredExtensionDisablingArguments As String() = {"--disable-extensions", "--disable-component-extensions-with-background-pages"}
    ''' <summary>Diagnostic prefix for a text-only response that does not match a recognized refusal.</summary>
    Private Const NoImageDetail As String = "No image generated (text-only reply, not a recognized refusal). Response: "
    ''' <summary>Minimum continuous interval, in milliseconds, for confirmed attachment readiness before proceeding.</summary>
    Private Const ChatGPTAttachmentStableMilliseconds As Integer = 750
    ''' <summary>Minimum continuous interval, in milliseconds, for a ready ChatGPT composer before proceeding.</summary>
    Private Const ChatGPTComposerStableMilliseconds As Integer = 750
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
            Me._report($"Extension directories on disk: {count} (not a confirmation that extensions are enabled). Check chrome://extensions in this window.")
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
        If Me._settings.Provider <> ChatProvider.ChatGPT Then Return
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
        If count <> 1 Then Throw New InvalidOperationException($"{description}: {count} matches; calibrate selector in Settings.")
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
        ' Both providers expose a public new-chat page. Navigate in the same tab
        ' rather than depending on responsive sidebar controls or localized labels.
        Me._report("Opening a new " & Me._settings.Provider.ToString() & " conversation at " & Me._settings.HomeUrl)
        Dim navigationResponse As IResponse = Await Me._page.GotoAsync(Me._settings.HomeUrl,
            New PageGotoOptions With {
                .WaitUntil = WaitUntilState.DOMContentLoaded,
                .Timeout = AppSettings.Milliseconds(Me._settings.NewConversationTimeoutSeconds)}).ConfigureAwait(False)
        token.ThrowIfCancellationRequested()
        Await Me.CheckVerificationAsync().ConfigureAwait(False)
        If navigationResponse IsNot Nothing AndAlso navigationResponse.Status >= 400 Then
            Throw New InvalidOperationException($"{Me._settings.Provider} returned HTTP {navigationResponse.Status} while opening a new conversation. No request was sent. Check the browser.")
        End If
        ' The previous chat may remain mounted briefly during SPA navigation.
        Dim timer As Stopwatch = Stopwatch.StartNew()
        Dim fresh As Boolean = False
        Dim isChatGPT As Boolean = Me._settings.Provider = ChatProvider.ChatGPT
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
                        fresh = True
                        Exit While
                    End If
                Else
                    stable.Reset()
                End If
            Else
                Dim state As String = Await Me.GeminiConversationReadinessAsync().ConfigureAwait(False)
                If state <> lastState Then
                    Me._report("Gemini new conversation: " & state)
                    lastState = state
                End If
                If state = "ready" Then
                    fresh = True
                    Exit While
                End If
            End If
            Await Task.Delay(Me._settings.ConversationPollMilliseconds, token).ConfigureAwait(False)
        End While
        If Not fresh Then
            Dim detail As String = If(String.IsNullOrEmpty(lastState), "", " Last state: " & lastState & ".")
            Throw New InvalidOperationException("Could not confirm an empty new conversation. No image was submitted." & detail)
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
        Me._report("New conversation opened.")
    End Function


    ''' <summary>Reports why Gemini has not yet exposed an empty new conversation with a unique visible prompt editor.</summary>
    ''' <returns>A task whose result describes the current conversation readiness state.</returns>
    Private Async Function GeminiConversationReadinessAsync() As Task(Of String)
        Dim currentUrl As String = Me._page.Url
        Dim uri As Uri = Nothing
        If Not Me._settings.IsProviderUrl(currentUrl) Then
            If Uri.TryCreate(currentUrl, UriKind.Absolute, uri) AndAlso
               String.Equals(uri.Host, "accounts.google.com", StringComparison.OrdinalIgnoreCase) Then
                Return "Google sign-in page detected; use Sign in (normal Chrome)"
            End If
            Return "waiting for navigation to the Gemini page"
        End If
        If Not String.Equals(New Uri(currentUrl).AbsolutePath.TrimEnd("/"c), New Uri(Me._settings.HomeUrl).AbsolutePath.TrimEnd("/"c), StringComparison.OrdinalIgnoreCase) Then
            Return "waiting for navigation to the new conversation URL"
        End If

        Dim userCount As Integer = Await Me._page.Locator(Me._settings.UserTurnSelector).CountAsync().ConfigureAwait(False)
        Dim responseCount As Integer = Await Me._page.Locator(Me._settings.ResponseSelector).CountAsync().ConfigureAwait(False)
        If userCount <> 0 OrElse responseCount <> 0 Then
            Return $"waiting for empty conversation (user turns: {userCount}; assistant responses: {responseCount})"
        End If

        Dim editor As ILocator = Me._page.Locator(Me._settings.EditorSelector)
        Dim editorCount As Integer = Await editor.CountAsync().ConfigureAwait(False)
        If editorCount = 1 AndAlso Await VisibleAsync(editor).ConfigureAwait(False) Then Return "ready"
        If editorCount > 1 Then Return $"prompt editor selector is ambiguous ({editorCount} matches); check Settings"

        Dim state As String = If(editorCount = 0, "waiting for prompt editor (no selector matches)", "waiting for prompt editor to become visible")
        ' A guest banner is a diagnostic hint, not proof that sign-in is required.
        ' Do not stop a page that may still be loading or permit guest access.
        Dim signInNotice As ILocator = Me._page.GetByText(New Regex("^(?:Inicia sesi[oó]n para guardar (?:la|tu) actividad|Sign in to save (?:your )?activity)$", RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1)))
        If Await VisibleAsync(signInNotice).ConfigureAwait(False) Then
            state &= "; Gemini displays a sign-in notice; check Sign in (normal Chrome)"
        End If
        Return state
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
            Me._report($"Attachment menu attempt {attempt}/{Me._settings.UploadMenuAttempts}: aria-expanded={If(expanded, "not present")}; visible menu items={itemsVisible}.")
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

    ' Use DOM evidence only inside the ChatGPT composer; never count images in earlier turns.
    ' Codegen confirmed the chooser, not the attachment preview. This is a conservative fallback
    ' for UI variants where the remove control has a different accessible name.
    ''' <summary>Builds a locator for the visible ChatGPT prompt editor.</summary>
    ''' <returns>A locator restricted to visible elements matching the configured editor selector.</returns>
    Private Function ChatGPTEditorLocator() As ILocator
        Return Me._page.Locator(Me._settings.EditorSelector).And(Me._page.Locator(":visible"))
    End Function

    ''' <summary>Resolves the visible form containing the unique prompt editor, preferring the current ChatGPT composer markup.</summary>
    ''' <param name="editor">The locator identifying the current prompt editor.</param>
    ''' <returns>A task whose result is the unique composer locator, or Nothing if its identity cannot be established.</returns>
    Private Async Function ChatGPTComposerAsync(editor As ILocator) As Task(Of ILocator)
        If Await editor.CountAsync().ConfigureAwait(False) <> 1 Then Return Nothing
        ' Prefer the recorded outer form to a nested legacy unified-composer.
        Dim composer As ILocator = editor.Locator("xpath=ancestor::form[@data-chatgpt-composer][1]").And(Me._page.Locator(":visible"))
        If Await composer.CountAsync().ConfigureAwait(False) = 1 Then Return composer
        composer = editor.Locator("xpath=ancestor::*[@data-type='unified-composer'][1]").And(Me._page.Locator(":visible"))
        If Await composer.CountAsync().ConfigureAwait(False) = 1 Then Return composer
        composer = editor.Locator("xpath=ancestor::form[1]").And(Me._page.Locator(":visible"))
        If Await composer.CountAsync().ConfigureAwait(False) = 1 Then Return composer
        Return Nothing
    End Function

    ' The prompt can appear before its form or upload controls are mounted.
    ' Evaluate the current editor rather than assuming an attached node is usable.
    ''' <summary>Evaluates editor and composer state, including the upload controls when required, without assuming that mounted elements are ready.</summary>
    ''' <param name="editor">The locator identifying the current prompt editor.</param>
    ''' <param name="composer">The locator for the form containing the current prompt editor and its attachment controls.</param>
    ''' <param name="requireUpload">True to require the file upload controls as part of composer readiness.</param>
    ''' <returns>A task whose result describes the current composer readiness state.</returns>
    Private Async Function ChatGPTComposerReadinessAsync(editor As ILocator, composer As ILocator, requireUpload As Boolean) As Task(Of String)
        Dim count As Integer = Await editor.CountAsync().ConfigureAwait(False)
        If count <> 1 Then Return $"waiting for unique visible editor ({count} matches)"
        If composer Is Nothing OrElse Await composer.CountAsync().ConfigureAwait(False) <> 1 Then Return "waiting for composer form"
        Const editableScript As String = "elements => elements.length === 1 && (() => {
            const el = elements[0];
            if (!el.isConnected || el.closest('[inert], [aria-disabled=true], [aria-readonly=true]') || el.matches(':disabled')) return false;
            return el.isContentEditable || (el.matches('textarea, input:not([type]), input[type=text], input[type=search]') && !el.readOnly);
        })()"
        If Not Await editor.EvaluateAllAsync(Of Boolean)(editableScript).ConfigureAwait(False) Then Return "waiting for editable prompt"
        If requireUpload Then
            If AppSettings.SelectorConfigured(Me._settings.DirectFileInputSelector) Then
                Dim input As ILocator = Me._page.Locator(Me._settings.DirectFileInputSelector)
                If Not Await input.EvaluateAllAsync(Of Boolean)("elements => elements.length === 1 && elements[0].matches('input[type=file]:not(:disabled)')").ConfigureAwait(False) Then Return "waiting for file input"
            Else
                Dim menu As ILocator = Me._page.Locator(Me._settings.AttachmentMenuSelector).And(Me._page.Locator(":visible"))
                If Not Await menu.EvaluateAllAsync(Of Boolean)("elements => elements.length === 1 && !elements[0].matches(':disabled') && !elements[0].closest('[inert], [aria-disabled=true]')").ConfigureAwait(False) Then Return "waiting for attachment menu"
            End If
        End If
        Return "ready"
    End Function

    ''' <summary>Polls for an actionable ChatGPT composer that remains ready for the configured stability interval.</summary>
    ''' <param name="requireUpload">True to require the file upload controls as part of composer readiness.</param>
    ''' <param name="token">The cancellation token used to observe a request to stop the operation.</param>
    ''' <returns>A task whose result is the confirmed composer locator.</returns>
    '''
    ''' <exception cref="OperationCanceledException">Cancellation has been requested.</exception>
    ''' <exception cref="InvalidOperationException">The composer does not become ready in time or the active page no longer belongs to ChatGPT.</exception>
    Private Async Function WaitForChatGPTComposerAsync(requireUpload As Boolean, token As CancellationToken) As Task(Of ILocator)
        Dim timer As Stopwatch = Stopwatch.StartNew()
        Dim stable As New Stopwatch()
        Dim lastState As String = ""
        Dim editor As ILocator = Me.ChatGPTEditorLocator()
        While timer.Elapsed < TimeSpan.FromSeconds(Me._settings.ActionTimeoutSeconds)
            token.ThrowIfCancellationRequested()
            Await Me.CheckVerificationAsync().ConfigureAwait(False)
            If Not Me._settings.IsProviderUrl(Me._page.Url) Then Throw New InvalidOperationException("ChatGPT is not available. No request was sent.")
            Dim composer As ILocator = Await Me.ChatGPTComposerAsync(editor).ConfigureAwait(False)
            Dim state As String = Await Me.ChatGPTComposerReadinessAsync(editor, composer, requireUpload).ConfigureAwait(False)
            If state <> lastState Then
                Me._report("ChatGPT composer: " & state)
                lastState = state
            End If
            If state = "ready" Then
                If Not stable.IsRunning Then stable.Start()
                If stable.ElapsedMilliseconds >= ChatGPTComposerStableMilliseconds Then
                    token.ThrowIfCancellationRequested()
                    Return composer
                End If
            Else
                stable.Reset()
            End If
            Await Task.Delay(Me._settings.ConversationPollMilliseconds, token).ConfigureAwait(False)
        End While
        Throw New InvalidOperationException($"ChatGPT composer did not become ready within {Me._settings.ActionTimeoutSeconds} s. Last state: {lastState}. No request was sent.")
    End Function

    ' Negative one means the recorded attachment-region structure is absent (legacy UI).
    ' Count occupied tiles before upload, and confirm the single loaded named preview afterwards.
    ' Never count a conversation image or accept an unrelated file name as the requested file.
    ''' <summary>Counts matching attachment evidence inside the modern ChatGPT composer, optionally requiring upload readiness.</summary>
    ''' <param name="composer">The composer locator, or Nothing when no unique composer has been resolved.</param>
    ''' <param name="fileName">The expected attachment file name, used to correlate preview evidence with the current request.</param>
    ''' <param name="requireReady">True to count only attachment evidence that confirms readiness of the expected image.</param>
    ''' <returns>A task whose result is the attachment count, or -1 when the modern composer evidence is unavailable.</returns>
    Private Shared Async Function ChatGPTModernAttachmentEvidenceAsync(composer As ILocator, fileName As String, requireReady As Boolean) As Task(Of Integer)
        If composer Is Nothing Then Return -1
        Const script As String = "(roots, options) => {
            if (roots.length !== 1) return -1;
            const visible = el => {
                const style = getComputedStyle(el);
                return el.getClientRects().length > 0 && style.visibility !== 'hidden' && style.display !== 'none';
            };
            const regions = [...roots[0].querySelectorAll('[data-composer-attachments]')].filter(visible);
            if (!regions.length) return -1;
            if (regions.length > 1) return regions.length;
            const region = regions[0];
            const tiles = [...region.querySelectorAll('div[class~=""group/composer-attachment""]')].filter(visible);
            const buttons = [...region.querySelectorAll('button[aria-haspopup=dialog][aria-keyshortcuts]')].filter(visible);
            const count = Math.max(tiles.length, buttons.length);
            if (count > 1) return count;
            if (!options.requireReady) return count || (region.querySelector('img,button,[role=button]') ? 1 : 0);
            if (count !== 1 || buttons.length !== 1) return 0;
            const button = buttons[0];
            if (tiles.length && !tiles[0].contains(button)) return 0;
            const images = [...button.querySelectorAll('img')].filter(visible);
            if (images.length !== 1) return 0;
            const image = images[0];
            const normalize = value => (value || '').trim().toLowerCase();
            const expected = normalize(options.fileName);
            const displayed = normalize(image.alt);
            const buttonName = normalize(button.getAttribute('aria-label'));
            if (!expected || !displayed || displayed !== buttonName) return 0;
            // The upload pipeline may change the image format or append a collision suffix.
            // Apply the same image-extension rule to both filenames.
            const imageName = /^(.+)\.(?:jpe?g|png|webp|bmp|gif|tiff?|avif|heic|heif)$/i;
            const matches = (original, actual) => {
                const source = imageName.exec(original);
                const target = imageName.exec(actual);
                if (!source || !target) return false;
                const stem = target[1];
                if (stem === source[1]) return true;
                if (!stem.startsWith(source[1])) return false;
                return /^\s*\(\d+\)$/.test(stem.slice(source[1].length));
            };
            if (!matches(expected, displayed)) return 0;
            return image.complete && image.naturalWidth > 0 && image.naturalHeight > 0 ? 1 : 0;
        }"
        Return Await composer.EvaluateAllAsync(Of Integer)(script, New With {.fileName = fileName, .requireReady = requireReady}).ConfigureAwait(False)
    End Function

    ''' <summary>Evaluates current and legacy attachment evidence within the composer, independently of images in older conversation turns.</summary>
    ''' <param name="composer">The locator for the form containing the current prompt editor and its attachment controls.</param>
    ''' <param name="fileName">The expected attachment file name, used to correlate preview evidence with the current request.</param>
    ''' <param name="requireReady">True to count only attachment evidence that confirms readiness of the expected image.</param>
    ''' <returns>A task whose result is the attachment count determined from visible composer evidence.</returns>
    Private Shared Async Function ChatGPTAttachmentEvidenceAsync(composer As ILocator, fileName As String, requireReady As Boolean) As Task(Of Integer)
        If composer Is Nothing Then Return 0
        ' Count attachment controls or actual preview thumbnails, not arbitrary icons.
        ' A filename in metadata, a blob thumbnail, or a remove-attachment control is evidence.
        ' Math.max avoids counting both the remove button and the image of the same attachment.
        Const script As String = "(roots, options) => {
            if (roots.length !== 1) return 0;
            const root = roots[0];
            const visible = el => {
                const style = getComputedStyle(el);
                return el.getClientRects().length > 0 && style.visibility !== 'hidden' && style.display !== 'none';
            };
            const lower = v => (v || '').trim().toLowerCase();
            const name = lower(options.fileName);
            const removals = [...root.querySelectorAll('button,[role=button]')].filter(el => {
                if (!visible(el)) return false;
                const label = lower(el.getAttribute('aria-label') || el.getAttribute('title'));
                const id = lower(el.getAttribute('data-testid'));
                return /^(remove|delete|quitar|eliminar|borrar)(?:\s+(?:the|el|la|un|una))?\s+(?:file|attachment|image|photo|archivo|adjunto|imagen|foto)(?:\b|$)/i.test(label)
                    || /^(?:(?:composer-)?(?:remove|delete)-(?:file|attachment|image)(?:-button)?|(?:file|attachment|image)-(?:remove|delete)(?:-button)?)$/i.test(id)
                    || (name && label.includes(name) && /^(remove|delete|quitar|eliminar|borrar)\b/i.test(label));
            });
            const images = [...root.querySelectorAll('img')].filter(el => {
                if (!visible(el)) return false;
                const attrs = [el.alt, el.title, el.getAttribute('aria-label'), el.getAttribute('data-filename')].map(lower);
                const src = el.currentSrc || el.getAttribute('src') || '';
                return (name && attrs.includes(name)) || src.startsWith('blob:');
            });
            const count = Math.max(removals.length, images.length);
            if (!options.requireReady || count > 1) return count;
            // A generic remove button or a blob URL alone proves neither the
            // identity of the attached image nor that its preview is ready.
            if (count !== 1 || images.length !== 1 || !name) return 0;
            const image = images[0];
            const attrs = [image.alt, image.title, image.getAttribute('aria-label'), image.getAttribute('data-filename')].map(lower);
            return attrs.includes(name) && image.complete && image.naturalWidth > 0 && image.naturalHeight > 0 ? 1 : 0;
        }"
        Return Await composer.EvaluateAllAsync(Of Integer)(script, New With {.fileName = fileName, .requireReady = requireReady}).ConfigureAwait(False)
    End Function

    ''' <summary>Counts attachments using the configured preview selector and provider-specific composer evidence.</summary>
    ''' <param name="preview">The configured attachment preview locator.</param>
    ''' <param name="composer">The locator for the form containing the current prompt editor and its attachment controls.</param>
    ''' <param name="fileName">The expected attachment file name, used to correlate preview evidence with the current request.</param>
    ''' <param name="requireReady">True to count only attachment evidence that confirms readiness of the expected image.</param>
    ''' <returns>A task whose result is the number of matching attachments.</returns>
    Private Async Function AttachmentCountAsync(preview As ILocator, composer As ILocator, fileName As String, Optional requireReady As Boolean = False) As Task(Of Integer)
        If Me._settings.Provider = ChatProvider.ChatGPT Then
            Dim modernCount As Integer = Await ChatGPTModernAttachmentEvidenceAsync(composer, fileName, requireReady).ConfigureAwait(False)
            If modernCount >= 0 Then Return modernCount
        End If
        Dim count As Integer = 0
        For Each item As ILocator In Await preview.AllAsync().ConfigureAwait(False)
            If Await item.IsVisibleAsync().ConfigureAwait(False) Then count += 1
        Next
        If Me._settings.Provider = ChatProvider.ChatGPT Then
            Dim evidence As Integer = Await ChatGPTAttachmentEvidenceAsync(composer, fileName, requireReady).ConfigureAwait(False)
            If requireReady AndAlso count <= 1 Then Return evidence
            count = Math.Max(count, evidence)
        End If
        Return count
    End Function

    ' The thumbnail can be completely decoded while the provider still processes
    ' the attachment. Read only visible composer status and attachment indicators;
    ' never interpret the user's prompt or an earlier chat turn as upload status.
    ''' <summary>Inspects attachment upload indicators inside the ChatGPT composer.</summary>
    ''' <param name="composer">The locator for the form containing the current prompt editor and its attachment controls.</param>
    ''' <returns>A task whose result describes the current attachment state.</returns>
    Private Shared Async Function ChatGPTAttachmentStateAsync(composer As ILocator) As Task(Of String)
        If composer Is Nothing Then Return "missing composer"
        Const script As String = "roots => {
            if (roots.length !== 1) return 'missing composer';
            const root = roots[0];
            const visible = el => {
                const style = getComputedStyle(el);
                return el.getClientRects().length > 0 && style.visibility !== 'hidden' && style.display !== 'none';
            };
            const normalize = value => (value || '').trim().replace(/\s+/g, ' ').replace(/[.…]+$/, '').trim().toLowerCase();
            const pending = /^(?:(?:procesando|cargando|subiendo|adjuntando|preparando|processing|loading|uploading|attaching|preparing)(?: (?:el |la |los |las |the )?(?:archivos?|im[aá]gen(?:es)?|adjuntos?|files?|images?|attachments?))?)(?:\s*\d{1,3}\s*%)?$/i;
            const error = /^(?:(?:error (?:al|de) (?:cargar|subir|adjuntar|procesar))|(?:no se pudo (?:cargar|subir|adjuntar|procesar))|(?:upload|attachment|file|image) (?:failed|error)|(?:failed to (?:upload|attach|process))|(?:could not (?:upload|attach|process)))(?:\b|$)/i;
            const attachmentRegions = [...root.querySelectorAll('[data-composer-attachments], [class~=""group/composer-attachment""]')];
            const inAttachment = el => attachmentRegions.some(region => region.contains(el));
            let processing = root.getAttribute('aria-busy') === 'true';
            for (const el of root.querySelectorAll('*')) {
                if (el.closest('[contenteditable=true], textarea, [role=textbox]') || !visible(el)) continue;
                const scoped = inAttachment(el);
                const status = el.matches('[role=status], [role=alert], [aria-live]');
                // Match short status labels, not arbitrary text containing a keyword.
                const labels = [el.getAttribute('aria-label'), el.getAttribute('title')];
                if (el.children.length === 0 || (status && !el.querySelector('[contenteditable=true], textarea, [role=textbox]'))) labels.push(el.textContent);
                else labels.push([...el.childNodes].filter(node => node.nodeType === 3).map(node => node.textContent).join(' '));
                if (labels.some(label => error.test(normalize(label)))) return 'upload error';
                if (labels.some(label => pending.test(normalize(label)))) processing = true;
                if ((scoped || status) && el.getAttribute('aria-busy') === 'true') processing = true;
                if (el.matches('[role=progressbar], progress')) processing = true;
                if (scoped) {
                    const state = normalize(el.getAttribute('data-state') || el.getAttribute('data-status'));
                    if (/^(?:error|failed)$/.test(state)) return 'upload error';
                    if (/^(?:pending|processing|uploading|loading|attaching)$/.test(state)) processing = true;
                    if (el.matches('[class~=animate-spin], [class~=animate-pulse]')) processing = true;
                    const testId = el.getAttribute('data-testid') || '';
                    if (/(?:upload|attachment|file|image)[-_](?:progress|spinner|loading|processing)|(?:uploading|processing)[-_](?:file|image|attachment)/i.test(testId)) processing = true;
                }
            }
            return processing ? 'processing' : 'idle';
        }"
        Return Await composer.EvaluateAllAsync(Of String)(script).ConfigureAwait(False)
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
        Dim count As Integer = Await Me.AttachmentCountAsync(preview, composer, fileName, requireReady:=True).ConfigureAwait(False)
        If count > 1 Then Throw New InvalidOperationException("More than one attachment was found. No request was sent.")
        If Me._settings.Provider <> ChatProvider.ChatGPT Then Return If(count = 1, "ready", "waiting for preview")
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
        Dim isChatGPT As Boolean = Me._settings.Provider = ChatProvider.ChatGPT
        Dim timeoutSeconds As Integer = If(requireSend, Me._settings.SendEnabledTimeoutSeconds, Me._settings.AttachmentPreviewTimeoutSeconds)
        Dim lastState As String = ""
        While timer.Elapsed < TimeSpan.FromSeconds(timeoutSeconds)
            token.ThrowIfCancellationRequested()
            Await Me.CheckVerificationAsync().ConfigureAwait(False)
            Dim state As String = Await Me.AttachmentReadinessAsync(preview, composer, fileName, requireSend).ConfigureAwait(False)
            token.ThrowIfCancellationRequested()
            If isChatGPT AndAlso Not String.Equals(state, lastState, StringComparison.Ordinal) Then
                Me._report("ChatGPT attachment: " & state & " — " & fileName)
            End If
            lastState = state
            If state = "ready" Then
                If Not isChatGPT Then Return
                If Not readySince.IsRunning Then readySince.Start()
                If readySince.ElapsedMilliseconds >= ChatGPTAttachmentStableMilliseconds Then Return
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
            Throw New InvalidOperationException($"ChatGPT attachment '{fileName}' did not become ready in {timeoutSeconds} s (last state: {lastState}). No request was sent.")
        End If
        Throw New InvalidOperationException("The file was supplied to the browser, but its attachment preview could not be confirmed. No request was sent. Check the attachment preview selector in Settings.")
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
        Me._chatGPTPreparedFileName = ""
        Await Me.CheckVerificationAsync().ConfigureAwait(False)
        Me.RequirePage()
        token.ThrowIfCancellationRequested()
        Await Me.RestoreMinimizedChromeAsync().ConfigureAwait(False)
        token.ThrowIfCancellationRequested()
        If Await VisibleAsync(Me._page.Locator(Me._settings.BusySelector)).ConfigureAwait(False) Then Throw New InvalidOperationException("The chatbot is still generating.")
        If Me._settings.Provider = ChatProvider.ChatGPT AndAlso AppSettings.SelectorConfigured(Me._settings.DownloadDialogSelector) Then
            If Await VisibleAsync(Me._page.Locator(Me._settings.DownloadDialogSelector)).ConfigureAwait(False) Then Throw New InvalidOperationException("Close the open ChatGPT dialog before continuing. No request was sent.")
        End If
        Dim editor As ILocator
        Dim composer As ILocator = Nothing
        If Me._settings.Provider = ChatProvider.ChatGPT Then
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
            Me._report($"Waiting for the file chooser (timeout: {Me._settings.FileChooserTimeoutSeconds} s).")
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
        Me._report($"Waiting for the attachment preview (timeout: {Me._settings.AttachmentPreviewTimeoutSeconds} s).")
        Await Me.WaitForAttachmentAsync(preview, composer, Path.GetFileName(absolutePath), token).ConfigureAwait(False)
        token.ThrowIfCancellationRequested()
        Me._report(If(Me._settings.Provider = ChatProvider.ChatGPT, "Attachment processed and preview confirmed: ", "Attachment preview confirmed: ") & Path.GetFileName(absolutePath))
        token.ThrowIfCancellationRequested()
        Await editor.FillAsync(prompt).ConfigureAwait(False)
        token.ThrowIfCancellationRequested()
        If Me._settings.Provider = ChatProvider.ChatGPT Then
            Await Me.WaitForAttachmentAsync(preview, composer, Path.GetFileName(absolutePath), token, requireSend:=True).ConfigureAwait(False)
            Me._chatGPTPreparedFileName = Path.GetFileName(absolutePath)
        End If
        token.ThrowIfCancellationRequested()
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
        Me._chatGPTPreparedFileName = ""
        Await Me.CheckVerificationAsync().ConfigureAwait(False)
        Me.RequirePage()
        token.ThrowIfCancellationRequested()
        Await Me.RestoreMinimizedChromeAsync().ConfigureAwait(False)
        token.ThrowIfCancellationRequested()
        If Await VisibleAsync(Me._page.Locator(Me._settings.BusySelector)).ConfigureAwait(False) Then Throw New InvalidOperationException("The chatbot is still generating. The follow-up was not sent.")
        If Me._settings.Provider = ChatProvider.ChatGPT AndAlso AppSettings.SelectorConfigured(Me._settings.DownloadDialogSelector) Then
            If Await VisibleAsync(Me._page.Locator(Me._settings.DownloadDialogSelector)).ConfigureAwait(False) Then Throw New InvalidOperationException("Close the open ChatGPT dialog before continuing. The follow-up was not sent.")
        End If
        Dim editor As ILocator
        Dim composer As ILocator = Nothing
        If Me._settings.Provider = ChatProvider.ChatGPT Then
            editor = Me.ChatGPTEditorLocator()
            composer = Await Me.WaitForChatGPTComposerAsync(requireUpload:=False, token:=token).ConfigureAwait(False)
        Else
            editor = Await Me.UniqueAsync(Me._page.Locator(Me._settings.EditorSelector), "Prompt editor").ConfigureAwait(False)
        End If
        Dim preview As ILocator = If(composer Is Nothing, Me._page.Locator(Me._settings.AttachmentPreviewSelector), composer.Locator(Me._settings.AttachmentPreviewSelector))
        If Await Me.AttachmentCountAsync(preview, composer, "").ConfigureAwait(False) <> 0 Then Throw New InvalidOperationException("Composer contains an attachment. The follow-up was not sent.")
        If Not String.IsNullOrWhiteSpace(Await editor.EvaluateAsync(Of String)("el => typeof el.value === 'string' ? el.value : (el.innerText || '')").ConfigureAwait(False)) Then Throw New InvalidOperationException("Composer already contains text. The follow-up was not sent.")
        Await editor.FillAsync(text).ConfigureAwait(False)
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
        Await Me.CheckVerificationAsync().ConfigureAwait(False)
        token.ThrowIfCancellationRequested()
        Dim send As ILocator = Await Me.UniqueAsync(Me._page.Locator(Me._settings.SendSelector), "Send button").ConfigureAwait(False)
        Await Assertions.Expect(send).ToBeEnabledAsync(New LocatorAssertionsToBeEnabledOptions With {.Timeout = AppSettings.Milliseconds(Me._settings.SendEnabledTimeoutSeconds)}).ConfigureAwait(False)
        token.ThrowIfCancellationRequested()
        If textOnlyFollowUp Then
            ' No attachment is involved. Only recheck composer and response identity.
            If Me._settings.Provider = ChatProvider.ChatGPT Then
                Await Me.WaitForChatGPTComposerAsync(requireUpload:=False, token:=token).ConfigureAwait(False)
                Await Me.ConfirmChatGPTBaselineAsync().ConfigureAwait(False)
            End If
        ElseIf Me._settings.Provider = ChatProvider.ChatGPT Then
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
        token.ThrowIfCancellationRequested()
        Await send.ClickAsync().ConfigureAwait(False)
    End Function

    ' The ChatGPT DOM exposes opaque per-turn identities. Never reuse a fixed
    ' key from a recording or count a previous image as the current result.
    ''' <summary>Requires unique, nonempty turn keys for the identified ChatGPT assistant response containers.</summary>
    ''' <param name="keys">The currently mounted assistant response keys.</param>
    '''
    ''' <exception cref="InvalidOperationException">The selected responses have missing or duplicate turn keys.</exception>
    Private Shared Sub ValidateChatGPTResponseKeys(keys As String())
        If Array.Exists(keys, Function(key As String) Not Regex.IsMatch(key, "\A[A-Za-z0-9_-]+\z", RegexOptions.CultureInvariant, Regex.InfiniteMatchTimeout)) OrElse
           keys.Distinct(StringComparer.Ordinal).Count() <> keys.Length Then
            Throw New InvalidOperationException("ChatGPT response selector must identify unique containers with valid data-turn-key attributes. Queue stopped.")
        End If
    End Sub

    ' Capture response matches and enclosing turn identities in one DOM evaluation.
    ' Older response bodies may be unmounted even while their turn remains in place.
    ''' <summary>Reads the currently mounted assistant response keys and outer turn keys from the ChatGPT DOM.</summary>
    ''' <param name="responses">The locator identifying mounted assistant response containers in the current conversation.</param>
    ''' <returns>A task whose result contains the mounted assistant response keys and the outer conversation turn keys.</returns>
    Private Shared Async Function ReadChatGPTResponseSnapshotAsync(responses As ILocator) As Task(Of String()())
        Dim snapshot As String()() = Await responses.EvaluateAllAsync(Of String()())(
            "elements => [elements.map(e => e.getAttribute('data-turn-key') || ''), Array.from(document.querySelectorAll('[data-turn-key]'), e => e.getAttribute('data-turn-key') || '')]").ConfigureAwait(False)
        ValidateChatGPTResponseKeys(snapshot(0))
        Return snapshot
    End Function

    ''' <summary>Verifies that previously confirmed responses still mounted in the DOM appear in the expected order.</summary>
    ''' <param name="keys">The currently mounted assistant response keys.</param>
    ''' <param name="outerKeys">The currently mounted outer conversation turn keys in DOM order.</param>
    ''' <param name="expectedKeys">The assistant response keys already confirmed for the current conversation, in order.</param>
    ''' <returns>True if the mounted response keys and outer turn order are consistent with the previously confirmed keys; otherwise, False.</returns>
    Private Shared Function ChatGPTTurnOrderConfirmed(keys As String(), outerKeys As String(), expectedKeys As String()) As Boolean
        ' Older confirmed turns are allowed to disappear from the DOM. Compare
        ' only the surviving identities, still enforcing uniqueness and order.
        ' A response match must have its outer turn present exactly once.
        Dim relevantOuterKeys As String() = outerKeys.Where(Function(key As String) expectedKeys.Contains(key, StringComparer.Ordinal)).ToArray()
        Dim expectedOuterKeys As String() = expectedKeys.Where(Function(key As String) relevantOuterKeys.Contains(key, StringComparer.Ordinal)).ToArray()
        Dim expectedVisibleKeys As String() = expectedKeys.Where(Function(key As String) keys.Contains(key, StringComparer.Ordinal)).ToArray()
        Return relevantOuterKeys.SequenceEqual(expectedOuterKeys, StringComparer.Ordinal) AndAlso
               keys.SequenceEqual(expectedVisibleKeys, StringComparer.Ordinal) AndAlso
               Array.TrueForAll(keys, Function(key As String) relevantOuterKeys.Contains(key, StringComparer.Ordinal))
    End Function

    ''' <summary>Checks the current ChatGPT response snapshot against the conversation baseline before submitting another request.</summary>
    ''' <returns>A task that represents completion of the asynchronous operation.</returns>
    '''
    ''' <exception cref="InvalidOperationException">The mounted conversation turns no longer agree with the confirmed response baseline.</exception>
    Private Async Function ConfirmChatGPTBaselineAsync() As Task
        Dim snapshot As String()() = Await ReadChatGPTResponseSnapshotAsync(Me._page.Locator(Me._settings.ResponseSelector)).ConfigureAwait(False)
        Dim keys As String() = snapshot(0)
        Dim outerKeys As String() = snapshot(1)
        ' All mounted assistant responses must be from this session's confirmed
        ' history. For a nonempty history, at least one old outer key must remain
        ' as a continuity anchor; otherwise stop rather than guess the chat.
        Dim hasAnchor As Boolean = Me._chatGPTResponseBaseline.Length = 0 OrElse Array.Exists(Me._chatGPTResponseBaseline, Function(key As String) outerKeys.Contains(key, StringComparer.Ordinal))
        If Not hasAnchor OrElse Not ChatGPTTurnOrderConfirmed(keys, outerKeys, Me._chatGPTResponseBaseline) Then
            Throw New InvalidOperationException("ChatGPT response turns changed before submission or no confirmed turn remains visible. No request was sent.")
        End If
    End Function

    ''' <summary>Adds the newly confirmed assistant turn to the conversation baseline when appropriate and returns its generation outcome.</summary>
    ''' <param name="result">The classified generation outcome and associated response information.</param>
    ''' <param name="key">The stable assistant turn key of the identified ChatGPT response.</param>
    ''' <returns>The supplied generation result after recording the confirmed turn key.</returns>
    '''
    ''' <exception cref="InvalidOperationException">The response key is missing or has already been confirmed.</exception>
    Private Function ConfirmChatGPTResult(result As GenerationResult, key As String) As GenerationResult
        If Me._settings.Provider = ChatProvider.ChatGPT Then
            If String.IsNullOrEmpty(key) OrElse Me._chatGPTResponseBaseline.Contains(key, StringComparer.Ordinal) Then
                Throw New InvalidOperationException("Cannot confirm a missing or previously confirmed ChatGPT response key.")
            End If
            Me._chatGPTResponseBaseline = Me._chatGPTResponseBaseline.Append(key).ToArray()
        End If
        Return result
    End Function

    ''' <summary>Counts assistant responses; for ChatGPT, confirms and uses the logical response baseline rather than the number of currently rendered turns.</summary>
    ''' <returns>A task whose result is the logical baseline count for ChatGPT, or the number of matching response elements for Gemini.</returns>
    Public Async Function ResponseCountAsync() As Task(Of Integer)
        If Me._settings.Provider = ChatProvider.ChatGPT Then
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
        Dim timer As Stopwatch = Stopwatch.StartNew()
        Dim stable As Integer = 0
        Dim lastSignature As String = ""
        Dim lastDiagnostic As String = ""
        Dim observedNewKey As String = ""
        Dim choiceGate As New ChatGPTChoiceGate()
        Dim preferenceImageCount As Integer = 0
        Me._chatGPTExpectedDownloadCount = 0
        Dim lastChoiceNotice As String = ""
        Dim isChatGPT As Boolean = (Me._settings.Provider = ChatProvider.ChatGPT)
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
                turnDiagnostic = $"previous response keys={previousResponses}; current={keys.Length}; new={newKeys.Length}; previous outer turns present={matchedPrevious}/{previousResponses}; user matches={users}."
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
                    Me.ReportResponseProgress($"ChatGPT response monitor: new response identified; user matches={users}; generating={busy}; complete={done}; images={imageCount}; share controls={downloads}; {turnDiagnostic}", lastDiagnostic)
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
                            Me._report($"ChatGPT image preference: selecting image 1 (attempt {choiceGate.Attempts}/2) in the confirmed response.")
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
                                New GenerationResult With {.State = JobStatus.Failed, .Detail = $"Multiple image share controls ({downloads}) found in the current response. Cannot identify a unique download; queue stopped.", .Response = latest},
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
        Return If(Me._settings.Provider = ChatProvider.ChatGPT, controls.And(Me._page.Locator(":visible")), controls)
    End Function

    ' Keep the legacy configurable direct selector, and only consider the
    ' observed image options menu when a generated image has been identified.
    ''' <summary>Chooses a direct download or image menu only when the observed controls identify an unambiguous route.</summary>
    ''' <param name="directCount">The total number of controls matching the direct Gemini download selector.</param>
    ''' <param name="visibleDirectCount">The number of currently visible direct Gemini download controls.</param>
    ''' <param name="menuCount">The number of visible image options menu buttons in the Gemini response.</param>
    ''' <param name="imageCount">The number of generated images detected in the identified response.</param>
    ''' <returns>The direct, menu, ambiguous or unavailable route determined from the control counts.</returns>
    Friend Shared Function SelectGeminiDownloadRoute(directCount As Integer, visibleDirectCount As Integer, menuCount As Integer, imageCount As Integer) As GeminiDownloadRoute
        If visibleDirectCount > 1 Then Return GeminiDownloadRoute.Ambiguous
        If visibleDirectCount = 1 Then Return GeminiDownloadRoute.Direct
        If imageCount > 0 AndAlso menuCount > 0 Then
            Return If(imageCount = 1 AndAlso menuCount = 1, GeminiDownloadRoute.Menu, GeminiDownloadRoute.Ambiguous)
        End If
        If directCount > 1 Then Return GeminiDownloadRoute.Ambiguous
        Return If(directCount = 1, GeminiDownloadRoute.Direct, GeminiDownloadRoute.None)
    End Function

    ''' <summary>Locates visible image options buttons inside the identified Gemini response.</summary>
    ''' <param name="response">The locator scoped to the identified assistant response for the current request.</param>
    ''' <returns>The response-scoped locator for visible image options menus.</returns>
    Private Function GeminiImageMenus(response As ILocator) As ILocator
        Return response.Locator(GeminiMoreOptionsSelector).And(Me._page.Locator(":visible"))
    End Function

    ''' <summary>Reads an actual DOM identifier from the unique Gemini response when available.</summary>
    ''' <param name="response">The locator scoped to the identified assistant response for the current request.</param>
    ''' <returns>A task whose result is the verified DOM identifier, or an empty string when none is available.</returns>
    '''
    ''' <exception cref="InvalidOperationException">The response does not resolve to exactly one element while reading its identifier.</exception>
    Private Shared Async Function ReadGeminiResponseIdAsync(response As ILocator) As Task(Of String)
        ' A real DOM ID, when present, is supplemental evidence. Do not invent
        ' a Gemini equivalent of ChatGPT's data-turn-key or use a recorded ID.
        Dim ids As String() = Await response.EvaluateAllAsync(Of String())("roots => roots.map(root => { const items = root.querySelectorAll('[id^=model-response-message-content]'); const id = items.length === 1 ? items[0].id : root.id; return id && document.getElementById(id) && (root === document.getElementById(id) || root.contains(document.getElementById(id))) ? id : ''; })").ConfigureAwait(False)
        If ids.Length <> 1 Then Throw New InvalidOperationException("Gemini response changed while checking download identity.")
        Return ids(0)
    End Function

    ''' <summary>Verifies that the Gemini conversation counts and available response identifier have not changed since image detection.</summary>
    ''' <param name="response">The locator scoped to the identified assistant response for the current request.</param>
    ''' <param name="token">The cancellation token used to observe a request to stop the operation.</param>
    ''' <returns>A task that represents completion of the asynchronous operation.</returns>
    '''
    ''' <exception cref="OperationCanceledException">Cancellation has been requested.</exception>
    ''' <exception cref="InvalidOperationException">The current conversation or response no longer matches the captured download identity.</exception>
    Private Async Function CheckGeminiDownloadResponseAsync(response As ILocator, token As CancellationToken) As Task
        token.ThrowIfCancellationRequested()
        Dim responseCount As Integer = Await Me._page.Locator(Me._settings.ResponseSelector).CountAsync().ConfigureAwait(False)
        Dim userCount As Integer = Await Me.UserTurnCountAsync().ConfigureAwait(False)
        If responseCount <> Me._geminiDownloadResponseCount OrElse userCount <> Me._geminiDownloadUserCount OrElse Await response.CountAsync().ConfigureAwait(False) <> 1 Then
            Throw New InvalidOperationException("Gemini conversation changed after image detection. Queue stopped to avoid downloading the wrong response.")
        End If
        If Me._geminiDownloadResponseId.Length > 0 AndAlso Not String.Equals(Me._geminiDownloadResponseId, Await ReadGeminiResponseIdAsync(response).ConfigureAwait(False), StringComparison.Ordinal) Then
            Throw New InvalidOperationException("Gemini response identity changed after image detection. Queue stopped to avoid downloading the wrong response.")
        End If
    End Function

    ''' <summary>Polls the identified Gemini response until a unique direct download control or image options menu is available.</summary>
    ''' <param name="response">The locator scoped to the identified assistant response for the current request.</param>
    ''' <param name="token">The cancellation token used to observe a request to stop the operation.</param>
    ''' <returns>A task whose result contains the selected route and its actionable locator.</returns>
    '''
    ''' <exception cref="InvalidOperationException">No unique supported download control becomes available within the configured timeout.</exception>
    Private Async Function FindGeminiDownloadControlAsync(response As ILocator, token As CancellationToken) As Task(Of (Route As GeminiDownloadRoute, Control As ILocator))
        Dim direct As ILocator = Me.DownloadButtons(response)
        Dim visibleDirect As ILocator = direct.And(Me._page.Locator(":visible"))
        Dim menus As ILocator = Me.GeminiImageMenus(response)
        Dim timer As Stopwatch = Stopwatch.StartNew()
        Dim diagnostic As String = ""
        While timer.Elapsed < TimeSpan.FromSeconds(Me._settings.DownloadButtonTimeoutSeconds)
            Await Me.CheckGeminiDownloadResponseAsync(response, token).ConfigureAwait(False)
            Dim directCount As Integer = Await direct.CountAsync().ConfigureAwait(False)
            Dim visibleCount As Integer = Await visibleDirect.CountAsync().ConfigureAwait(False)
            Dim menuCount As Integer = Await menus.CountAsync().ConfigureAwait(False)
            Dim imageCount As Integer = Await response.Locator(Me._settings.GeneratedImageSelector).CountAsync().ConfigureAwait(False)
            Dim route As GeminiDownloadRoute = SelectGeminiDownloadRoute(directCount, visibleCount, menuCount, imageCount)
            Me.ReportResponseProgress($"Gemini download control: direct={directCount}; visible direct={visibleCount}; image menus={menuCount}; images={imageCount}; route={route}.", diagnostic)
            Select Case route
                Case GeminiDownloadRoute.Direct
                    Return (route, If(visibleCount = 1, visibleDirect, direct))
                Case GeminiDownloadRoute.Menu
                    Return (route, menus)
            End Select
            Await Task.Delay(Me._settings.UploadMenuPollMilliseconds, token).ConfigureAwait(False)
        End While
        Throw New InvalidOperationException("Could not identify a unique Gemini download control. " & diagnostic)
    End Function

    ''' <summary>Opens the identified Gemini image options menu and waits for its unique visible download action, rejecting pre-existing menus.</summary>
    ''' <param name="response">The locator scoped to the identified assistant response for the current request.</param>
    ''' <param name="menu">The unique visible Gemini image options button within the identified response.</param>
    ''' <param name="token">The cancellation token used to observe a request to stop the operation.</param>
    ''' <returns>A task whose result is the download menu item locator.</returns>
    '''
    ''' <exception cref="InvalidOperationException">An existing menu, multiple download actions or a missing download action prevents an unambiguous selection.</exception>
    ''' <exception cref="OperationCanceledException">Cancellation has been requested.</exception>
    Private Async Function OpenGeminiDownloadMenuAsync(response As ILocator, menu As ILocator, token As CancellationToken) As Task(Of ILocator)
        ' The popup may be rendered in an overlay outside the response container.
        ' Never use an existing menu, a previous response, or a broad page button.
        Dim visibleItems As ILocator = Me._page.GetByRole(AriaRole.Menuitem).And(Me._page.Locator(":visible"))
        Dim action As ILocator = Me._page.Locator(GeminiDownloadMenuItemSelector).And(Me._page.Locator(":visible"))
        Await Me.CheckGeminiDownloadResponseAsync(response, token).ConfigureAwait(False)
        If Await visibleItems.CountAsync().ConfigureAwait(False) > 0 OrElse Await action.CountAsync().ConfigureAwait(False) > 0 Then
            Throw New InvalidOperationException("A Gemini menu is already open. Close it before downloading.")
        End If
        If String.Equals(Await menu.GetAttributeAsync("aria-expanded").ConfigureAwait(False), "true", StringComparison.OrdinalIgnoreCase) Then
            Throw New InvalidOperationException("The Gemini image options menu is already expanded. Close it before downloading.")
        End If
        token.ThrowIfCancellationRequested()
        Await menu.ClickAsync(New LocatorClickOptions With {.Timeout = AppSettings.Milliseconds(Me._settings.DownloadButtonTimeoutSeconds)}).ConfigureAwait(False)
        Dim timer As Stopwatch = Stopwatch.StartNew()
        While timer.Elapsed < TimeSpan.FromSeconds(Me._settings.DownloadButtonTimeoutSeconds)
            Await Me.CheckGeminiDownloadResponseAsync(response, token).ConfigureAwait(False)
            Dim count As Integer = Await action.CountAsync().ConfigureAwait(False)
            If count = 1 Then Return action
            If count > 1 Then Throw New InvalidOperationException("Multiple visible Gemini Download menu items. Queue stopped to avoid downloading the wrong image.")
            Await Task.Delay(Me._settings.UploadMenuPollMilliseconds, token).ConfigureAwait(False)
        End While
        Throw New InvalidOperationException("Gemini image options opened, but the Download menu item was not found. Review the conversation.")
    End Function

    ''' <summary>Uses the confirmed Gemini download route, waits for the browser download event and saves the full-size image.</summary>
    ''' <param name="response">The locator scoped to the identified assistant response for the current request.</param>
    ''' <param name="sourcePath">The original image path used to derive the downloaded file's base name.</param>
    ''' <param name="token">The cancellation token used to observe a request to stop the operation.</param>
    ''' <returns>A task whose result is the path of the saved image.</returns>
    '''
    ''' <exception cref="OperationCanceledException">Cancellation has been requested.</exception>
    Private Async Function DownloadGeminiAsync(response As ILocator, sourcePath As String, token As CancellationToken) As Task(Of String)
        Dim selected As (Route As GeminiDownloadRoute, Control As ILocator) = Await Me.FindGeminiDownloadControlAsync(response, token).ConfigureAwait(False)
        Dim button As ILocator = selected.Control
        If selected.Route = GeminiDownloadRoute.Menu Then
            Me._report("Gemini image download: opening More options > Download.")
            button = Await Me.OpenGeminiDownloadMenuAsync(response, button, token).ConfigureAwait(False)
        Else
            Me._report("Gemini image download: using the direct download button.")
        End If
        Await Me.CheckGeminiDownloadResponseAsync(response, token).ConfigureAwait(False)
        token.ThrowIfCancellationRequested()
        Dim download As IDownload = Await Me._page.RunAndWaitForDownloadAsync(Function() button.ClickAsync(New LocatorClickOptions With {.Timeout = AppSettings.Milliseconds(Me._settings.DownloadButtonTimeoutSeconds)}), New PageRunAndWaitForDownloadOptions With {.Timeout = AppSettings.Milliseconds(Me._settings.DownloadStartTimeoutSeconds)}).ConfigureAwait(False)
        Return Await Me.SaveDownloadAsync(download, Path.GetFileNameWithoutExtension(sourcePath) & "_" & Me._settings.Provider.ToString()).ConfigureAwait(False)
    End Function

    ''' <summary>Checks that each generated image gallery contains exactly one image and one download control.</summary>
    ''' <param name="response">The locator scoped to the identified assistant response for the current request.</param>
    ''' <param name="imageCount">The number of generated images detected in the identified response.</param>
    ''' <param name="downloadCount">The number of download controls identified in the response.</param>
    ''' <returns>A task whose result is True if all image controls can be associated with distinct galleries; otherwise, False.</returns>
    Private Async Function HasDistinctChatGPTImageControlsAsync(response As ILocator, imageCount As Integer, downloadCount As Integer) As Task(Of Boolean)
        If imageCount < 2 OrElse downloadCount <> imageCount Then Return False
        Dim galleries As IReadOnlyList(Of ILocator) = Await response.Locator("[data-testid='generated-image-gallery']:visible").AllAsync().ConfigureAwait(False)
        If galleries.Count <> imageCount Then Return False
        For Each gallery As ILocator In galleries
            Dim descendants As ILocator = gallery.Locator("*")
            If Await response.Locator(Me._settings.GeneratedImageSelector).And(descendants).CountAsync().ConfigureAwait(False) <> 1 OrElse
                Await Me.DownloadButtons(response).And(descendants).CountAsync().ConfigureAwait(False) <> 1 Then Return False
        Next
        Return True
    End Function

    ''' <summary>Resolves the share control for the identified ChatGPT response without selecting a control from another turn.</summary>
    ''' <param name="response">The locator scoped to the identified assistant response for the current request.</param>
    ''' <returns>A task whose result is the share control locator.</returns>
    '''
    ''' <exception cref="InvalidOperationException">The confirmed response or its share control cannot be resolved uniquely.</exception>
    Private Async Function GetChatGPTShareControlAsync(response As ILocator) As Task(Of ILocator)
        If Await response.CountAsync().ConfigureAwait(False) <> 1 Then Throw New InvalidOperationException("The confirmed ChatGPT response is no longer uniquely available.")
        Dim controls As ILocator = Me.DownloadButtons(response)
        Dim count As Integer = Await controls.CountAsync().ConfigureAwait(False)
        Dim imageCount As Integer = Await response.Locator(Me._settings.GeneratedImageSelector).CountAsync().ConfigureAwait(False)
        If Await Me.HasDistinctChatGPTImageControlsAsync(response, imageCount, count).ConfigureAwait(False) Then
            ' A deliberate first-image choice among separately identified galleries, not an arbitrary duplicate.
            Return controls.First
        End If
        Return Await Me.UniqueAsync(controls, "Generated image download control", AppSettings.Milliseconds(Me._settings.DownloadButtonTimeoutSeconds)).ConfigureAwait(False)
    End Function

    ''' <summary>Resolves visible text matches to a unique action without selecting an arbitrary duplicate.</summary>
    ''' <param name="matches">Visible scope matches, or Nothing when the scope is not configured.</param>
    ''' <returns>The unique actionable locator, the raw match count and the distinct action count.</returns>
    Private Shared Async Function ResolveChatGPTScopeAsync(matches As ILocator) As Task(Of (Control As ILocator, MatchCount As Integer, ActionCount As Integer))
        If matches Is Nothing Then Return (Nothing, 0, 0)
        Dim matchCount As Integer = Await matches.CountAsync().ConfigureAwait(False)
        If matchCount = 0 Then Return (Nothing, 0, 0)
        If matchCount = 1 Then Return (matches, 1, 1)
        ' A label and its nested spans can both match. Only merge them when all
        ' matches belong to the same interactive element; distinct actions remain ambiguous.
        Dim owners As ILocator = matches.Locator("xpath=ancestor-or-self::*[self::button or self::label or @role='button' or @role='menuitem' or @role='menuitemradio' or @role='menuitemcheckbox' or @role='option' or @role='radio'][1]")
        Dim ownerCount As Integer = Await owners.CountAsync().ConfigureAwait(False)
        If ownerCount = 1 Then
            Dim contained As ILocator = owners.Locator("xpath=descendant-or-self::*").And(matches)
            If Await contained.CountAsync().ConfigureAwait(False) = matchCount Then Return (owners, matchCount, ownerCount)
        End If
        Return (Nothing, matchCount, ownerCount)
    End Function

    ''' <summary>Returns the configured scope locator and includes the observed Codegen phrase for stock series settings.</summary>
    ''' <param name="selector">Provider-specific configured selector.</param>
    ''' <param name="isSeries">Whether the requested scope is the whole image series.</param>
    ''' <returns>A visible scope locator, or Nothing when no selector is configured.</returns>
    Private Function ChatGPTDownloadScope(selector As String, isSeries As Boolean) As ILocator
        If Not AppSettings.SelectorConfigured(selector) Then Return Nothing
        Dim matches As ILocator = Me._page.Locator(selector)
        If isSeries AndAlso String.Equals(selector, AppSettings.ChatGPTDefaultSeriesScopeSelector, StringComparison.Ordinal) Then
            ' Reuse the user's verified Codegen locator. GetByText without Exact
            ' matches the phrase inside a label, including an optional image count.
            matches = matches.Or(Me._page.GetByText("imágenes de esta serie (todas)"))
        End If
        Return matches.And(Me._page.Locator(":visible"))
    End Function

    ''' <summary>Reports visible download-menu labels without dumping the entire conversation.</summary>
    ''' <returns>A task that represents completion of the asynchronous operation.</returns>
    Private Async Function ReportChatGPTDownloadMenuAsync() As Task
        Try
            Dim controls As ILocator = Me._page.Locator("button:visible, label:visible, [role=menuitem]:visible, [role=menuitemradio]:visible, [role=menuitemcheckbox]:visible, [role=option]:visible, [role=radio]:visible, [role=menu]:visible")
            Dim labels As String() = Await controls.EvaluateAllAsync(Of String())("els => els.map(el => (el.getAttribute('aria-label') || el.textContent || '').replace(/\s+/g,' ').trim().slice(0,160)).filter(label => /imagen|image|serie|download|descargar/i.test(label)).slice(-24)").ConfigureAwait(False)
            Me._report($"ChatGPT download menu labels: {String.Join(" | ", labels)}")
        Catch ex As PlaywrightException
            Me._report($"ChatGPT download menu diagnostic failed: {ex.Message}")
        End Try
    End Function

    ''' <summary>Opens the current response's share menu and prefers the complete image series.</summary>
    ''' <param name="response">The confirmed response locator.</param>
    ''' <param name="dialog">The visible download dialog locator.</param>
    ''' <param name="preferSeries">Whether multiple images are expected.</param>
    ''' <param name="events">The queue of observed browser download events.</param>
    ''' <param name="token">The cancellation token.</param>
    ''' <returns>True when the series scope was selected; otherwise, False.</returns>
    '''
    ''' <exception cref="InvalidOperationException">A dialog or scope menu is already open, the response changed, or no unique download route is available.</exception>
    ''' <exception cref="OperationCanceledException">Cancellation has been requested.</exception>
    Private Async Function OpenChatGPTDownloadDialogAsync(response As ILocator, dialog As ILocator, preferSeries As Boolean,
                                                          events As System.Collections.Concurrent.ConcurrentQueue(Of IDownload), token As CancellationToken) As Task(Of Boolean)
        If Await VisibleAsync(dialog).ConfigureAwait(False) Then Throw New InvalidOperationException("A ChatGPT dialog is already open. Close it before downloading.")
        Dim series As ILocator = Me.ChatGPTDownloadScope(Me._settings.ImageSeriesScopeSelector, True)
        Dim singleImageScope As ILocator = Me.ChatGPTDownloadScope(Me._settings.ImageScopeSelector, False)
        If (series IsNot Nothing AndAlso Await series.CountAsync().ConfigureAwait(False) > 0) OrElse
            (singleImageScope IsNot Nothing AndAlso Await singleImageScope.CountAsync().ConfigureAwait(False) > 0) Then
            Throw New InvalidOperationException("A ChatGPT image scope menu is already open. Close it before downloading.")
        End If
        Dim button As ILocator = Await Me.GetChatGPTShareControlAsync(response).ConfigureAwait(False)
        token.ThrowIfCancellationRequested()
        Await button.ClickAsync(New LocatorClickOptions With {.Timeout = AppSettings.Milliseconds(Me._settings.ActionTimeoutSeconds)}).ConfigureAwait(False)
        Dim waiter As Stopwatch = Stopwatch.StartNew()
        Dim diagnostic As String = ""
        While waiter.Elapsed < TimeSpan.FromSeconds(Me._settings.DownloadButtonTimeoutSeconds)
            token.ThrowIfCancellationRequested()
            If Not events.IsEmpty Then
                If preferSeries Then Me._report("WARNING: ChatGPT started a direct download before offering the series scope.")
                Return False
            End If
            Dim allScope As (Control As ILocator, MatchCount As Integer, ActionCount As Integer) = Await ResolveChatGPTScopeAsync(series).ConfigureAwait(False)
            Dim oneScope As (Control As ILocator, MatchCount As Integer, ActionCount As Integer) = Await ResolveChatGPTScopeAsync(singleImageScope).ConfigureAwait(False)
            Dim dialogReady As Boolean = Await Me.ChatGPTDownloadDialogReadyAsync(dialog).ConfigureAwait(False)
            If preferSeries Then
                Me.ReportResponseProgress($"ChatGPT image scope: all matches={allScope.MatchCount}; all actions={allScope.ActionCount}; single matches={oneScope.MatchCount}; download dialog ready={dialogReady}.", diagnostic)
            End If
            Dim selectedScope As ILocator = If(preferSeries, allScope.Control, oneScope.Control)
            If selectedScope IsNot Nothing Then
                If Await response.CountAsync().ConfigureAwait(False) = 1 Then
                    token.ThrowIfCancellationRequested()
                    If Not events.IsEmpty Then Return False
                    Me._report(If(preferSeries, "ChatGPT image download: choosing all images in this series.", "ChatGPT image download: choosing This image."))
                    Await selectedScope.ClickAsync(New LocatorClickOptions With {.Timeout = AppSettings.Milliseconds(Me._settings.ActionTimeoutSeconds)}).ConfigureAwait(False)
                    Return preferSeries
                End If
            ElseIf Not preferSeries AndAlso oneScope.MatchCount = 0 AndAlso allScope.MatchCount = 0 AndAlso dialogReady Then
                Return False
            End If
            ' A dialog alone is not proof that the series choice is unavailable:
            ' some UI variants place the scope options inside that very dialog.
            Await Task.Delay(Me._settings.UploadMenuPollMilliseconds, token).ConfigureAwait(False)
        End While
        token.ThrowIfCancellationRequested()
        If Not events.IsEmpty Then Return False
        Await Me.ReportChatGPTDownloadMenuAsync().ConfigureAwait(False)
        Dim finalSeries As (Control As ILocator, MatchCount As Integer, ActionCount As Integer) = Await ResolveChatGPTScopeAsync(series).ConfigureAwait(False)
        Dim finalSingle As (Control As ILocator, MatchCount As Integer, ActionCount As Integer) = Await ResolveChatGPTScopeAsync(singleImageScope).ConfigureAwait(False)
        Dim finalScope As ILocator = If(preferSeries, finalSeries.Control, finalSingle.Control)
        If Await response.CountAsync().ConfigureAwait(False) <> 1 Then Throw New InvalidOperationException("The confirmed ChatGPT response changed while opening its download menu.")
        If Not events.IsEmpty Then Return False
        If finalScope IsNot Nothing Then
            Me._report(If(preferSeries, "ChatGPT image download: choosing all images in this series.", "ChatGPT image download: choosing This image."))
            Await finalScope.ClickAsync(New LocatorClickOptions With {.Timeout = AppSettings.Milliseconds(Me._settings.ActionTimeoutSeconds)}).ConfigureAwait(False)
            Return preferSeries
        End If
        If preferSeries Then
            Me._report(If(finalSeries.MatchCount = 0,
                          "WARNING: All images option not found (0 visible matches).",
                          $"WARNING: All images option is ambiguous ({finalSeries.MatchCount} visible matches; {finalSeries.ActionCount} distinct actions)."))
            If finalSingle.Control IsNot Nothing Then
                token.ThrowIfCancellationRequested()
                If Not events.IsEmpty Then Return False
                Me._report("Downloading the first image as a fallback.")
                Await finalSingle.Control.ClickAsync(New LocatorClickOptions With {.Timeout = AppSettings.Milliseconds(Me._settings.ActionTimeoutSeconds)}).ConfigureAwait(False)
                Return False
            End If
        End If
        If finalSeries.MatchCount = 0 AndAlso finalSingle.MatchCount = 0 AndAlso Await Me.ChatGPTDownloadDialogReadyAsync(dialog).ConfigureAwait(False) Then
            If preferSeries Then Me._report("WARNING: ChatGPT offered a direct download only. Downloading the available image.")
            Return False
        End If
        Throw New InvalidOperationException($"No unique ChatGPT download scope or dialog became available. All matches={finalSeries.MatchCount}; single matches={finalSingle.MatchCount}. Review the conversation.")
    End Function

    ''' <summary>Checks whether the visible dialog contains its unique download action.</summary>
    ''' <param name="dialog">The visible download dialog locator.</param>
    ''' <returns>True when a unique dialog and download action are present.</returns>
    Private Async Function ChatGPTDownloadDialogReadyAsync(dialog As ILocator) As Task(Of Boolean)
        If Await dialog.CountAsync().ConfigureAwait(False) <> 1 Then Return False
        Dim buttons As ILocator = dialog.Locator(Me._settings.DownloadDialogButtonSelector).And(Me._page.Locator(":visible"))
        Return Await buttons.CountAsync().ConfigureAwait(False) = 1
    End Function

    ''' <summary>Closes a visible ChatGPT download dialog using its unique configured close action and waits for it to disappear.</summary>
    ''' <param name="dialog">The locator identifying the configured ChatGPT download dialog.</param>
    ''' <returns>A task that represents completion of the asynchronous operation.</returns>
    Private Async Function CloseChatGPTDownloadDialogAsync(dialog As ILocator) As Task
        If Not Await VisibleAsync(dialog).ConfigureAwait(False) Then Return
        Dim closeButton As ILocator = Await Me.UniqueAsync(dialog.Locator(Me._settings.DownloadDialogCloseSelector).And(Me._page.Locator(":visible")), "Close image dialog", AppSettings.Milliseconds(Me._settings.DownloadButtonTimeoutSeconds)).ConfigureAwait(False)
        Await closeButton.ClickAsync().ConfigureAwait(False)
        Await dialog.WaitForAsync(New LocatorWaitForOptions With {.State = WaitForSelectorState.Hidden, .Timeout = AppSettings.Milliseconds(Me._settings.DownloadButtonTimeoutSeconds)}).ConfigureAwait(False)
    End Function

    ''' <summary>Represents a transfer in which every requested ChatGPT image download reported a terminal failure.</summary>
    Private NotInheritable Class ChatGPTSeriesTransferException
        Inherits IOException

        ''' <summary>Initializes a new instance of the <see cref="ChatGPTSeriesTransferException"/> class.</summary>
        ''' <param name="message">The diagnostic or activity message text.</param>
        ''' <remarks>Initializes a series transfer exception with the supplied diagnostic message.</remarks>
        Friend Sub New(message As String)
            MyBase.New(message)
        End Sub
    End Class

    ' Observe events before opening the share menu. Some versions start downloading
    ' immediately after a scope is selected, while others present a download dialog.
    ''' <summary>Waits for the selected scope to initiate a browser download or clicks the unique enabled action in the download dialog.</summary>
    ''' <param name="dialog">The locator identifying the configured ChatGPT download dialog.</param>
    ''' <param name="events">The thread-safe queue of browser download events captured for the current transfer.</param>
    ''' <param name="series">True when the selected download action requests all images in the generated series.</param>
    ''' <param name="token">The cancellation token used to observe a request to stop the operation.</param>
    ''' <returns>A task that represents completion of the asynchronous operation.</returns>
    '''
    ''' <exception cref="OperationCanceledException">Cancellation has been requested.</exception>
    ''' <exception cref="System.TimeoutException">Neither a download event nor a unique actionable download dialog becomes available before the timeout.</exception>
    Private Async Function StartChatGPTTransfersAsync(dialog As ILocator,
                                                       events As System.Collections.Concurrent.ConcurrentQueue(Of IDownload),
                                                       series As Boolean, token As CancellationToken) As Task
        Dim timer As Stopwatch = Stopwatch.StartNew()
        Dim waitSeconds As Integer = If(series, Math.Max(Me._settings.DownloadButtonTimeoutSeconds, Me._settings.DownloadStartTimeoutSeconds), Me._settings.DownloadButtonTimeoutSeconds)
        While timer.Elapsed < TimeSpan.FromSeconds(waitSeconds)
            token.ThrowIfCancellationRequested()
            If Not events.IsEmpty Then Return
            Dim buttons As ILocator = dialog.Locator(Me._settings.DownloadDialogButtonSelector).And(Me._page.Locator(":visible"))
            If Await dialog.CountAsync().ConfigureAwait(False) = 1 AndAlso Await buttons.CountAsync().ConfigureAwait(False) = 1 Then
                If Await buttons.IsEnabledAsync().ConfigureAwait(False) Then
                    token.ThrowIfCancellationRequested()
                    If events.IsEmpty Then
                        Await buttons.ClickAsync(New LocatorClickOptions With {.Timeout = AppSettings.Milliseconds(Me._settings.ActionTimeoutSeconds)}).ConfigureAwait(False)
                    End If
                    Return
                End If
            End If
            Await Task.Delay(Me._settings.UploadMenuPollMilliseconds, token).ConfigureAwait(False)
        End While
        ' Scope selection may already have reached the server. Do not send a second
        ' request on an ambiguous timeout; a delayed browser download may still arrive.
        Throw New System.TimeoutException("No download event or unique download dialog appeared after the ChatGPT scope selection. Review the conversation before retrying.")
    End Function

    ''' <summary>Saves the expected individual image transfers, preserving successful files and stopping on ambiguous or missing download events.</summary>
    ''' <param name="events">The thread-safe queue of browser download events captured for the current transfer.</param>
    ''' <param name="baseName">The base file name to use for the saved generated image, without its final extension.</param>
    ''' <param name="expectedCount">The number of individual image downloads expected for the current request.</param>
    ''' <param name="token">The cancellation token used to observe a request to stop the operation.</param>
    ''' <returns>A task whose result is the first successfully saved image path; the activity log records every saved path.</returns>
    '''
    ''' <exception cref="OperationCanceledException">Cancellation has been requested.</exception>
    ''' <exception cref="IOException">A series transfer has an unexpected file extension.</exception>
    ''' <exception cref="System.TimeoutException">Fewer downloads arrive than expected within the permitted interval.</exception>
    ''' <exception cref="InvalidOperationException">More ChatGPT download events arrived than expected. Saved files are preserved; review the conversation before continuing.</exception>
    ''' <exception cref="ChatGPTSeriesTransferException">Every requested image download reports a terminal failure.</exception>
    Private Async Function CollectChatGPTDownloadsAsync(events As System.Collections.Concurrent.ConcurrentQueue(Of IDownload),
                                                         baseName As String, expectedCount As Integer, token As CancellationToken) As Task(Of String)
        Dim saved As New List(Of String)()
        Dim failed As Integer = 0
        Dim waiter As Stopwatch = Stopwatch.StartNew()
        While saved.Count + failed < expectedCount
            token.ThrowIfCancellationRequested()
            Dim item As IDownload = Nothing
            If events.TryDequeue(item) Then
                Dim failure As String = Await item.FailureAsync().WaitAsync(TimeSpan.FromSeconds(Me._settings.DownloadSaveTimeoutSeconds), token).ConfigureAwait(False)
                If Not String.IsNullOrEmpty(failure) Then
                    failed += 1
                    Me._report("WARNING: ChatGPT image download failed: " & failure)
                Else
                    ' This action produces individual image files, not an archive.
                    If expectedCount > 1 AndAlso Not Regex.IsMatch(Path.GetExtension(item.SuggestedFilename), "^\.(?:png|jpe?g|webp|gif|bmp|avif|tiff?)$", RegexOptions.IgnoreCase Or RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1)) Then
                        Throw New IOException("The browser returned an unexpected file type for the image download: " & item.SuggestedFilename)
                    End If
                    Dim savedPath As String = Await Me.SaveDownloadAsync(item, baseName).ConfigureAwait(False)
                    saved.Add(savedPath)
                    Me._report($"ChatGPT image download saved ({saved.Count}/{expectedCount}): {savedPath}")
                End If
                ' Give each distinct browser transfer its own arrival timeout.
                waiter.Restart()
            Else
                If waiter.Elapsed >= TimeSpan.FromSeconds(Me._settings.DownloadStartTimeoutSeconds) Then
                    Throw New System.TimeoutException($"Only {saved.Count}/{expectedCount} ChatGPT image downloads were saved. Another transfer may still be pending; review the browser before retrying. Already saved files are preserved.")
                End If
                Await Task.Delay(100, token).ConfigureAwait(False)
            End If
        End While
        If Not events.IsEmpty Then Throw New InvalidOperationException("More ChatGPT download events arrived than expected. Saved files are preserved; review the conversation before continuing.")
        If saved.Count = 0 Then Throw New ChatGPTSeriesTransferException("The browser reported that all requested image transfers failed.")
        If saved.Count < expectedCount Then
            Me._report($"WARNING: Saved {saved.Count}/{expectedCount} requested images; the remaining transfers failed. Keeping the successful download(s) without requesting duplicates.")
        End If
        ' Retain the existing history contract: DownloadPath records one saved file.
        ' Every individual file is saved and its full path is reported above.
        Return saved(0)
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
        Await Me.CheckVerificationAsync().ConfigureAwait(False)
        token.ThrowIfCancellationRequested()
        Await Me.RestoreMinimizedChromeAsync().ConfigureAwait(False)
        token.ThrowIfCancellationRequested()
        If Me._settings.Provider = ChatProvider.Gemini Then
            Volatile.Write(Me._autoDownloading, True)
            Try
                Return Await Me.DownloadGeminiAsync(response, sourcePath, token).ConfigureAwait(False)
            Finally
                Volatile.Write(Me._autoDownloading, False)
            End Try
        End If
        Dim imageCount As Integer = Math.Max(Me._chatGPTExpectedDownloadCount, Await response.Locator(Me._settings.GeneratedImageSelector).CountAsync().ConfigureAwait(False))
        Dim dialog As ILocator = Me._page.Locator(Me._settings.DownloadDialogSelector).And(Me._page.Locator(":visible"))
        If Await VisibleAsync(dialog).ConfigureAwait(False) Then Throw New InvalidOperationException("A ChatGPT dialog is already open. Close it before downloading.")
        Dim events As New System.Collections.Concurrent.ConcurrentQueue(Of IDownload)()
        Dim handler As EventHandler(Of IDownload) = Sub(sender As Object, item As IDownload) events.Enqueue(item)
        Volatile.Write(Me._autoDownloading, True)
        AddHandler Me._page.Download, handler
        Try
            Dim series As Boolean = Await Me.OpenChatGPTDownloadDialogAsync(response, dialog, imageCount > 1, events, token).ConfigureAwait(False)
            Await Me.StartChatGPTTransfersAsync(dialog, events, series, token).ConfigureAwait(False)
            Dim baseName As String = Path.GetFileNameWithoutExtension(sourcePath) & "_" & Me._settings.Provider.ToString()
            Dim savedPath As String = Nothing
            Dim transferError As ChatGPTSeriesTransferException = Nothing
            Try
                savedPath = Await Me.CollectChatGPTDownloadsAsync(events, baseName, If(series, imageCount, 1), token).ConfigureAwait(False)
            Catch ex As ChatGPTSeriesTransferException When series
                transferError = ex
            End Try
            If transferError IsNot Nothing Then
                token.ThrowIfCancellationRequested()
                ' All requested individual transfers reported a terminal failure. A
                ' single-image fallback is safe here, unlike an unconfirmed timeout.
                Await Me.CloseChatGPTDownloadDialogAsync(dialog).ConfigureAwait(False)
                If Not events.IsEmpty Then Throw New InvalidOperationException("Unexpected additional ChatGPT download events. Review the conversation before retrying.")
                Me._report("WARNING: ChatGPT series transfer failed. Trying the first image: " & transferError.Message)
                Await Me.OpenChatGPTDownloadDialogAsync(response, dialog, False, events, token).ConfigureAwait(False)
                Await Me.StartChatGPTTransfersAsync(dialog, events, False, token).ConfigureAwait(False)
                savedPath = Await Me.CollectChatGPTDownloadsAsync(events, baseName, 1, token).ConfigureAwait(False)
            End If
            Try
                Await Me.CloseChatGPTDownloadDialogAsync(dialog).ConfigureAwait(False)
            Catch ex As Exception
                ' Preserve the confirmed downloads. The next preparation refuses to send while a dialog is open.
                Me._report("WARNING: Image was downloaded, but the ChatGPT dialog could not be closed. Close it before continuing. " & ex.Message)
            End Try
            Return savedPath
        Finally
            RemoveHandler Me._page.Download, handler
            Volatile.Write(Me._autoDownloading, False)
        End Try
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
