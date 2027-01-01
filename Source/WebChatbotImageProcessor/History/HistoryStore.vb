#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " Imports "

Imports System
Imports System.Collections.Generic
Imports System.Linq
Imports System.IO
Imports System.Security.Cryptography
Imports System.IO.Hashing
Imports System.Threading
Imports System.Threading.Tasks

#End Region

#Region " HistoryStore "

''' <summary>Owns one provider's image history, discovery, content fingerprints and atomic persistence operations.</summary>
Friend Class HistoryStore
    ''' <summary>Gets the in-memory collection of persisted image jobs.</summary>
    Public ReadOnly Property Jobs As List(Of ImageJob)
        Get
            Return Me._jobs
        End Get
    End Property

    ''' <summary>The committed in-memory collection of image history records.</summary>
    Private _jobs As List(Of ImageJob)

    ''' <summary>Independent snapshots of the last successfully saved records, keyed by their live instances.</summary>
    Private _committed As Dictionary(Of ImageJob, ImageJob)

    ''' <summary>The JSON file containing this history store's persistent records.</summary>
    Private ReadOnly _filePath As String

    ''' <summary>Initializes a new instance of the <see cref="HistoryStore"/> class.</summary>
    ''' <param name="provider">The selected chatbot provider.</param>
    ''' <remarks>Loads and normalizes the persisted history for the selected provider.</remarks>
    Public Sub New(Optional provider As ChatProvider = ChatProvider.Gemini)
        Me.New(AppPaths.HistoryFor(provider), provider)
    End Sub

    ''' <summary>Initializes a new instance of the <see cref="HistoryStore"/> class.</summary>
    ''' <param name="filePath">The JSON file containing the provider's persistent image history.</param>
    ''' <param name="provider">The chatbot provider whose settings, history or logo are required.</param>
    ''' <remarks>Loads history records from the selected provider's history file, applying compatibility conversions during initialization.</remarks>
    '''
    ''' <exception cref="InvalidDataException"></exception>
    Friend Sub New(filePath As String, provider As ChatProvider)
        Me._filePath = filePath
        Me._jobs = JsonStore.Read(Me._filePath, New List(Of ImageJob)())
        Dim changed As Boolean = False
        For Each job As ImageJob In Me.Jobs
            If job.SequenceResults Is Nothing Then job.SequenceResults = New List(Of PromptStepResult)()
            For Each item As PromptStepResult In job.SequenceResults
                If item Is Nothing Then Throw New InvalidDataException("History contains a null prompt step result.")
                If item.Status = JobStatus.Sending OrElse item.Status = JobStatus.Submitted Then
                    item.Status = JobStatus.Failed
                    item.Detail = "Previous submission or response monitoring did not finish. Review the conversation."
                    item.Updated = DateTimeOffset.Now
                    job.SequenceRequiresReview = True
                    changed = True
                End If
            Next
            If job.Status = JobStatus.Rejected OrElse job.Status = JobStatus.QuotaExceeded OrElse job.Status = JobStatus.NeedsReview Then
                Dim cleaned As String = ResponseClassifier.CleanResponseText(job.Detail)
                Const unknownPrefix As String = "Unrecognized final response: "
                If cleaned.StartsWith(unknownPrefix, StringComparison.Ordinal) Then
                    cleaned = unknownPrefix & ResponseClassifier.CleanResponseText(cleaned.Substring(unknownPrefix.Length))
                End If
                If Not String.Equals(job.Detail, cleaned, StringComparison.Ordinal) Then
                    job.Detail = cleaned
                    changed = True
                End If
            End If
            If job.Status = JobStatus.Sending OrElse job.Status = JobStatus.Submitted OrElse job.Status = JobStatus.NeedsReview Then
                job.Status = JobStatus.Failed
                Const previousPrefix As String = "Full-size download button not found and no recognized refusal. Review the conversation. Response: "
                If job.Detail.StartsWith(previousPrefix, StringComparison.Ordinal) Then
                    Dim responseText As String = ResponseClassifier.CleanResponseText(job.Detail.Substring(previousPrefix.Length))
                    If ResponseClassifier.IsQuota(responseText) Then
                        job.Status = JobStatus.QuotaExceeded
                        job.Detail = responseText
                    ElseIf ResponseClassifier.IsTemporaryError(responseText) Then
                        job.Detail = responseText
                    ElseIf ResponseClassifier.IsRefusal(responseText) Then
                        job.Status = JobStatus.Rejected
                        job.Detail = responseText
                    End If
                ElseIf String.IsNullOrWhiteSpace(job.Detail) Then
                    job.Detail = "Previous processing did not finish."
                End If
                job.Updated = DateTimeOffset.Now
                changed = True
            End If
            If provider = ChatProvider.ChatGPT AndAlso job.Status = JobStatus.Failed AndAlso Not String.IsNullOrEmpty(job.Detail) Then
                Const unverifiedTurnPrefix As String = "Completed ChatGPT turn without a generated image; the user turn could not be verified. Queue stopped. Response: "
                If job.Detail.StartsWith(unverifiedTurnPrefix, StringComparison.Ordinal) Then
                    Dim responseText As String = ResponseClassifier.CleanChatGPTResponseBody(job.Detail.Substring(unverifiedTurnPrefix.Length))
                    If Not String.IsNullOrWhiteSpace(responseText) AndAlso Not ResponseClassifier.IsQuota(responseText) Then
                        If ResponseClassifier.IsTemporaryError(responseText) Then
                            job.Detail = responseText
                            changed = True
                        ElseIf ResponseClassifier.IsRefusal(responseText) Then
                            job.Status = JobStatus.Rejected
                            job.Detail = responseText
                            changed = True
                        End If
                    End If
                End If
            End If
            If job.Status = JobStatus.Failed AndAlso Not String.IsNullOrEmpty(job.Detail) Then
                For Each prefix As String In New String() {
                    "Full-size download button not found and no recognized refusal or temporary error. Response: ",
                    "Full-size download button not found and no recognized refusal. Review the conversation. Response: "}
                    If Not job.Detail.StartsWith(prefix, StringComparison.Ordinal) Then Continue For
                    Dim responseText As String = ResponseClassifier.CleanResponseText(job.Detail.Substring(prefix.Length))
                    If ResponseClassifier.IsTemporaryError(responseText) Then
                        job.Detail = responseText
                        changed = True
                    ElseIf ResponseClassifier.IsContentUnavailable(responseText) AndAlso Not ResponseClassifier.IsQuota(responseText) Then
                        job.Status = JobStatus.Rejected
                        job.Detail = responseText
                        changed = True
                    End If
                    Exit For
                Next
            End If
            If job.Status = JobStatus.Completed AndAlso String.IsNullOrWhiteSpace(job.DownloadPath) AndAlso job.Detail.StartsWith("Generated image detected:", StringComparison.Ordinal) Then
                job.Status = JobStatus.Generated
                job.Detail = "Image generated; not downloaded automatically."
                changed = True
            End If
        Next
        If changed Then
            Me.Save()
        Else
            Me.CaptureCommitted()
        End If
    End Sub

    ''' <summary>Persists the current history to disk.</summary>
    Public Sub Save()
        JsonStore.Write(Me._filePath, Me.Jobs)
        Me.CaptureCommitted()
    End Sub

    ''' <summary>Updates a job state, details and timestamp and persists the history.</summary>
    ''' <param name="job">The image job to update.</param>
    ''' <param name="state">The new processing state.</param>
    ''' <param name="detail">The associated diagnostic text.</param>
    Public Sub Update(job As ImageJob, state As JobStatus, detail As String)
        job.Status = state
        job.Detail = detail
        job.Updated = DateTimeOffset.Now
        Me.Save()
    End Sub

    ' Batch changes are staged on independent records, persisted once, then published.
    ' The UI can keep displaying the previous snapshot while the worker writes JSON.
    ''' <summary>Stages state changes for the selected history records, persists the new snapshot once and publishes it only after saving succeeds.</summary>
    ''' <param name="selected">The history records selected for the batch update.</param>
    ''' <param name="state">The processing state to assign to the selected history records.</param>
    ''' <param name="detail">The diagnostic detail to store with the new history state.</param>
    ''' <param name="clearSequenceState">True to clear previous sequence state when the selected records are returned to Pending.</param>
    ''' <returns>A mapping from the previous records to their committed replacement records.</returns>
    Friend Function UpdateMany(selected As IEnumerable(Of ImageJob), state As JobStatus, detail As String, Optional clearSequenceState As Boolean = True) As Dictionary(Of ImageJob, ImageJob)
        Dim staged As List(Of ImageJob) = Nothing
        Dim replacements As Dictionary(Of ImageJob, ImageJob) = StageUpdates(Me._jobs, selected, state, detail, clearSequenceState, staged)
        If replacements.Count > 0 Then
            JsonStore.Write(Me._filePath, staged)
            Me._jobs = staged
            Me.CaptureCommitted()
        End If
        Return replacements
    End Function

    ''' <summary>Builds a replacement batch without modifying its original records.</summary>
    ''' <param name="records">The current history.</param>
    ''' <param name="selected">Records to change.</param>
    ''' <param name="state">The requested state.</param>
    ''' <param name="detail">The diagnostic detail.</param>
    ''' <param name="clearSequenceState">Whether requeue clears previous sequence state.</param>
    ''' <param name="staged">Receives the staged history list.</param>
    ''' <returns>The replaced live records and their new instances.</returns>
    Private Shared Function StageUpdates(records As List(Of ImageJob), selected As IEnumerable(Of ImageJob), state As JobStatus, detail As String, clearSequenceState As Boolean, ByRef staged As List(Of ImageJob)) As Dictionary(Of ImageJob, ImageJob)
        Dim wanted As New HashSet(Of ImageJob)(selected)
        Dim replacements As New Dictionary(Of ImageJob, ImageJob)()
        staged = New List(Of ImageJob)(records.Count)
        Dim now As DateTimeOffset = DateTimeOffset.Now
        For Each job As ImageJob In records
            Dim current As ImageJob = job
            If wanted.Contains(job) Then
                current = job.Copy()
                current.Status = state
                current.Detail = detail
                current.Updated = now
                If state = JobStatus.Pending AndAlso clearSequenceState Then
                    current.SequenceRequiresReview = False
                    If current.SequenceResults.Count > 0 Then
                        current.SequenceResults.Clear()
                        current.DownloadPath = ""
                    End If
                End If
                replacements.Add(job, current)
            End If
            staged.Add(current)
        Next
        Return replacements
    End Function

    ''' <summary>Refreshes the independent committed snapshots after synchronous initialization, discovery or persistence.</summary>
    Private Sub CaptureCommitted()
        Me._committed = Me._jobs.ToDictionary(Function(job As ImageJob) job, Function(job As ImageJob) job.Copy())
    End Sub

    ''' <summary>Writes an isolated history snapshot off the UI thread, then publishes the committed snapshot on the caller's context.</summary>
    ''' <param name="records">The live records that will remain in the history.</param>
    ''' <param name="changes">New committed copies for changed records.</param>
    ''' <param name="backup">Whether to back up the previous history before writing.</param>
    ''' <returns>A task that completes after persistence.</returns>
    ''' <remarks>The caller serializes all history writers. Unchanged records use their last committed copies, not mutable in-flight queue data.</remarks>
    Private Async Function CommitAsync(records As List(Of ImageJob), changes As Dictionary(Of ImageJob, ImageJob), Optional backup As Boolean = False) As Task
        Dim committed As New Dictionary(Of ImageJob, ImageJob)(records.Count)
        Dim snapshot As New List(Of ImageJob)(records.Count)
        For Each job As ImageJob In records
            Dim saved As ImageJob = Nothing
            If Not changes.TryGetValue(job, saved) Then saved = Me._committed(job)
            committed.Add(job, saved)
            snapshot.Add(saved)
        Next
        Await Task.Run(Sub()
                           If backup Then Me.CreateBackup()
                           JsonStore.Write(Me._filePath, snapshot)
                       End Sub).ConfigureAwait(True)
        Me._committed = committed
        Me._jobs = records
    End Function

    ''' <summary>Persists one queue record without serializing mutable live records on a worker.</summary>
    ''' <param name="job">The reserved live queue record.</param>
    ''' <param name="state">The new processing state.</param>
    ''' <param name="detail">The diagnostic detail.</param>
    ''' <returns>A task that completes after the update is committed.</returns>
    ''' <exception cref="InvalidOperationException">The job no longer belongs to this history.</exception>
    Friend Async Function UpdateAsync(job As ImageJob, state As JobStatus, detail As String) As Task
        If Not Me._committed.ContainsKey(job) Then Throw New InvalidOperationException("The queue job no longer belongs to this history.")
        Dim saved As ImageJob = job.Copy()
        saved.Status = state
        saved.Detail = detail
        saved.Updated = DateTimeOffset.Now
        Dim changes As New Dictionary(Of ImageJob, ImageJob) From {{job, saved}}
        Await Me.CommitAsync(Me._jobs, changes).ConfigureAwait(True)
        job.Status = saved.Status
        job.Detail = saved.Detail
        job.Updated = saved.Updated
    End Function

    ''' <summary>Commits a manual status batch immediately, retaining the live instances of unrelated queue jobs.</summary>
    ''' <param name="selected">The selected live records.</param>
    ''' <param name="state">The requested state.</param>
    ''' <param name="detail">The diagnostic detail.</param>
    ''' <returns>The mapping of old records to their committed replacements.</returns>
    Friend Async Function UpdateManyAsync(selected As IEnumerable(Of ImageJob), state As JobStatus, detail As String) As Task(Of Dictionary(Of ImageJob, ImageJob))
        Dim staged As List(Of ImageJob) = Nothing
        Dim replacements As Dictionary(Of ImageJob, ImageJob) = StageUpdates(Me._jobs, selected, state, detail, True, staged)
        If replacements.Count > 0 Then
            Dim changes As Dictionary(Of ImageJob, ImageJob) = replacements.Values.ToDictionary(Function(job As ImageJob) job, Function(job As ImageJob) job.Copy())
            Await Me.CommitAsync(staged, changes).ConfigureAwait(True)
        End If
        Return replacements
    End Function

    ''' <summary>Removes selected history records only, retaining the previous history in a backup.</summary>
    ''' <param name="selected">The selected live history records to remove.</param>
    ''' <returns>The records actually removed after a successful commit.</returns>
    Friend Async Function RemoveManyAsync(selected As IEnumerable(Of ImageJob)) As Task(Of List(Of ImageJob))
        Dim wanted As New HashSet(Of ImageJob)(selected)
        Dim removed As New List(Of ImageJob)()
        Dim staged As New List(Of ImageJob)(Me._jobs.Count)
        For Each job As ImageJob In Me._jobs
            If wanted.Contains(job) Then
                removed.Add(job)
            Else
                staged.Add(job)
            End If
        Next
        If removed.Count > 0 Then Await Me.CommitAsync(staged, New Dictionary(Of ImageJob, ImageJob)(), backup:=True).ConfigureAwait(True)
        Return removed
    End Function

    ' Keep a separate backup before replacing only this provider's history.
    ''' <summary>Creates a backup of the existing provider history before replacing it with an empty committed history.</summary>
    ''' <returns>The path of the history backup, or Nothing if the history file did not exist.</returns>
    Friend Function Reset() As String
        Dim backup As String = Me.CreateBackup()
        Dim empty As New List(Of ImageJob)()
        JsonStore.Write(Me._filePath, empty)
        Me._jobs = empty
        Me.CaptureCommitted()
        Return backup
    End Function

    ''' <summary>Backs up the current provider history before a destructive history-only change.</summary>
    ''' <returns>The backup path, or Nothing when no history file exists.</returns>
    Private Function CreateBackup() As String
        Dim backup As String = Nothing
        If File.Exists(Me._filePath) Then
            Dim folder As String = Path.Combine(Path.GetDirectoryName(Me._filePath), "backups")
            Directory.CreateDirectory(folder)
            backup = Path.Combine(folder, $"history-{Date.UtcNow:yyyyMMdd-HHmmssfff}-{Guid.NewGuid():N}.json")
            File.Copy(Me._filePath, backup, False)
        End If
        Return backup
    End Function

    ''' <summary>Computes the XXH3-128 content fingerprint of a file.</summary>
    ''' <param name="filePath">The path of the file.</param>
    ''' <param name="token">Cancellation token checked during reading.</param>
    ''' <returns>The XXH3-128 fingerprint prefixed with xxh128:.</returns>
    Public Shared Function Hash(filePath As String, Optional token As CancellationToken = Nothing) As String
        Using stream As New FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, FileOptions.SequentialScan)
            Return Hash(stream, token)
        End Using
    End Function

    ''' <summary>Computes the XXH3-128 content fingerprint of a stream.</summary>
    ''' <param name="stream">The stream containing the data to hash.</param>
    ''' <param name="token">Cancellation token checked during reading.</param>
    ''' <returns>The XXH3-128 fingerprint prefixed with xxh128:.</returns>
    Public Shared Function Hash(stream As Stream, Optional token As CancellationToken = Nothing) As String
        Dim unused As String = Nothing
        Return HashContent(stream, False, unused, token)
    End Function

    ''' <summary>Verifies a source stream against its recorded current or legacy content fingerprint.</summary>
    ''' <param name="stream">The readable source stream.</param>
    ''' <param name="expected">The fingerprint stored in history.</param>
    ''' <param name="token">The operation cancellation token.</param>
    ''' <returns>True when the content matches the historical record.</returns>
    Friend Shared Function MatchesFingerprint(stream As Stream, expected As String, token As CancellationToken) As Boolean
        Dim legacyDigest As String = Nothing
        Dim needsLegacy As Boolean = IsLegacyHash(expected)
        Dim digest As String = HashContent(stream, needsLegacy, legacyDigest, token)
        Return String.Equals(expected, If(needsLegacy, legacyDigest, digest), StringComparison.OrdinalIgnoreCase)
    End Function

    ''' <summary>Verifies a source file against its recorded content fingerprint.</summary>
    ''' <param name="filePath">The source or archive path.</param>
    ''' <param name="expected">The fingerprint stored in history.</param>
    ''' <param name="token">The operation cancellation token.</param>
    ''' <returns>True when the content matches the historical record.</returns>
    Friend Shared Function MatchesFingerprint(filePath As String, expected As String, token As CancellationToken) As Boolean
        Using stream As New FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, FileOptions.SequentialScan)
            Return MatchesFingerprint(stream, expected, token)
        End Using
    End Function

    ''' <summary>Identifies an unversioned SHA-256 digest that requires legacy history matching.</summary>
    ''' <param name="value">The stored content fingerprint to classify.</param>
    ''' <returns>True if the value is a legacy SHA-256 fingerprint; otherwise, False.</returns>
    Private Shared Function IsLegacyHash(value As String) As Boolean
        Return value IsNot Nothing AndAlso value.Length = 64 AndAlso value.All(Function(c As Char) Uri.IsHexDigit(c))
    End Function

    ''' <summary>Streams the input through XXH3-128, optionally calculating a legacy SHA-256 digest during the same read.</summary>
    ''' <param name="stream">The readable stream positioned at the content to hash.</param>
    ''' <param name="includeLegacy">True to calculate the legacy SHA-256 digest in addition to the current fingerprint.</param>
    ''' <param name="legacyDigest">Receives the legacy SHA-256 digest when requested; otherwise, Nothing.</param>
    ''' <param name="token">The cancellation token used to observe a request to stop the operation.</param>
    ''' <returns>The version-prefixed XXH3-128 content fingerprint.</returns>
    '''
    ''' <exception cref="OperationCanceledException">Cancellation has been requested.</exception>
    Private Shared Function HashContent(stream As Stream, includeLegacy As Boolean, ByRef legacyDigest As String, token As CancellationToken) As String
        Dim algorithm As New XxHash128()
        Using legacy As IncrementalHash = If(includeLegacy, IncrementalHash.CreateHash(HashAlgorithmName.SHA256), Nothing)
            Dim buffer(65535) As Byte
            Do
                token.ThrowIfCancellationRequested()
                Dim count As Integer = stream.Read(buffer, 0, buffer.Length)
                If count = 0 Then Exit Do
                If legacy IsNot Nothing Then legacy.AppendData(buffer, 0, count)
                If count = buffer.Length Then
                    algorithm.Append(buffer)
                Else
                    Dim tail(count - 1) As Byte
                    Global.System.Buffer.BlockCopy(buffer, 0, tail, 0, count)
                    algorithm.Append(tail)
                End If
            Loop
            token.ThrowIfCancellationRequested()
            legacyDigest = If(legacy Is Nothing, Nothing, Convert.ToHexString(legacy.GetHashAndReset()))
            Return "xxh128:" & Convert.ToHexString(algorithm.GetCurrentHash())
        End Using
    End Function

    ''' <summary>Indexes a validated nonempty path for a record whose legacy fingerprint may need migration.</summary>
    ''' <param name="index">The dictionary mapping candidate file paths to records with legacy fingerprints.</param>
    ''' <param name="filePath">The nonempty original or archived path to index for legacy fingerprint matching.</param>
    ''' <param name="job">The history record associated with the source image.</param>
    '''
    ''' <exception cref="ArgumentException">The candidate file path is empty or consists only of whitespace.</exception>
    ''' <exception cref="ArgumentNullException">The candidate file path is Nothing.</exception>
    Private Shared Sub AddLegacyCandidate(index As Dictionary(Of String, List(Of ImageJob)), filePath As String, job As ImageJob)
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath)
        Dim candidates As List(Of ImageJob) = Nothing
        If Not index.TryGetValue(filePath, candidates) Then
            candidates = New List(Of ImageJob)()
            index.Add(filePath, candidates)
        End If
        If Not candidates.Contains(job) Then candidates.Add(job)
    End Sub

    ''' <summary>Adds a history record and its archived path to the discovery indexes.</summary>
    ''' <param name="job">The history record associated with the source image.</param>
    ''' <param name="map">The history index keyed by original path and content fingerprint.</param>
    ''' <param name="archived">The set of archived path and fingerprint keys used to exclude moved originals from discovery.</param>
    Private Shared Sub IndexJob(job As ImageJob, map As Dictionary(Of String, ImageJob), archived As HashSet(Of String))
        map(job.FilePath & "|" & job.ContentHash) = job
        If Not String.IsNullOrWhiteSpace(job.MovedPath) Then archived.Add(job.MovedPath & "|" & job.ContentHash)
    End Sub

    ''' <summary>Checks whether a historical original belongs to the configured source collection.</summary>
    ''' <param name="filePath">The original source path recorded in history.</param>
    ''' <param name="sourceDirectory">The normalized source directory.</param>
    ''' <param name="includeSubdirectories">Whether nested originals are included.</param>
    ''' <returns>True when the original path is within the current scan scope.</returns>
    Private Shared Function IsInSourceScope(filePath As String, sourceDirectory As String, includeSubdirectories As Boolean) As Boolean
        If String.IsNullOrWhiteSpace(filePath) OrElse Not Path.IsPathFullyQualified(filePath) Then Return False
        Dim relative As String = Path.GetRelativePath(sourceDirectory, filePath)
        If Path.IsPathRooted(relative) OrElse String.Equals(relative, ".", StringComparison.Ordinal) OrElse
            String.Equals(relative, "..", StringComparison.Ordinal) OrElse
            relative.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal) Then Return False
        Return includeSubdirectories OrElse String.IsNullOrEmpty(Path.GetDirectoryName(relative))
    End Function

    ''' <summary>Returns the configured archive prefix when it is nested inside the source folder.</summary>
    ''' <param name="settings">The active provider settings.</param>
    ''' <returns>The archive prefix, or an empty string when no exclusion is needed.</returns>
    Private Shared Function GetArchivePrefix(settings As AppSettings) As String
        If Not String.IsNullOrWhiteSpace(settings.ProcessedDirectory) AndAlso Path.IsPathFullyQualified(settings.ProcessedDirectory) Then
            Try
                Dim archive As String = Path.GetFullPath(settings.ProcessedDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                Dim source As String = Path.GetFullPath(settings.SourceDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                If archive.StartsWith(source & Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) Then Return archive & Path.DirectorySeparatorChar
            Catch ex As ArgumentException When Not settings.MoveOriginals
                ' An unused folder setting must not prevent scanning.
            Catch ex As NotSupportedException When Not settings.MoveOriginals
                ' An unused folder setting must not prevent scanning.
            End Try
        End If
        Return ""
    End Function

    ''' <summary>Returns existing history records in the configured source scope without discovering, hashing or saving files.</summary>
    ''' <param name="settings">The selected source folder, recursion and archive settings.</param>
    ''' <param name="token">The operation cancellation token.</param>
    ''' <returns>The live committed history records, including explicitly requeued archived originals.</returns>
    Friend Function GetSourceJobs(settings As AppSettings, token As CancellationToken) As List(Of ImageJob)
        token.ThrowIfCancellationRequested()
        Dim sourceDirectory As String = Path.GetFullPath(settings.SourceDirectory)
        Dim archivePrefix As String = GetArchivePrefix(settings)
        Dim archived As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
        For Each job As ImageJob In Me._jobs
            token.ThrowIfCancellationRequested()
            If Not String.IsNullOrWhiteSpace(job.MovedPath) Then archived.Add(job.MovedPath & "|" & job.ContentHash)
        Next
        Dim result As New List(Of ImageJob)()
        For Each job As ImageJob In Me._jobs
            token.ThrowIfCancellationRequested()
            If Not IsInSourceScope(job.FilePath, sourceDirectory, settings.IncludeSubdirectories) Then Continue For
            If String.IsNullOrWhiteSpace(job.MovedPath) Then
                Dim original As String = Path.GetFullPath(job.FilePath)
                If archivePrefix.Length > 0 AndAlso original.StartsWith(archivePrefix, StringComparison.OrdinalIgnoreCase) Then Continue For
                If archived.Contains(original & "|" & job.ContentHash) Then Continue For
            End If
            result.Add(job)
        Next
        token.ThrowIfCancellationRequested()
        Return result
    End Function

    ''' <summary>Returns the eligible jobs in Windows natural order using their original paths.</summary>
    ''' <param name="jobs">The committed jobs in the current source collection.</param>
    ''' <param name="autoDownload">Whether automatic downloading is enabled.</param>
    ''' <param name="retryFailedJobs">Whether to include failed jobs that do not require sequence review.</param>
    ''' <returns>The naturally ordered processing queue.</returns>
    Friend Shared Function GetQueueJobs(jobs As IEnumerable(Of ImageJob), autoDownload As Boolean, Optional retryFailedJobs As Boolean = False) As List(Of ImageJob)
        Return jobs.Where(Function(job As ImageJob) job.IsQueueEligible(autoDownload, retryFailedJobs)).OrderBy(Function(job As ImageJob) job.FilePath, WindowsNaturalComparer.Instance).ToList()
    End Function

    ''' <summary>Verifies the archived source of an eligible historical record and upgrades its legacy fingerprint when necessary.</summary>
    ''' <param name="job">The staged historical record to verify.</param>
    ''' <param name="report">The callback receiving diagnostic messages.</param>
    ''' <param name="token">The cancellation token for hashing the archived source.</param>
    ''' <returns>True when the archived file exists and matches the recorded fingerprint.</returns>
    Private Shared Function VerifyArchivedSource(job As ImageJob, report As Action(Of String), token As CancellationToken) As Boolean
        Dim digest As String
        Dim legacyDigest As String = Nothing
        Dim needsLegacy As Boolean = IsLegacyHash(job.ContentHash)
        Try
            Using stream As New FileStream(job.MovedPath, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, FileOptions.SequentialScan)
                digest = HashContent(stream, needsLegacy, legacyDigest, token)
            End Using
        Catch ex As IOException
            report($"SKIPPED: {job.FilePath} — Archived source unavailable: {job.MovedPath} — {ex.Message}")
            Return False
        Catch ex As UnauthorizedAccessException
            report($"SKIPPED: {job.FilePath} — Archived source inaccessible: {job.MovedPath} — {ex.Message}")
            Return False
        End Try
        If Not String.Equals(job.ContentHash, If(needsLegacy, legacyDigest, digest), StringComparison.OrdinalIgnoreCase) Then
            report($"SKIPPED: {job.FilePath} — Archived source fingerprint has changed: {job.MovedPath}")
            Return False
        End If
        job.ContentHash = digest
        Return True
    End Function

    ''' <summary>Scans and hashes images, committing history only after successful discovery.</summary>
    ''' <param name="settings">The settings for the selected provider.</param>
    ''' <param name="report">The callback that receives diagnostic messages.</param>
    ''' <param name="token">The cancellation token for the operation.</param>
    ''' <returns>The discovered image jobs for the current source collection.</returns>
    '''
    ''' <exception cref="OperationCanceledException">Cancellation has been requested.</exception>
    Public Function Discover(settings As AppSettings, report As Action(Of String), token As CancellationToken) As List(Of ImageJob)
        Dim extensions As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase) From {".jpg", ".jpeg", ".png", ".webp", ".bmp", ".gif", ".avif", ".heic", ".heif"}
        Dim options As New EnumerationOptions With {.RecurseSubdirectories = False, .IgnoreInaccessible = False, .AttributesToSkip = FileAttributes.ReparsePoint}
        Dim map As New Dictionary(Of String, ImageJob)(StringComparer.OrdinalIgnoreCase)
        Dim archived As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
        Dim legacyIndex As New Dictionary(Of String, List(Of ImageJob))(StringComparer.OrdinalIgnoreCase)
        Dim staged As New List(Of ImageJob)(Me._jobs.Count)
        For Each oldJob As ImageJob In Me._jobs
            token.ThrowIfCancellationRequested()
            Dim job As ImageJob = oldJob.Copy()
            staged.Add(job)
            IndexJob(job, map, archived)
            If IsLegacyHash(job.ContentHash) Then
                If Not String.IsNullOrWhiteSpace(job.FilePath) Then AddLegacyCandidate(legacyIndex, job.FilePath, job)
                If Not String.IsNullOrWhiteSpace(job.MovedPath) Then AddLegacyCandidate(legacyIndex, job.MovedPath, job)
            End If
        Next
        Dim result As New List(Of ImageJob)()
        Dim archivePrefix As String = GetArchivePrefix(settings)
        ' Do not use OrderBy on the enumerator: it buffers the entire tree before
        ' yielding the first file, preventing timely cancellation during discovery.
        Dim files As New List(Of String)()
        Dim folders As New Stack(Of DirectoryInfo)()
        folders.Push(New DirectoryInfo(settings.SourceDirectory))
        Dim lastReport As Diagnostics.Stopwatch = Diagnostics.Stopwatch.StartNew()
        While folders.Count > 0
            token.ThrowIfCancellationRequested()
            Dim folder As DirectoryInfo = folders.Pop()
            For Each entry As FileSystemInfo In folder.EnumerateFileSystemInfos("*", options)
#If DEBUG Then
                Thread.CurrentThread.Join(0) ' Pumps pending messages to prevent ContextSwitchDeadlock during long-running file system enumerations.
#End If
                token.ThrowIfCancellationRequested()
                If archivePrefix.Length > 0 AndAlso (entry.FullName & Path.DirectorySeparatorChar).StartsWith(archivePrefix, StringComparison.OrdinalIgnoreCase) Then Continue For
                If TypeOf entry Is DirectoryInfo Then
                    If settings.IncludeSubdirectories Then folders.Push(DirectCast(entry, DirectoryInfo))
                ElseIf extensions.Contains(entry.Extension) Then
                    files.Add(entry.FullName)
                End If
                If lastReport.ElapsedMilliseconds >= 500 Then
                    report($"Scanning folders: {DisplayFormatting.Number(files.Count)} image(s) found…")
                    lastReport.Restart()
                End If
            Next
        End While
        token.ThrowIfCancellationRequested()
        files.Sort(WindowsNaturalComparer.Instance)
        Dim processed As Integer = 0
        lastReport.Restart()
        For Each filePath As String In files
            token.ThrowIfCancellationRequested()
            processed += 1
            If lastReport.ElapsedMilliseconds >= 500 OrElse processed = files.Count Then
                report($"Scanning images: {DisplayFormatting.Number(processed)} / {DisplayFormatting.Number(files.Count)}")
                lastReport.Restart()
            End If
            Dim digest As String
            Dim legacyDigest As String = Nothing
            Dim candidates As List(Of ImageJob) = Nothing
            Dim needsLegacy As Boolean = legacyIndex.TryGetValue(filePath, candidates) AndAlso candidates.Exists(Function(item As ImageJob) IsLegacyHash(item.ContentHash))
            Try
                Using stream As New FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, FileOptions.SequentialScan)
                    digest = HashContent(stream, needsLegacy, legacyDigest, token)
                End Using
            Catch ex As IOException
                report($"Skipped unreadable or missing file: {filePath} — {ex.Message}")
                Continue For
            Catch ex As UnauthorizedAccessException
                report($"Skipped inaccessible file: {filePath} — {ex.Message}")
                Continue For
            End Try
            If needsLegacy Then
                For Each candidate As ImageJob In candidates
                    If String.Equals(candidate.ContentHash, legacyDigest, StringComparison.OrdinalIgnoreCase) Then
                        candidate.ContentHash = digest
                        IndexJob(candidate, map, archived)
                    End If
                Next
            End If
            Dim key As String = filePath & "|" & digest
            If archived.Contains(Path.GetFullPath(filePath) & "|" & digest) Then Continue For
            Dim job As ImageJob = Nothing
            If Not map.TryGetValue(key, job) Then
                job = New ImageJob With {.FilePath = filePath, .ContentHash = digest}
                staged.Add(job)
                map.Add(key, job)
            End If
            ' Archived jobs are reconciled below using their recorded archive, not a
            ' replacement file that happens to occupy the original path.
            If String.IsNullOrWhiteSpace(job.MovedPath) OrElse
                (job.Status <> JobStatus.QuotaExceeded AndAlso Not job.IsQueueEligible(settings.AutoDownload, settings.RetryFailedJobsOnQueueStart)) Then result.Add(job)
        Next
        ' An explicit requeue must remain discoverable even when its original was
        ' moved into an excluded archive (including with recursion disabled).
        Dim sourceDirectory As String = Path.GetFullPath(settings.SourceDirectory)
        For Each job As ImageJob In staged
            token.ThrowIfCancellationRequested()
            If String.IsNullOrWhiteSpace(job.MovedPath) OrElse
                (job.Status <> JobStatus.QuotaExceeded AndAlso Not job.IsQueueEligible(settings.AutoDownload, settings.RetryFailedJobsOnQueueStart)) OrElse
                Not IsInSourceScope(job.FilePath, sourceDirectory, settings.IncludeSubdirectories) Then Continue For
            If VerifyArchivedSource(job, report, token) Then result.Add(job)
        Next
        result = result.OrderBy(Function(job As ImageJob) job.FilePath, WindowsNaturalComparer.Instance).ToList()
        token.ThrowIfCancellationRequested()
        ' Atomic replacement is a commit point: do not cancel halfway through it.
        JsonStore.Write(Me._filePath, staged)
        Me._jobs = staged
        Me.CaptureCommitted()
        Return result
    End Function
End Class

#End Region
