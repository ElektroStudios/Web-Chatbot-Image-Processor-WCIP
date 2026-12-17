#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " Imports "

Imports System
Imports System.Runtime.InteropServices
Imports System.Threading
Imports System.Threading.Tasks

#End Region

#Region " QueueSleepPrevention "

''' <summary>Requests a temporary Windows idle-sleep inhibition for an active queue.</summary>
Friend Module QueueSleepPrevention
    ''' <summary>Specifies a continuous execution state until explicitly cleared.</summary>
    Private Const Continuous As UInteger = 1UI << 31
    ''' <summary>Indicates that the system must remain awake; the display may turn off.</summary>
    Private Const SystemRequired As UInteger = 1UI << 0

    ''' <summary>Sets the calling Windows thread's execution requirements.</summary>
    ''' <param name="flags">The native execution state flags.</param>
    ''' <returns>The previous execution state, or zero on failure.</returns>
    <DllImport("kernel32.dll", ExactSpelling:=True)>
    Private Function SetThreadExecutionState(flags As UInteger) As UInteger
    End Function

    ''' <summary>Runs a queue while requesting that Windows prevent automatic idle sleep.</summary>
    ''' <param name="action">The queue operation to run.</param>
    ''' <param name="token">The queue cancellation token.</param>
    ''' <param name="report">The activity log callback.</param>
    ''' <param name="setExecutionState">An optional replacement for the native call used by deterministic tests.</param>
    ''' <returns>A task that completes after the queue and execution-state cleanup finish.</returns>
    '''
    ''' <exception cref="OperationCanceledException">Cancellation has been requested.</exception>
    ''' <remarks>Call on the WinForms UI thread. The captured synchronization context ensures acquisition and release occur on the same thread.</remarks>
    Friend Async Function RunAsync(action As Func(Of CancellationToken, Task), token As CancellationToken, report As Action(Of String), Optional setExecutionState As Func(Of UInteger, UInteger) = Nothing) As Task
        token.ThrowIfCancellationRequested()
        If setExecutionState Is Nothing Then setExecutionState = AddressOf SetThreadExecutionState
        Dim acquired As Boolean = setExecutionState(Continuous Or SystemRequired) <> 0UI
        Try
            If acquired Then
                report("System sleep prevention enabled for the active queue.")
            Else
                report("WARNING: Windows could not prevent system sleep. The queue will continue.")
            End If
            Await action(token).ConfigureAwait(True)
        Finally
            If acquired Then
                If setExecutionState(Continuous) = 0UI Then
                    report("WARNING: Windows could not release the system sleep prevention request.")
                Else
                    report("System sleep prevention released.")
                End If
            End If
        End Try
    End Function
End Module

#End Region
