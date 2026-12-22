#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " Imports "

Imports System
Imports System.Collections.Generic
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

    ''' <summary>Reads both message roles in a single DOM evaluation, preserving their relative order.</summary>
    ''' <returns>The role-prefixed mounted message keys in DOM order.</returns>
    Private Async Function ReadGrokMountedTurnsAsync() As Task(Of String())
        Dim turns As ILocator = Me._page.Locator(Me._settings.UserTurnSelector).Or(Me._page.Locator(Me._settings.ResponseSelector))
        ' Grok virtualizes whole response-* wrappers, including user wrappers.
        ' The user heading and its enclosing response-* wrapper share the same
        ' suffix. Both wrappers and their contents may disappear and remount at
        ' either end of the viewport, unlike a persistent outer turn anchor.
        ' Read both roles atomically: independent reads can straddle a remount.
        Const script As String = "elements => {
            const wrappers = new Set();
            return elements.map(el => {
                const heading = el.getAttribute('aria-labelledby') || '';
                const outer = el.closest('div[id^=response-]');
                if (!outer || wrappers.has(outer) || document.querySelectorAll('[id=' + JSON.stringify(outer.id) + ']').length !== 1) return '';
                wrappers.add(outer);
                if (el === outer && el.querySelector('[data-testid=assistant-message]')) return 'a:' + outer.id;
                if (heading.startsWith('turn-heading-') && outer.id === 'response-' + heading.slice('turn-heading-'.length)) return 'u:' + heading;
                return '';
            });
        }"
        Return Await turns.EvaluateAllAsync(Of String())(script).ConfigureAwait(False)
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
        If mounted Is Nothing Then Return False
        Dim known As New Dictionary(Of String, Integer)(StringComparer.Ordinal)
        For index As Integer = 0 To baseline.Length - 1
            known.Add(baseline(index), index)
        Next
        Dim seen As New HashSet(Of String)(StringComparer.Ordinal)
        Dim lastKnown As Integer = -1
        Dim newUser As Boolean = False
        Dim newAssistant As Boolean = False
        For Each key As String In mounted
            If String.IsNullOrEmpty(key) OrElse Not Regex.IsMatch(key, "\A(?:u:turn-heading-|a:response-)[A-Za-z0-9_-]+\z", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(250)) OrElse Not seen.Add(key) Then Return False
            Dim position As Integer
            If known.TryGetValue(key, position) Then
                ' Reappearing confirmed turns are not new messages. Surviving
                ' identities must form an ordered subsequence of the full history.
                If newUser OrElse newAssistant OrElse position <= lastKnown Then Return False
                lastKnown = position
            Else
                If Not allowNew Then Return False
                ' The new turn may itself be partially unmounted. Accept at most
                ' one new identity per role, and require user-before-assistant
                ' whenever both are mounted in the same snapshot.
                If key.StartsWith("u:", StringComparison.Ordinal) Then
                    If newUser OrElse newAssistant Then Return False
                    newUser = True
                Else
                    If newAssistant Then Return False
                    newAssistant = True
                End If
            End If
        Next
        Return True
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
