#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " DirectImageProfile "

''' <summary>Defines the internal MetaAI direct-image DOM identity contract.</summary>
Partial Friend NotInheritable Class DirectImageProfile
    ''' <summary>Registers the observed MetaAI message and attachment identity attributes.</summary>
    Public Shared ReadOnly MetaAI As New DirectImageProfile("data-message-id", "data-message-id", ".markdown-content", "alt")
End Class

#End Region
