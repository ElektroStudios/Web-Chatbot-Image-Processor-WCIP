#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " Imports "

Imports System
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
        Assert.False(ChatbotWebClient.GrokTurnOrderConsistent(baseline, {""}, allowNew:=True))
        Assert.False(ChatbotWebClient.GrokTurnOrderConsistent(baseline, {"u:turn-heading-u2", "a:response-a1"}, allowNew:=True))
        Assert.False(ChatbotWebClient.GrokTurnOrderConsistent(baseline, {"a:response-a2", "a:response-a2"}, allowNew:=False))
        Assert.False(ChatbotWebClient.GrokTurnOrderConsistent(baseline, {"a:response-a2", "u:turn-heading-u3"}, allowNew:=False))
        Assert.False(ChatbotWebClient.GrokTurnOrderConsistent(baseline, {"u:turn-heading-u3", "a:response-a2"}, allowNew:=True))
        Assert.False(ChatbotWebClient.GrokTurnOrderConsistent(baseline, {"a:response-a3", "u:turn-heading-u3"}, allowNew:=True))
        Assert.False(ChatbotWebClient.GrokTurnOrderConsistent(baseline, {"a:response-a2", "u:turn-heading-u3", "u:turn-heading-u4"}, allowNew:=True))
        Assert.False(ChatbotWebClient.GrokTurnOrderConsistent(baseline, {"a:response-a2", "a:response-a3", "a:response-a4"}, allowNew:=True))
    End Sub
End Class

#End Region
