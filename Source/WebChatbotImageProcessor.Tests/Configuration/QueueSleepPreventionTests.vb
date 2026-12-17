#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " Imports "

Imports System
Imports System.Collections.Generic
Imports System.IO
Imports System.Threading
Imports System.Threading.Tasks

Imports WebChatbotImageProcessor

Imports Xunit

#End Region

#Region " QueueSleepPreventionTests "

''' <summary>Verifies the opt-in preference and queue execution-state lifetime without changing system power state.</summary>
Public NotInheritable Class QueueSleepPreventionTests
    ''' <summary>Initializes a new instance of the <see cref="QueueSleepPreventionTests"/> class.</summary>
    Public Sub New()
    End Sub

    ''' <summary>Verifies the default and round-trip of the provider-local sleep prevention setting.</summary>
    ''' <param name="provider">The provider whose configuration is inspected.</param>
    <Theory>
    <InlineData(ChatProvider.ChatGPT)>
    <InlineData(ChatProvider.Gemini)>
    <InlineData(ChatProvider.Grok)>
    <InlineData(ChatProvider.MetaAI)>
    Public Sub PreferenceIsOptInAndPersists(provider As ChatProvider)
        TestWorkspace.Run(Sub(root As String)
                              Dim filePath As String = Path.Combine(root, "settings.json")
                              File.WriteAllText(filePath, "{}")
                              Dim settings As AppSettings = JsonStore.ReadSettings(filePath, provider)
                              Assert.False(settings.PreventSystemSleep)
                              settings.PreventSystemSleep = True
                              JsonStore.Write(filePath, settings)
                              Assert.True(JsonStore.ReadSettings(filePath, provider).PreventSystemSleep)
                          End Sub)
    End Sub

    ''' <summary>Verifies that a successful request remains active until the queue finishes.</summary>
    ''' <returns>A task representing completion of the test.</returns>
    <Fact>
    Public Async Function ReleasesAfterCompletionAsync() As Task
        Dim calls As New List(Of UInteger)()
        Dim messages As New List(Of String)()
        Dim queue As New TaskCompletionSource(Of Boolean)(TaskCreationOptions.RunContinuationsAsynchronously)
        Dim running As Task = QueueSleepPrevention.RunAsync(Function(token As CancellationToken) queue.Task, CancellationToken.None, AddressOf messages.Add,
            Function(flags As UInteger) As UInteger
                calls.Add(flags)
                Return 1UI
            End Function)
        Dim beforeCompletion As UInteger() = calls.ToArray()
        Dim completedEarly As Boolean = running.IsCompleted
        queue.SetResult(True)
        Await running.ConfigureAwait(False)
        Assert.Equal(&H80000001UI, Assert.Single(beforeCompletion))
        Assert.False(completedEarly)
        Assert.Equal(2, calls.Count)
        Assert.Equal(&H80000000UI, calls(1))
        Assert.Contains("System sleep prevention released.", messages)
    End Function

    ''' <summary>Verifies that cancellation and exceptions still clear an acquired request.</summary>
    ''' <param name="cancel">True for cancellation; False for a queue failure.</param>
    ''' <returns>A task representing completion of the test.</returns>
    <Theory>
    <InlineData(True)>
    <InlineData(False)>
    Public Async Function ReleasesAfterFailureAsync(cancel As Boolean) As Task
        Dim calls As New List(Of UInteger)()
        Dim messages As New List(Of String)()
        Using source As New CancellationTokenSource()
            Dim action As Func(Of CancellationToken, Task) = Function(token As CancellationToken) As Task
                                                                 If cancel Then
                                                                     source.Cancel()
                                                                     Return Task.FromCanceled(token)
                                                                 End If
                                                                 Return Task.FromException(New InvalidOperationException("Queue failure."))
                                                             End Function
            Dim nativeCall As Func(Of UInteger, UInteger) = Function(flags As UInteger) As UInteger
                                                               calls.Add(flags)
                                                               Return 1UI
                                                           End Function
            If cancel Then
                Await Assert.ThrowsAnyAsync(Of OperationCanceledException)(Function() QueueSleepPrevention.RunAsync(action, source.Token, AddressOf messages.Add, nativeCall)).ConfigureAwait(False)
            Else
                Await Assert.ThrowsAsync(Of InvalidOperationException)(Function() QueueSleepPrevention.RunAsync(action, source.Token, AddressOf messages.Add, nativeCall)).ConfigureAwait(False)
            End If
        End Using
        Assert.Equal(2, calls.Count)
        Assert.Equal(&H80000001UI, calls(0))
        Assert.Equal(&H80000000UI, calls(1))
    End Function

    ''' <summary>Verifies that a failed acquisition is reported without cancelling the queue or releasing a request that was not acquired.</summary>
    ''' <returns>A task representing completion of the test.</returns>
    <Fact>
    Public Async Function ContinuesWhenWindowsRejectsRequestAsync() As Task
        Dim calls As New List(Of UInteger)()
        Dim messages As New List(Of String)()
        Dim ran As Boolean = False
        Await QueueSleepPrevention.RunAsync(Function(token As CancellationToken) As Task
                                                ran = True
                                                Return Task.CompletedTask
                                            End Function, CancellationToken.None, AddressOf messages.Add,
                                            Function(flags As UInteger) As UInteger
                                                calls.Add(flags)
                                                Return 0UI
                                            End Function).ConfigureAwait(False)
        Assert.True(ran)
        Assert.Equal(&H80000001UI, Assert.Single(calls))
        Assert.Contains("WARNING: Windows could not prevent system sleep. The queue will continue.", messages)
    End Function
End Class

#End Region
