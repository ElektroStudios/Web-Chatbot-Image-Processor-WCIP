#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " Imports "

Imports System
Imports System.IO
Imports System.Collections.Generic
Imports System.Text.Json.Serialization

#End Region

#Region " ImageJob "

''' <summary>Records the processing state and file information for a source image.</summary>
Public Class ImageJob
    ''' <summary>Initializes a new instance of the <see cref="ImageJob"/> class.</summary>
    ''' <remarks>Initializes a pending image job.</remarks>
    Public Sub New()
    End Sub

    ''' <summary>Gets or sets the original image path.</summary>
    Public Property FilePath As String = ""
    ''' <summary>Gets or sets the versioned content fingerprint of the original image.</summary>
    Public Property ContentHash As String = ""

    ''' <summary>Reads the legacy JSON property without writing it in new history files.</summary>
    <JsonIgnore(Condition:=JsonIgnoreCondition.WhenWritingNull)>
    Public Property Sha256 As String
        Get
            Return Nothing
        End Get
        Set(value As String)
            If String.IsNullOrEmpty(Me.ContentHash) Then Me.ContentHash = If(value, "")
        End Set
    End Property

    ''' <summary>Creates an independent copy of the image job and its sequence results for staged history updates.</summary>
    ''' <returns>A separate image job containing the current record values.</returns>
    '''
    ''' <exception cref="InvalidDataException"></exception>
    Friend Function Copy() As ImageJob
        Dim result As ImageJob = DirectCast(Me.MemberwiseClone(), ImageJob)
        result.SequenceResults = New List(Of PromptStepResult)()
        If Me.SequenceResults IsNot Nothing Then
            For Each item As PromptStepResult In Me.SequenceResults
                If item Is Nothing Then Throw New InvalidDataException("History contains a null prompt step result.")
                result.SequenceResults.Add(item.Copy())
            Next
        End If
        Return result
    End Function
    ''' <summary>Gets or sets the current processing state.</summary>
    Public Property Status As JobStatus = JobStatus.Pending
    ''' <summary>Gets or sets the number of submission attempts.</summary>
    Public Property Attempts As Integer
    ''' <summary>Gets or sets the associated conversation URL.</summary>
    Public Property ConversationUrl As String = ""
    ''' <summary>Gets or sets the timestamp of the last history update.</summary>
    Public Property Updated As DateTimeOffset = DateTimeOffset.Now
    ''' <summary>Gets or sets the diagnostic details of the outcome.</summary>
    Public Property Detail As String = ""
    ''' <summary>Gets or sets the path to the downloaded generated image.</summary>
    Public Property DownloadPath As String = ""
    ''' <summary>Gets or sets outcomes recorded for an ordered multi-prompt run.</summary>
    Public Property SequenceResults As New List(Of PromptStepResult)()
    ''' <summary>Gets or sets whether the sequence needs explicit review or requeue rather than automatic replay.</summary>
    Public Property SequenceRequiresReview As Boolean
    ''' <summary>Gets or sets the archive path of the original image.</summary>
    Public Property MovedPath As String = ""
    ''' <summary>Gets the actual source path without changing the historical identity.</summary>
    <JsonIgnore>
    Friend ReadOnly Property ProcessingPath As String
        Get
            Return If(String.IsNullOrWhiteSpace(Me.MovedPath), Me.FilePath, Me.MovedPath)
        End Get
    End Property

    ''' <summary>Determines whether an original still needs to be archived after a successful download.</summary>
    ''' <param name="moveOriginals">Whether moving originals is enabled for the current queue.</param>
    ''' <returns>True when the original has not already been archived and moving is enabled.</returns>
    Friend Function RequiresOriginalMove(moveOriginals As Boolean) As Boolean
        Return moveOriginals AndAlso String.IsNullOrWhiteSpace(Me.MovedPath)
    End Function

    ''' <summary>Determines whether the job is eligible for processing after quota handling.</summary>
    ''' <param name="autoDownload">Whether automatic downloading is enabled.</param>
    ''' <param name="retryFailedJobs">Whether previously failed jobs may be admitted without an explicit requeue.</param>
    ''' <returns>True when the current state permits queue processing.</returns>
    Friend Function IsQueueEligible(autoDownload As Boolean, Optional retryFailedJobs As Boolean = False) As Boolean
        Return Me.Status = JobStatus.MovePending OrElse
            (Not Me.SequenceRequiresReview AndAlso
             (Me.Status = JobStatus.Pending OrElse
              (retryFailedJobs AndAlso (Me.Status = JobStatus.Failed OrElse Me.Status = JobStatus.TemporaryError OrElse Me.Status = JobStatus.NeedsReview)) OrElse
              (Me.Status = JobStatus.Generated AndAlso autoDownload)))
    End Function

    ''' <summary>Gets or sets the one-based position in the loaded history, independent of display sorting.</summary>
    <JsonIgnore>
    Public Property HistoryIndex As Integer

    ''' <summary>Gets the file name of the source image.</summary>
    <JsonIgnore>
    Public ReadOnly Property FileName As String
        Get
            Return Path.GetFileName(Me.FilePath)
        End Get
    End Property
End Class

#End Region
