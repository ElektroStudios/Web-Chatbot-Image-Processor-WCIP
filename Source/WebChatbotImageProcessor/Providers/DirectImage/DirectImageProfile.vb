#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " Imports "

Imports System
Imports System.Collections.Generic
Imports System.ComponentModel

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
    ''' <summary>The provider's stock selector values.</summary>
    Private ReadOnly _defaults As IReadOnlyDictionary(Of String, String)

    ''' <summary>Initializes a new instance of the <see cref="DirectImageProfile"/> class.</summary>
    ''' <param name="userKey">The user message identity attribute.</param>
    ''' <param name="responseKey">The assistant response identity attribute.</param>
    ''' <param name="body">The assistant text selector.</param>
    ''' <param name="previewName">The attachment identity attribute.</param>
    ''' <param name="defaults">The provider-specific stock selectors.</param>
    Public Sub New(userKey As String, responseKey As String, body As String, previewName As String, defaults As IReadOnlyDictionary(Of String, String))
        Me.UserKeyAttribute = userKey
        Me.ResponseKeyAttribute = responseKey
        Me.BodySelector = body
        Me.PreviewNameAttribute = previewName
        Me._defaults = defaults
    End Sub

    ''' <summary>Installs missing selectors without overwriting user calibrations.</summary>
    ''' <param name="settings">The provider-local settings.</param>
    ''' <returns>True when settings changed.</returns>
    Public Function ApplyDefaults(settings As AppSettings) As Boolean
        Dim changed As Boolean = False
        For Each prop As PropertyDescriptor In TypeDescriptor.GetProperties(settings)
            Dim value As String = Nothing
            If Not Me._defaults.TryGetValue(prop.Name, value) Then Continue For
            Dim current As String = TryCast(prop.GetValue(settings), String)
            Dim legacyMetaPreview As Boolean = settings.Provider = ChatProvider.MetaAI AndAlso
                prop.Name = NameOf(AppSettings.AttachmentPreviewSelector) AndAlso
                String.Equals(current, LegacyMetaAttachmentPreviewSelector, StringComparison.Ordinal)
            If Not AppSettings.SelectorConfigured(current) OrElse legacyMetaPreview Then
                prop.SetValue(settings, value)
                changed = True
            End If
        Next
        Return changed
    End Function

    ''' <summary>Accessible names used by the direct download buttons in English and Spanish.</summary>
    Friend Const DownloadNameSelector As String = "role=button[name=/^(?:Descargar(?: (?:la )?imagen)?(?: a tama[ñn]o completo)?|Download(?: (?:the )?image)?(?: (?:at|in) full[-\s\u2010\u2011]size)?|Download full[-\s\u2010\u2011]size(?: image)?)$/i]"

End Class

#End Region
