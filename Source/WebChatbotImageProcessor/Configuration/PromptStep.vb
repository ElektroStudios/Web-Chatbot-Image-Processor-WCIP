#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " PromptStep "

''' <summary>Defines one ordered generation request and its optional rejection follow-up.</summary>
Public NotInheritable Class PromptStep
    ''' <summary>Initializes a new instance of the <see cref="PromptStep"/> class.</summary>
    Public Sub New()
    End Sub

    ''' <summary>Gets or sets the optional display name of the step.</summary>
    Public Property Name As String = ""
    ''' <summary>Gets or sets the generation instructions.</summary>
    Public Property Prompt As String = ""
    ''' <summary>Gets or sets whether to attach the original source again.</summary>
    Public Property ReattachOriginalImage As Boolean
    ''' <summary>Gets or sets whether the step has an optional rejection follow-up.</summary>
    Public Property FollowUpDraftEnabled As Boolean
    ''' <summary>Gets or sets the follow-up instructions for this step.</summary>
    Public Property ManualFollowUpDraft As String = ""
    ''' <summary>Gets or sets whether the optional follow-up attaches the original.</summary>
    Public Property FollowUpReattachImage As Boolean

    ''' <summary>Creates an independent copy of the step.</summary>
    ''' <returns>A separate step with the same values.</returns>
    Friend Function Copy() As PromptStep
        Return DirectCast(Me.MemberwiseClone(), PromptStep)
    End Function
End Class

#End Region
