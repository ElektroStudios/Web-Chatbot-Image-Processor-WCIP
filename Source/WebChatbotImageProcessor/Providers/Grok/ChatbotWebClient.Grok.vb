#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " Imports "

Imports System
Imports System.Collections.Generic
Imports System.IO
Imports System.Linq
Imports System.Text.RegularExpressions
Imports System.Threading.Tasks

Imports Microsoft.Playwright

#End Region

#Region " ChatbotWebClient.Grok "

''' <summary>Tracks Grok's logical conversation independently of its virtualized DOM.</summary>
Partial Friend Class ChatbotWebClient
    ''' <summary>Path of the confirmed Grok conversation; empty until the first submission leaves the home page.</summary>
    Private _grokConversationPath As String = ""
    ''' <summary>Exact artifact path confirmed when Grok exposes both a tool image and an artifact image.</summary>
    Private _grokDownloadArtifactLabel As String = ""

    ''' <summary>Determines whether Grok changed only the extension of an attachment preview name.</summary>
    ''' <param name="fileName">The original source file name.</param>
    ''' <param name="previewName">The file name extracted from the attachment preview.</param>
    ''' <returns>True when the names differ only by a conventional file extension; otherwise, false.</returns>
    Friend Shared Function IsGrokConvertedAttachmentName(fileName As String, previewName As String) As Boolean
        If String.IsNullOrEmpty(fileName) OrElse String.IsNullOrEmpty(previewName) OrElse String.Equals(fileName, previewName, StringComparison.Ordinal) Then Return False
        Dim sourceExtension As String = Path.GetExtension(fileName)
        Dim previewExtension As String = Path.GetExtension(previewName)
        Const extensionPattern As String = "\A\.[A-Za-z0-9]+\z"
        If Not Regex.IsMatch(sourceExtension, extensionPattern, RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(250)) OrElse
           Not Regex.IsMatch(previewExtension, extensionPattern, RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(250)) Then Return False
        Dim sourceStem As String = Path.GetFileNameWithoutExtension(fileName)
        If String.IsNullOrEmpty(sourceStem) OrElse sourceStem.Contains("/"c) OrElse sourceStem.Contains("\"c) Then Return False
        ' Grok may convert uploaded images to a different format. Do not bind
        ' preview verification to a particular pair of extensions. Compare the
        ' complete file names, not merely the last path component; only the
        ' extension may differ. The exact original file input is verified separately.
        Return String.Equals(previewName, sourceStem & previewExtension, StringComparison.Ordinal) AndAlso
               String.Equals(fileName, sourceStem & sourceExtension, StringComparison.Ordinal)
    End Function

    ''' <summary>Identifies Grok image viewer buttons that reference workspace image artifacts.</summary>
    Private Const GrokArtifactButtonSelector As String = "button[aria-label^='/workspace/artifacts/imagine_images/']"

    ''' <summary>Accepts a single well-formed workspace image artifact label without using tile order or image dimensions.</summary>
    ''' <param name="labels">All artifact viewer labels in the candidate tiles.</param>
    ''' <returns>The unique exact artifact label, or an empty string if no unambiguous artifact exists.</returns>
    Friend Shared Function SelectGrokArtifactLabel(labels As String()) As String
        If labels Is Nothing OrElse labels.Length <> 1 OrElse String.IsNullOrEmpty(labels(0)) Then Return ""
        If Not Regex.IsMatch(labels(0), "\A/workspace/artifacts/imagine_images/[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}\.(?:jpg|jpeg|png|webp)\z", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(250)) Then Return ""
        Return labels(0)
    End Function

    ''' <summary>Locates the nearest generated image tile of the exact confirmed artifact viewer.</summary>
    ''' <param name="response">The confirmed assistant response.</param>
    ''' <param name="label">A validated workspace image artifact label.</param>
    ''' <returns>A response-local locator that remains bound to the exact artifact across DOM remounts.</returns>
    Private Shared Function GrokArtifactTile(response As ILocator, label As String) As ILocator
        Return response.Locator($"button[aria-label='{label}']").Locator("xpath=ancestor::*[@data-generated-image-tile][1]")
    End Function

    ''' <summary>Resolves the observed two-tile tool image and workspace artifact presentation in a completed Grok response.</summary>
    ''' <param name="images">All configured generated image matches in the response.</param>
    ''' <param name="controls">All configured download control matches in the response.</param>
    ''' <returns>The exact artifact label, or an empty string if the two-tile layout is ambiguous.</returns>
    Private Shared Async Function ReadGrokArtifactLabelAsync(images As ILocator, controls As ILocator) As Task(Of String)
        ' Expert can display the generated tool image and its workspace artifact
        ' as separate ready tiles, each with a different source URL and download
        ' button. The artifact viewer has an explicit workspace path instead of
        ' a generation prompt. Prefer that unique output; equal dimensions or
        ' DOM order alone do not prove that two images represent the same result.
        ' Keep the original strict behavior for other multiple-image layouts.
        If Await images.CountAsync().ConfigureAwait(False) <> 2 OrElse Await controls.CountAsync().ConfigureAwait(False) <> 2 Then Return ""
        Dim tiles As ILocator = images.Locator("xpath=ancestor::*[@data-generated-image-tile][1]")
        If Await tiles.CountAsync().ConfigureAwait(False) <> 2 Then Return ""
        For index As Integer = 0 To 1
            Dim descendants As ILocator = tiles.Nth(index).Locator("xpath=descendant::*")
            If Await images.And(descendants).CountAsync().ConfigureAwait(False) <> 1 OrElse Await controls.And(descendants).CountAsync().ConfigureAwait(False) <> 1 Then Return ""
        Next
        Dim labels As String() = Await tiles.Locator(GrokArtifactButtonSelector).EvaluateAllAsync(Of String())("els => els.map(el => el.getAttribute('aria-label') || '')").ConfigureAwait(False)
        Return SelectGrokArtifactLabel(labels)
    End Function

    ''' <summary>Reads both message roles in a single DOM evaluation, preserving their relative order.</summary>
    ''' <param name="nodeTokens">Optional dictionary populated with document-local object identities for the mounted turns.</param>
    ''' <returns>The role-prefixed mounted message keys in DOM order.</returns>
    Private Async Function ReadGrokMountedTurnsAsync(Optional nodeTokens As Dictionary(Of String, String) = Nothing) As Task(Of String())
        Dim turns As ILocator = Me._page.Locator(Me._settings.UserTurnSelector).Or(Me._page.Locator(Me._settings.ResponseSelector))
        ' Grok virtualizes whole response-* wrappers, including user wrappers.
        ' The user heading and its enclosing response-* wrapper share the same
        ' suffix. Both wrappers and their contents may disappear and remount at
        ' either end of the viewport, unlike a persistent outer turn anchor.
        ' Read both roles atomically: independent reads can straddle a remount.
        ' Expert mode optimistically assigns UUIDs to the newly submitted pair,
        ' then rewrites both wrapper IDs and aria-labelledby on the SAME nodes.
        ' Keep object tokens in a document-local WeakMap, not in DOM attributes.
        ' Never use text or position alone to infer that a changed UUID is safe:
        ' consecutive image jobs can have exactly the same prompt text.
        Const script As String = "(elements, trackNodes) => {
            const wrappers = new Set();
            const tokens = trackNodes ? (window.__wcipGrokTurnTokens ??= new WeakMap()) : null;
            const encode = (key, el) => {
                if (!tokens) return key;
                if (!tokens.has(el)) tokens.set(el, crypto.randomUUID());
                return key + '|' + tokens.get(el);
            };
            return elements.map(el => {
                const heading = el.getAttribute('aria-labelledby') || '';
                const outer = el.closest('div[id^=response-]');
                if (!outer || wrappers.has(outer) || document.querySelectorAll('[id=' + JSON.stringify(outer.id) + ']').length !== 1) return '';
                wrappers.add(outer);
                if (el === outer && el.querySelector('[data-testid=assistant-message]')) return encode('a:' + outer.id, el);
                if (heading.startsWith('turn-heading-') && outer.id === 'response-' + heading.slice('turn-heading-'.length)) return encode('u:' + heading, el);
                return '';
            });
        }"
        Dim mounted As String() = Await turns.EvaluateAllAsync(Of String())(script, nodeTokens IsNot Nothing).ConfigureAwait(False)
        If nodeTokens IsNot Nothing Then
            nodeTokens.Clear()
            For index As Integer = 0 To mounted.Length - 1
                Dim separator As Integer = mounted(index).IndexOf("|"c)
                If separator <= 0 Then Continue For
                Dim key As String = mounted(index).Substring(0, separator)
                Dim node As String = mounted(index).Substring(separator + 1)
                mounted(index) = key
                If Not nodeTokens.TryAdd(key, node) Then mounted(index) = ""
            Next
        End If
        Return mounted
    End Function

    ''' <summary>Checks an unconfirmed Grok turn against its preceding observation.</summary>
    ''' <param name="previousKey">The previously observed message identity, or an empty string.</param>
    ''' <param name="previousNode">The preceding document-local DOM object token.</param>
    ''' <param name="currentKey">The currently mounted message identity.</param>
    ''' <param name="currentNode">The current document-local DOM object token.</param>
    ''' <returns>True for an initial observation, an unchanged identity or a proven in-place identity update.</returns>
    Friend Shared Function GrokProvisionalIdentityConsistent(previousKey As String, previousNode As String, currentKey As String, currentNode As String) As Boolean
        If String.IsNullOrEmpty(currentKey) OrElse String.IsNullOrEmpty(currentNode) Then Return False
        If String.IsNullOrEmpty(previousKey) OrElse String.Equals(previousKey, currentKey, StringComparison.Ordinal) Then Return True
        ' A remount with the same key is valid; a different key is only valid
        ' on the same DOM object. Confirmed history never uses this exception.
        Return Not String.IsNullOrEmpty(previousNode) AndAlso String.Equals(previousNode, currentNode, StringComparison.Ordinal)
    End Function

    ''' <summary>Updates the provisional identity of a mounted Grok message after validating its continuity.</summary>
    ''' <param name="currentKey">The currently mounted message identity.</param>
    ''' <param name="prefix">The role prefix used in the atomic DOM snapshot.</param>
    ''' <param name="nodeTokens">The object tokens from that same snapshot.</param>
    ''' <param name="observedKey">The tracked provisional identity, updated on success.</param>
    ''' <param name="observedNode">The tracked object token, updated on success.</param>
    ''' <param name="stable">The number of stable completion samples, reset on an identity change or remount.</param>
    ''' <returns>True if the observation can be attributed to the same provisional turn.</returns>
    Friend Shared Function ObserveGrokProvisionalTurn(currentKey As String, prefix As String, nodeTokens As Dictionary(Of String, String), ByRef observedKey As String, ByRef observedNode As String, ByRef stable As Integer) As Boolean
        Dim currentNode As String = Nothing
        If Not nodeTokens.TryGetValue(prefix & currentKey, currentNode) OrElse Not GrokProvisionalIdentityConsistent(observedKey, observedNode, currentKey, currentNode) Then Return False
        If Not String.Equals(observedKey, currentKey, StringComparison.Ordinal) OrElse Not String.Equals(observedNode, currentNode, StringComparison.Ordinal) Then stable = 0
        observedKey = currentKey
        observedNode = currentNode
        Return True
    End Function

    ''' <summary>Returns the complete ordered sequence of previously confirmed Grok turns.</summary>
    ''' <returns>The role-prefixed logical history, not the current viewport contents.</returns>
    Private Function GrokLogicalTurns() As String()
        Dim turns As New List(Of String)(Me._directUsers.Length + Me._directResponses.Length)
        For index As Integer = 0 To Me._directUsers.Length - 1
            turns.Add($"u:{Me._directUsers(index)}")
            turns.Add($"a:{Me._directResponses(index)}")
        Next
        Return turns.ToArray()
    End Function

    ''' <summary>Checks surviving Grok turns and, during monitoring, permits at most one new ordered user/assistant pair.</summary>
    ''' <param name="baseline">The full role-prefixed sequence of confirmed turns.</param>
    ''' <param name="mounted">The currently mounted role-prefixed turns.</param>
    ''' <param name="allowNew">True only after an intentional submission.</param>
    ''' <returns>True when the snapshot has valid, unique identities in logical order.</returns>
    ''' <remarks>Continuity anchors and the conversation URL are checked separately by the caller.</remarks>
    Friend Shared Function GrokTurnOrderConsistent(baseline As String(), mounted As String(), allowNew As Boolean) As Boolean
        Return GrokTurnOrderProblem(baseline, mounted, allowNew).Length = 0
    End Function

    ''' <summary>Describes the first invalid observation without accepting it as conversation history.</summary>
    ''' <param name="baseline">The ordered confirmed turn identities.</param>
    ''' <param name="mounted">The current atomic DOM observation.</param>
    ''' <param name="allowNew">True only while monitoring an intentional submission.</param>
    ''' <returns>An empty string for a valid observation; otherwise a technical diagnostic.</returns>
    Friend Shared Function GrokTurnOrderProblem(baseline As String(), mounted As String(), allowNew As Boolean) As String
        If mounted Is Nothing Then Return "no DOM snapshot"
        Dim known As New Dictionary(Of String, Integer)(StringComparer.Ordinal)
        For index As Integer = 0 To baseline.Length - 1
            known.Add(baseline(index), index)
        Next
        Dim seen As New HashSet(Of String)(StringComparer.Ordinal)
        Dim lastKnown As Integer = -1
        Dim newUser As Boolean = False
        Dim newAssistant As Boolean = False
        For Each key As String In mounted
            If String.IsNullOrEmpty(key) OrElse Not Regex.IsMatch(key, "\A(?:u:turn-heading-|a:response-)[A-Za-z0-9_-]+\z", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(250)) Then Return "invalid or incomplete mounted turn identity"
            If Not seen.Add(key) Then Return $"duplicate mounted turn identity ({key})"
            Dim position As Integer
            If known.TryGetValue(key, position) Then
                ' Reappearing confirmed turns are not new messages. Surviving
                ' identities must form an ordered subsequence of the full history.
                If newUser OrElse newAssistant Then Return $"confirmed turn follows an unconfirmed turn ({key})"
                If position <= lastKnown Then Return $"confirmed turns are out of order ({key})"
                lastKnown = position
            Else
                If Not allowNew Then Return $"unexpected unconfirmed turn ({key})"
                ' The new turn may itself be partially unmounted. Accept at most
                ' one new identity per role, and require user-before-assistant
                ' whenever both are mounted in the same snapshot.
                If key.StartsWith("u:", StringComparison.Ordinal) Then
                    If newUser Then Return $"multiple unconfirmed user turns ({key})"
                    If newAssistant Then Return $"unconfirmed user follows an unconfirmed assistant ({key})"
                    newUser = True
                Else
                    If newAssistant Then Return $"multiple unconfirmed assistant turns ({key})"
                    newAssistant = True
                End If
            End If
        Next
        Return ""
    End Function

    ''' <summary>Projects a mounted new identity onto the complete confirmed role history.</summary>
    ''' <param name="baseline">The confirmed keys for the requested role.</param>
    ''' <param name="mounted">A previously validated mounted-turn snapshot.</param>
    ''' <param name="prefix">The role prefix, including its separator.</param>
    ''' <returns>The full logical role history, with the new key appended only while it is mounted.</returns>
    Friend Shared Function ProjectGrokMountedTurns(baseline As String(), mounted As String(), prefix As String) As String()
        For Each turn As String In mounted
            If Not turn.StartsWith(prefix, StringComparison.Ordinal) Then Continue For
            Dim key As String = turn.Substring(prefix.Length)
            If Not baseline.Contains(key, StringComparer.Ordinal) Then Return baseline.Append(key).ToArray()
        Next
        Return baseline
    End Function

    ''' <summary>Verifies the conversation path and binds the first submitted turn to its new chat.</summary>
    ''' <returns>True if the browser remains in the expected Grok conversation or is awaiting its first navigation.</returns>
    Private Function ObserveGrokConversationPath() As Boolean
        If Not Me._settings.IsProviderUrl(Me._page.Url) Then Return False
        Dim path As String = New Uri(Me._page.Url).AbsolutePath.TrimEnd("/"c)
        If Me._grokConversationPath.Length > 0 Then Return String.Equals(path, Me._grokConversationPath, StringComparison.Ordinal)
        If String.Equals(path, New Uri(Me._settings.HomeUrl).AbsolutePath.TrimEnd("/"c), StringComparison.Ordinal) Then Return True
        If Not path.StartsWith("/c/", StringComparison.Ordinal) OrElse path.Length <= 3 Then Return False
        Me._grokConversationPath = path
        Return True
    End Function

    ''' <summary>Verifies Grok's confirmed history before submission or download without requiring all turns to remain mounted.</summary>
    ''' <param name="errorMessage">The operation-specific failure diagnostic.</param>
    ''' <returns>A task representing the validation operation.</returns>
    '''
    ''' <exception cref="InvalidOperationException">The path, identities or continuity anchor cannot be verified.</exception>
    Private Async Function ConfirmGrokBaselineAsync(errorMessage As String) As Task
        If Not Me._settings.IsProviderUrl(Me._page.Url) Then Throw New InvalidOperationException(errorMessage)
        Dim path As String = New Uri(Me._page.Url).AbsolutePath.TrimEnd("/"c)
        Dim expectedPath As String = If(Me._grokConversationPath.Length = 0, New Uri(Me._settings.HomeUrl).AbsolutePath.TrimEnd("/"c), Me._grokConversationPath)
        If Not String.Equals(path, expectedPath, StringComparison.Ordinal) Then Throw New InvalidOperationException(errorMessage)
        Dim baseline As String() = Me.GrokLogicalTurns()
        Dim mounted As String() = Await Me.ReadGrokMountedTurnsAsync().ConfigureAwait(False)
        ' A nonempty logical history needs at least one surviving known turn.
        ' Do not replace the baseline with the viewport or accept unknown turns
        ' before a send. The logical count must never shrink on scroll/resize.
        If Not GrokTurnOrderConsistent(baseline, mounted, allowNew:=False) OrElse (baseline.Length > 0 AndAlso mounted.Length = 0) Then Throw New InvalidOperationException(errorMessage)
        If Not Me._settings.IsProviderUrl(Me._page.Url) OrElse Not String.Equals(New Uri(Me._page.Url).AbsolutePath.TrimEnd("/"c), expectedPath, StringComparison.Ordinal) Then Throw New InvalidOperationException(errorMessage)
    End Function
End Class

#End Region
