#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " Imports "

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

#End Region

#Region " ChatbotWebClient.Gemini "

''' <summary>Contains the Gemini-specific browser controls, readiness and response verification helpers.</summary>
Partial Friend Class ChatbotWebClient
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
            Return $"waiting for empty conversation (user turns: {DisplayFormatting.Number(userCount)}; assistant responses: {DisplayFormatting.Number(responseCount)})"
        End If

        Dim editor As ILocator = Me._page.Locator(Me._settings.EditorSelector)
        Dim editorCount As Integer = Await editor.CountAsync().ConfigureAwait(False)
        If editorCount = 1 AndAlso Await VisibleAsync(editor).ConfigureAwait(False) Then Return "ready"
        If editorCount > 1 Then Return $"prompt editor selector is ambiguous ({DisplayFormatting.Number(editorCount)} matches); check Settings"

        Dim state As String = If(editorCount = 0, "waiting for prompt editor (no selector matches)", "waiting for prompt editor to become visible")
        ' A guest banner is a diagnostic hint, not proof that sign-in is required.
        ' Do not stop a page that may still be loading or permit guest access.
        Dim signInNotice As ILocator = Me._page.GetByText(New Regex("^(?:Inicia sesi[oó]n para guardar (?:la|tu) actividad|Sign in to save (?:your )?activity)$", RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1)))
        If Await VisibleAsync(signInNotice).ConfigureAwait(False) Then
            state &= "; Gemini displays a sign-in notice; check Sign in (normal Chrome)"
        End If
        Return state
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
            Me.ReportResponseProgress($"Gemini download control: direct={DisplayFormatting.Number(directCount)}; visible direct={DisplayFormatting.Number(visibleCount)}; image menus={DisplayFormatting.Number(menuCount)}; images={DisplayFormatting.Number(imageCount)}; route={route}.", diagnostic)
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
End Class

#End Region
