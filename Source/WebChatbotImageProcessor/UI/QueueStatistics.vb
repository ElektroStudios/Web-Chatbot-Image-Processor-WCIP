Option Strict On
Option Explicit On
Option Infer Off

Imports System.Collections.Generic

''' <summary>Counts image records by their current persisted status, independently of prompt attempts.</summary>
Friend NotInheritable Class QueueStatistics
    ''' <summary>The number of image records in the supplied scope.</summary>
    Public ReadOnly Property Total As Integer
    ''' <summary>The number of completed image records.</summary>
    Public ReadOnly Property Done As Integer
    ''' <summary>The number of rejected image records.</summary>
    Public ReadOnly Property Rejected As Integer
    ''' <summary>The number of records explicitly marked Pending.</summary>
    Public ReadOnly Property Pending As Integer
    ''' <summary>The number of records in all remaining states, including failures and in-progress jobs.</summary>
    Public ReadOnly Property Other As Integer
        Get
            Return Me.Total - Me.Done - Me.Rejected - Me.Pending
        End Get
    End Property

    ''' <summary>Counts the supplied scope exactly once.</summary>
    ''' <param name="jobs">The image records to count.</param>
    Public Sub New(jobs As IEnumerable(Of ImageJob))
        Dim totalCount As Integer = 0
        Dim doneCount As Integer = 0
        Dim rejectedCount As Integer = 0
        Dim pendingCount As Integer = 0
        For Each job As ImageJob In jobs
            totalCount += 1
            Select Case job.Status
                Case JobStatus.Completed
                    doneCount += 1
                Case JobStatus.Rejected
                    rejectedCount += 1
                Case JobStatus.Pending
                    pendingCount += 1
            End Select
        Next
        Me.Total = totalCount
        Me.Done = doneCount
        Me.Rejected = rejectedCount
        Me.Pending = pendingCount
    End Sub

    ''' <summary>Formats the scope using invariant numeric grouping.</summary>
    ''' <param name="caption">The scope label displayed before the counts.</param>
    ''' <returns>The formatted status line.</returns>
    Public Function FormatLine(caption As String) As String
        Return $"{caption}:  Total {DisplayFormatting.Number(Me.Total)}  |  Done {DisplayFormatting.Number(Me.Done)}  |  Rejected {DisplayFormatting.Number(Me.Rejected)}  |  Pending {DisplayFormatting.Number(Me.Pending)}  |  Other {DisplayFormatting.Number(Me.Other)}"
    End Function
End Class
