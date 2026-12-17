Option Strict On
Option Explicit On
Option Infer Off

Imports System
Imports System.Windows.Forms
Imports WebChatbotImageProcessor
Imports WebChatbotImageProcessor.Theming
Imports Xunit

''' <summary>Verifies the statistics and drop-down dismissal rules without opening any windows.</summary>
Public NotInheritable Class QueueStatisticsTests
    ''' <summary>Verifies that previously recorded results do not leak into session counts.</summary>
    <Fact>
    Public Sub SessionAndHistoryUseIndependentScopes()
        Dim completed As New ImageJob With {.Status = JobStatus.Completed, .Attempts = 3}
        Dim pending As New ImageJob With {.Status = JobStatus.Pending}
        Dim failed As New ImageJob With {.Status = JobStatus.Failed}
        Dim earlierCompleted As New ImageJob With {.Status = JobStatus.Completed}
        Dim earlierRejected As New ImageJob With {.Status = JobStatus.Rejected}
        Dim session As New QueueStatistics(New ImageJob() {completed, pending, failed})
        Dim history As New QueueStatistics(New ImageJob() {completed, pending, failed, earlierCompleted, earlierRejected})
        Assert.Equal(3, session.Total)
        Assert.Equal(1, session.Done)
        Assert.Equal(0, session.Rejected)
        Assert.Equal(1, session.Pending)
        Assert.Equal(1, session.Other)
        Assert.Equal(5, history.Total)
        Assert.Equal(2, history.Done)
        Assert.Equal(1, history.Rejected)
        Assert.Equal(1, history.Pending)
        Assert.Equal(1, history.Other)
        Assert.Equal("Session:  Total 3  |  Done 1  |  Rejected 0  |  Pending 1  |  Other 1", session.FormatLine("Session"))
    End Sub

    ''' <summary>Verifies that an empty session does not display previous historical outcomes.</summary>
    <Fact>
    Public Sub EmptySessionHasZeroCounts()
        Dim session As New QueueStatistics(Array.Empty(Of ImageJob)())
        Assert.Equal(0, session.Total)
        Assert.Equal(0, session.Done)
        Assert.Equal(0, session.Rejected)
        Assert.Equal(0, session.Pending)
        Assert.Equal(0, session.Other)
    End Sub

    ''' <summary>Checks that only automatic dismissal caused by clicking the owner is deferred.</summary>
    ''' <param name="reason">The proposed menu close reason.</param>
    ''' <param name="buttons">The pressed mouse buttons.</param>
    ''' <param name="overOwner">Whether the pointer is over the owner.</param>
    ''' <param name="expected">Whether to let the owner handle dismissal.</param>
    <Theory>
    <InlineData(ToolStripDropDownCloseReason.AppClicked, MouseButtons.Left, True, True)>
    <InlineData(ToolStripDropDownCloseReason.AppClicked, MouseButtons.Left, False, False)>
    <InlineData(ToolStripDropDownCloseReason.AppClicked, MouseButtons.Right, True, False)>
    <InlineData(ToolStripDropDownCloseReason.AppClicked, MouseButtons.None, True, False)>
    <InlineData(ToolStripDropDownCloseReason.CloseCalled, MouseButtons.Left, True, False)>
    <InlineData(ToolStripDropDownCloseReason.ItemClicked, MouseButtons.Left, True, False)>
    <InlineData(ToolStripDropDownCloseReason.Keyboard, MouseButtons.None, True, False)>
    <InlineData(ToolStripDropDownCloseReason.AppFocusChange, MouseButtons.Left, True, False)>
    Public Sub OwnerDismissalIsDeferredOnlyForItsLeftClick(reason As ToolStripDropDownCloseReason, buttons As MouseButtons, overOwner As Boolean, expected As Boolean)
        Assert.Equal(expected, DarkContextMenu.DeferOwnerDismissal(reason, buttons, overOwner))
    End Sub
End Class
