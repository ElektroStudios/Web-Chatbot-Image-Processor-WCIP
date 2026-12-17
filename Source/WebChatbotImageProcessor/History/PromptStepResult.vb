#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " Imports "

Imports System

#End Region

#Region " PromptStepResult "

''' <summary>Records the persisted outcome of one step in a prompt sequence.</summary>
Public NotInheritable Class PromptStepResult
    ''' <summary>Initializes a new instance of the <see cref="PromptStepResult"/> class.</summary>
    Public Sub New()
    End Sub

    ''' <summary>Gets or sets the one-based step number.</summary>
    Public Property StepNumber As Integer
    ''' <summary>Gets or sets the step name captured at processing time.</summary>
    Public Property Name As String = ""
    ''' <summary>Gets or sets the stage outcome.</summary>
    Public Property Status As JobStatus = JobStatus.Pending
    ''' <summary>Gets or sets the number of attempted submissions for this step.</summary>
    Public Property Attempts As Integer
    ''' <summary>Gets or sets whether the optional follow-up has been attempted.</summary>
    Public Property FollowUpUsed As Boolean
    ''' <summary>Gets or sets the response or processing diagnostic.</summary>
    Public Property Detail As String = ""
    ''' <summary>Gets or sets the verified conversation URL.</summary>
    Public Property ConversationUrl As String = ""
    ''' <summary>Gets or sets the saved output path for the step.</summary>
    Public Property DownloadPath As String = ""
    ''' <summary>Gets or sets when the stage was last updated.</summary>
    Public Property Updated As DateTimeOffset = DateTimeOffset.Now

    ''' <summary>Creates an independent snapshot of the result.</summary>
    ''' <returns>A copy of the stage result.</returns>
    Friend Function Copy() As PromptStepResult
        Return DirectCast(Me.MemberwiseClone(), PromptStepResult)
    End Function
End Class

#End Region
