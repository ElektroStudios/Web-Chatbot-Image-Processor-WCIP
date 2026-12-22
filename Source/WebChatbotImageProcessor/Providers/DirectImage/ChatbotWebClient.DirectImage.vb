#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " Imports "

Imports System
Imports System.Diagnostics
Imports System.IO
Imports System.Collections.Generic
Imports System.Globalization
Imports System.Linq
Imports System.Text.RegularExpressions
Imports System.Threading
Imports System.Threading.Tasks

Imports Microsoft.Playwright

#End Region

#Region " ChatbotWebClient.DirectImage "

''' <summary>Shared response tracking and direct download workflow for providers registered with a direct image DOM contract.</summary>
Partial Friend Class ChatbotWebClient
    ''' <summary>Minimum uninterrupted readiness interval for direct image composers.</summary>
    Private Const DirectReadinessStableMilliseconds As Integer = 750
    ''' <summary>Logical identities of the confirmed user messages before the next submission.</summary>
    Private _directUsers As String() = Array.Empty(Of String)()
    ''' <summary>Logical identities of the confirmed assistant messages before the next submission.</summary>
    Private _directResponses As String() = Array.Empty(Of String)()
    ''' <summary>Conversation URL captured before preparing the next submission.</summary>
    Private _directBaselineUrl As String = ""
    ''' <summary>File name verified while preparing the unsent attachment.</summary>
    Private _directPreparedFile As String = ""
    ''' <summary>Identity of the response confirmed for automatic downloading.</summary>
    Private _directDownloadKey As String = ""
    ''' <summary>Source URL of the image confirmed for automatic downloading.</summary>
    Private _directDownloadImage As String = ""
    ''' <summary>Verified Meta AI gallery identifier for a download whose preview was not loaded.</summary>
    Private _directDownloadGalleryIdentity As String = ""

    ''' <summary>Clears the direct image workflow's conversation-local evidence.</summary>
    Private Sub ResetDirectImageState()
        Me.ResetMetaAIRecoveryState()
        Me._grokConversationPath = ""
        Me._grokDownloadArtifactLabel = ""
        Me._directUsers = Array.Empty(Of String)()
        Me._directResponses = Array.Empty(Of String)()
        Me._directBaselineUrl = ""
        Me._directPreparedFile = ""
        Me._directDownloadKey = ""
        Me._directDownloadImage = ""
        Me._directDownloadGalleryIdentity = ""
    End Sub

    ''' <summary>Reports readiness without assuming Gemini or ChatGPT markup.</summary>
    ''' <returns>A diagnostic state for the new conversation.</returns>
    Private Async Function DirectConversationReadinessAsync() As Task(Of String)
        If Not Me._settings.IsProviderUrl(Me._page.Url) Then Return "waiting for provider navigation"
        If Not String.Equals(New Uri(Me._page.Url).AbsolutePath.TrimEnd("/"c), New Uri(Me._settings.HomeUrl).AbsolutePath.TrimEnd("/"c), StringComparison.OrdinalIgnoreCase) Then Return "waiting for new conversation URL"
        Dim users As Integer = Await Me._page.Locator(Me._settings.UserTurnSelector).CountAsync().ConfigureAwait(False)
        Dim responses As Integer = Await Me._page.Locator(Me._settings.ResponseSelector).CountAsync().ConfigureAwait(False)
        If users <> 0 OrElse responses <> 0 Then Return $"waiting for empty conversation (users={DisplayFormatting.Number(users)}; responses={DisplayFormatting.Number(responses)})"
        If Await VisibleAsync(Me._page.Locator(Me._settings.BusySelector)).ConfigureAwait(False) Then Return "waiting for idle conversation"
        Dim editor As ILocator = Me._page.Locator(Me._settings.EditorSelector)
        Dim count As Integer = Await editor.CountAsync().ConfigureAwait(False)
        If count <> 1 Then Return $"waiting for unique prompt editor ({DisplayFormatting.Number(count)} matches)"
        If Not Await editor.IsVisibleAsync().ConfigureAwait(False) OrElse Not Await editor.IsEditableAsync().ConfigureAwait(False) Then Return "waiting for editable prompt editor"
        Dim upload As ILocator = Me._page.Locator(If(AppSettings.SelectorConfigured(Me._settings.DirectFileInputSelector), Me._settings.DirectFileInputSelector, Me._settings.AttachmentMenuSelector))
        If Await upload.CountAsync().ConfigureAwait(False) <> 1 Then Return "waiting for unique attachment control"
        If Not AppSettings.SelectorConfigured(Me._settings.DirectFileInputSelector) AndAlso Not Await upload.IsVisibleAsync().ConfigureAwait(False) Then Return "waiting for visible attachment control"
        Return "ready"
    End Function

    ''' <summary>Reads ordered, unique message identities; Nothing denotes incomplete or ambiguous DOM evidence.</summary>
    ''' <param name="user">True to inspect user messages; otherwise inspect assistant messages.</param>
    ''' <returns>The observed identities, or Nothing when an identity is invalid.</returns>
    Private Async Function ReadDirectKeysAsync(user As Boolean) As Task(Of String())
        Dim profile As DirectImageProfile = Me._settings.Definition.DirectImage
        Dim locator As ILocator = Me._page.Locator(If(user, Me._settings.UserTurnSelector, Me._settings.ResponseSelector))
        Dim attribute As String = If(user, profile.UserKeyAttribute, profile.ResponseKeyAttribute)
        Dim keys As String() = Await locator.EvaluateAllAsync(Of String())("(els, attr) => els.map(el => el.getAttribute(attr) || '')", attribute).ConfigureAwait(False)
        If Array.Exists(keys, Function(key As String) Not Regex.IsMatch(key, "\A[A-Za-z0-9_-]+\z", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(250))) OrElse keys.Distinct(StringComparer.Ordinal).Count() <> keys.Length Then Return Nothing
        Return keys
    End Function

    ''' <summary>Checks that all earlier identities remain in order, followed by at most one new message.</summary>
    ''' <param name="baseline">The previously confirmed identities.</param>
    ''' <param name="current">The currently mounted identities.</param>
    ''' <returns>True when the current identity sequence is consistent.</returns>
    Friend Shared Function DirectSequenceConsistent(baseline As String(), current As String()) As Boolean
        Return current IsNot Nothing AndAlso current.Length >= baseline.Length AndAlso current.Length <= baseline.Length + 1 AndAlso
            current.Distinct(StringComparer.Ordinal).Count() = current.Length AndAlso current.Take(baseline.Length).SequenceEqual(baseline, StringComparer.Ordinal)
    End Function

    ''' <summary>Captures the mounted messages while checking continuity with the last completed turn.</summary>
    ''' <param name="user">True to capture user messages; otherwise capture assistant messages.</param>
    ''' <returns>The logical number of confirmed messages, even when Grok virtualizes its DOM.</returns>
    '''
    ''' <exception cref="InvalidOperationException"></exception>
    Private Async Function CaptureDirectCountAsync(user As Boolean) As Task(Of Integer)
        If Not Me._settings.IsProviderUrl(Me._page.Url) Then Throw New InvalidOperationException("The active page is not the selected chatbot.")
        Dim previous As String() = If(user, Me._directUsers, Me._directResponses)
        If Me._settings.Provider = ChatProvider.Grok Then
            Await Me.ConfirmGrokBaselineAsync("Conversation changed before preparing a request. No request was sent.").ConfigureAwait(False)
            If Not user Then Me._directBaselineUrl = Me._page.Url
            Return previous.Length
        End If
        Dim keys As String() = Await Me.ReadDirectKeysAsync(user).ConfigureAwait(False)
        If keys Is Nothing OrElse Not keys.SequenceEqual(previous, StringComparer.Ordinal) Then Throw New InvalidOperationException("Conversation message identities changed or are no longer mounted. Start a fresh conversation before submitting another request.")
        If Not user Then Me._directBaselineUrl = Me._page.Url
        Return keys.Length
    End Function

    ''' <summary>Checks the attachment's actual file name rather than relying solely on preview count.</summary>
    ''' <param name="preview">The configured preview locator.</param>
    ''' <param name="fileName">The expected source file name.</param>
    ''' <param name="requireSend">Whether an enabled send control is also required.</param>
    ''' <returns>A diagnostic state for attachment readiness.</returns>
    '''
    ''' <exception cref="InvalidOperationException"></exception>
    Private Async Function DirectAttachmentReadinessAsync(preview As ILocator, fileName As String, requireSend As Boolean) As Task(Of String)
        Dim visible As ILocator = preview.And(Me._page.Locator(":visible"))
        Dim count As Integer = Await visible.CountAsync().ConfigureAwait(False)
        If count > 1 Then Throw New InvalidOperationException("More than one attachment preview was found. No request was sent.")
        If count <> 1 Then Return "waiting for attachment preview"
        Dim attr As String = Me._settings.Definition.DirectImage.PreviewNameAttribute
        Dim name As String = If(Await visible.GetAttributeAsync(attr).ConfigureAwait(False), "")
        If String.Equals(attr, "aria-label", StringComparison.Ordinal) Then name = Regex.Replace(name, "\A(?:Abrir|Open)\s+", "", RegexOptions.IgnoreCase Or RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(250))
        If Not String.Equals(name, fileName, StringComparison.Ordinal) Then
            If Me._settings.Provider <> ChatProvider.Grok OrElse Not IsGrokConvertedAttachmentName(fileName, name) Then Return "waiting for matching attachment file name"
            ' Grok can change the preview file extension while the native file
            ' input still contains the original image. Verify that exact file
            ' selection before accepting a preview with a different extension.
            Dim selectedFileMatches As Boolean = Await Me._page.Locator("input[type='file']").EvaluateAllAsync(Of Boolean)("(elements, expected) => { const files = elements.flatMap(el => Array.from(el.files || [])); return files.length === 1 && files[0].name === expected; }", fileName).ConfigureAwait(False)
            If Not selectedFileMatches Then Return "waiting for matching attachment file name"
        End If
        If String.Equals(attr, "alt", StringComparison.Ordinal) AndAlso Not Await visible.EvaluateAsync(Of Boolean)("el => el.complete && el.naturalWidth > 0").ConfigureAwait(False) Then Return "waiting for loaded preview image"
        If requireSend Then
            Dim send As ILocator = Me._page.Locator(Me._settings.SendSelector)
            If Await send.CountAsync().ConfigureAwait(False) <> 1 OrElse Not Await send.IsEnabledAsync().ConfigureAwait(False) Then Return "waiting for enabled Send button"
        End If
        Return "ready"
    End Function

    ''' <summary>Revalidates the conversation and prepared attachment immediately before a single send.</summary>
    ''' <param name="textOnly">Whether this is an unattached follow-up message.</param>
    ''' <param name="token">The operation cancellation token.</param>
    ''' <returns>A task representing the validation operation.</returns>
    '''
    ''' <exception cref="InvalidOperationException"></exception>
    Private Async Function ValidateDirectSubmissionAsync(textOnly As Boolean, token As CancellationToken) As Task
        If Not String.Equals(Me._directBaselineUrl, Me._page.Url, StringComparison.Ordinal) Then Throw New InvalidOperationException("Conversation URL changed during preparation. No request was sent.")
        Await Me.ConfirmDirectBaselineAsync("Conversation messages changed during preparation. No request was sent.").ConfigureAwait(False)
        Dim preview As ILocator = Me._page.Locator(Me._settings.AttachmentPreviewSelector)
        If textOnly Then
            If Await VisibleAsync(preview).ConfigureAwait(False) Then Throw New InvalidOperationException("Unexpected attachment. No follow-up was sent.")
        Else
            If Me._directPreparedFile.Length = 0 OrElse Await Me.DirectAttachmentReadinessAsync(preview, Me._directPreparedFile, True).ConfigureAwait(False) <> "ready" Then Throw New InvalidOperationException("The prepared attachment could not be verified. No request was sent.")
        End If
        If Await VisibleAsync(Me._page.Locator(Me._settings.BusySelector)).ConfigureAwait(False) Then Throw New InvalidOperationException("The chatbot is already generating. No request was sent.")
        If Me._settings.Provider = ChatProvider.Grok Then Await Me.ConfirmGrokBaselineAsync("Conversation messages changed immediately before sending. No request was sent.").ConfigureAwait(False)
        token.ThrowIfCancellationRequested()
        Me._directPreparedFile = ""
    End Function

    ''' <summary>Verifies the confirmed conversation history using the selected provider's DOM contract.</summary>
    ''' <param name="errorMessage">The diagnostic to report if the baseline is inconsistent.</param>
    ''' <returns>A task representing the validation operation.</returns>
    '''
    ''' <exception cref="InvalidOperationException">The mounted identities do not establish conversation continuity.</exception>
    Private Async Function ConfirmDirectBaselineAsync(errorMessage As String) As Task
        If Me._settings.Provider = ChatProvider.Grok Then
            Await Me.ConfirmGrokBaselineAsync(errorMessage).ConfigureAwait(False)
            Return
        End If
        Dim users As String() = Await Me.ReadDirectKeysAsync(True).ConfigureAwait(False)
        Dim responses As String() = Await Me.ReadDirectKeysAsync(False).ConfigureAwait(False)
        If users Is Nothing OrElse responses Is Nothing OrElse Not users.SequenceEqual(Me._directUsers, StringComparer.Ordinal) OrElse Not responses.SequenceEqual(Me._directResponses, StringComparer.Ordinal) Then Throw New InvalidOperationException(errorMessage)
    End Function

    ''' <summary>Locates a particular message by its validated identity, never by its position.</summary>
    ''' <param name="key">The validated DOM identity.</param>
    ''' <param name="user">True to locate a user message; otherwise locate an assistant response.</param>
    ''' <returns>The identity-scoped locator.</returns>
    Private Function DirectMessageLocator(key As String, user As Boolean) As ILocator
        Dim profile As DirectImageProfile = Me._settings.Definition.DirectImage
        Dim attr As String = If(user, profile.UserKeyAttribute, profile.ResponseKeyAttribute)
        Return Me._page.Locator(If(user, Me._settings.UserTurnSelector, Me._settings.ResponseSelector)).And(Me._page.Locator($"[{attr}='{key}']"))
    End Function

    ''' <summary>Waits for the next identified user and assistant messages to finish, without using old images.</summary>
    ''' <param name="previousResponses">The assistant count before submission.</param>
    ''' <param name="previousUsers">The user count before submission.</param>
    ''' <param name="token">The operation cancellation token.</param>
    ''' <returns>The classified response and its identity-scoped locator.</returns>
    '''
    ''' <exception cref="InvalidOperationException"></exception>
    Private Async Function WaitForDirectResultAsync(previousResponses As Integer, previousUsers As Integer, token As CancellationToken) As Task(Of GenerationResult)
        If previousResponses <> Me._directResponses.Length OrElse previousUsers <> Me._directUsers.Length Then Throw New InvalidOperationException("Direct response baseline does not match the submission.")
        Me._directDownloadKey = ""
        Me._directDownloadImage = ""
        Me._directDownloadGalleryIdentity = ""
        Dim timer As Stopwatch = Stopwatch.StartNew()
        Dim stable As Integer = 0
        Dim signature As String = ""
        Dim lastState As String = ""
        Dim observedUser As String = ""
        Dim observedResponse As String = ""
        Dim grokUserNode As String = ""
        Dim grokResponseNode As String = ""
        Dim grokIdentityUnverified As Boolean = False
        Dim grokLastOrderProblem As String = ""
        Dim scrollPending As Boolean = Me._settings.AutoScrollAfterSubmit
        While timer.Elapsed < TimeSpan.FromSeconds(Me._settings.ResponseTimeoutSeconds)
            token.ThrowIfCancellationRequested()
            Me.RequirePage()
            If Not Me._settings.IsProviderUrl(Me._page.Url) Then Return New GenerationResult With {.State = JobStatus.Failed, .Detail = "The browser left the selected chatbot. Queue stopped."}
            If Await Me.RestoreMinimizedChromeAsync().ConfigureAwait(False) Then
                stable = 0
                Await Task.Delay(Me._settings.WindowRestoreDelayMilliseconds, token).ConfigureAwait(False)
            End If
            ' History recovery may leave the responsive modal sidebar mounted after navigation.
            ' Do not dismiss it while the home-page recovery still needs its links.
            If Me._settings.Provider = ChatProvider.MetaAI AndAlso Not Me.IsMetaAIHomePage() Then
                Await Me.CloseMetaAIMobileSidebarAsync(token).ConfigureAwait(False)
            End If
            If scrollPending AndAlso timer.ElapsedMilliseconds >= Me._settings.PostSubmitScrollDelayMilliseconds Then scrollPending = Not Await Me.TryScrollConversationAsync(token).ConfigureAwait(False)
            Dim notice As String = ResponseClassifier.CleanResponseText(Await Me.NotificationsAsync().ConfigureAwait(False))
            If ResponseClassifier.IsQuota(notice) Then
                If Me._settings.Provider = ChatProvider.MetaAI AndAlso (Me._metaAIHomeSubmission AndAlso Me.IsMetaAIHomePage() OrElse Me._metaAIRecoveredPath.Length > 0 AndAlso Not Me._metaAIRecoveredMessageVerified) Then
                    Return New GenerationResult With {.State = JobStatus.Failed, .Detail = "Meta AI displayed a quota notice before the submitted conversation could be verified. Queue stopped; no request was resent. " & notice}
                End If
                Return New GenerationResult With {.State = JobStatus.QuotaExceeded, .Detail = notice}
            End If
            Dim users As String() = Nothing
            Dim responses As String() = Nothing
            If Me._settings.Provider = ChatProvider.Grok Then
                If Not Me.ObserveGrokConversationPath() Then Return New GenerationResult With {.State = JobStatus.Failed, .Detail = "Grok conversation URL changed. Queue stopped; no request was resent."}
                Dim nodeTokens As New Dictionary(Of String, String)(StringComparer.Ordinal)
                Dim mounted As String() = Await Me.ReadGrokMountedTurnsAsync(nodeTokens).ConfigureAwait(False)
                Dim baseline As String() = Me.GrokLogicalTurns()
                Dim orderProblem As String = GrokTurnOrderProblem(baseline, mounted, allowNew:=True)
                If orderProblem.Length > 0 Then
                    ' A single inconsistent observation during generation is not
                    ' proof that the conversation changed. Discard the snapshot,
                    ' retain confirmed history and provisional node evidence, and
                    ' wait for a valid snapshot within the existing response timeout.
                    ' Never classify, download or resend based on an invalid snapshot.
                    grokLastOrderProblem = orderProblem
                    grokIdentityUnverified = True
                    stable = 0
                    signature = ""
                    Me.ReportResponseProgress($"Grok response monitor: waiting for consistent message identities ({orderProblem})", lastState)
                    Await Task.Delay(Me._settings.ResponsePollMilliseconds, token).ConfigureAwait(False)
                    Continue While
                End If
                ' A viewport can temporarily omit every known turn or the new pair.
                ' Wait for continuity evidence instead of classifying a remounted old image.
                If Me._grokConversationPath.Length = 0 OrElse (baseline.Length > 0 AndAlso Not mounted.Any(Function(key As String) baseline.Contains(key, StringComparer.Ordinal))) Then
                    stable = 0
                    grokIdentityUnverified = True
                    Me.ReportResponseProgress("Grok response monitor: waiting for conversation continuity", lastState)
                    Await Task.Delay(Me._settings.ResponsePollMilliseconds, token).ConfigureAwait(False)
                    Continue While
                End If
                users = ProjectGrokMountedTurns(Me._directUsers, mounted, "u:")
                responses = ProjectGrokMountedTurns(Me._directResponses, mounted, "a:")
                grokIdentityUnverified = (observedUser.Length > 0 AndAlso users.Length = previousUsers) OrElse (observedResponse.Length > 0 AndAlso responses.Length = previousResponses)
                ' Expert can replace the provisional UUID of either newly submitted
                ' message. Accept only an in-place update or a remount of the same
                ' key, and discard completion samples collected for the old identity.
                If users.Length = previousUsers + 1 AndAlso Not ObserveGrokProvisionalTurn(users(users.Length - 1), "u:", nodeTokens, observedUser, grokUserNode, stable) Then Return New GenerationResult With {.State = JobStatus.Failed, .Detail = "The new user message identity changed without DOM node continuity. Queue stopped."}
                If responses.Length = previousResponses + 1 AndAlso Not ObserveGrokProvisionalTurn(responses(responses.Length - 1), "a:", nodeTokens, observedResponse, grokResponseNode, stable) Then Return New GenerationResult With {.State = JobStatus.Failed, .Detail = "The new assistant response identity changed without DOM node continuity. Queue stopped."}
            Else
                users = Await Me.ReadDirectKeysAsync(True).ConfigureAwait(False)
                responses = Await Me.ReadDirectKeysAsync(False).ConfigureAwait(False)
            End If
            If Me._settings.Provider = ChatProvider.MetaAI Then
                If Me._metaAIHomeSubmission AndAlso Me.IsMetaAIHomePage() AndAlso users IsNot Nothing AndAlso responses IsNot Nothing AndAlso users.Length = 0 AndAlso responses.Length = 0 Then
                    If observedUser.Length > 0 OrElse observedResponse.Length > 0 Then Return New GenerationResult With {.State = JobStatus.Failed, .Detail = "Meta AI returned to the home page after mounting a submitted message. Queue stopped; no request was resent."}
                    If timer.ElapsedMilliseconds >= MetaAIRecoveryGraceMilliseconds Then
                        If Await Me.TryRecoverMetaAIConversationAsync(token).ConfigureAwait(False) Then
                            stable = 0
                            scrollPending = Me._settings.AutoScrollAfterSubmit
                        End If
                    End If
                    Me.ReportResponseProgress("Meta AI response monitor: waiting for submitted conversation to open", lastState)
                    Await Task.Delay(Me._settings.ResponsePollMilliseconds, token).ConfigureAwait(False)
                    Continue While
                End If
                If Me._metaAIRecoveredPath.Length > 0 Then
                    If Not String.Equals(MetaAIConversationPath(Me._page.Url), Me._metaAIRecoveredPath, StringComparison.OrdinalIgnoreCase) Then Return New GenerationResult With {.State = JobStatus.Failed, .Detail = "Recovered Meta AI conversation changed. Queue stopped; no request was resent."}
                    If Not Me._metaAIRecoveredMessageVerified Then
                        If users Is Nothing OrElse users.Length > 1 Then Return New GenerationResult With {.State = JobStatus.Failed, .Detail = "Recovered Meta AI conversation has ambiguous user messages. Queue stopped; no request was resent."}
                        If users.Length = 0 Then
                            Await Task.Delay(Me._settings.ResponsePollMilliseconds, token).ConfigureAwait(False)
                            Continue While
                        End If
                        If Not Await Me.VerifyRecoveredMetaAIMessageAsync(users(0)).ConfigureAwait(False) Then
                            Me.ReportResponseProgress("Meta AI response monitor: waiting to verify recovered user message", lastState)
                            Await Task.Delay(Me._settings.ResponsePollMilliseconds, token).ConfigureAwait(False)
                            Continue While
                        End If
                        Me._metaAIRecoveredMessageVerified = True
                        Me._report("Meta AI conversation recovered; submitted prompt and attachment verified. No request was resent.")
                    End If
                End If
            End If
            If users Is Nothing OrElse responses Is Nothing OrElse
               Not DirectSequenceConsistent(Me._directUsers, users) OrElse
               Not DirectSequenceConsistent(Me._directResponses, responses) Then
                Return New GenerationResult With {.State = JobStatus.Failed, .Detail = "Message identities changed or older messages are no longer mounted. Queue stopped to avoid using the wrong response."}
            End If
            If users.Length = previousUsers + 1 Then
                If observedUser.Length > 0 AndAlso Not String.Equals(observedUser, users(users.Length - 1), StringComparison.Ordinal) Then Return New GenerationResult With {.State = JobStatus.Failed, .Detail = "The new user message identity changed. Queue stopped."}
                observedUser = users(users.Length - 1)
            End If
            If responses.Length = previousResponses + 1 Then
                If observedResponse.Length > 0 AndAlso Not String.Equals(observedResponse, responses(responses.Length - 1), StringComparison.Ordinal) Then Return New GenerationResult With {.State = JobStatus.Failed, .Detail = "The new assistant response identity changed. Queue stopped."}
                observedResponse = responses(responses.Length - 1)
            End If
            Dim state As String = "waiting for new user and assistant messages"
            If users.Length = previousUsers + 1 AndAlso responses.Length = previousResponses + 1 Then
                Dim latest As ILocator = Me.DirectMessageLocator(observedResponse, False)
                Dim user As ILocator = Me.DirectMessageLocator(observedUser, True)
                Dim order As Boolean = Await user.Or(latest).EvaluateAllAsync(Of Boolean)("(els, arg) => els.length === 2 && els[0].getAttribute(arg[0]) === arg[1] && els[1].getAttribute(arg[2]) === arg[3]", New String() {Me._settings.Definition.DirectImage.UserKeyAttribute, observedUser, Me._settings.Definition.DirectImage.ResponseKeyAttribute, observedResponse}).ConfigureAwait(False)
                If Not order Then
                    If Me._settings.Provider <> ChatProvider.Grok Then Return New GenerationResult With {.State = JobStatus.Failed, .Detail = "The new response does not follow the expected user message. Queue stopped."}
                    ' Grok can unmount either member of the new pair between locator reads.
                    ' Revalidate the next atomic snapshot; never classify an absent pair.
                    grokIdentityUnverified = True
                    stable = 0
                    Await Task.Delay(Me._settings.ResponsePollMilliseconds, token).ConfigureAwait(False)
                    Continue While
                End If
                Dim complete As Boolean = Await latest.Locator(Me._settings.CompletionSelector).CountAsync().ConfigureAwait(False) = 1
                Dim busy As Boolean = Await VisibleAsync(Me._page.Locator(Me._settings.BusySelector)).ConfigureAwait(False)
                If complete AndAlso Not busy Then
                    Dim images As ILocator = latest.Locator(Me._settings.GeneratedImageSelector)
                    Dim sources As String() = Await images.EvaluateAllAsync(Of String())("els => els.map(el => el.complete && el.naturalWidth > 0 ? (el.currentSrc || el.src || '') : '')").ConfigureAwait(False)
                    Dim downloadControls As ILocator = latest.Locator(Me._settings.DownloadSelector)
                    Dim downloads As Integer = Await downloadControls.CountAsync().ConfigureAwait(False)
                    Dim grokArtifactLabel As String = ""
                    If Me._settings.Provider = ChatProvider.Grok AndAlso sources.Length = 2 AndAlso downloads = 2 Then
                        Dim candidate As String = Await ReadGrokArtifactLabelAsync(images, downloadControls).ConfigureAwait(False)
                        If candidate.Length > 0 Then
                            Dim tile As ILocator = GrokArtifactTile(latest, candidate)
                            Dim descendants As ILocator = tile.Locator("xpath=descendant::*")
                            Dim artifactSources As String() = Await images.And(descendants).EvaluateAllAsync(Of String())("els => els.map(el => el.complete && el.naturalWidth > 0 ? (el.currentSrc || el.src || '') : '')").ConfigureAwait(False)
                            If Await tile.CountAsync().ConfigureAwait(False) = 1 AndAlso artifactSources.Length = 1 AndAlso artifactSources(0).Length > 0 AndAlso Await downloadControls.And(descendants).CountAsync().ConfigureAwait(False) = 1 Then
                                grokArtifactLabel = candidate
                                sources = artifactSources
                                downloads = 1
                            End If
                        End If
                    End If
                    Dim galleryIdentity As String = ""
                    If Me._settings.Provider = ChatProvider.MetaAI AndAlso sources.Length = 1 AndAlso sources(0).Length = 0 AndAlso downloads = 1 Then
                        galleryIdentity = Await ReadMetaAIGalleryIdentityAsync(images, downloadControls).ConfigureAwait(False)
                    End If
                    Dim body As IReadOnlyList(Of String) = Await latest.Locator(Me._settings.Definition.DirectImage.BodySelector).AllInnerTextsAsync().ConfigureAwait(False)
                    Dim text As String = ResponseClassifier.CleanResponseText(String.Join(Environment.NewLine, body))
                    Dim currentSignature As String = String.Join("|"c, sources.Concat(New String() {downloads.ToString(CultureInfo.InvariantCulture), text, galleryIdentity}))
                    If grokArtifactLabel.Length > 0 Then currentSignature &= "|" & grokArtifactLabel
                    stable = If(String.Equals(signature, currentSignature, StringComparison.Ordinal), stable + 1, 1)
                    signature = currentSignature
                    state = $"completed response; images={DisplayFormatting.Number(sources.Length)}; download controls={DisplayFormatting.Number(downloads)}"
                    If galleryIdentity.Length > 0 Then state &= "; preview not loaded; gallery identity and download control verified"
                    If grokArtifactLabel.Length > 0 Then state &= "; unique workspace image artifact selected from two tiles"
                    If stable >= Me._settings.ResponseStableSamples Then
                        If Me._settings.Provider = ChatProvider.Grok Then
                            If Not Me.ObserveGrokConversationPath() Then Return New GenerationResult With {.State = JobStatus.Failed, .Detail = "Grok conversation URL changed before confirming the response. Queue stopped."}
                            Dim confirmedNodes As New Dictionary(Of String, String)(StringComparer.Ordinal)
                            Dim confirmed As String() = Await Me.ReadGrokMountedTurnsAsync(confirmedNodes).ConfigureAwait(False)
                            Dim baseline As String() = Me.GrokLogicalTurns()
                            Dim confirmationProblem As String = GrokTurnOrderProblem(baseline, confirmed, allowNew:=True)
                            If confirmationProblem.Length > 0 Then
                                ' Confirmation can race a DOM update too. Discard all
                                ' completion evidence and require a fresh valid sample.
                                grokLastOrderProblem = confirmationProblem
                                grokIdentityUnverified = True
                                stable = 0
                                signature = ""
                                Me.ReportResponseProgress($"Grok response monitor: waiting for consistent message identities before confirmation ({confirmationProblem})", lastState)
                                Await Task.Delay(Me._settings.ResponsePollMilliseconds, token).ConfigureAwait(False)
                                Continue While
                            End If
                            Dim confirmedUsers As String() = ProjectGrokMountedTurns(Me._directUsers, confirmed, "u:")
                            Dim confirmedResponses As String() = ProjectGrokMountedTurns(Me._directResponses, confirmed, "a:")
                            ' A UUID can change after the initial snapshot but before
                            ' completion is confirmed. Reconcile only the provisional
                            ' pair, then obtain fresh completion/image evidence. Do not
                            ' promote either key to the logical history prematurely.
                            If confirmedUsers.Length = previousUsers + 1 AndAlso Not ObserveGrokProvisionalTurn(confirmedUsers(confirmedUsers.Length - 1), "u:", confirmedNodes, observedUser, grokUserNode, stable) Then Return New GenerationResult With {.State = JobStatus.Failed, .Detail = "The new user message identity changed without DOM node continuity before confirmation. Queue stopped."}
                            If confirmedResponses.Length = previousResponses + 1 AndAlso Not ObserveGrokProvisionalTurn(confirmedResponses(confirmedResponses.Length - 1), "a:", confirmedNodes, observedResponse, grokResponseNode, stable) Then Return New GenerationResult With {.State = JobStatus.Failed, .Detail = "The new assistant response identity changed without DOM node continuity before confirmation. Queue stopped."}
                            If stable = 0 OrElse confirmedUsers.Length <> previousUsers + 1 OrElse confirmedResponses.Length <> previousResponses + 1 OrElse (baseline.Length > 0 AndAlso Not confirmed.Any(Function(key As String) baseline.Contains(key, StringComparer.Ordinal))) Then
                                grokIdentityUnverified = True
                                stable = 0
                                Await Task.Delay(Me._settings.ResponsePollMilliseconds, token).ConfigureAwait(False)
                                Continue While
                            End If
                            If Not Me.ObserveGrokConversationPath() Then Return New GenerationResult With {.State = JobStatus.Failed, .Detail = "Grok conversation URL changed before confirming the response. Queue stopped."}
                            If grokArtifactLabel.Length > 0 Then
                                ' Re-read the exact artifact after turn validation; a tool tile
                                ' must never become the download target if the artifact remounts.
                                Dim tile As ILocator = GrokArtifactTile(latest, grokArtifactLabel)
                                Dim descendants As ILocator = tile.Locator("xpath=descendant::*")
                                Dim artifactSources As String() = Await images.And(descendants).EvaluateAllAsync(Of String())("els => els.map(el => el.complete && el.naturalWidth > 0 ? (el.currentSrc || el.src || '') : '')").ConfigureAwait(False)
                                If Not String.Equals(Await ReadGrokArtifactLabelAsync(images, downloadControls).ConfigureAwait(False), grokArtifactLabel, StringComparison.Ordinal) OrElse Await tile.CountAsync().ConfigureAwait(False) <> 1 OrElse Not artifactSources.SequenceEqual(sources, StringComparer.Ordinal) OrElse Await downloadControls.And(descendants).CountAsync().ConfigureAwait(False) <> 1 OrElse Await latest.Locator(Me._settings.CompletionSelector).CountAsync().ConfigureAwait(False) <> 1 OrElse Await VisibleAsync(Me._page.Locator(Me._settings.BusySelector)).ConfigureAwait(False) Then
                                    stable = 0
                                    Await Task.Delay(Me._settings.ResponsePollMilliseconds, token).ConfigureAwait(False)
                                    Continue While
                                End If
                            End If
                        End If
                        If sources.Length = 1 AndAlso (sources(0).Length > 0 OrElse galleryIdentity.Length > 0) AndAlso downloads = 1 Then
                            Me._directUsers = users
                            Me._directResponses = responses
                            Me._directDownloadKey = observedResponse
                            Me._directDownloadImage = sources(0)
                            If Me._settings.Provider = ChatProvider.Grok Then Me._grokDownloadArtifactLabel = grokArtifactLabel
                            Me._directDownloadGalleryIdentity = galleryIdentity
                            If galleryIdentity.Length > 0 Then Me._report("Meta AI response monitor: preview not loaded; using the verified gallery image download control.")
                            Return New GenerationResult With {.State = JobStatus.Completed, .Detail = "Generated image detected in the confirmed response.", .Response = latest}
                        End If
                        If sources.Length > 0 OrElse downloads > 0 Then
                            If stable >= Me._settings.DownloadGraceSamples Then Return New GenerationResult With {.State = JobStatus.Failed, .Detail = "Generated image or download controls are missing or ambiguous. Queue stopped to avoid selecting the wrong image.", .Response = latest}
                        ElseIf text.Length > 0 Then
                            Dim result As GenerationResult = Nothing
                            If ResponseClassifier.IsQuota(text) Then
                                result = New GenerationResult With {.State = JobStatus.QuotaExceeded, .Detail = text, .Response = latest}
                            ElseIf ResponseClassifier.IsTemporaryError(text) Then
                                result = New GenerationResult With {.State = JobStatus.TemporaryError, .Detail = text, .Response = latest}
                            ElseIf ResponseClassifier.IsRefusal(text) Then
                                result = New GenerationResult With {.State = JobStatus.Rejected, .Detail = text, .Response = latest}
                            ElseIf stable >= Me._settings.DownloadGraceSamples Then
                                result = New GenerationResult With {.State = JobStatus.Rejected, .Detail = $"{NoImageDetail}{text}", .Response = latest}
                            End If
                            If result IsNot Nothing Then
                                Me._directUsers = users
                                Me._directResponses = responses
                                Return result
                            End If
                        End If
                    End If
                Else
                    state = "waiting for completed idle response"
                    stable = 0
                End If
            Else
                stable = 0
            End If
            Me.ReportResponseProgress($"{Me._settings.Definition.DisplayName} response monitor: {state}", lastState)
            Await Task.Delay(Me._settings.ResponsePollMilliseconds, token).ConfigureAwait(False)
        End While
        ' A submitted Grok turn that cannot be re-identified is not an ordinary
        ' generation timeout. Stop for inspection rather than replay the request.
        If Me._settings.Provider = ChatProvider.Grok AndAlso (grokIdentityUnverified OrElse grokLastOrderProblem.Length > 0) Then
            ' Even if a later snapshot is valid but no result is confirmed, do
            ' not turn an ambiguous submitted request into an automatic resend.
            Dim orderDetail As String = If(grokLastOrderProblem.Length > 0, $" Last inconsistent snapshot: {grokLastOrderProblem}.", "")
            Return New GenerationResult With {.State = JobStatus.Failed, .Detail = $"Grok conversation continuity or the submitted turn could not be verified before the timeout. Queue stopped; no request was resent. Last observation: {lastState}{orderDetail}"}
        End If
        If Me._settings.Provider = ChatProvider.MetaAI AndAlso (Me._metaAIRecoveredPath.Length > 0 OrElse (Me._metaAIHomeSubmission AndAlso observedUser.Length = 0)) Then
            Return New GenerationResult With {.State = JobStatus.Failed, .Detail = $"Meta AI submission could not be resolved before the response timeout. Queue stopped; no request was resent. Last observation: {lastState}"}
        End If
        Return New GenerationResult With {.State = JobStatus.Failed, .Detail = $"Response timed out. Last observation: {lastState}", .ResponseTimedOut = True}
    End Function

    ''' <summary>Downloads the single verified image through its response-local control.</summary>
    ''' <param name="sourcePath">The original image path used to name the download.</param>
    ''' <param name="token">The operation cancellation token.</param>
    ''' <returns>The saved image path.</returns>
    '''
    ''' <exception cref="InvalidOperationException"></exception>
    Private Async Function DownloadDirectImageAsync(sourcePath As String, token As CancellationToken) As Task(Of String)
        If Me._directDownloadKey.Length = 0 OrElse Not Me._settings.IsProviderUrl(Me._page.Url) Then Throw New InvalidOperationException("No confirmed response is available for download.")
        Await Me.ConfirmDirectBaselineAsync("Conversation changed before downloading. No download was started.").ConfigureAwait(False)
        Dim latest As ILocator = Me.DirectMessageLocator(Me._directDownloadKey, False)
        If Await latest.CountAsync().ConfigureAwait(False) <> 1 OrElse Await latest.Locator(Me._settings.CompletionSelector).CountAsync().ConfigureAwait(False) <> 1 OrElse Await VisibleAsync(Me._page.Locator(Me._settings.BusySelector)).ConfigureAwait(False) Then Throw New InvalidOperationException("The confirmed response is no longer complete and idle. No download was started.")
        Dim imageCandidates As ILocator = latest.Locator(Me._settings.GeneratedImageSelector)
        Dim downloadControls As ILocator = latest.Locator(Me._settings.DownloadSelector)
        If Me._settings.Provider = ChatProvider.Grok AndAlso Me._grokDownloadArtifactLabel.Length > 0 Then
            ' Bind both locators to the same exact artifact path confirmed by
            ' the response monitor. Never fall back to the tool image, even
            ' when it becomes the only remaining mounted image.
            Dim tile As ILocator = GrokArtifactTile(latest, Me._grokDownloadArtifactLabel)
            If Await latest.Locator($"button[aria-label='{Me._grokDownloadArtifactLabel}']").CountAsync().ConfigureAwait(False) <> 1 OrElse Await tile.CountAsync().ConfigureAwait(False) <> 1 Then Throw New InvalidOperationException("The confirmed Grok image artifact is missing or ambiguous. No download was started.")
            Dim descendants As ILocator = tile.Locator("xpath=descendant::*")
            imageCandidates = imageCandidates.And(descendants)
            downloadControls = downloadControls.And(descendants)
        End If
        Dim image As ILocator = Await Me.UniqueAsync(imageCandidates, "Generated image").ConfigureAwait(False)
        If Me._directDownloadGalleryIdentity.Length > 0 Then
            If Not String.Equals(Await ReadMetaAIGalleryIdentityAsync(image, downloadControls).ConfigureAwait(False), Me._directDownloadGalleryIdentity, StringComparison.Ordinal) Then Throw New InvalidOperationException("The confirmed Meta AI gallery image changed. No download was started.")
            ' Bind subsequent hover/click to the verified gallery identifier, not the current preview URL.
            image = image.And(latest.Locator($"img[data-testid='ur-image-tile'][alt='{Me._directDownloadGalleryIdentity}']"))
        ElseIf Not String.Equals(Await image.EvaluateAsync(Of String)("el => el.currentSrc || el.src || ''").ConfigureAwait(False), Me._directDownloadImage, StringComparison.Ordinal) Then
            Throw New InvalidOperationException("The confirmed generated image changed. No download was started.")
        End If
        token.ThrowIfCancellationRequested()
        Await image.HoverAsync(New LocatorHoverOptions With {.Timeout = AppSettings.Milliseconds(Me._settings.DownloadButtonTimeoutSeconds)}).ConfigureAwait(False)
        Dim button As ILocator = Await Me.UniqueAsync(downloadControls, "Image download button", AppSettings.Milliseconds(Me._settings.DownloadButtonTimeoutSeconds)).ConfigureAwait(False)
        If Me._directDownloadGalleryIdentity.Length > 0 Then
            If Not String.Equals(Await ReadMetaAIGalleryIdentityAsync(latest.Locator(Me._settings.GeneratedImageSelector), downloadControls).ConfigureAwait(False), Me._directDownloadGalleryIdentity, StringComparison.Ordinal) Then Throw New InvalidOperationException("The Meta AI gallery image changed after revealing its download control. No download was started.")
            button = MetaAIImageDownloadControls(image, button)
        ElseIf Not String.Equals(Await image.EvaluateAsync(Of String)("el => el.currentSrc || el.src || ''").ConfigureAwait(False), Me._directDownloadImage, StringComparison.Ordinal) Then
            Throw New InvalidOperationException("The generated image changed after revealing its download control.")
        End If
        Await Me.ConfirmDirectBaselineAsync("Conversation changed while revealing the download control. No download was started.").ConfigureAwait(False)
        If Me._settings.Provider = ChatProvider.Grok AndAlso Me._grokDownloadArtifactLabel.Length > 0 Then
            If Await latest.Locator($"button[aria-label='{Me._grokDownloadArtifactLabel}']").CountAsync().ConfigureAwait(False) <> 1 OrElse Await image.CountAsync().ConfigureAwait(False) <> 1 OrElse Await downloadControls.CountAsync().ConfigureAwait(False) <> 1 OrElse Not String.Equals(Await image.EvaluateAsync(Of String)("el => el.currentSrc || el.src || ''").ConfigureAwait(False), Me._directDownloadImage, StringComparison.Ordinal) Then Throw New InvalidOperationException("The confirmed Grok artifact changed while revealing its download control. No download was started.")
        End If
        If Me._settings.Provider = ChatProvider.Grok AndAlso (Await latest.CountAsync().ConfigureAwait(False) <> 1 OrElse Await latest.Locator(Me._settings.CompletionSelector).CountAsync().ConfigureAwait(False) <> 1 OrElse Await VisibleAsync(Me._page.Locator(Me._settings.BusySelector)).ConfigureAwait(False)) Then Throw New InvalidOperationException("The confirmed Grok response is no longer complete and idle. No download was started.")
        If Me._directDownloadGalleryIdentity.Length > 0 AndAlso (Await latest.Locator(Me._settings.CompletionSelector).CountAsync().ConfigureAwait(False) <> 1 OrElse Await VisibleAsync(Me._page.Locator(Me._settings.BusySelector)).ConfigureAwait(False)) Then Throw New InvalidOperationException("The confirmed Meta AI response is no longer complete and idle. No download was started.")
        token.ThrowIfCancellationRequested()
        Volatile.Write(Me._autoDownloading, True)
        Try
            Dim download As IDownload = Await Me._page.RunAndWaitForDownloadAsync(Function() button.ClickAsync(New LocatorClickOptions With {.Timeout = AppSettings.Milliseconds(Me._settings.DownloadButtonTimeoutSeconds)}), New PageRunAndWaitForDownloadOptions With {.Timeout = AppSettings.Milliseconds(Me._settings.DownloadStartTimeoutSeconds)}).ConfigureAwait(False)
            Return Await Me.SaveDownloadAsync(download, $"{Path.GetFileNameWithoutExtension(sourcePath)}_{Me._settings.Provider}").ConfigureAwait(False)
        Finally
            Volatile.Write(Me._autoDownloading, False)
        End Try
    End Function
End Class

#End Region
