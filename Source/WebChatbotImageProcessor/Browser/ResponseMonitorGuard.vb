Option Strict On
Option Explicit On
Option Infer Off

Imports System
Imports System.Threading
Imports System.Threading.Tasks

''' <summary>Bounds response monitoring even when the underlying browser task does not observe cancellation.</summary>
Friend NotInheritable Class ResponseMonitorGuard
    ''' <summary>Allows cooperative cancellation to unwind before isolating a stalled session.</summary>
    Private Shared ReadOnly DrainGrace As TimeSpan = TimeSpan.FromSeconds(1)

    ''' <summary>Prevents instantiation of the shared response guard.</summary>
    Private Sub New()
    End Sub

    ''' <summary>Waits for a response, deadline, cancellation or browser interruption independently of the provider's polling loop.</summary>
    ''' <param name="monitor">The existing provider monitor.</param>
    ''' <param name="timeout">The configured response timeout.</param>
    ''' <param name="token">The user cancellation token.</param>
    ''' <param name="interrupted">A signal containing the reason for a browser crash or closure.</param>
    ''' <param name="retire">Isolates a browser session that must not be used again.</param>
    ''' <returns>The confirmed result or an ordinary cooperative response timeout.</returns>
    ''' <exception cref="OperationCanceledException">The user cancelled processing.</exception>
    ''' <exception cref="InvalidOperationException">The page failed or its monitor could not be stopped safely.</exception>
    Friend Shared Async Function RunAsync(monitor As Func(Of CancellationToken, Task(Of GenerationResult)), timeout As TimeSpan, token As CancellationToken, interrupted As Task(Of String), retire As Action(Of Task)) As Task(Of GenerationResult)
        token.ThrowIfCancellationRequested()
        If interrupted.IsCompletedSuccessfully Then
            retire(Task.CompletedTask)
            Throw New InvalidOperationException(Await interrupted.ConfigureAwait(False))
        End If
        Using monitorCancellation As CancellationTokenSource = CancellationTokenSource.CreateLinkedTokenSource(token)
            Dim monitorToken As CancellationToken = monitorCancellation.Token
            Dim deadline As Task = Task.Delay(timeout, monitorToken)
            Dim monitoring As Task(Of GenerationResult) = Task.Run(Of GenerationResult)(Function() monitor(monitorToken))
            Dim winner As Task = Await Task.WhenAny(monitoring, deadline, interrupted).ConfigureAwait(False)
            If winner Is monitoring AndAlso Not token.IsCancellationRequested AndAlso Not interrupted.IsCompletedSuccessfully Then
                monitorCancellation.Cancel()
                Return Await monitoring.ConfigureAwait(False)
            End If

            ' WaitAsync/WhenAny do not cancel the underlying Playwright operation.
            ' Signal the monitor, allow a short drain, then isolate it if still pending.
            monitorCancellation.Cancel()
            If Not monitoring.IsCompleted Then
                Await Task.WhenAny(monitoring, Task.Delay(DrainGrace)).ConfigureAwait(False)
            End If
            Dim browserFailed As Boolean = interrupted.IsCompletedSuccessfully
            Dim stalled As Boolean = Not monitoring.IsCompleted
            If browserFailed OrElse stalled OrElse monitoring.IsFaulted Then
                retire(monitoring)
                token.ThrowIfCancellationRequested()
                If browserFailed Then Throw New InvalidOperationException(Await interrupted.ConfigureAwait(False))
                If stalled Then Throw New InvalidOperationException("Response timeout reached while a Chrome operation was still pending. Queue stopped; the browser session was detached.")
                ' Preserve the real browser error instead of classifying it as a normal timeout.
                Return Await monitoring.ConfigureAwait(False)
            End If
            token.ThrowIfCancellationRequested()
            Return New GenerationResult With {.State = JobStatus.Failed, .ResponseTimedOut = True,
                .Detail = "Response timed out before confirming an image download button or a definitive response."}
        End Using
    End Function

    ''' <summary>Observes faults from a task that can outlive a bounded wait.</summary>
    ''' <param name="pending">The task to observe without blocking its caller.</param>
    Friend Shared Sub ObserveFault(pending As Task)
        Dim observer As Task = pending.ContinueWith(Sub(completed As Task)
                                                        If completed.IsFaulted Then GC.KeepAlive(completed.Exception)
                                                    End Sub, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default)
        GC.KeepAlive(observer)
    End Sub
End Class
