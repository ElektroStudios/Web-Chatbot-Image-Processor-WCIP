Option Strict On
Option Explicit On
Option Infer Off

Imports System
Imports System.Collections.Generic
Imports System.IO
Imports System.Linq
Imports System.Security.Cryptography
Imports System.Threading
Imports System.Threading.Tasks
Imports WebChatbotImageProcessor
Imports Xunit

''' <summary>Verifies that explicit discovery and history-based queue admission remain independent.</summary>
Public NotInheritable Class QueueSourceTests
    ''' <summary>Checks that deleted records and newly added files stay outside the queue until an explicit scan, even after reopening history.</summary>
    <Fact>
    Public Async Function QueueDoesNotRediscoverDeletedOrNewFilesAsync() As Task
        Dim root As String = Directory.CreateTempSubdirectory("wcip-queue-source-").FullName
        Try
            Dim source As String = Directory.CreateDirectory(Path.Combine(root, "images")).FullName
            Dim historyPath As String = Path.Combine(root, "history.json")
            Dim settings As New AppSettings With {.SourceDirectory = source, .IncludeSubdirectories = False, .AutoDownload = True}
            Dim deletedPath As String = Path.Combine(source, "image-1.png")
            Dim pendingPath As String = Path.Combine(source, "image-2.png")
            Dim completedPath As String = Path.Combine(source, "image-3.png")
            Dim rejectedPath As String = Path.Combine(source, "image-4.png")
            Dim newPath As String = Path.Combine(source, "image-5.png")
            For Each filePath As String In New String() {deletedPath, pendingPath, completedPath, rejectedPath}
                File.WriteAllText(filePath, Path.GetFileName(filePath))
            Next

            Dim store As New HistoryStore(historyPath, ChatProvider.ChatGPT)
            Assert.Empty(store.GetSourceJobs(settings, CancellationToken.None))
            Assert.Equal(4, store.Discover(settings, AddressOf IgnoreProgress, CancellationToken.None).Count)
            store.UpdateMany({store.Jobs.Single(Function(job As ImageJob) job.FilePath = completedPath)}, JobStatus.Completed, "Manually completed.")
            store.UpdateMany({store.Jobs.Single(Function(job As ImageJob) job.FilePath = rejectedPath)}, JobStatus.Rejected, "Manually rejected.")
            Await store.RemoveManyAsync({store.Jobs.Single(Function(job As ImageJob) job.FilePath = deletedPath)}).ConfigureAwait(False)
            File.WriteAllText(newPath, "New image not yet scanned.")

            Dim reopened As New HistoryStore(historyPath, ChatProvider.ChatGPT)
            Dim before As String = File.ReadAllText(historyPath)
            ' Admission must use committed history only, without even opening the registered files.
            Using locked As New FileStream(pendingPath, FileMode.Open, FileAccess.Read, FileShare.None)
                Dim scoped As List(Of ImageJob) = reopened.GetSourceJobs(settings, CancellationToken.None)
                Dim pending As List(Of ImageJob) = HistoryStore.GetQueueJobs(scoped, settings.AutoDownload)
                Assert.Equal(3, scoped.Count)
                Assert.Same(reopened.Jobs.Single(Function(job As ImageJob) job.FilePath = pendingPath), Assert.Single(pending))
                Assert.Equal(before, File.ReadAllText(historyPath))
            End Using
            Assert.True(File.Exists(deletedPath))
            Assert.True(File.Exists(newPath))

            Assert.Equal(5, reopened.Discover(settings, AddressOf IgnoreProgress, CancellationToken.None).Count)
            Dim rescanned As List(Of ImageJob) = HistoryStore.GetQueueJobs(reopened.GetSourceJobs(settings, CancellationToken.None), True)
            Assert.Equal("image-1.png,image-2.png,image-5.png", String.Join(",", rescanned.Select(Function(job As ImageJob) job.FileName)))
            Assert.Equal(JobStatus.Completed, reopened.Jobs.Single(Function(job As ImageJob) job.FilePath = completedPath).Status)
            Assert.Equal(JobStatus.Rejected, reopened.Jobs.Single(Function(job As ImageJob) job.FilePath = rejectedPath).Status)

            reopened.Reset()
            Dim resetStore As New HistoryStore(historyPath, ChatProvider.ChatGPT)
            Assert.Empty(resetStore.GetSourceJobs(settings, CancellationToken.None))
            Assert.Equal(5, Directory.GetFiles(source).Length)
        Finally
            Directory.Delete(root, recursive:=True)
        End Try
    End Function

    ''' <summary>Checks source and subfolder scoping, natural ordering, archived originals and existing eligibility rules.</summary>
    <Fact>
    Public Sub QueueScopeRespectsSubfoldersArchivesAndEligibility()
        TestWorkspace.Run(Sub(root As String)
                              Dim source As String = Path.Combine(root, "images")
                              Dim archive As String = Path.Combine(source, "processed")
                              Dim nested As String = Path.Combine(source, "nested")
                              Dim other As String = Path.Combine(root, "images-other")
                              Dim historyPath As String = Path.Combine(root, "history.json")
                              Dim entries As New List(Of ImageJob) From {
                                  New ImageJob With {.FilePath = Path.Combine(source, "image-10.png")},
                                  New ImageJob With {.FilePath = Path.Combine(source, "image-2.png")},
                                  New ImageJob With {.FilePath = Path.Combine(source, "image-3.png"), .MovedPath = Path.Combine(archive, "image-3.png"), .ContentHash = "xxh128:archive"},
                                  New ImageJob With {.FilePath = Path.Combine(archive, "image-3.png"), .ContentHash = "xxh128:archive"},
                                  New ImageJob With {.FilePath = Path.Combine(archive, "not-an-original.png")},
                                  New ImageJob With {.FilePath = Path.Combine(nested, "nested.png")},
                                  New ImageJob With {.FilePath = Path.Combine(other, "outside.png")},
                                  New ImageJob With {.FilePath = Path.Combine(source, "completed.png"), .Status = JobStatus.Completed},
                                  New ImageJob With {.FilePath = Path.Combine(source, "rejected.png"), .Status = JobStatus.Rejected},
                                  New ImageJob With {.FilePath = Path.Combine(source, "review.png"), .SequenceRequiresReview = True},
                                  New ImageJob With {.FilePath = Path.Combine(source, "generated.png"), .Status = JobStatus.Generated}}
                              JsonStore.Write(historyPath, entries)
                              Dim store As New HistoryStore(historyPath, ChatProvider.ChatGPT)
                              Dim settings As New AppSettings With {.SourceDirectory = source, .ProcessedDirectory = archive, .IncludeSubdirectories = False}
                              ' The directories and files intentionally do not exist. Admission uses paths and status only.
                              Dim scoped As List(Of ImageJob) = store.GetSourceJobs(settings, CancellationToken.None)
                              Dim pending As List(Of ImageJob) = HistoryStore.GetQueueJobs(scoped, False)
                              Assert.Equal("image-2.png,image-3.png,image-10.png", String.Join(",", pending.Select(Function(job As ImageJob) job.FileName)))
                              Assert.Equal(Path.Combine(archive, "image-3.png"), pending(1).ProcessingPath)
                              Assert.Same(store.Jobs(2), pending(1))
                              Assert.Equal(4, HistoryStore.GetQueueJobs(scoped, True).Count)

                              settings.IncludeSubdirectories = True
                              scoped = store.GetSourceJobs(settings, CancellationToken.None)
                              pending = HistoryStore.GetQueueJobs(scoped, False)
                              Assert.Equal(4, pending.Count)
                              Assert.True(pending.Any(Function(job As ImageJob) job.FilePath = Path.Combine(nested, "nested.png")))
                              Assert.False(scoped.Any(Function(job As ImageJob) job.FilePath.StartsWith(archive & Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)))
                              settings.SourceDirectory = other
                              Assert.Equal("outside.png", Assert.Single(store.GetSourceJobs(settings, CancellationToken.None)).FileName)
                          End Sub)
    End Sub

    ''' <summary>Verifies that failed jobs are opt-in and review-protected sequences are never automatically admitted.</summary>
    ''' <param name="retryFailedJobs">Whether to include failed jobs.</param>
    <Theory>
    <InlineData(False)>
    <InlineData(True)>
    Public Sub FailedJobsRequireOptIn(retryFailedJobs As Boolean)
        Dim pending As New ImageJob With {.FilePath = "image-1.png", .Status = JobStatus.Pending}
        Dim failed As New ImageJob With {.FilePath = "image-2.png", .Status = JobStatus.Failed}
        Dim temporary As New ImageJob With {.FilePath = "image-3.png", .Status = JobStatus.TemporaryError}
        Dim legacy As New ImageJob With {.FilePath = "image-4.png", .Status = JobStatus.NeedsReview}
        Dim interrupted As New ImageJob With {.FilePath = "image-5.png", .Status = JobStatus.Failed, .SequenceRequiresReview = True}
        Dim rejected As New ImageJob With {.FilePath = "image-6.png", .Status = JobStatus.Rejected}
        Dim movePending As New ImageJob With {.FilePath = "image-7.png", .Status = JobStatus.MovePending}
        Dim generated As New ImageJob With {.FilePath = "image-8.png", .Status = JobStatus.Generated}
        Dim jobs As ImageJob() = {generated, movePending, rejected, interrupted, legacy, temporary, failed, pending}
        Dim queue As List(Of ImageJob) = HistoryStore.GetQueueJobs(jobs, True, retryFailedJobs)
        Assert.Equal(If(retryFailedJobs, "image-1.png,image-2.png,image-3.png,image-4.png,image-7.png,image-8.png", "image-1.png,image-7.png,image-8.png"), String.Join(",", queue.Select(Function(job As ImageJob) job.FileName)))
        Assert.False(interrupted.IsQueueEligible(True, retryFailedJobs))
        Assert.Equal(JobStatus.Failed, failed.Status)
        Assert.DoesNotContain(generated, HistoryStore.GetQueueJobs(jobs, False, retryFailedJobs))
        Assert.False(failed.IsQueueEligible(True))
    End Sub

    ''' <summary>Checks that cancelled admission leaves persisted and live history untouched.</summary>
    <Fact>
    Public Sub CancelledAdmissionDoesNotModifyHistory()
        TestWorkspace.Run(Sub(root As String)
                              Dim historyPath As String = Path.Combine(root, "history.json")
                              JsonStore.Write(historyPath, New List(Of ImageJob) From {New ImageJob With {.FilePath = Path.Combine(root, "image.png")}})
                              Dim store As New HistoryStore(historyPath, ChatProvider.Gemini)
                              Dim before As String = File.ReadAllText(historyPath)
                              Dim job As ImageJob = Assert.Single(store.Jobs)
                              Dim settings As New AppSettings With {.SourceDirectory = root}
                              Using cancellation As New CancellationTokenSource()
                                  cancellation.Cancel()
                                  Assert.Throws(Of OperationCanceledException)(Sub() store.GetSourceJobs(settings, cancellation.Token))
                              End Using
                              Assert.Same(job, Assert.Single(store.Jobs))
                              Assert.Equal(before, File.ReadAllText(historyPath))
                          End Sub)
    End Sub

    ''' <summary>Checks current and legacy fingerprint validation without requiring a scan or mutating the record.</summary>
    <Fact>
    Public Sub SourceFingerprintRejectsChangedContentWithoutRescanning()
        TestWorkspace.Run(Sub(root As String)
                              Dim filePath As String = Path.Combine(root, "image.png")
                              File.WriteAllText(filePath, "Original content.")
                              Dim current As String = HistoryStore.Hash(filePath)
                              Dim legacy As String = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(filePath)))
                              Assert.True(HistoryStore.MatchesFingerprint(filePath, current, CancellationToken.None))
                              Assert.True(HistoryStore.MatchesFingerprint(filePath, legacy, CancellationToken.None))
                              Using stream As New FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read)
                                  Assert.True(HistoryStore.MatchesFingerprint(stream, legacy, CancellationToken.None))
                              End Using
                              File.WriteAllText(filePath, "Changed content.")
                              Assert.False(HistoryStore.MatchesFingerprint(filePath, current, CancellationToken.None))
                              Assert.False(HistoryStore.MatchesFingerprint(filePath, legacy, CancellationToken.None))
                              File.Delete(filePath)
                              Assert.Throws(Of FileNotFoundException)(Sub() HistoryStore.MatchesFingerprint(filePath, current, CancellationToken.None))
                          End Sub)
    End Sub

    ''' <summary>Checks that changed files are not admitted as new revisions until explicitly discovered.</summary>
    <Fact>
    Public Sub ChangedContentRequiresExplicitDiscovery()
        TestWorkspace.Run(Sub(root As String)
                              Dim source As String = Directory.CreateDirectory(Path.Combine(root, "images")).FullName
                              Dim filePath As String = Path.Combine(source, "image.png")
                              Dim historyPath As String = Path.Combine(root, "history.json")
                              Dim settings As New AppSettings With {.SourceDirectory = source}
                              File.WriteAllText(filePath, "Original content.")
                              Dim store As New HistoryStore(historyPath, ChatProvider.ChatGPT)
                              Dim original As ImageJob = Assert.Single(store.Discover(settings, AddressOf IgnoreProgress, CancellationToken.None))
                              Dim originalHash As String = original.ContentHash
                              File.WriteAllText(filePath, "New revision.")
                              Dim admitted As ImageJob = Assert.Single(store.GetSourceJobs(settings, CancellationToken.None))
                              Assert.Same(original, admitted)
                              Assert.False(HistoryStore.MatchesFingerprint(filePath, admitted.ContentHash, CancellationToken.None))
                              Assert.Single(store.Jobs)
                              Dim current As ImageJob = Assert.Single(store.Discover(settings, AddressOf IgnoreProgress, CancellationToken.None))
                              Assert.NotEqual(originalHash, current.ContentHash)
                              Assert.Equal(2, store.Jobs.Count)
                              Assert.True(HistoryStore.MatchesFingerprint(filePath, current.ContentHash, CancellationToken.None))
                          End Sub)
    End Sub

    ''' <summary>Discards discovery progress in isolated test fixtures.</summary>
    ''' <param name="message">The discovery progress message.</param>
    Private Shared Sub IgnoreProgress(message As String)
    End Sub
End Class
