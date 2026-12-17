Option Strict On
Option Explicit On
Option Infer Off

Imports System
Imports System.Threading
Imports System.Threading.Tasks
Imports Xunit
Imports WebChatbotImageProcessor

''' <summary>Exercises response deadlines and cancellation with simulated browser operations.</summary>
Public NotInheritable Class ResponseMonitorGuardTests
    ''' <summary>Preserves a verified result from an ordinary responsive monitor.</summary>
    <Fact>
    Public Async Function CompletedResponseIsPreservedAsync() As Task
        Dim signal As New TaskCompletionSource(Of String)(TaskCreationOptions.RunContinuationsAsynchronously)
        Dim expected As New GenerationResult With {.State = JobStatus.Completed}
        Dim retired As Boolean = False
        Dim actual As GenerationResult = Await ResponseMonitorGuard.RunAsync(Function(token As CancellationToken) Task.FromResult(expected), TimeSpan.FromSeconds(10), CancellationToken.None, signal.Task, Sub(pending As Task) retired = True)
        Assert.Same(expected, actual)
        Assert.False(retired)
    End Function

    ''' <summary>Preserves the normal retry classification when a deadline cancels a cooperative monitor.</summary>
    <Fact>
    Public Async Function CooperativeDeadlineRetainsTimeoutClassificationAsync() As Task
        Dim signal As New TaskCompletionSource(Of String)(TaskCreationOptions.RunContinuationsAsynchronously)
        Dim retired As Boolean = False
        Dim result As GenerationResult = Await ResponseMonitorGuard.RunAsync(AddressOf CooperativeMonitorAsync, TimeSpan.FromMilliseconds(50), CancellationToken.None, signal.Task, Sub(pending As Task) retired = True)
        Assert.Equal(JobStatus.Failed, result.State)
        Assert.True(result.ResponseTimedOut)
        Assert.False(retired)
    End Function

    ''' <summary>Returns from Stop even when an underlying browser task never completes.</summary>
    <Fact>
    Public Async Function StopRetiresStalledMonitorAsync() As Task
        Dim pending As New TaskCompletionSource(Of GenerationResult)(TaskCreationOptions.RunContinuationsAsynchronously)
        Dim signal As New TaskCompletionSource(Of String)(TaskCreationOptions.RunContinuationsAsynchronously)
        Dim retired As Task = Nothing
        Using cts As New CancellationTokenSource()
            Dim running As Task(Of GenerationResult) = ResponseMonitorGuard.RunAsync(Function(token As CancellationToken) pending.Task, TimeSpan.FromMinutes(5), cts.Token, signal.Task, Sub(task As Task) retired = task)
            cts.Cancel()
            Await Assert.ThrowsAnyAsync(Of OperationCanceledException)(Async Function() As Task
                                                                          Await running.WaitAsync(TimeSpan.FromSeconds(10))
                                                                      End Function)
        End Using
        Assert.NotNull(retired)
        Assert.False(pending.Task.IsCompleted)
        pending.TrySetResult(New GenerationResult With {.State = JobStatus.Completed})
    End Function

    ''' <summary>Stops a hung response at its deadline or when Chrome crashes, without a successful classification.</summary>
    ''' <param name="crash">Whether to simulate a renderer crash rather than a response deadline.</param>
    <Theory>
    <InlineData(False)>
    <InlineData(True)>
    Public Async Function StalledMonitorStopsAsync(crash As Boolean) As Task
        Dim pending As New TaskCompletionSource(Of GenerationResult)(TaskCreationOptions.RunContinuationsAsynchronously)
        Dim signal As New TaskCompletionSource(Of String)(TaskCreationOptions.RunContinuationsAsynchronously)
        Dim retired As Boolean = False
        Dim running As Task(Of GenerationResult) = ResponseMonitorGuard.RunAsync(Function(token As CancellationToken) pending.Task, If(crash, TimeSpan.FromMinutes(5), TimeSpan.FromMilliseconds(50)), CancellationToken.None, signal.Task, Sub(task As Task) retired = True)
        If crash Then signal.TrySetResult("Chrome renderer crashed.")
        Dim ex As InvalidOperationException = Await Assert.ThrowsAsync(Of InvalidOperationException)(Async Function() As Task
                                                                                                            Await running.WaitAsync(TimeSpan.FromSeconds(10))
                                                                                                        End Function)
        Assert.Contains(If(crash, "crashed", "timeout"), ex.Message, StringComparison.OrdinalIgnoreCase)
        Assert.True(retired)
        pending.TrySetResult(New GenerationResult With {.State = JobStatus.Completed})
    End Function

    ''' <summary>Simulates a monitor that observes cancellation during its polling delay.</summary>
    ''' <param name="token">The monitor cancellation token.</param>
    ''' <returns>An unused result when the simulated delay completes.</returns>
    Private Shared Async Function CooperativeMonitorAsync(token As CancellationToken) As Task(Of GenerationResult)
        Await Task.Delay(Timeout.Infinite, token)
        Return New GenerationResult()
    End Function
End Class
