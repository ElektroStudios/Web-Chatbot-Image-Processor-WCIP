Option Strict On
Option Explicit On
Option Infer Off

Imports System
Imports System.Collections.Generic
Imports System.IO
Imports System.Linq
Imports System.Threading
Imports System.Threading.Tasks
Imports System.IO.Hashing
Imports System.Security.Cryptography
Imports WebChatbotImageProcessor
Imports Xunit

''' <summary>Regression coverage for history persistence, hashing and cancellation.</summary>
Public NotInheritable Class HistoryStoreTests

#Region " Constructors "

    ''' <summary>
    ''' Initializes a new instance of the <see cref="HistoryStoreTests"/> class.
    ''' </summary>
    Public Sub New()
    End Sub

#End Region

    ''' <summary>Checks streaming hashes, unchanged files and legacy fingerprint migration.</summary>
    <Fact>
    Public Sub MigratesLegacyFingerprints()
        TestWorkspace.Run(AddressOf FingerprintsAndMigration)
    End Sub

    ''' <summary>Checks batch persistence, failed commits and provider-local reset backups.</summary>
    <Fact>
    Public Sub BatchUpdatesAndResetAreAtomic()
        TestWorkspace.Run(AddressOf BatchAndReset)
    End Sub

    ''' <summary>Checks that obsolete history metadata is ignored and does not prevent normal queue processing.</summary>
    <Fact>
    Public Sub LegacyAlternativeFlagDoesNotAffectQueueEligibility()
        TestWorkspace.Run(Sub(root As String)
                              Dim historyPath As String = Path.Combine(root, "history.json")
                              File.WriteAllText(historyPath, "[{""FilePath"":""source.png"",""Status"":""Generated"",""SafeAlternativeGenerated"":true,""DownloadPath"":""output.png""}]")
                              Dim store As New HistoryStore(historyPath, ChatProvider.ChatGPT)
                              Dim job As ImageJob = Assert.Single(store.Jobs)
                              Assert.Equal(JobStatus.Generated, job.Status)
                              Assert.Equal("output.png", job.DownloadPath)
                              Assert.True(job.IsQueueEligible(True))
                              Assert.False(job.IsQueueEligible(False))
                              Assert.True(job.RequiresOriginalMove(True))
                              store.Update(job, JobStatus.Completed, "Downloaded.")
                              Assert.DoesNotContain("SafeAlternativeGenerated", File.ReadAllText(historyPath))
                              Assert.Equal(JobStatus.Completed, Assert.Single(New HistoryStore(historyPath, ChatProvider.ChatGPT).Jobs).Status)
                          End Sub)
    End Sub

    ''' <summary>Checks that quota reset preserves sequence progress while explicit requeue clears it.</summary>
    <Fact>
    Public Sub QuotaResetPreservesSequenceState()
        TestWorkspace.Run(Sub(root As String)
                              Dim historyPath As String = Path.Combine(root, "history.json")
                              Dim entry As New ImageJob With {.FilePath = "source.png", .Status = JobStatus.QuotaExceeded,
                                  .SequenceRequiresReview = True, .DownloadPath = "output.png"}
                              entry.SequenceResults.Add(New PromptStepResult With {.StepNumber = 1, .Status = JobStatus.Completed, .DownloadPath = entry.DownloadPath})
                              JsonStore.Write(historyPath, New List(Of ImageJob) From {entry})
                              Dim store As New HistoryStore(historyPath, ChatProvider.ChatGPT)
                              Dim job As ImageJob = Assert.Single(store.Jobs)
                              Dim resetRecords As Dictionary(Of ImageJob, ImageJob) = store.UpdateMany({job}, JobStatus.Pending, "Quota reset", clearSequenceState:=False)
                              Dim reset As ImageJob = resetRecords(job)
                              Assert.True(reset.SequenceRequiresReview)
                              Assert.False(reset.IsQueueEligible(True))
                              Assert.Equal("output.png", reset.DownloadPath)
                              Assert.Equal(JobStatus.Completed, Assert.Single(reset.SequenceResults).Status)
                              Dim requeuedRecords As Dictionary(Of ImageJob, ImageJob) = store.UpdateMany({reset}, JobStatus.Pending, "Explicit requeue")
                              Dim requeued As ImageJob = requeuedRecords(reset)
                              Assert.False(requeued.SequenceRequiresReview)
                              Assert.Empty(requeued.SequenceResults)
                              Assert.Equal("", requeued.DownloadPath)
                              Assert.True(requeued.IsQueueEligible(True))
                          End Sub)
    End Sub

    ''' <summary>Verifies repeated manual commits preserve the reserved job's last persisted state and later automatic updates retain manual changes.</summary>
    <Fact>
    Public Async Function ManualChangesPreserveActiveJobAndLaterQueueCommitsAsync() As Task
        Dim local As String = Directory.CreateTempSubdirectory("wcip-history-").FullName
        Try
            Dim historyPath As String = Path.Combine(local, "history.json")
            Dim entries As New List(Of ImageJob) From {
                New ImageJob With {.FilePath = "active.png", .Status = JobStatus.Pending},
                New ImageJob With {.FilePath = "first.png"},
                New ImageJob With {.FilePath = "second.png"}}
            JsonStore.Write(historyPath, entries)
            Dim store As New HistoryStore(historyPath, ChatProvider.ChatGPT)
            Dim active As ImageJob = store.Jobs(0)
            Await store.UpdateAsync(active, JobStatus.Submitted, "Waiting for response.").ConfigureAwait(False)
            active.DownloadPath = "not-yet-committed.png"
            active.Attempts = 2
            Dim first As ImageJob = store.Jobs(1)
            Dim second As ImageJob = store.Jobs(2)
            Await store.UpdateManyAsync({first}, JobStatus.Completed, "Manually marked Completed").ConfigureAwait(False)
            Await store.UpdateManyAsync({second}, JobStatus.Rejected, "Manually marked Rejected").ConfigureAwait(False)
            Dim saved As List(Of ImageJob) = JsonStore.Read(historyPath, New List(Of ImageJob)())
            Assert.Same(active, store.Jobs(0))
            Assert.Equal(JobStatus.Submitted, saved(0).Status)
            Assert.Equal("", saved(0).DownloadPath)
            Assert.Equal(0, saved(0).Attempts)
            Assert.Equal(JobStatus.Completed, saved(1).Status)
            Assert.Equal(JobStatus.Rejected, saved(2).Status)
            Assert.Equal("not-yet-committed.png", active.DownloadPath)
            Await store.UpdateAsync(active, JobStatus.Generated, "Image generated.").ConfigureAwait(False)
            saved = JsonStore.Read(historyPath, New List(Of ImageJob)())
            Assert.Equal(JobStatus.Generated, saved(0).Status)
            Assert.Equal(active.DownloadPath, saved(0).DownloadPath)
            Assert.Equal(2, saved(0).Attempts)
            Assert.Equal(JobStatus.Completed, saved(1).Status)
            Assert.Equal(JobStatus.Rejected, saved(2).Status)
        Finally
            Directory.Delete(local, True)
        End Try
    End Function

    ''' <summary>Verifies selective history deletion is persisted and backed up without touching source or generated image files.</summary>
    <Fact>
    Public Async Function RemoveHistoryRecordsPreservesFilesAndCreatesBackupAsync() As Task
        Dim local As String = Directory.CreateTempSubdirectory("wcip-delete-").FullName
        Try
            Dim historyPath As String = Path.Combine(local, "history.json")
            Dim source As String = Path.Combine(local, "source.png")
            Dim download As String = Path.Combine(local, "download.png")
            File.WriteAllText(source, "source")
            File.WriteAllText(download, "download")
            Dim entries As New List(Of ImageJob) From {
                New ImageJob With {.FilePath = source, .DownloadPath = download},
                New ImageJob With {.FilePath = "old-folder.png"},
                New ImageJob With {.FilePath = "keep.png"}}
            JsonStore.Write(historyPath, entries)
            Dim store As New HistoryStore(historyPath, ChatProvider.MetaAI)
            Dim retained As ImageJob = store.Jobs(2)
            Dim removed As List(Of ImageJob) = Await store.RemoveManyAsync({store.Jobs(0), store.Jobs(1)}).ConfigureAwait(False)
            Assert.Equal(2, removed.Count)
            Assert.Same(retained, Assert.Single(store.Jobs))
            Assert.Equal("keep.png", Assert.Single(JsonStore.Read(historyPath, New List(Of ImageJob)())).FilePath)
            Assert.Equal("source", File.ReadAllText(source))
            Assert.Equal("download", File.ReadAllText(download))
            Dim backup As String = Assert.Single(Directory.GetFiles(Path.Combine(local, "backups"), "*.json"))
            Assert.Equal(3, JsonStore.Read(backup, New List(Of ImageJob)()).Count)
        Finally
            Directory.Delete(local, True)
        End Try
    End Function

    ''' <summary>Verifies a failed deletion write leaves the previous history and live records intact.</summary>
    <Fact>
    Public Async Function FailedHistoryDeletionDoesNotPublishAsync() As Task
        Dim local As String = Directory.CreateTempSubdirectory("wcip-delete-failed-").FullName
        Try
            Dim historyPath As String = Path.Combine(local, "history.json")
            Dim entries As New List(Of ImageJob) From {New ImageJob With {.FilePath = "keep.png"}}
            JsonStore.Write(historyPath, entries)
            Dim store As New HistoryStore(historyPath, ChatProvider.MetaAI)
            Dim selected As ImageJob = store.Jobs(0)
            Dim before As String = File.ReadAllText(historyPath)
            Directory.CreateDirectory($"{historyPath}.tmp")
            Await Assert.ThrowsAnyAsync(Of Exception)(Async Function() As Task
                                                         Await store.RemoveManyAsync({selected}).ConfigureAwait(False)
                                                     End Function).ConfigureAwait(False)
            Assert.Same(selected, Assert.Single(store.Jobs))
            Assert.Equal(before, File.ReadAllText(historyPath))
        Finally
            Directory.Delete(local, True)
        End Try
    End Function

    ''' <summary>Checks cancellation leaves persisted history intact.</summary>
    <Fact>
    Public Sub CancelledScanDoesNotPublishHistory()
        TestWorkspace.Run(AddressOf CancelledDiscovery)
    End Sub

    ''' <summary>Checks manual requeue of moved originals and Windows natural ordering across archived and ordinary jobs.</summary>
    <Fact>
    Public Sub RequeuedArchivedOriginalsJoinNaturalQueueOrder()
        TestWorkspace.Run(AddressOf RequeuedArchivedOriginals)
    End Sub

    ''' <summary>Checks archive integrity, legacy compatibility, scan scope and unavailable source diagnostics.</summary>
    <Fact>
    Public Sub ArchivedRequeueRespectsScopeAndFingerprints()
        TestWorkspace.Run(AddressOf ArchivedScopeAndFingerprints)
    End Sub

    ''' <summary>Exercises the completed-to-pending transition for archived files without creating duplicate history entries.</summary>
    ''' <param name="local">Isolated test directory.</param>
    Private Shared Sub RequeuedArchivedOriginals(local As String)
        Dim source As String = Directory.CreateDirectory(Path.Combine(local, "images")).FullName
        Dim archive As String = Directory.CreateDirectory(Path.Combine(source, "processed")).FullName
        Dim historyPath As String = Path.Combine(local, "ChatGPT", "history.json")
        Dim entries As New List(Of ImageJob)()
        For Each number As Integer In New Integer() {3, 4, 11}
            Dim name As String = $"image-{number}.png"
            Dim moved As String = Path.Combine(archive, name)
            File.WriteAllText(moved, name)
            entries.Add(New ImageJob With {.FilePath = Path.Combine(source, name), .MovedPath = moved,
                .ContentHash = HistoryStore.Hash(moved), .Status = If(number = 11, JobStatus.Pending, JobStatus.Completed),
                .Attempts = 2, .DownloadPath = $"download-{number}.png"})
        Next
        For Each number As Integer In New Integer() {2, 10}
            File.WriteAllText(Path.Combine(source, $"image-{number}.png"), $"ordinary-{number}")
        Next
        JsonStore.Write(historyPath, entries)
        Dim store As New HistoryStore(historyPath, ChatProvider.ChatGPT)
        Dim selected As New List(Of ImageJob) From {store.Jobs(0)}
        store.UpdateMany(selected, JobStatus.Pending, "Manually marked Pending")
        Dim settings As New AppSettings With {.SourceDirectory = source, .ProcessedDirectory = archive,
            .MoveOriginals = True, .IncludeSubdirectories = False, .AutoDownload = True}
        ' A restart must not lose pending archive records. No second requeue is required.
        Dim reopened As New HistoryStore(historyPath, ChatProvider.ChatGPT)
        Dim discovered As List(Of ImageJob) = reopened.Discover(settings, Sub(message As String) Console.WriteLine(message), CancellationToken.None)
        Dim queue As List(Of ImageJob) = HistoryStore.GetQueueJobs(discovered, settings.AutoDownload)
        Dim names As String = String.Join(",", queue.Select(Function(job As ImageJob) job.FileName))
        Xunit.Assert.Equal("image-2.png,image-3.png,image-10.png,image-11.png", names)
        Xunit.Assert.Equal(5, reopened.Jobs.Count)
        Dim requeued As ImageJob = queue(1)
        Xunit.Assert.Same(reopened.Jobs(0), requeued)
        Xunit.Assert.Equal(JobStatus.Pending, requeued.Status)
        Xunit.Assert.Equal(2, requeued.Attempts)
        Xunit.Assert.Equal("download-3.png", requeued.DownloadPath)
        Xunit.Assert.Equal(Path.Combine(source, "image-3.png"), requeued.FilePath)
        Xunit.Assert.Equal(Path.Combine(archive, "image-3.png"), requeued.ProcessingPath)
        Xunit.Assert.Equal(requeued.ContentHash, HistoryStore.Hash(requeued.ProcessingPath))
        Xunit.Assert.False(File.Exists(requeued.FilePath))
        Xunit.Assert.False(requeued.RequiresOriginalMove(True))
        Xunit.Assert.False(requeued.RequiresOriginalMove(False))
        Xunit.Assert.True(queue(0).RequiresOriginalMove(True))
        Xunit.Assert.False(queue(0).RequiresOriginalMove(False))
        Xunit.Assert.Equal(queue(0).FilePath, queue(0).ProcessingPath)
        Xunit.Assert.Equal(JobStatus.Completed, reopened.Jobs(1).Status)
        ' A restored identical copy cannot enqueue the same historical record twice.
        File.Copy(requeued.MovedPath, requeued.FilePath)
        discovered = reopened.Discover(settings, Sub(message As String) Console.WriteLine(message), CancellationToken.None)
        queue = HistoryStore.GetQueueJobs(discovered, settings.AutoDownload)
        Xunit.Assert.Equal(names, String.Join(",", queue.Select(Function(job As ImageJob) job.FileName)))
        Xunit.Assert.Equal(5, reopened.Jobs.Count)
        Xunit.Assert.Equal(requeued.MovedPath, queue(1).ProcessingPath)
        ' Completion of the repeated request makes it ineligible again without another move.
        reopened.Update(queue(1), JobStatus.Sending, "Sending")
        reopened.Update(queue(1), JobStatus.Submitted, "Submitted")
        reopened = New HistoryStore(historyPath, ChatProvider.ChatGPT)
        discovered = reopened.Discover(settings, Sub(message As String) Console.WriteLine(message), CancellationToken.None)
        Xunit.Assert.Equal("image-2.png,image-10.png,image-11.png", String.Join(",", HistoryStore.GetQueueJobs(discovered, True).Select(Function(job As ImageJob) job.FileName)))
        settings.RetryFailedJobsOnQueueStart = True
        discovered = reopened.Discover(settings, Sub(message As String) Console.WriteLine(message), CancellationToken.None)
        queue = HistoryStore.GetQueueJobs(discovered, True, settings.RetryFailedJobsOnQueueStart)
        Xunit.Assert.Equal(names, String.Join(",", queue.Select(Function(job As ImageJob) job.FileName)))
        Xunit.Assert.Equal(JobStatus.Failed, queue(1).Status)
        Xunit.Assert.Equal(requeued.MovedPath, queue(1).ProcessingPath)
        reopened.Update(queue(1), JobStatus.Completed, "Downloaded.")
        discovered = reopened.Discover(settings, Sub(message As String) Console.WriteLine(message), CancellationToken.None)
        Xunit.Assert.Equal("image-2.png,image-10.png,image-11.png", String.Join(",", HistoryStore.GetQueueJobs(discovered, True).Select(Function(job As ImageJob) job.FileName)))
        Xunit.Assert.True(File.Exists(requeued.MovedPath), "The archived source must remain in place.")
    End Sub

    ''' <summary>Checks that unavailable or altered archives are reported, not substituted, and that recursion controls original scope.</summary>
    ''' <param name="local">Isolated test directory.</param>
    Private Shared Sub ArchivedScopeAndFingerprints(local As String)
        Dim source As String = Directory.CreateDirectory(Path.Combine(local, "images")).FullName
        Dim archive As String = Directory.CreateDirectory(Path.Combine(source, "processed")).FullName
        Dim historyPath As String = Path.Combine(local, "Gemini", "history.json")
        Dim entries As New List(Of ImageJob)()
        For Each name As String In New String() {"legacy.png", "missing.png", "changed.png", "nested.png", "outside.png"}
            Dim moved As String = Path.Combine(archive, name)
            File.WriteAllText(moved, name)
            Dim original As String = Path.Combine(source, name)
            If String.Equals(name, "nested.png", StringComparison.Ordinal) Then original = Path.Combine(source, "subfolder", name)
            If String.Equals(name, "outside.png", StringComparison.Ordinal) Then original = Path.Combine(local, "images-other", name)
            Dim digest As String = If(String.Equals(name, "legacy.png", StringComparison.Ordinal), LegacyHash(moved), HistoryStore.Hash(moved))
            entries.Add(New ImageJob With {.FilePath = original, .MovedPath = moved, .ContentHash = digest, .Status = JobStatus.Pending})
        Next
        File.Delete(entries(1).MovedPath)
        File.WriteAllText(entries(2).MovedPath, "different bytes")
        JsonStore.Write(historyPath, entries)
        Dim store As New HistoryStore(historyPath, ChatProvider.Gemini)
        Dim settings As New AppSettings With {.SourceDirectory = source, .ProcessedDirectory = archive,
            .IncludeSubdirectories = False, .MoveOriginals = False, .AutoDownload = True}
        Dim messages As New List(Of String)()
        Dim discovered As List(Of ImageJob) = store.Discover(settings, AddressOf messages.Add, CancellationToken.None)
        Xunit.Assert.Equal(1, discovered.Count)
        Xunit.Assert.Equal("legacy.png", discovered(0).FileName)
        Xunit.Assert.Equal(HistoryStore.Hash(entries(0).MovedPath), discovered(0).ContentHash)
        Xunit.Assert.True(messages.Any(Function(message As String) message.Contains("missing.png", StringComparison.Ordinal) AndAlso message.Contains("Archived source unavailable", StringComparison.Ordinal)))
        Xunit.Assert.True(messages.Any(Function(message As String) message.Contains("changed.png", StringComparison.Ordinal) AndAlso message.Contains("fingerprint has changed", StringComparison.Ordinal)))
        Xunit.Assert.Equal(5, store.Jobs.Count)
        Xunit.Assert.True(store.Jobs.All(Function(job As ImageJob) job.Status = JobStatus.Pending))
        Xunit.Assert.Equal(entries(2).ContentHash, store.Jobs(2).ContentHash)
        settings.IncludeSubdirectories = True
        discovered = store.Discover(settings, AddressOf messages.Add, CancellationToken.None)
        Xunit.Assert.Equal("legacy.png,nested.png", String.Join(",", HistoryStore.GetQueueJobs(discovered, True).Select(Function(job As ImageJob) job.FileName)))
        Xunit.Assert.Equal(5, store.Jobs.Count)
    End Sub

    ''' <summary>Calculates the historical SHA-256 fingerprint used to prepare a compatibility test fixture.</summary>
    ''' <param name="filePath">The fixture file whose SHA-256 digest is required.</param>
    ''' <returns>The legacy content digest.</returns>
    Private Shared Function LegacyHash(filePath As String) As String
        Using stream As FileStream = File.OpenRead(filePath)
            Return Convert.ToHexString(SHA256.HashData(stream))
        End Using
    End Function

    ''' <summary>Verifies streaming hashes and compatible migration without requeueing unchanged files.</summary>
    ''' <param name="local">Isolated test directory.</param>
    Private Shared Sub FingerprintsAndMigration(local As String)
        Dim source As String = Directory.CreateDirectory(Path.Combine(local, "images")).FullName
        Dim historyPath As String = Path.Combine(local, "Gemini", "history.json")
        Dim unchanged As String = Path.Combine(source, "image-1.png")
        Dim changed As String = Path.Combine(source, "image-2.png")
        Dim moved As String = Path.Combine(source, "archived.png")
        File.WriteAllText(unchanged, "unchanged", New Text.UTF8Encoding(encoderShouldEmitUTF8Identifier:=False))
        File.WriteAllText(changed, "before", New Text.UTF8Encoding(encoderShouldEmitUTF8Identifier:=False))
        File.WriteAllText(moved, "archived", New Text.UTF8Encoding(encoderShouldEmitUTF8Identifier:=False))
        Dim entries As New List(Of ImageJob) From {
            New ImageJob With {.FilePath = unchanged, .ContentHash = LegacyHash(unchanged), .Status = JobStatus.Completed, .Attempts = 2, .DownloadPath = "download.png"},
            New ImageJob With {.FilePath = changed, .ContentHash = LegacyHash(changed), .Status = JobStatus.Completed},
            New ImageJob With {.FilePath = Path.Combine(source, "missing.png"), .MovedPath = moved, .ContentHash = LegacyHash(moved), .Status = JobStatus.Completed}}
        JsonStore.Write(historyPath, entries)
        ' Model the actual historical JSON field, not a new-format record.
        File.WriteAllText(historyPath, File.ReadAllText(historyPath, New Text.UTF8Encoding(encoderShouldEmitUTF8Identifier:=False)).Replace("""ContentHash""", """Sha256""", StringComparison.Ordinal), New Text.UTF8Encoding(encoderShouldEmitUTF8Identifier:=False))
        File.WriteAllText(changed, "after", New Text.UTF8Encoding(encoderShouldEmitUTF8Identifier:=False))
        Dim store As New HistoryStore(historyPath, ChatProvider.Gemini)
        Dim settings As New AppSettings With {.SourceDirectory = source, .ProcessedDirectory = "", .IncludeSubdirectories = True}
        Dim discovered As List(Of ImageJob) = store.Discover(settings, Sub(message As String) Console.WriteLine(message), CancellationToken.None)
        Xunit.Assert.True(discovered.Count = 2, "Archived original was rediscovered or source was lost.")
        Xunit.Assert.True(discovered(0).Status = JobStatus.Completed AndAlso discovered(0).Attempts = 2 AndAlso discovered(0).DownloadPath = "download.png", "Legacy completion was lost.")
        Xunit.Assert.True(discovered(0).ContentHash = HistoryStore.Hash(unchanged), "Unchanged legacy fingerprint was not upgraded.")
        Xunit.Assert.True(discovered(1).Status = JobStatus.Pending AndAlso discovered(1).ContentHash = HistoryStore.Hash(changed), "Changed source did not receive a new pending record.")
        Xunit.Assert.True(store.Jobs.Count = 4, "Existing historical records were discarded or duplicated.")
        Xunit.Assert.True(store.Jobs.Exists(Function(job As ImageJob) job.MovedPath = moved AndAlso job.ContentHash = HistoryStore.Hash(moved)), "Archived legacy fingerprint was not upgraded.")
        Dim persisted As String = File.ReadAllText(historyPath, New Text.UTF8Encoding(encoderShouldEmitUTF8Identifier:=False))
        Xunit.Assert.True(Not persisted.Contains("""Sha256""", StringComparison.Ordinal), "Legacy property was written to new JSON.")
        Dim reopened As New HistoryStore(historyPath, ChatProvider.Gemini)
        Xunit.Assert.True(reopened.Discover(settings, Sub(message As String) Console.WriteLine(message), CancellationToken.None).Count = 2 AndAlso reopened.Jobs.Count = 4, "Repeated scan duplicated history.")
        For Each length As Integer In New Integer() {0, 1, 65535, 65536, 65537, 131072}
            Dim bytes As Byte() = Array.Empty(Of Byte)()
            If length > 0 Then ReDim bytes(length - 1)
            Dim random As New Random(123)
            random.NextBytes(bytes)
            Dim expected As New XxHash128()
            expected.Append(bytes)
            Using stream As New MemoryStream(bytes, False)
                Xunit.Assert.True(HistoryStore.Hash(stream) = "xxh128:" & Convert.ToHexString(expected.GetCurrentHash()), $"Streaming hash mismatch at {length} bytes.")
            End Using
        Next
    End Sub

    ''' <summary>Verifies batch persistence, failure isolation and provider-local backup/reset.</summary>
    ''' <param name="local">Isolated test directory.</param>
    Private Shared Sub BatchAndReset(local As String)
        Dim historyPath As String = Path.Combine(local, "Gemini", "history.json")
        Dim otherPath As String = Path.Combine(local, "ChatGPT", "history.json")
        Dim entries As New List(Of ImageJob)()
        For index As Integer = 1 To 1000
            entries.Add(New ImageJob With {.FilePath = Path.Combine(local, $"{index}.png"), .ContentHash = $"hash-{index}", .Status = JobStatus.Completed, .Attempts = 2})
        Next
        JsonStore.Write(historyPath, entries)
        JsonStore.Write(otherPath, entries)
        Dim settingsPath As String = Path.Combine(local, "Gemini", "settings.json")
        File.WriteAllText(settingsPath, "unchanged settings", New Text.UTF8Encoding(encoderShouldEmitUTF8Identifier:=False))
        Dim store As New HistoryStore(historyPath, ChatProvider.Gemini)
        Dim previous As List(Of ImageJob) = store.Jobs
        Dim selection As List(Of ImageJob) = previous.Take(999).ToList()
        Dim replacements As Dictionary(Of ImageJob, ImageJob) = store.UpdateMany(selection, JobStatus.Pending, "Requeued")
        Xunit.Assert.True(replacements.Count = 999 AndAlso previous(0).Status = JobStatus.Completed, "Batch changed bound records before committing.")
        Xunit.Assert.True(store.Jobs.Take(999).All(Function(job As ImageJob) job.Status = JobStatus.Pending AndAlso job.Attempts = 2), "Selected records were not updated correctly.")
        Xunit.Assert.True(store.Jobs(999).Status = JobStatus.Completed, "Unselected record was modified.")
        Dim saved As String = File.ReadAllText(historyPath, New Text.UTF8Encoding(encoderShouldEmitUTF8Identifier:=False))
        Dim snapshot As List(Of ImageJob) = store.Jobs
        ' Deny staging-file writes to simulate a failed atomic save.
        Using locked As New FileStream(historyPath & ".tmp", FileMode.Create, FileAccess.ReadWrite, FileShare.None)
            Dim failed As Boolean = False
            Try
                store.UpdateMany(snapshot, JobStatus.Rejected, "Must not commit")
            Catch ex As IOException
                failed = True
            End Try
            Xunit.Assert.True(failed, "Expected the locked staging file to prevent persistence.")
            Xunit.Assert.True(Object.ReferenceEquals(snapshot, store.Jobs) AndAlso File.ReadAllText(historyPath, New Text.UTF8Encoding(encoderShouldEmitUTF8Identifier:=False)) = saved, "Failed update changed the existing history.")
        End Using
        File.Delete(historyPath & ".tmp")
        Dim otherBefore As String = File.ReadAllText(otherPath, New Text.UTF8Encoding(encoderShouldEmitUTF8Identifier:=False))
        Dim backup As String = store.Reset()
        Xunit.Assert.True(File.Exists(backup) AndAlso File.ReadAllText(backup, New Text.UTF8Encoding(encoderShouldEmitUTF8Identifier:=False)) = saved, "Reset did not preserve the previous history.")
        Dim reopened As New HistoryStore(historyPath, ChatProvider.Gemini)
        Xunit.Assert.True(store.Jobs.Count = 0 AndAlso reopened.Jobs.Count = 0, "Reset was not persisted.")
        Xunit.Assert.True(File.ReadAllText(otherPath, New Text.UTF8Encoding(encoderShouldEmitUTF8Identifier:=False)) = otherBefore AndAlso File.ReadAllText(settingsPath, New Text.UTF8Encoding(encoderShouldEmitUTF8Identifier:=False)) = "unchanged settings", "Reset affected another provider or settings.")
    End Sub

    ''' <summary>Checks that cancelling an in-flight scan does not publish a partial history.</summary>
    ''' <param name="local">Isolated test directory.</param>
    Private Shared Sub CancelledDiscovery(local As String)
        Dim source As String = Directory.CreateDirectory(Path.Combine(local, "images")).FullName
        File.WriteAllText(Path.Combine(source, "1.png"), "first", New Text.UTF8Encoding(encoderShouldEmitUTF8Identifier:=False))
        File.WriteAllText(Path.Combine(source, "2.png"), "second", New Text.UTF8Encoding(encoderShouldEmitUTF8Identifier:=False))
        Dim historyPath As String = Path.Combine(local, "Gemini", "history.json")
        Dim store As New HistoryStore(historyPath, ChatProvider.Gemini)
        store.Save()
        Dim saved As String = File.ReadAllText(historyPath, New Text.UTF8Encoding(encoderShouldEmitUTF8Identifier:=False))
        Dim settings As New AppSettings With {.SourceDirectory = source, .ProcessedDirectory = "", .IncludeSubdirectories = True}
        Using cancellation As New CancellationTokenSource()
            Dim cancelled As Boolean = False
            Try
                store.Discover(settings, Sub(message As String) cancellation.Cancel(), cancellation.Token)
            Catch ex As OperationCanceledException
                cancelled = True
            End Try
            Xunit.Assert.True(cancelled AndAlso store.Jobs.Count = 0 AndAlso File.ReadAllText(historyPath, New Text.UTF8Encoding(encoderShouldEmitUTF8Identifier:=False)) = saved, "Cancelled scan committed a partial history.")
        End Using
    End Sub
End Class
