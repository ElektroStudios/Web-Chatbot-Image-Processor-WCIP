#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " DirectImageProfile "

''' <summary>Defines the DOM contract for a provider with a direct image download workflow.</summary>
Partial Friend NotInheritable Class DirectImageProfile
    ''' <summary>The attribute identifying a user message.</summary>
    Public ReadOnly Property UserKeyAttribute As String
    ''' <summary>The attribute identifying an assistant response.</summary>
    Public ReadOnly Property ResponseKeyAttribute As String
    ''' <summary>The response-local selector for assistant-generated text.</summary>
    Public ReadOnly Property BodySelector As String
    ''' <summary>The attribute containing attachment preview identity.</summary>
    Public ReadOnly Property PreviewNameAttribute As String

    ''' <summary>Initializes a new instance of the <see cref="DirectImageProfile"/> class.</summary>
    ''' <param name="userKey">The user message identity attribute.</param>
    ''' <param name="responseKey">The assistant response identity attribute.</param>
    ''' <param name="body">The assistant text selector.</param>
    ''' <param name="previewName">The attachment identity attribute.</param>
    Public Sub New(userKey As String, responseKey As String, body As String, previewName As String)
        Me.UserKeyAttribute = userKey
        Me.ResponseKeyAttribute = responseKey
        Me.BodySelector = body
        Me.PreviewNameAttribute = previewName
    End Sub

End Class

#End Region
