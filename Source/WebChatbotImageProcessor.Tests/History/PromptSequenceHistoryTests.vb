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
Imports System.Threading

Imports WebChatbotImageProcessor

Imports Xunit

#End Region

#Region " PromptSequenceHistoryTests "

''' <summary>Tests persisted stage results and recovery of interrupted sequences.</summary>
Public NotInheritable Class PromptSequenceHistoryTests
    ''' <summary>Initializes a new instance of the <see cref="PromptSequenceHistoryTests"/> class.</summary>
    Public Sub New()
    End Sub

    <Fact>
    Public Sub InterruptedSequenceRetainsEarlierResultAndRequiresReview()
        TestWorkspace.Run(Sub(root As String)
                              Dim pathName As String = Path.Combine(root, "history.json")
                              Dim output As String = Path.Combine(root, "first.png")
                              File.WriteAllText(output, "output fixture")
                              Dim job As New ImageJob With {.FilePath = Path.Combine(root, "source.png"), .Status = JobStatus.Submitted, .SequenceRequiresReview = True, .DownloadPath = output}
                              job.SequenceResults.Add(New PromptStepResult With {.StepNumber = 1, .Status = JobStatus.Completed, .DownloadPath = output, .Attempts = 1})
                              job.SequenceResults.Add(New PromptStepResult With {.StepNumber = 2, .Status = JobStatus.Submitted, .Attempts = 1})
                              job.SequenceResults.Add(New PromptStepResult With {.StepNumber = 3, .Status = JobStatus.Pending})
                              JsonStore.Write(pathName, New List(Of ImageJob) From {job})
                              Dim store As New HistoryStore(pathName, ChatProvider.ChatGPT)
                              Dim reopened As ImageJob = Assert.Single(store.Jobs)
                              Assert.True(reopened.SequenceRequiresReview)
                              Assert.Equal(JobStatus.Failed, reopened.Status)
                              Assert.Equal(JobStatus.Completed, reopened.SequenceResults(0).Status)
                              Assert.Equal(output, reopened.SequenceResults(0).DownloadPath)
                              Assert.Equal(JobStatus.Failed, reopened.SequenceResults(1).Status)
                              Assert.Equal(JobStatus.Pending, reopened.SequenceResults(2).Status)
                              Assert.Equal(1, reopened.SequenceResults(1).Attempts)
                              Dim replacements As Dictionary(Of ImageJob, ImageJob) = store.UpdateMany(New ImageJob() {reopened}, JobStatus.Pending, "Explicit requeue")
                              Dim requeued As ImageJob = replacements(reopened)
                              Assert.False(requeued.SequenceRequiresReview)
                              Assert.Empty(requeued.SequenceResults)
                              Assert.Equal("", requeued.DownloadPath)
                              Assert.Equal(3, reopened.SequenceResults.Count)
                              Assert.True(File.Exists(output))
                              Dim committed As ImageJob = Assert.Single(New HistoryStore(pathName, ChatProvider.ChatGPT).Jobs)
                              Assert.Empty(committed.SequenceResults)
                              Assert.False(committed.SequenceRequiresReview)
                          End Sub)
    End Sub

    ''' <summary>Verifies that explicit requeue restores an archived sequence without replaying an interrupted submission automatically.</summary>
    <Fact>
    Public Sub ArchivedSequenceRequiresExplicitRequeue()
        TestWorkspace.Run(Sub(root As String)
                              Dim source As String = Directory.CreateDirectory(Path.Combine(root, "images")).FullName
                              Dim archive As String = Directory.CreateDirectory(Path.Combine(source, "processed")).FullName
                              Dim historyPath As String = Path.Combine(root, "history.json")
                              Dim original As String = Path.Combine(source, "image-3.png")
                              Dim archived As String = Path.Combine(archive, "image-3.png")
                              File.WriteAllText(archived, "original bytes")
                              File.WriteAllText(Path.Combine(source, "image-2.png"), "first")
                              File.WriteAllText(Path.Combine(source, "image-10.png"), "last")
                              Dim job As New ImageJob With {.FilePath = original, .MovedPath = archived,
                                  .ContentHash = HistoryStore.Hash(archived), .Status = JobStatus.Submitted, .SequenceRequiresReview = True}
                              job.SequenceResults.Add(New PromptStepResult With {.StepNumber = 1, .Status = JobStatus.Completed})
                              job.SequenceResults.Add(New PromptStepResult With {.StepNumber = 2, .Status = JobStatus.Submitted})
                              JsonStore.Write(historyPath, New List(Of ImageJob) From {job})
                              Dim store As New HistoryStore(historyPath, ChatProvider.ChatGPT)
                              Dim settings As New AppSettings With {.SourceDirectory = source, .ProcessedDirectory = archive,
                                  .MoveOriginals = True, .IncludeSubdirectories = False, .AutoDownload = True}
                              Dim interrupted As ImageJob = Assert.Single(store.Jobs)
                              Assert.True(interrupted.SequenceRequiresReview)
                              Assert.False(interrupted.IsQueueEligible(True))
                              Assert.False(interrupted.IsQueueEligible(True, True))
                              Dim discovered As List(Of ImageJob) = store.Discover(settings, Sub(message As String) Console.WriteLine(message), CancellationToken.None)
                              Dim queue As List(Of ImageJob) = HistoryStore.GetQueueJobs(discovered, True)
                              Assert.Equal(2, queue.Count)
                              Dim requeued As ImageJob = store.UpdateMany(New ImageJob() {store.Jobs.Find(Function(item As ImageJob) item.FilePath = original)}, JobStatus.Pending, "Explicit requeue").Values.Single()
                              Assert.False(requeued.SequenceRequiresReview)
                              Assert.Empty(requeued.SequenceResults)
                              discovered = store.Discover(settings, Sub(message As String) Console.WriteLine(message), CancellationToken.None)
                              queue = HistoryStore.GetQueueJobs(discovered, True)
                              Assert.Equal(3, queue.Count)
                              Assert.Equal("image-2.png", queue(0).FileName)
                              Assert.Equal("image-3.png", queue(1).FileName)
                              Assert.Equal("image-10.png", queue(2).FileName)
                              Assert.Equal(archived, queue(1).ProcessingPath)
                              Assert.False(queue(1).RequiresOriginalMove(True))
                              Assert.Equal(queue(1).ContentHash, HistoryStore.Hash(queue(1).ProcessingPath))
                              Assert.False(File.Exists(original))
                              Assert.True(File.Exists(archived))
                          End Sub)
    End Sub

    <Fact>
    Public Sub LegacyHistoryRemainsSingleOutputAndCopyOwnsItsResults()
        Dim job As New ImageJob With {.DownloadPath = "old.png"}
        Assert.Empty(job.SequenceResults)
        Assert.False(job.SequenceRequiresReview)
        job.SequenceResults.Add(New PromptStepResult With {.StepNumber = 1, .Detail = "Before"})
        Dim snapshot As ImageJob = job.Copy()
        snapshot.SequenceResults(0).Detail = "After"
        Assert.Equal("Before", job.SequenceResults(0).Detail)
        Assert.Equal("old.png", snapshot.DownloadPath)
    End Sub
End Class

#End Region
