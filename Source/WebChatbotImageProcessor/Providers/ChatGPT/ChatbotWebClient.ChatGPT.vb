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

#Region " ChatbotWebClient.ChatGPT "

''' <summary>Contains the ChatGPT-specific browser controls, readiness and response verification helpers.</summary>
Partial Friend Class ChatbotWebClient
    ' Confirmed assistant keys are retained for the whole conversation, even
    ' when ChatGPT removes an older turn from the live DOM.
    ''' <summary>The confirmed assistant turn keys retained for the conversation, including turns no longer mounted in the DOM.</summary>
    Private _chatGPTResponseBaseline As String() = Array.Empty(Of String)()
    ''' <summary>The file name of the attachment confirmed in the ChatGPT composer before submission.</summary>
    Private _chatGPTPreparedFileName As String = ""
    ''' <summary>The number of generated images observed before an image preference can replace the visible response.</summary>
    Private _chatGPTExpectedDownloadCount As Integer = 0
    ''' <summary>Minimum continuous interval, in milliseconds, for confirmed attachment readiness before proceeding.</summary>
    Private Const ChatGPTAttachmentStableMilliseconds As Integer = 750
    ''' <summary>Minimum continuous interval, in milliseconds, for a ready ChatGPT composer before proceeding.</summary>
    Private Const ChatGPTComposerStableMilliseconds As Integer = 750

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
        If count <> 1 Then Return $"waiting for unique visible editor ({DisplayFormatting.Number(count)} matches)"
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
        Throw New InvalidOperationException($"ChatGPT composer did not become ready within {DisplayFormatting.Number(Me._settings.ActionTimeoutSeconds)} s. Last state: {lastState}. No request was sent.")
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
                return /^\s*\(\d+(?:-\d+)?\)$/.test(stem.slice(source[1].length));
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
        If Me._settings.Definition.Workflow = ProviderWorkflow.ChatGPT Then
            If String.IsNullOrEmpty(key) OrElse Me._chatGPTResponseBaseline.Contains(key, StringComparer.Ordinal) Then
                Throw New InvalidOperationException("Cannot confirm a missing or previously confirmed ChatGPT response key.")
            End If
            Me._chatGPTResponseBaseline = Me._chatGPTResponseBaseline.Append(key).ToArray()
        End If
        Return result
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
                Me.ReportResponseProgress($"ChatGPT image scope: all matches={DisplayFormatting.Number(allScope.MatchCount)}; all actions={DisplayFormatting.Number(allScope.ActionCount)}; single matches={DisplayFormatting.Number(oneScope.MatchCount)}; download dialog ready={dialogReady}.", diagnostic)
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
                          $"WARNING: All images option is ambiguous ({DisplayFormatting.Number(finalSeries.MatchCount)} visible matches; {DisplayFormatting.Number(finalSeries.ActionCount)} distinct actions)."))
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
        Throw New InvalidOperationException($"No unique ChatGPT download scope or dialog became available. All matches={DisplayFormatting.Number(finalSeries.MatchCount)}; single matches={DisplayFormatting.Number(finalSingle.MatchCount)}. Review the conversation.")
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
                    Me._report($"ChatGPT image download saved ({DisplayFormatting.Number(saved.Count)}/{DisplayFormatting.Number(expectedCount)}): {savedPath}")
                End If
                ' Give each distinct browser transfer its own arrival timeout.
                waiter.Restart()
            Else
                If waiter.Elapsed >= TimeSpan.FromSeconds(Me._settings.DownloadStartTimeoutSeconds) Then
                    Throw New System.TimeoutException($"Only {DisplayFormatting.Number(saved.Count)}/{DisplayFormatting.Number(expectedCount)} ChatGPT image downloads were saved. Another transfer may still be pending; review the browser before retrying. Already saved files are preserved.")
                End If
                Await Task.Delay(100, token).ConfigureAwait(False)
            End If
        End While
        If Not events.IsEmpty Then Throw New InvalidOperationException("More ChatGPT download events arrived than expected. Saved files are preserved; review the conversation before continuing.")
        If saved.Count = 0 Then Throw New ChatGPTSeriesTransferException("The browser reported that all requested image transfers failed.")
        If saved.Count < expectedCount Then
            Me._report($"WARNING: Saved {DisplayFormatting.Number(saved.Count)}/{DisplayFormatting.Number(expectedCount)} requested images; the remaining transfers failed. Keeping the successful download(s) without requesting duplicates.")
        End If
        ' Retain the existing history contract: DownloadPath records one saved file.
        ' Every individual file is saved and its full path is reported above.
        Return saved(0)
    End Function
    ''' <summary>Downloads the image or image series associated with the verified ChatGPT response.</summary>
    ''' <param name="response">The confirmed response locator.</param>
    ''' <param name="sourcePath">The original image path used to derive the download name.</param>
    ''' <param name="token">The cancellation token for the operation.</param>
    ''' <returns>The first successfully saved image path.</returns>
    '''
    ''' <exception cref="InvalidOperationException"></exception>
    Private Async Function DownloadChatGPTAsync(response As ILocator, sourcePath As String, token As CancellationToken) As Task(Of String)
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
End Class

#End Region
