Option Strict On
Option Explicit On
Option Infer Off

Imports System
Imports System.Collections.Generic
Imports System.Diagnostics
Imports System.Linq
Imports System.Text.RegularExpressions
Imports System.Threading
Imports System.Threading.Tasks
Imports Microsoft.Playwright

''' <summary>Recovers Meta AI conversations that were created in history without opening in the main view.</summary>
Partial Friend Class ChatbotWebClient
    ''' <summary>Expected Meta AI draft text, retained until the final submission check.</summary>
    Private _metaAIPreparedPrompt As String = Nothing
    ''' <summary>Text already present in the editor due to the inline attachment, if any.</summary>
    Private _metaAIInitialEditorText As String = ""
    Private Const MetaAIHistoryLinkSelector As String = "a[href]"
    Private Const MetaAIMobileSidebarSelector As String = "[role='dialog'][data-mobile='true'][data-slot='sidebar'][data-sidebar='sidebar']:visible"
    Private Const MetaAIRecoveryGraceMilliseconds As Integer = 3000
    Private Const MetaAIHistoryStableMilliseconds As Integer = 1500
    Private _metaAIHistoryBefore As String() = Nothing
    Private _metaAIHomeSubmission As Boolean
    Private _metaAIRecoveryPrompt As String = ""
    Private _metaAIRecoveryFile As String = ""
    Private _metaAIRecoveryCandidate As String = ""
    Private ReadOnly _metaAIRecoveryCandidateStable As New Stopwatch()
    Private _metaAIRecoverySidebarAttempted As Boolean
    Private _metaAIRecoveredPath As String = ""
    Private _metaAIRecoveredMessageVerified As Boolean
    Private _metaAIRecoveryDiagnostic As String = ""

    ''' <summary>Identifies the observed gallery asset independently of its browser preview source.</summary>
    ''' <param name="alt">The image tile's alternative text.</param>
    ''' <param name="imageCount">The number of image tiles in the confirmed response.</param>
    ''' <param name="downloadCount">The number of matching download controls in that response.</param>
    ''' <param name="sameTileCount">The number of matching controls inside the image's own media tile.</param>
    ''' <returns>The gallery asset identifier, or an empty string when the evidence is insufficient.</returns>
    Friend Shared Function MetaAIGalleryIdentity(alt As String, imageCount As Integer, downloadCount As Integer, sameTileCount As Integer) As String
        If imageCount <> 1 OrElse downloadCount <> 1 OrElse sameTileCount <> 1 OrElse String.IsNullOrEmpty(alt) Then Return ""
        ' This is an identifier observed in the DOM, not a URL to fetch.
        Return If(Regex.IsMatch(alt, "\Agallery/image_[A-Za-z0-9_-]+\.(?:webp|png|jpe?g)\z", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1)), alt, "")
    End Function

    ''' <summary>Scopes the configured download controls to the observed media tile containing an image.</summary>
    ''' <param name="image">The response-local image locator.</param>
    ''' <param name="downloads">The response-local download control locator.</param>
    ''' <returns>The download controls belonging to that image's media tile.</returns>
    Private Shared Function MetaAIImageDownloadControls(image As ILocator, downloads As ILocator) As ILocator
        Dim tile As ILocator = image.Locator("xpath=ancestor::div[contains(concat(' ', normalize-space(@class), ' '), ' group/media-item ')][1]")
        Return downloads.And(tile.Locator("button"))
    End Function

    ''' <summary>Reads the gallery identity only when the image and its own download control are unambiguous.</summary>
    ''' <param name="images">The response-local generated image locator.</param>
    ''' <param name="downloads">The response-local download control locator.</param>
    ''' <returns>The verified asset identity, or an empty string.</returns>
    Private Shared Async Function ReadMetaAIGalleryIdentityAsync(images As ILocator, downloads As ILocator) As Task(Of String)
        Dim imageCount As Integer = Await images.CountAsync().ConfigureAwait(False)
        Dim downloadCount As Integer = Await downloads.CountAsync().ConfigureAwait(False)
        If imageCount <> 1 OrElse downloadCount <> 1 Then Return ""
        If Not String.Equals(Await images.GetAttributeAsync("data-testid").ConfigureAwait(False), "ur-image-tile", StringComparison.Ordinal) Then Return ""
        Dim tile As ILocator = images.Locator("xpath=ancestor::div[contains(concat(' ', normalize-space(@class), ' '), ' group/media-item ')][1]")
        If Await tile.CountAsync().ConfigureAwait(False) <> 1 OrElse Await tile.Locator("img[data-testid='ur-image-tile']").CountAsync().ConfigureAwait(False) <> 1 Then Return ""
        Dim alt As String = Await images.GetAttributeAsync("alt").ConfigureAwait(False)
        Dim sameTileCount As Integer = Await MetaAIImageDownloadControls(images, downloads).CountAsync().ConfigureAwait(False)
        Return MetaAIGalleryIdentity(alt, imageCount, downloadCount, sameTileCount)
    End Function

    ''' <summary>Discards evidence from the previous request or conversation.</summary>
    Private Sub ResetMetaAIRecoveryState()
        Me._metaAIHistoryBefore = Nothing
        Me.ResetMetaAISubmissionRecovery()
    End Sub

    ''' <summary>Clears the evidence and navigation state of the most recent Meta AI submission.</summary>
    Private Sub ResetMetaAISubmissionRecovery()
        Me._metaAIHomeSubmission = False
        Me._metaAIRecoveryPrompt = ""
        Me._metaAIRecoveryFile = ""
        Me._metaAIRecoveryCandidate = ""
        Me._metaAIRecoveryCandidateStable.Reset()
        Me._metaAIRecoverySidebarAttempted = False
        Me._metaAIRecoveredPath = ""
        Me._metaAIRecoveredMessageVerified = False
        Me._metaAIRecoveryDiagnostic = ""
    End Sub

    ''' <summary>Recognizes only HTTPS Meta AI conversation URLs with an observed GUID-shaped path.</summary>
    ''' <param name="value">The relative or absolute conversation URL to validate.</param>
    ''' <returns>The normalized conversation path, or an empty string when the URL is invalid.</returns>
    Friend Shared Function MetaAIConversationPath(value As String) As String
        Dim uri As Uri = Nothing
        If Not Uri.TryCreate(New Uri("https://www.meta.ai/"), value, uri) OrElse uri.Scheme <> Uri.UriSchemeHttps OrElse Not uri.IsDefaultPort OrElse uri.UserInfo.Length <> 0 OrElse
            (Not String.Equals(uri.Host, "www.meta.ai", StringComparison.OrdinalIgnoreCase) AndAlso Not String.Equals(uri.Host, "meta.ai", StringComparison.OrdinalIgnoreCase)) Then Return ""
        Dim path As String = uri.AbsolutePath.TrimEnd("/"c)
        Dim id As Guid
        If Not path.StartsWith("/prompt/", StringComparison.Ordinal) OrElse Not Guid.TryParseExact(path.Substring(8), "D", id) Then Return ""
        Return "/prompt/" & id.ToString("D")
    End Function

    ''' <summary>Returns distinct conversation paths newly observed after submission.</summary>
    ''' <param name="before">The conversation URLs observed before submission.</param>
    ''' <param name="after">The conversation URLs observed after submission.</param>
    ''' <returns>The distinct valid conversation paths that were not present in the baseline.</returns>
    Friend Shared Function NewMetaAIConversationPaths(before As IEnumerable(Of String), after As IEnumerable(Of String)) As String()
        If before Is Nothing OrElse after Is Nothing Then Return Array.Empty(Of String)()
        Dim known As New HashSet(Of String)(before.Select(Function(value As String) MetaAIConversationPath(value)).Where(Function(value As String) value.Length > 0), StringComparer.OrdinalIgnoreCase)
        Return after.Select(Function(value As String) MetaAIConversationPath(value)).Where(Function(value As String) value.Length > 0 AndAlso Not known.Contains(value)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray()
    End Function

    ''' <summary>Checks whether the current page is the Meta AI home page.</summary>
    ''' <returns>True when the current URL is a recognized Meta AI root URL.</returns>
    Private Function IsMetaAIHomePage() As Boolean
        Return Me._settings.IsProviderUrl(Me._page.Url) AndAlso New Uri(Me._page.Url).AbsolutePath.TrimEnd("/"c).Length = 0
    End Function

    ''' <summary>Reads the currently mounted Meta AI history links.</summary>
    ''' <returns>The distinct normalized conversation paths in ordinal order.</returns>
    Private Async Function ReadMetaAIHistoryPathsAsync() As Task(Of String())
        Dim hrefs As String() = Await Me._page.Locator(MetaAIHistoryLinkSelector).EvaluateAllAsync(Of String())("els => els.map(el => el.href || '')").ConfigureAwait(False)
        Return hrefs.Select(Function(value As String) MetaAIConversationPath(value)).Where(Function(value As String) value.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(Function(value As String) value, StringComparer.OrdinalIgnoreCase).ToArray()
    End Function

    ''' <summary>Dismisses only Meta AI's responsive modal sidebar, leaving the ordinary desktop sidebar untouched.</summary>
    ''' <param name="token">The cancellation token for the sidebar operation.</param>
    ''' <returns>A task that represents completion of the asynchronous operation.</returns>
    '''
    ''' <exception cref="InvalidOperationException">The page left Meta AI, the mobile sidebar is ambiguous, or the sidebar failed to close.</exception>
    Private Async Function CloseMetaAIMobileSidebarAsync(token As CancellationToken) As Task
        token.ThrowIfCancellationRequested()
        If Not Me._settings.IsProviderUrl(Me._page.Url) Then Throw New InvalidOperationException("The browser left Meta AI while checking the mobile sidebar.")
        Dim dialog As ILocator = Me._page.Locator(MetaAIMobileSidebarSelector)
        Dim count As Integer = Await dialog.CountAsync().ConfigureAwait(False)
        If count = 0 Then Return
        If count <> 1 Then Throw New InvalidOperationException("Meta AI mobile history sidebar is ambiguous. Queue stopped.")
        Dim timeout As Single = AppSettings.Milliseconds(Me._settings.ActionTimeoutSeconds)
        Me._report("Closing Meta AI mobile history sidebar before interacting with the conversation.")
        token.ThrowIfCancellationRequested()
        If String.Equals(Await dialog.GetAttributeAsync("data-state").ConfigureAwait(False), "open", StringComparison.Ordinal) Then
            ' Radix modal dialogs normally dismiss on Escape. Target the observed dialog,
            ' not a generic overlay or the composer hidden behind it.
            Await dialog.PressAsync("Escape", New LocatorPressOptions With {.Timeout = timeout}).ConfigureAwait(False)
        End If
        token.ThrowIfCancellationRequested()
        ' Include closing animations: data-state=closed alone does not mean pointer events are unblocked.
        Try
            Await dialog.WaitForAsync(New LocatorWaitForOptions With {.State = WaitForSelectorState.Hidden, .Timeout = timeout}).ConfigureAwait(False)
        Catch ex As System.TimeoutException
            Throw New InvalidOperationException("Meta AI mobile history sidebar did not close. Close it before continuing. Queue stopped.", ex)
        End Try
        token.ThrowIfCancellationRequested()
        Me._report("Meta AI mobile history sidebar closed.")
    End Function

    ''' <summary>Reveals history using the configured sidebar control only when there are no mounted history links.</summary>
    ''' <param name="token">The cancellation token for revealing the history sidebar.</param>
    ''' <returns>A task that represents completion of the asynchronous operation.</returns>
    Private Async Function TryRevealMetaAIHistoryAsync(token As CancellationToken) As Task
        If Await Me._page.Locator(MetaAIMobileSidebarSelector).CountAsync().ConfigureAwait(False) > 0 Then Return
        If Not AppSettings.SelectorConfigured(Me._settings.SidebarMenuSelector) Then Return
        Dim sidebar As ILocator = Me._page.Locator(Me._settings.SidebarMenuSelector).And(Me._page.Locator(":visible"))
        If Await sidebar.CountAsync().ConfigureAwait(False) <> 1 Then Return
        token.ThrowIfCancellationRequested()
        If Not Me.IsMetaAIHomePage() Then Return
        Try
            Await sidebar.ClickAsync(New LocatorClickOptions With {.Timeout = AppSettings.Milliseconds(Me._settings.ActionTimeoutSeconds)}).ConfigureAwait(False)
        Catch ex As PlaywrightException
            Me._report("Meta AI history sidebar unavailable: " & ex.Message)
        Catch ex As System.TimeoutException
            Me._report("Meta AI history sidebar timed out: " & ex.Message)
        End Try
    End Function

    ''' <summary>Captures a stable history baseline before attaching a file on the home page.</summary>
    ''' <param name="token">The cancellation token for capturing history and closing the mobile sidebar.</param>
    ''' <returns>A task that represents completion of the asynchronous operation.</returns>
    Private Async Function CaptureMetaAIHistoryAsync(token As CancellationToken) As Task
        Await Me.CaptureMetaAIHistoryCoreAsync(token).ConfigureAwait(False)
        ' The mobile history drawer blocks the attachment controls even when Playwright
        ' reports those controls as visible. Close it on every successful/empty baseline path.
        Await Me.CloseMetaAIMobileSidebarAsync(token).ConfigureAwait(False)
    End Function

    ''' <summary>Reads history without discarding the captured links when the mobile drawer is dismissed.</summary>
    ''' <param name="token">The cancellation token for capturing the history baseline.</param>
    ''' <returns>A task that represents completion of the asynchronous operation.</returns>
    '''
    ''' <exception cref="InvalidOperationException">The conversation changed while capturing the history baseline.</exception>
    Private Async Function CaptureMetaAIHistoryCoreAsync(token As CancellationToken) As Task
        Me.ResetMetaAIRecoveryState()
        If Not Me.IsMetaAIHomePage() OrElse Me._directUsers.Length <> 0 OrElse Me._directResponses.Length <> 0 Then Return
        Dim timer As Stopwatch = Stopwatch.StartNew()
        Dim stable As New Stopwatch()
        Dim last As String() = Array.Empty(Of String)()
        Dim seen As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
        Dim sidebarAttempted As Boolean = False
        While timer.Elapsed < TimeSpan.FromSeconds(Math.Min(5, Me._settings.NewConversationTimeoutSeconds))
            token.ThrowIfCancellationRequested()
            If Not Me.IsMetaAIHomePage() Then Throw New InvalidOperationException("Meta AI conversation changed while capturing history. No request was sent.")
            Dim current As String() = Await Me.ReadMetaAIHistoryPathsAsync().ConfigureAwait(False)
            seen.UnionWith(current)
            If current.Length = 0 AndAlso Not sidebarAttempted Then
                sidebarAttempted = True
                Await Me.TryRevealMetaAIHistoryAsync(token).ConfigureAwait(False)
            End If
            If current.Length > 0 AndAlso current.SequenceEqual(last, StringComparer.OrdinalIgnoreCase) Then
                If Not stable.IsRunning Then stable.Start()
                If stable.ElapsedMilliseconds >= MetaAIHistoryStableMilliseconds Then
                    Me._metaAIHistoryBefore = seen.ToArray()
                    Me._report($"Meta AI history baseline captured ({DisplayFormatting.Number(seen.Count)} conversation links).")
                    Return
                End If
            Else
                stable.Reset()
            End If
            last = current
            Await Task.Delay(Me._settings.ConversationPollMilliseconds, token).ConfigureAwait(False)
        End While
        ' An empty or unstable history is not proof of an empty account; don't guess after sending.
        Me._report("Meta AI history baseline unavailable; automatic home-page recovery will be disabled for this submission.")
    End Function

    ''' <summary>Retains the verified draft and attachment identity for post-submit recovery; does not interact with the editor.</summary>
    ''' <param name="token">The cancellation token for capturing the submitted message evidence.</param>
    ''' <returns>A task that represents completion of the asynchronous operation.</returns>
    Private Async Function CaptureMetaAISubmissionAsync(token As CancellationToken) As Task
        Me.ResetMetaAISubmissionRecovery()
        If Not Me.IsMetaAIHomePage() OrElse Me._directUsers.Length <> 0 OrElse Me._directResponses.Length <> 0 Then Return
        Me._metaAIHomeSubmission = True
        Me._metaAIRecoveryPrompt = If(Me._metaAIPreparedPrompt, "")
        Me._metaAIRecoveryFile = Me._directPreparedFile
        token.ThrowIfCancellationRequested()
        If Me._metaAIHistoryBefore IsNot Nothing Then
            Dim current As String() = Await Me.ReadMetaAIHistoryPathsAsync().ConfigureAwait(False)
            Me._metaAIHistoryBefore = Me._metaAIHistoryBefore.Union(current, StringComparer.OrdinalIgnoreCase).ToArray()
        End If
    End Function

    ''' <summary>Opens a unique new history conversation after the normal navigation grace period, without resubmitting.</summary>
    ''' <param name="token">The cancellation token for conversation recovery.</param>
    ''' <returns>True when recovery navigation was initiated or the page has already navigated; otherwise, False.</returns>
    '''
    ''' <exception cref="InvalidOperationException">Recovery navigation returned an unsuccessful HTTP response.</exception>
    Private Async Function TryRecoverMetaAIConversationAsync(token As CancellationToken) As Task(Of Boolean)
        If Me._metaAIHistoryBefore Is Nothing OrElse Me._metaAIRecoveryPrompt.Length = 0 OrElse Me._metaAIRecoveryFile.Length = 0 OrElse Me._metaAIRecoveredPath.Length > 0 Then Return False
        Dim paths As String() = Await Me.ReadMetaAIHistoryPathsAsync().ConfigureAwait(False)
        If paths.Length = 0 AndAlso Not Me._metaAIRecoverySidebarAttempted Then
            Me._metaAIRecoverySidebarAttempted = True
            Await Me.TryRevealMetaAIHistoryAsync(token).ConfigureAwait(False)
            Return False
        End If
        Dim candidates As String() = NewMetaAIConversationPaths(Me._metaAIHistoryBefore, paths)
        If Not paths.Intersect(Me._metaAIHistoryBefore, StringComparer.OrdinalIgnoreCase).Any() Then
            Me.ReportResponseProgress("Meta AI history recovery: previous history links are not mounted; waiting for a comparable snapshot", Me._metaAIRecoveryDiagnostic)
            Me._metaAIRecoveryCandidate = ""
            Me._metaAIRecoveryCandidateStable.Reset()
            Return False
        End If
        If candidates.Length <> 1 Then
            Me.ReportResponseProgress($"Meta AI history recovery: {DisplayFormatting.Number(candidates.Length)} new conversation links; waiting for a unique candidate", Me._metaAIRecoveryDiagnostic)
            Me._metaAIRecoveryCandidate = ""
            Me._metaAIRecoveryCandidateStable.Reset()
            Return False
        End If
        If Not String.Equals(Me._metaAIRecoveryCandidate, candidates(0), StringComparison.OrdinalIgnoreCase) Then
            Me._metaAIRecoveryCandidate = candidates(0)
            Me.ReportResponseProgress("Meta AI history recovery: new conversation detected; waiting for stable identity", Me._metaAIRecoveryDiagnostic)
            Me._metaAIRecoveryCandidateStable.Restart()
            Return False
        End If
        If Me._metaAIRecoveryCandidateStable.ElapsedMilliseconds < MetaAIHistoryStableMilliseconds Then Return False
        token.ThrowIfCancellationRequested()
        If Not Me.IsMetaAIHomePage() OrElse Await Me._page.Locator(Me._settings.UserTurnSelector).CountAsync().ConfigureAwait(False) <> 0 OrElse Await Me._page.Locator(Me._settings.ResponseSelector).CountAsync().ConfigureAwait(False) <> 0 Then Return False
        Dim finalPaths As String() = Await Me.ReadMetaAIHistoryPathsAsync().ConfigureAwait(False)
        Dim finalCandidates As String() = NewMetaAIConversationPaths(Me._metaAIHistoryBefore, finalPaths)
        If Not finalPaths.Intersect(Me._metaAIHistoryBefore, StringComparer.OrdinalIgnoreCase).Any() OrElse finalCandidates.Length <> 1 OrElse Not String.Equals(finalCandidates(0), Me._metaAIRecoveryCandidate, StringComparison.OrdinalIgnoreCase) OrElse Not Me.IsMetaAIHomePage() Then Return False
        token.ThrowIfCancellationRequested()
        Me._metaAIRecoveredPath = finalCandidates(0)
        Me._report("Meta AI stayed on the home page; recovering the new history conversation: " & Me._metaAIRecoveredPath)
        Dim destination As String = New Uri(New Uri(Me._settings.HomeUrl), Me._metaAIRecoveredPath).AbsoluteUri
        Dim link As ILocator = Me._page.Locator($"a[href='{Me._metaAIRecoveredPath}']:visible, a[href='{destination}']:visible")
        Dim linkCount As Integer = Await link.CountAsync().ConfigureAwait(False)
        token.ThrowIfCancellationRequested()
        If Not Me.IsMetaAIHomePage() Then Return True
        If linkCount = 1 Then
            ' Prefer the site's own SPA navigation to avoid reloading an active generation.
            Await link.ClickAsync(New LocatorClickOptions With {.Timeout = AppSettings.Milliseconds(Me._settings.ActionTimeoutSeconds)}).ConfigureAwait(False)
        Else
            Dim response As IResponse = Await Me._page.GotoAsync(destination, New PageGotoOptions With {.WaitUntil = WaitUntilState.DOMContentLoaded, .Timeout = AppSettings.Milliseconds(Me._settings.NewConversationTimeoutSeconds)}).ConfigureAwait(False)
            If response IsNot Nothing AndAlso response.Status >= 400 Then Throw New InvalidOperationException($"Meta AI recovery navigation returned HTTP {response.Status}. No request was resent.")
        End If
        Return True
    End Function

    ''' <summary>Checks the full submitted text and original attachment name in the recovered user turn.</summary>
    ''' <param name="key">The validated identity of the recovered user message.</param>
    ''' <returns>True when exactly one matching message contains the expected prompt and attachment.</returns>
    Private Async Function VerifyRecoveredMetaAIMessageAsync(key As String) As Task(Of Boolean)
        Dim user As ILocator = Me.DirectMessageLocator(key, True)
        If Await user.CountAsync().ConfigureAwait(False) <> 1 Then Return False
        Dim evidence As String() = Await user.EvaluateAsync(Of String())("el => { const body = el.querySelector('[data-message-type=user] .text-response'); if (!body) return []; const files = [...body.querySelectorAll('button[data-inline-image-id] img[alt]')].map(img => img.getAttribute('alt') || ''); return [body.innerText || '', ...files]; }").ConfigureAwait(False)
        Return MetaAIRecoveredMessageMatches(Me._metaAIRecoveryPrompt, Me._metaAIRecoveryFile, evidence)
    End Function

    ''' <summary>Compares rendered text with the original prompt, ignoring presentation-only whitespace differences.</summary>
    ''' <param name="prompt">The original submitted prompt.</param>
    ''' <param name="fileName">The original attachment file name.</param>
    ''' <param name="evidence">The rendered message text followed by the observed attachment names.</param>
    ''' <returns>True when the normalized prompt and attachment name both match the supplied evidence.</returns>
    Friend Shared Function MetaAIRecoveredMessageMatches(prompt As String, fileName As String, evidence As String()) As Boolean
        If String.IsNullOrWhiteSpace(prompt) OrElse String.IsNullOrWhiteSpace(fileName) OrElse evidence Is Nothing OrElse evidence.Length <> 2 Then Return False
        Dim expected As String = Regex.Replace(prompt, "\s+", " ", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(250)).Trim()
        Dim actual As String = Regex.Replace(If(evidence(0), ""), "\s+", " ", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(250)).Trim()
        Return String.Equals(expected, actual, StringComparison.Ordinal) AndAlso String.Equals(fileName, evidence(1), StringComparison.Ordinal)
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
        Dim actual As String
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

End Class
