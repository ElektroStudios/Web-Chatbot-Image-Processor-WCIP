Option Strict On
Option Explicit On
Option Infer Off

Imports System
Imports System.Collections.Generic
Imports System.Text.Json
Imports WebChatbotImageProcessor
Imports Xunit

''' <summary>Verifies history navigation, record indexing and manual update eligibility without creating a form.</summary>
Public NotInheritable Class HistoryActionsTests
    ''' <summary>Checks filename navigation in displayed order, including case, wraparound and missing matches.</summary>
    ''' <param name="current">The selected row, or -1.</param>
    ''' <param name="key">The typed character.</param>
    ''' <param name="expected">The expected row, or -1.</param>
    <Theory>
    <InlineData(-1, "b", 1)>
    <InlineData(0, "B", 1)>
    <InlineData(1, "b", 3)>
    <InlineData(3, "B", 1)>
    <InlineData(1, "a", 2)>
    <InlineData(3, "9", 4)>
    <InlineData(1, "z", -1)>
    <InlineData(1, " ", -1)>
    Public Sub FindsNextMatchingFilename(current As Integer, key As String, expected As Integer)
        Dim names As String() = {"c.png", "Bravo.png", "alpha.png", "beta.png", "9.png"}
        Assert.Equal(expected, MainForm.FindNextHistoryFile(names, current, key(0)))
    End Sub

    ''' <summary>Checks that an empty or nonmatching history never selects an unrelated row.</summary>
    <Fact>
    Public Sub EmptyAndNonmatchingHistoryRemainUnchanged()
        Assert.Equal(-1, MainForm.FindNextHistoryFile(Array.Empty(Of String)(), -1, "b"c))
        Assert.Equal(-1, MainForm.FindNextHistoryFile({"alpha.png"}, 0, "b"c))
    End Sub

    ''' <summary>Rejects the entire selection if any selected record has the active source identity.</summary>
    <Fact>
    Public Sub ActiveJobProtectsEntireSelection()
        Dim active As New ImageJob With {.FilePath = "A.png", .ContentHash = "xxh128:123", .Status = JobStatus.Pending}
        Dim sameIdentity As New ImageJob With {.FilePath = "a.PNG", .ContentHash = "XXH128:123"}
        Dim changedRevision As New ImageJob With {.FilePath = "A.png", .ContentHash = "xxh128:456"}
        Dim other As New ImageJob With {.FilePath = "B.png", .ContentHash = "xxh128:789"}
        Dim activeKey As String = active.FilePath & ChrW(0) & active.ContentHash
        Assert.False(MainForm.ExcludesActiveHistoryJob(Array.Empty(Of ImageJob)(), activeKey))
        Assert.False(MainForm.ExcludesActiveHistoryJob({active}, activeKey))
        Assert.False(MainForm.ExcludesActiveHistoryJob({other, active}, activeKey))
        Assert.False(MainForm.ExcludesActiveHistoryJob({other, sameIdentity}, activeKey))
        Assert.True(MainForm.ExcludesActiveHistoryJob({other, changedRevision}, activeKey))
        Assert.True(MainForm.ExcludesActiveHistoryJob({active, other}, ""))
    End Sub

    ''' <summary>Verifies successive edits and removals preserve admitted queue positions and cannot leave stale jobs eligible.</summary>
    <Fact>
    Public Sub AdmittedQueueSlotsTrackCommittedManualChanges()
        Dim active As New ImageJob With {.FilePath = "active.png"}
        Dim first As New ImageJob With {.FilePath = "first.png"}
        Dim second As New ImageJob With {.FilePath = "second.png"}
        Dim slots As New List(Of ImageJob) From {active, first, second}
        Dim completed As ImageJob = first.Copy()
        completed.Status = JobStatus.Completed
        MainForm.SynchronizeQueueSlots(slots, New Dictionary(Of ImageJob, ImageJob) From {{first, completed}}, Nothing)
        Assert.Same(active, slots(0))
        Assert.Same(completed, slots(1))
        Assert.False(slots(1).IsQueueEligible(True))
        Dim rejected As ImageJob = second.Copy()
        rejected.Status = JobStatus.Rejected
        MainForm.SynchronizeQueueSlots(slots, New Dictionary(Of ImageJob, ImageJob) From {{second, rejected}}, Nothing)
        Assert.Same(rejected, slots(2))
        Assert.False(slots(2).IsQueueEligible(True))
        MainForm.SynchronizeQueueSlots(slots, Nothing, New HashSet(Of ImageJob) From {completed})
        Assert.Equal(3, slots.Count)
        Assert.Null(slots(1))
        Assert.Same(rejected, slots(2))
    End Sub

    ''' <summary>Ensures the display index does not modify the persistent JSON schema.</summary>
    <Fact>
    Public Sub HistoryIndexIsDisplayOnly()
        Dim job As New ImageJob With {.FilePath = "sample.png", .HistoryIndex = 1792}
        Dim json As String = JsonSerializer.Serialize(job)
        Assert.DoesNotContain("HistoryIndex", json, StringComparison.OrdinalIgnoreCase)
        Assert.Equal(0, JsonSerializer.Deserialize(Of ImageJob)(json).HistoryIndex)
    End Sub
End Class
