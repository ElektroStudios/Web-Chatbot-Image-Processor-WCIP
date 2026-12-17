Option Strict On
Option Explicit On
Option Infer Off

Imports System.Collections.Generic
Imports WebChatbotImageProcessor
Imports Xunit

''' <summary>Verifies saved history output selection without creating a form or contacting a provider.</summary>
Public NotInheritable Class HistoryResultSelectionTests
    ''' <summary>A completed retry must not be hidden by an earlier stage without a download.</summary>
    <Fact>
    Public Sub CompletedRetryExposesStandaloneDownload()
        Dim job As New ImageJob With {.Status = JobStatus.Failed}
        job.SequenceResults.Add(New PromptStepResult With {.StepNumber = 1, .Status = JobStatus.Failed})
        job.SequenceResults.Add(New PromptStepResult With {.StepNumber = 2, .Status = JobStatus.Pending})
        Assert.Empty(MainForm.HistoryResultChoices(job))
        Assert.Equal("", MainForm.DefaultHistoryDownload(job))
        job.DownloadPath = "new-output.png"
        job.Status = JobStatus.Completed
        Dim choice As KeyValuePair(Of String, String) = Assert.Single(MainForm.HistoryResultChoices(job))
        Assert.Equal("new-output.png", choice.Value)
        Assert.Equal(job.DownloadPath, MainForm.DefaultHistoryDownload(job))
    End Sub

    ''' <summary>Preserves real intermediate results while ignoring steps without downloads.</summary>
    <Fact>
    Public Sub SequenceExposesSavedStagesWithoutDuplicatingFinalDownload()
        Dim job As New ImageJob With {.Status = JobStatus.Completed, .DownloadPath = "final.png"}
        job.SequenceResults.Add(New PromptStepResult With {.StepNumber = 1, .Status = JobStatus.Completed, .DownloadPath = "first.png"})
        job.SequenceResults.Add(New PromptStepResult With {.StepNumber = 2, .Status = JobStatus.Completed})
        job.SequenceResults.Add(New PromptStepResult With {.StepNumber = 3, .Status = JobStatus.Completed, .DownloadPath = "final.png"})
        Dim choices As List(Of KeyValuePair(Of String, String)) = MainForm.HistoryResultChoices(job)
        Assert.Equal(2, choices.Count)
        Assert.Equal("first.png", choices(0).Value)
        Assert.Equal("final.png", choices(1).Value)
        Assert.Equal("final.png", MainForm.DefaultHistoryDownload(job))
    End Sub

    ''' <summary>Preserves an older saved stage and exposes a newer standalone result separately.</summary>
    <Fact>
    Public Sub StandaloneDownloadDoesNotReplaceSavedStages()
        Dim job As New ImageJob With {.Status = JobStatus.Completed, .DownloadPath = "new.png"}
        job.SequenceResults.Add(New PromptStepResult With {.StepNumber = 1, .Status = JobStatus.Completed, .DownloadPath = "earlier.png"})
        Dim choices As List(Of KeyValuePair(Of String, String)) = MainForm.HistoryResultChoices(job)
        Assert.Equal(2, choices.Count)
        Assert.Equal("earlier.png", choices(0).Value)
        Assert.Equal("new.png", choices(1).Value)
        Assert.Equal("new.png", MainForm.DefaultHistoryDownload(job))
    End Sub

    ''' <summary>Preserves legacy results and partial sequences when the aggregate path is empty.</summary>
    <Fact>
    Public Sub LegacyAndPartialOutputsRemainAvailable()
        Dim job As New ImageJob With {.DownloadPath = "legacy.png"}
        Assert.Equal("legacy.png", Assert.Single(MainForm.HistoryResultChoices(job)).Value)
        Assert.Equal("legacy.png", MainForm.DefaultHistoryDownload(job))
        job.DownloadPath = ""
        job.SequenceResults.Add(New PromptStepResult With {.StepNumber = 1, .Status = JobStatus.Completed, .DownloadPath = "partial.png"})
        job.SequenceResults.Add(New PromptStepResult With {.StepNumber = 2, .Status = JobStatus.Failed})
        Assert.Equal("partial.png", MainForm.DefaultHistoryDownload(job))
        Assert.Empty(MainForm.HistoryResultChoices(Nothing))
        Assert.Equal("", MainForm.DefaultHistoryDownload(Nothing))
    End Sub
End Class
