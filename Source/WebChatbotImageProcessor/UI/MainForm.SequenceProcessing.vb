#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " Imports "

Imports System
Imports System.Collections.Generic
Imports System.IO
Imports System.Runtime.ExceptionServices
Imports System.Threading
Imports System.Threading.Tasks

#End Region

#Region " MainForm "

''' <summary>Coordinates multi-prompt jobs and their persistent stage outcomes.</summary>
Partial Public Class MainForm
    ''' <summary>Returns the cancellation status appropriate to the active queue mode.</summary>
    ''' <returns>The user-facing cancellation status.</returns>
    Private Function CancelledQueueStatus() As String
        If Me._scanActive Then Return "Scan cancelled."
        If Me._settings IsNot Nothing AndAlso PromptSequenceSettings.IsSequentialEnabled(Me._settings) AndAlso Me._settings.PromptSequence IsNot Nothing AndAlso Me._settings.PromptSequence.Count > 1 Then
            Return "Stopped. Review interrupted sequences in History before requeueing."
        End If
        Return If(Me._settings IsNot Nothing AndAlso Me._settings.RetryFailedJobsOnQueueStart, "Stopped. Failed jobs can be retried when you start the queue again.", "Stopped. Requeue failed jobs in History before restarting them.")
    End Function

    ''' <summary>Processes multi-step jobs without mixing the context of different source images.</summary>
    ''' <param name="pending">The eligible history jobs admitted to this run.</param>
    ''' <param name="steps">The validated immutable-for-this-run prompt snapshot.</param>
    ''' <param name="token">The operation cancellation token.</param>
    ''' <returns>A task that completes when processing stops.</returns>
    Private Async Function RunPromptSequencesAsync(pending As List(Of ImageJob), steps As IReadOnlyList(Of PromptStep), token As CancellationToken) As Task
        For index As Integer = 0 To pending.Count - 1
            token.ThrowIfCancellationRequested()
            Await Me.WaitForManualHistoryAsync().ConfigureAwait(True)
            token.ThrowIfCancellationRequested()
            Dim job As ImageJob = pending(index)
            If job Is Nothing OrElse Not job.IsQueueEligible(Me._settings.AutoDownload, Me._settings.RetryFailedJobsOnQueueStart) Then Continue For
            Me._activeHistoryJobKey = JobKey(job)
            Me.UpdateHistoryActions()
            If Not Await Me.VerifyQueuedSourceAsync(job, token).ConfigureAwait(True) Then Continue For
            If job.Status = JobStatus.MovePending Then
                If Not HasSavedDownload(job) OrElse Not SequenceDownloadsAvailable(job) Then
                    job.SequenceRequiresReview = job.SequenceResults IsNot Nothing AndAlso job.SequenceResults.Count > 0
                    Await Me.PersistHistoryJobAsync(job, JobStatus.Failed, "A recorded download is missing. Review before processing again.").ConfigureAwait(True)
                    Me.RefreshHistory()
                    Continue For
                End If
                If job.RequiresOriginalMove(Me._settings.MoveOriginals) AndAlso Not Await Me.TryMoveOriginalAsync(job, token).ConfigureAwait(True) Then Return
                Await Me.PersistHistoryJobAsync(job, JobStatus.Completed, "Downloaded.").ConfigureAwait(True)
                Me.RefreshHistory()
                Continue For
            End If
            If job.RequiresOriginalMove(Me._settings.MoveOriginals) Then
                Dim target As String = Path.Combine(Path.GetFullPath(Me._settings.ProcessedDirectory), job.FileName)
                If File.Exists(target) OrElse Directory.Exists(target) Then
                    Await Me.PersistHistoryJobAsync(job, JobStatus.Failed, $"Cannot move original: destination already exists: {target}").ConfigureAwait(True)
                    Me.Log($"ERROR: {job.Detail}")
                    Me._status.Text = $"Queue stopped: {job.Detail}"
                    Return
                End If
            End If
            Me.ShowProcessingPreview(job)
            Await Me._web.OpenAsync(Me._settings, token).ConfigureAwait(True)
            Await Me.NewConversationAsync(token).ConfigureAwait(True)
            If Not Await Me.ProcessPromptSequenceAsync(job, steps, token).ConfigureAwait(True) Then Return
            If job IsNot pending(pending.Count - 1) Then Await Task.Delay(Me._settings.InterRequestDelayMilliseconds, token).ConfigureAwait(True)
        Next
        Me._status.Text = If(Me._web.IsOpen, "Queue completed. Chrome remains open for manual downloads.", "Queue completed.")
        Me.Log(Me._status.Text)
    End Function

    ''' <summary>Verifies that previously recorded step downloads still exist and are nonempty.</summary>
    ''' <param name="job">The history record being finalized.</param>
    ''' <returns>True when all recorded downloads remain available.</returns>
    Private Shared Function SequenceDownloadsAvailable(job As ImageJob) As Boolean
        If job.SequenceResults Is Nothing Then Return True
        For Each item As PromptStepResult In job.SequenceResults
            If item Is Nothing Then Return False
            If item.Status = JobStatus.Completed Then
                If String.IsNullOrWhiteSpace(item.DownloadPath) OrElse Not File.Exists(item.DownloadPath) OrElse New FileInfo(item.DownloadPath).Length = 0 Then Return False
            End If
        Next
        Return True
    End Function

    ''' <summary>Runs a complete sequence in a single conversation, recording every stage before submission and after verification.</summary>
    ''' <param name="job">The source image job.</param>
    ''' <param name="steps">The ordered generation instructions.</param>
    ''' <param name="token">The operation cancellation token.</param>
    ''' <returns>True to continue with the next source; False when the queue must stop.</returns>
    Private Async Function ProcessPromptSequenceAsync(job As ImageJob, steps As IReadOnlyList(Of PromptStep), token As CancellationToken) As Task(Of Boolean)
        job.SequenceResults = New List(Of PromptStepResult)(steps.Count)
        For index As Integer = 0 To steps.Count - 1
            job.SequenceResults.Add(New PromptStepResult With {.StepNumber = index + 1, .Name = If(steps(index).Name, "")})
        Next
        job.DownloadPath = ""
        job.SequenceRequiresReview = False
        job.ConversationUrl = ""
        Await Me.PersistHistoryJobAsync(job, JobStatus.Pending, "Preparing prompt sequence.").ConfigureAwait(True)
        Me.RefreshHistory()
        Dim conversation As String = ""
        Dim retries As Integer = 0
        For index As Integer = 0 To steps.Count - 1
            Dim item As PromptStep = steps(index)
            Dim stage As PromptStepResult = job.SequenceResults(index)
            Dim label As String = $"Prompt {DisplayFormatting.Number(index + 1)}/{DisplayFormatting.Number(steps.Count)}"
            Dim stageError As ExceptionDispatchInfo = Nothing
            Try
                Do
                    token.ThrowIfCancellationRequested()
                    If conversation.Length > 0 AndAlso Not String.Equals(conversation, Me._web.CurrentUrl, StringComparison.Ordinal) Then
                        Throw New InvalidOperationException("The sequence conversation changed. No additional request was sent.")
                    End If
                    If Await Me._web.CheckQuotaAsync().ConfigureAwait(True) Then
                        Await Me.StoreSequenceStageAsync(job, stage, JobStatus.QuotaExceeded, JobStatus.QuotaExceeded, "Visible quota message before preparation.").ConfigureAwait(True)
                        Await Me.WaitForQuotaRetryAsync(token).ConfigureAwait(True)
                        If index = 0 Then
                            Await Me.NewConversationAsync(token).ConfigureAwait(True)
                        Else
                            ' No prompt is outstanding here. Retain the same verified conversation.
                            Me._forceNewConversation = False
                        End If
                        Continue Do
                    End If
                    If Me._imageRequests >= Me._settings.MaxImagesPerConversation Then Throw New InvalidOperationException("The conversation request limit was reached during a prompt sequence.")
                    Me.Log($"{label}: preparing {job.FileName}.")
                    Me._status.Text = $"{label} — {job.FileName}"
                    Dim previousAttempts As Integer = stage.Attempts
                    Dim result As GenerationResult = Await Me.SubmitSequenceTurnAsync(job, stage, item.Prompt, index = 0 OrElse item.ReattachOriginalImage, False, token).ConfigureAwait(True)
                    If result.State = JobStatus.QuotaExceeded AndAlso stage.Attempts = previousAttempts AndAlso index = 0 Then
                        ' Only a known pre-submit quota check permits a fresh first attempt.
                        Await Me.StoreSequenceStageAsync(job, stage, JobStatus.QuotaExceeded, JobStatus.QuotaExceeded, result.Detail).ConfigureAwait(True)
                        Await Me.WaitForQuotaRetryAsync(token).ConfigureAwait(True)
                        Await Me.NewConversationAsync(token).ConfigureAwait(True)
                        Continue Do
                    End If
                    If conversation.Length = 0 AndAlso result.Response IsNot Nothing Then
                        conversation = Me._web.CurrentUrl
                        If Not Me._settings.IsProviderUrl(conversation) Then Throw New InvalidOperationException("The response conversation could not be verified.")
                    End If
                    If conversation.Length > 0 AndAlso Not String.Equals(conversation, Me._web.CurrentUrl, StringComparison.Ordinal) Then Throw New InvalidOperationException("The sequence conversation changed while monitoring the response.")
                    Me.Log($"{label} {ResultLabel(result)}: {job.FileName} — {result.Detail}")
                    If result.State = JobStatus.Rejected AndAlso Not stage.FollowUpUsed Then
                        Dim skipReason As String = result.FollowUpSkipReason(item.FollowUpDraftEnabled, item.FollowUpReattachImage, item.ManualFollowUpDraft)
                        If skipReason.Length = 0 AndAlso conversation.Length > 0 Then
                            stage.FollowUpUsed = True
                            Await Me.StoreSequenceStageAsync(job, stage, JobStatus.Rejected, JobStatus.Submitted, result.Detail).ConfigureAwait(True)
                            Await Task.Delay(Me._settings.InterRequestDelayMilliseconds, token).ConfigureAwait(True)
                            If Not String.Equals(conversation, Me._web.CurrentUrl, StringComparison.Ordinal) Then Throw New InvalidOperationException("The sequence conversation changed before the follow-up.")
                            If Await Me._web.CheckQuotaAsync().ConfigureAwait(True) Then
                                Await Me.StoreSequenceStageAsync(job, stage, JobStatus.Rejected, JobStatus.Rejected, "Quota unavailable before follow-up. Sequence ended.").ConfigureAwait(True)
                                Return False
                            End If
                            result = Await Me.SubmitSequenceTurnAsync(job, stage, item.ManualFollowUpDraft.Trim(), item.FollowUpReattachImage, True, token).ConfigureAwait(True)
                            If Not String.Equals(conversation, Me._web.CurrentUrl, StringComparison.Ordinal) Then Throw New InvalidOperationException("The sequence conversation changed while monitoring the follow-up.")
                            Me.Log($"{label} FOLLOW-UP {ResultLabel(result)}: {job.FileName} — {result.Detail}")
                        ElseIf item.FollowUpDraftEnabled Then
                            Me.Log($"{label} FOLLOW-UP skipped: {If(skipReason.Length > 0, skipReason, "conversation not verified.")}")
                        End If
                    End If
                    Select Case result.State
                        Case JobStatus.Completed
                            If conversation.Length = 0 OrElse result.Response Is Nothing Then Throw New InvalidOperationException("The generated step response could not be verified.")
                            Await Me.StoreSequenceStageAsync(job, stage, JobStatus.Generated, JobStatus.Submitted, "Image generated.").ConfigureAwait(True)
                            If PromptSequencePolicy.ShouldDownload(Me._settings.AutoDownload, Me._settings.DownloadIntermediateImages, index, steps.Count) Then
                                Dim downloadName As String = PromptSequencePolicy.DownloadName(job.FilePath, Me._provider, index + 1)
                                stage.DownloadPath = Await Me._web.DownloadFullSizeAsync(result.Response, downloadName, token).ConfigureAwait(True)
                                job.DownloadPath = stage.DownloadPath
                                If Not HasSavedDownload(job) Then Throw New IOException("The downloaded step image is missing or empty.")
                                Await Me.StoreSequenceStageAsync(job, stage, JobStatus.Completed, JobStatus.Submitted, "Downloaded.").ConfigureAwait(True)
                                Me.Log($"{label} DOWNLOADED: {stage.DownloadPath}")
                            End If
                            Exit Do
                        Case JobStatus.TemporaryError
                            ' Only a confirmed first-step technical failure can start over in a fresh conversation.
                            If PromptSequencePolicy.CanRetryConfirmedFailure(index, result.Response IsNot Nothing, result.State, result.CanRetryResponseFailure(retries, Me._settings.MaxTemporaryRetries, stage.FollowUpUsed)) Then
                                retries += 1
                                Await Me.StoreSequenceStageAsync(job, stage, JobStatus.Failed, JobStatus.Failed, result.Detail).ConfigureAwait(True)
                                Me.Log($"{label} RETRY {DisplayFormatting.Number(retries)}/{DisplayFormatting.Number(Me._settings.MaxTemporaryRetries)}: starting a fresh conversation.")
                                Await Task.Delay(Me._settings.InterRequestDelayMilliseconds, token).ConfigureAwait(True)
                                Await Me.NewConversationAsync(token).ConfigureAwait(True)
                                conversation = ""
                                Continue Do
                            End If
                            Await Me.StoreSequenceStageAsync(job, stage, JobStatus.Failed, JobStatus.Failed, $"{result.Detail} Sequence ended; earlier outputs retained. Review before requeueing.").ConfigureAwait(True)
                            Return True
                        Case JobStatus.Rejected
                            Await Me.StoreSequenceStageAsync(job, stage, JobStatus.Rejected, JobStatus.Rejected, $"{result.Detail} Sequence ended.").ConfigureAwait(True)
                            Return True
                        Case JobStatus.QuotaExceeded
                            Dim state As JobStatus = If(stage.FollowUpUsed, JobStatus.Rejected, JobStatus.QuotaExceeded)
                            Await Me.StoreSequenceStageAsync(job, stage, state, state, $"{result.Detail} Sequence paused for review; no request was resent.").ConfigureAwait(True)
                            Me._status.Text = "Quota unavailable during sequence. Queue stopped; review the conversation."
                            Return False
                        Case Else
                            Await Me.StoreSequenceStageAsync(job, stage, JobStatus.Failed, JobStatus.Failed, $"{result.Detail} Sequence stopped; no request was resent.").ConfigureAwait(True)
                            Me._status.Text = $"Queue stopped: {job.Detail}"
                            Return False
                    End Select
                Loop
            Catch ex As Exception
                stageError = ExceptionDispatchInfo.Capture(ex)
            End Try
            If stageError IsNot Nothing Then
                ' An in-flight stage remains review-required, even if cancellation interrupted it.
                Await Me.StoreSequenceStageAsync(job, stage, JobStatus.Failed, JobStatus.Failed, $"{stageError.SourceException.Message}{If(job.SequenceRequiresReview, " Sequence interrupted; review before requeueing.", " No sequence request was sent.")}").ConfigureAwait(True)
                stageError.Throw()
            End If
            If index < steps.Count - 1 Then Await Task.Delay(Me._settings.InterRequestDelayMilliseconds, token).ConfigureAwait(True)
        Next
        If Me._settings.AutoDownload Then
            If Not HasSavedDownload(job) OrElse Not SequenceDownloadsAvailable(job) Then
                Await Me.PersistHistoryJobAsync(job, JobStatus.Failed, "A sequence download is missing. Review before requeueing.").ConfigureAwait(True)
                Me.RefreshHistory()
                Return False
            End If
            job.SequenceRequiresReview = False
            Await Me.PersistHistoryJobAsync(job, If(job.RequiresOriginalMove(Me._settings.MoveOriginals), JobStatus.MovePending, JobStatus.Completed), $"Completed {DisplayFormatting.Number(steps.Count)} prompts.").ConfigureAwait(True)
            If job.RequiresOriginalMove(Me._settings.MoveOriginals) Then
                If Not Await Me.TryMoveOriginalAsync(job, token).ConfigureAwait(True) Then Return False
                Await Me.PersistHistoryJobAsync(job, JobStatus.Completed, $"Completed {DisplayFormatting.Number(steps.Count)} prompts.").ConfigureAwait(True)
            End If
        Else
            ' Reopening the queue must not regenerate an already generated sequence just to obtain downloads.
            Await Me.PersistHistoryJobAsync(job, JobStatus.Generated, $"Generated {DisplayFormatting.Number(steps.Count)} prompts; automatic downloads disabled.").ConfigureAwait(True)
        End If
        Me.RefreshHistory()
        Return True
    End Function

    ''' <summary>Prepares and submits one normal sequence prompt or its optional follow-up using existing provider validation.</summary>
    ''' <param name="job">The source image job.</param>
    ''' <param name="stage">The stage being submitted.</param>
    ''' <param name="prompt">The exact configured text.</param>
    ''' <param name="attach">Whether to attach the original source.</param>
    ''' <param name="isFollowUp">Whether this is the optional follow-up rather than a normal image request.</param>
    ''' <param name="token">The operation cancellation token.</param>
    ''' <returns>The classified, identity-scoped response, or a pre-submit quota result.</returns>
    '''
    ''' <exception cref="InvalidOperationException"></exception>
    ''' <exception cref="IOException"></exception>
    Private Async Function SubmitSequenceTurnAsync(job As ImageJob, stage As PromptStepResult, prompt As String, attach As Boolean, isFollowUp As Boolean, token As CancellationToken) As Task(Of GenerationResult)
        Dim conversationUrl As String = Me._web.CurrentUrl
        If Not Me._settings.IsProviderUrl(conversationUrl) Then Throw New InvalidOperationException("The browser left the selected chatbot. No request was sent.")
        Dim beforeResponses As Integer = Await Me._web.ResponseCountAsync().ConfigureAwait(True)
        Dim beforeUsers As Integer = Await Me._web.UserTurnCountAsync().ConfigureAwait(True)
        Dim unexpectedUsers As Boolean = If(Me._settings.Definition.Workflow = ProviderWorkflow.ChatGPT, beforeUsers > Me._turns, beforeUsers <> Me._turns)
        If beforeResponses <> Me._turns OrElse unexpectedUsers Then Throw New InvalidOperationException("Conversation changed unexpectedly. No request was sent.")
        Dim sourcePath As String = job.ProcessingPath
        If attach Then
            Using stream As New FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read)
                If Not Await Task.Run(Function() HistoryStore.MatchesFingerprint(stream, job.ContentHash, token), token).ConfigureAwait(True) Then Throw New IOException("Source changed since discovery. Use Scan folder to register the new content. No request was sent.")
                Await Me._web.PrepareAsync(sourcePath, NormalizeLineEndings(prompt), token, requireEmptyDraft:=True).ConfigureAwait(True)
            End Using
        Else
            Await Me._web.PrepareFollowUpAsync(NormalizeLineEndings(prompt), token).ConfigureAwait(True)
        End If
        If Await Me._web.CheckQuotaAsync().ConfigureAwait(True) Then Return New GenerationResult With {.State = JobStatus.QuotaExceeded, .Detail = "Visible quota message after preparation, before submission."}
        If Not String.Equals(conversationUrl, Me._web.CurrentUrl, StringComparison.Ordinal) OrElse
            Await Me._web.ResponseCountAsync().ConfigureAwait(True) <> beforeResponses OrElse
            (Me._settings.Definition.Workflow <> ProviderWorkflow.ChatGPT AndAlso Await Me._web.UserTurnCountAsync().ConfigureAwait(True) <> beforeUsers) Then
            Throw New InvalidOperationException("Conversation changed during preparation. No request was sent.")
        End If
        token.ThrowIfCancellationRequested()
        job.SequenceRequiresReview = True
        job.Attempts += 1
        stage.Attempts += 1
        job.ConversationUrl = conversationUrl
        stage.ConversationUrl = conversationUrl
        Await Me.StoreSequenceStageAsync(job, stage, JobStatus.Sending, JobStatus.Sending, If(isFollowUp, "About to submit follow-up.", "About to submit prompt.")).ConfigureAwait(True)
        Await Me._web.SendAsync(token, textOnlyFollowUp:=Not attach, expectedImagePath:=If(attach, sourcePath, Nothing)).ConfigureAwait(True)
        Me._turns += 1
        If Not isFollowUp Then Me._imageRequests += 1
        job.ConversationUrl = Me._web.CurrentUrl
        stage.ConversationUrl = job.ConversationUrl
        Await Me.StoreSequenceStageAsync(job, stage, JobStatus.Submitted, JobStatus.Submitted, "Waiting for response.").ConfigureAwait(True)
        Dim result As GenerationResult = Await Me._web.WaitForResultAsync(beforeResponses, beforeUsers, token).ConfigureAwait(True)
        job.ConversationUrl = Me._web.CurrentUrl
        stage.ConversationUrl = job.ConversationUrl
        Return result
    End Function

    ''' <summary>Persists a stage and the aggregate job status together before refreshing the history view.</summary>
    ''' <param name="job">The source image record.</param>
    ''' <param name="stage">The stage to update.</param>
    ''' <param name="stageState">The individual outcome.</param>
    ''' <param name="jobState">The aggregate job state.</param>
    ''' <param name="detail">The diagnostic text.</param>
    ''' <returns>A task that completes after committing the stage.</returns>
    Private Async Function StoreSequenceStageAsync(job As ImageJob, stage As PromptStepResult, stageState As JobStatus, jobState As JobStatus, detail As String) As Task
        stage.Status = stageState
        stage.Detail = detail
        stage.Updated = DateTimeOffset.Now
        Await Me.PersistHistoryJobAsync(job, jobState, $"Prompt {DisplayFormatting.Number(stage.StepNumber)}/{DisplayFormatting.Number(job.SequenceResults.Count)}: {detail}").ConfigureAwait(True)
        Me.RefreshHistory()
    End Function
End Class

#End Region
