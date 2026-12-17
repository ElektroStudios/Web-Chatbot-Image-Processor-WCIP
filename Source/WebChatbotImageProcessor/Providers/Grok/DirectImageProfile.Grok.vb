#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " DirectImageProfile "

''' <summary>Defines the internal Grok direct-image DOM identity contract.</summary>
Partial Friend NotInheritable Class DirectImageProfile
    ''' <summary>Registers the observed Grok message and attachment identity attributes.</summary>
    Public Shared ReadOnly Grok As New DirectImageProfile("aria-labelledby", "id", "[data-response-markdown='true']", "aria-label")
End Class

#End Region
