#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " Imports "

Imports System
Imports System.Collections.Generic
Imports System.Linq

Imports WebChatbotImageProcessor

Imports Xunit

#End Region

#Region " GrokVirtualizationTests "

''' <summary>Verifies that Grok's virtualized viewport cannot shrink or corrupt its logical conversation history.</summary>
Public NotInheritable Class GrokVirtualizationTests
    ''' <summary>Initializes a new instance of the <see cref="GrokVirtualizationTests"/> class.</summary>
    Public Sub New()
    End Sub

    ''' <summary>Replays the observed four-pair history as both ends of the viewport are unmounted and remounted.</summary>
    <Fact>
    Public Sub RemountedTurnsPreserveLogicalHistory()
        ' Sanitized identities from the December 22, 2026 diagnostic. The same
        ' eight turns survive logically even when only six or seven are mounted.
        Dim users As String() = {"turn-heading-u1", "turn-heading-u2", "turn-heading-u3", "turn-heading-u4"}
        Dim responses As String() = {"response-a1", "response-a2", "response-a3", "response-a4"}
        Dim baseline As String() = {"u:turn-heading-u1", "a:response-a1", "u:turn-heading-u2", "a:response-a2", "u:turn-heading-u3", "a:response-a3", "u:turn-heading-u4", "a:response-a4"}
        Dim withoutFirst As String() = baseline.Skip(1).ToArray()
        Dim withoutLast As String() = baseline.Take(7).ToArray()
        Dim withoutFirstPair As String() = baseline.Skip(2).ToArray()
        Dim snapshots As String()() = {withoutFirst, baseline, withoutLast, baseline, withoutFirst, baseline, withoutLast, baseline, withoutFirst, withoutFirstPair, withoutFirst, baseline, withoutLast, baseline, withoutFirst, baseline, withoutLast, baseline, withoutFirst, withoutFirst}
        For Each mounted As String() In snapshots
            Assert.True(ChatbotWebClient.GrokTurnOrderConsistent(baseline, mounted, allowNew:=False))
            Assert.Equal(users, ChatbotWebClient.ProjectGrokMountedTurns(users, mounted, "u:"))
            Assert.Equal(responses, ChatbotWebClient.ProjectGrokMountedTurns(responses, mounted, "a:"))
        Next
    End Sub

    ''' <summary>Verifies that the next pair is recognized only while mounted and old turns are never counted as new.</summary>
    <Fact>
    Public Sub NewPairMayUnmountBeforeConfirmation()
        Dim baseline As String() = {"u:turn-heading-u1", "a:response-a1", "u:turn-heading-u2", "a:response-a2"}
        Dim users As String() = {"turn-heading-u1", "turn-heading-u2"}
        Dim responses As String() = {"response-a1", "response-a2"}
        Dim userOnly As String() = {"a:response-a2", "u:turn-heading-u3"}
        Dim assistantOnly As String() = {"a:response-a2", "a:response-a3"}
        Dim pair As String() = {"a:response-a2", "u:turn-heading-u3", "a:response-a3"}
        Assert.True(ChatbotWebClient.GrokTurnOrderConsistent(baseline, userOnly, allowNew:=True))
        Assert.True(ChatbotWebClient.GrokTurnOrderConsistent(baseline, assistantOnly, allowNew:=True))
        Assert.True(ChatbotWebClient.GrokTurnOrderConsistent(baseline, pair, allowNew:=True))
        Assert.False(ChatbotWebClient.GrokTurnOrderConsistent(baseline, pair, allowNew:=False))
        Assert.Equal(users.Append("turn-heading-u3").ToArray(), ChatbotWebClient.ProjectGrokMountedTurns(users, userOnly, "u:"))
        Assert.Equal(responses, ChatbotWebClient.ProjectGrokMountedTurns(responses, userOnly, "a:"))
        Assert.Equal(users, ChatbotWebClient.ProjectGrokMountedTurns(users, assistantOnly, "u:"))
        Assert.Equal(responses.Append("response-a3").ToArray(), ChatbotWebClient.ProjectGrokMountedTurns(responses, assistantOnly, "a:"))
        Assert.Equal(users.Append("turn-heading-u3").ToArray(), ChatbotWebClient.ProjectGrokMountedTurns(users, pair, "u:"))
        Assert.Equal(responses.Append("response-a3").ToArray(), ChatbotWebClient.ProjectGrokMountedTurns(responses, pair, "a:"))
    End Sub

    ''' <summary>Rejects unexpected, reordered, duplicate or invalid identities rather than accepting an unrelated response.</summary>
    <Fact>
    Public Sub AmbiguousSnapshotsAreRejected()
        Dim baseline As String() = {"u:turn-heading-u1", "a:response-a1", "u:turn-heading-u2", "a:response-a2"}
        Assert.False(ChatbotWebClient.GrokTurnOrderConsistent(baseline, Nothing, allowNew:=True))
        Dim emptyIdentity As String() = {""}
        Assert.False(ChatbotWebClient.GrokTurnOrderConsistent(baseline, emptyIdentity, allowNew:=True))
        Dim reorderedTurns As String() = {"u:turn-heading-u2", "a:response-a1"}
        Assert.False(ChatbotWebClient.GrokTurnOrderConsistent(baseline, reorderedTurns, allowNew:=True))
        Dim duplicateIdentity As String() = {"a:response-a2", "a:response-a2"}
        Assert.False(ChatbotWebClient.GrokTurnOrderConsistent(baseline, duplicateIdentity, allowNew:=False))
        Dim unexpectedTurn As String() = {"a:response-a2", "u:turn-heading-u3"}
        Assert.False(ChatbotWebClient.GrokTurnOrderConsistent(baseline, unexpectedTurn, allowNew:=False))
        Dim confirmedAfterUnconfirmed As String() = {"u:turn-heading-u3", "a:response-a2"}
        Assert.False(ChatbotWebClient.GrokTurnOrderConsistent(baseline, confirmedAfterUnconfirmed, allowNew:=True))
        Dim assistantBeforeUser As String() = {"a:response-a3", "u:turn-heading-u3"}
        Assert.False(ChatbotWebClient.GrokTurnOrderConsistent(baseline, assistantBeforeUser, allowNew:=True))
        Dim multipleUsers As String() = {"a:response-a2", "u:turn-heading-u3", "u:turn-heading-u4"}
        Assert.False(ChatbotWebClient.GrokTurnOrderConsistent(baseline, multipleUsers, allowNew:=True))
        Dim multipleAssistants As String() = {"a:response-a2", "a:response-a3", "a:response-a4"}
        Assert.False(ChatbotWebClient.GrokTurnOrderConsistent(baseline, multipleAssistants, allowNew:=True))
    End Sub
    ''' <summary>Replays the in-place optimistic ID changes observed in Expert mode on December 22, 2026.</summary>
    <Theory>
    <InlineData("turn-heading-a59dc322", "turn-heading-0d5acde4")>
    <InlineData("response-a8d7b84a", "response-f9aaa0ed")>
    <InlineData("turn-heading-6d30ee69", "turn-heading-f44900bf")>
    <InlineData("response-2474778e", "response-e995766d")>
    <InlineData("turn-heading-40d62df5", "turn-heading-f8fc75cf")>
    <InlineData("response-7ebc439f", "response-eefc39b0")>
    <InlineData("turn-heading-0e0c1a24", "turn-heading-b8d26dad")>
    <InlineData("response-56338bb0", "response-83766dd2")>
    Public Sub ExpertProvisionalKeyCanChangeOnSameNode(previousKey As String, currentKey As String)
        Assert.True(ChatbotWebClient.GrokProvisionalIdentityConsistent("", "", previousKey, "node-1"))
        Assert.True(ChatbotWebClient.GrokProvisionalIdentityConsistent(previousKey, "node-1", currentKey, "node-1"))
        Assert.False(ChatbotWebClient.GrokProvisionalIdentityConsistent(previousKey, "node-1", currentKey, "node-2"))
        Assert.False(ChatbotWebClient.GrokProvisionalIdentityConsistent(previousKey, "node-1", currentKey, ""))
        Assert.True(ChatbotWebClient.GrokProvisionalIdentityConsistent(currentKey, "node-1", currentKey, "node-2"))
    End Sub

    ''' <summary>Verifies that completion evidence is discarded after an in-place UUID update or a virtualized remount.</summary>
    <Fact>
    Public Sub ProvisionalIdentityUpdatesResetCompletionStability()
        Dim observedKey As String = ""
        Dim observedNode As String = ""
        Dim stable As Integer = 3
        Dim tokens As New Dictionary(Of String, String)(StringComparer.Ordinal) From {{"a:response-local", "node-1"}}
        Assert.True(ChatbotWebClient.ObserveGrokProvisionalTurn("response-local", "a:", tokens, observedKey, observedNode, stable))
        Assert.Equal(0, stable)
        Assert.Equal("response-local", observedKey)
        stable = 3
        tokens.Clear()
        tokens.Add("a:response-server", "node-1")
        Assert.True(ChatbotWebClient.ObserveGrokProvisionalTurn("response-server", "a:", tokens, observedKey, observedNode, stable))
        Assert.Equal("response-server", observedKey)
        Assert.Equal(0, stable)
        stable = 3
        Assert.True(ChatbotWebClient.ObserveGrokProvisionalTurn("response-server", "a:", tokens, observedKey, observedNode, stable))
        Assert.Equal(3, stable)
        tokens("a:response-server") = "node-2"
        Assert.True(ChatbotWebClient.ObserveGrokProvisionalTurn("response-server", "a:", tokens, observedKey, observedNode, stable))
        Assert.Equal("node-2", observedNode)
        Assert.Equal(0, stable)
    End Sub

    ''' <summary>Rejects changed keys on unrelated nodes and missing evidence without modifying the tracked identity.</summary>
    <Fact>
    Public Sub UnrelatedProvisionalIdentityDoesNotReplaceObservation()
        Dim observedKey As String = "turn-heading-local"
        Dim observedNode As String = "node-1"
        Dim stable As Integer = 2
        Dim tokens As New Dictionary(Of String, String)(StringComparer.Ordinal) From {{"u:turn-heading-unrelated", "node-2"}}
        Assert.False(ChatbotWebClient.ObserveGrokProvisionalTurn("turn-heading-unrelated", "u:", tokens, observedKey, observedNode, stable))
        Assert.False(ChatbotWebClient.ObserveGrokProvisionalTurn("turn-heading-missing", "u:", tokens, observedKey, observedNode, stable))
        Assert.Equal("turn-heading-local", observedKey)
        Assert.Equal("node-1", observedNode)
        Assert.Equal(2, stable)
    End Sub

    ''' <summary>Ensures an in-place key update is never an exception to confirmed-history validation.</summary>
    <Fact>
    Public Sub ConfirmedKeysCannotBeReplacedByProvisionalIdentityRules()
        Dim baseline As String() = {"u:turn-heading-u1", "a:response-a1"}
        Dim replacedAssistant As String() = {"u:turn-heading-u1", "a:response-replaced"}
        Assert.False(ChatbotWebClient.GrokTurnOrderConsistent(baseline, replacedAssistant, allowNew:=False))
        Dim replacedUser As String() = {"u:turn-heading-replaced", "a:response-a1"}
        Assert.False(ChatbotWebClient.GrokTurnOrderConsistent(baseline, replacedUser, allowNew:=True))
    End Sub

    ''' <summary>Distinguishes the possible order failures without promoting invalid snapshots into confirmed history.</summary>
    <Fact>
    Public Sub SnapshotDiagnosticsPreserveStrictValidation()
        Dim baseline As String() = {"u:turn-heading-u1", "a:response-a1"}
        Dim valid As String() = {"a:response-a1", "u:turn-heading-u2", "a:response-a2"}
        Dim invalid As String()() = {
            New String() {""},
            New String() {"a:response-a1", "a:response-a1"},
            New String() {"a:response-a1", "u:turn-heading-u1"},
            New String() {"u:turn-heading-u2", "a:response-a1"},
            New String() {"a:response-a1", "u:turn-heading-u2", "u:turn-heading-u3"},
            New String() {"a:response-a1", "a:response-a2", "a:response-a3"},
            New String() {"a:response-a1", "a:response-a2", "u:turn-heading-u2"}
        }
        Dim expected As String() = {
            "invalid or incomplete mounted turn identity",
            "duplicate mounted turn identity",
            "confirmed turns are out of order",
            "confirmed turn follows an unconfirmed turn",
            "multiple unconfirmed user turns",
            "multiple unconfirmed assistant turns",
            "unconfirmed user follows an unconfirmed assistant"
        }
        For index As Integer = 0 To invalid.Length - 1
            Assert.False(ChatbotWebClient.GrokTurnOrderConsistent(baseline, invalid(index), allowNew:=True))
            Assert.StartsWith(expected(index), ChatbotWebClient.GrokTurnOrderProblem(baseline, invalid(index), allowNew:=True))
            ' A subsequent consistent observation is valid against the unchanged baseline.
            Assert.True(ChatbotWebClient.GrokTurnOrderConsistent(baseline, valid, allowNew:=True))
            Assert.Equal("", ChatbotWebClient.GrokTurnOrderProblem(baseline, valid, allowNew:=True))
        Next
        Assert.False(ChatbotWebClient.GrokTurnOrderConsistent(baseline, valid, allowNew:=False))
        Assert.StartsWith("unexpected unconfirmed turn", ChatbotWebClient.GrokTurnOrderProblem(baseline, valid, allowNew:=False))
    End Sub

End Class

#End Region
