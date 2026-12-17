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
Friend NotInheritable Class DirectImageProfile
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

    ''' <summary>Registers Grok's observed DOM attributes and bilingual accessible names.</summary>
    Public Shared ReadOnly Grok As New DirectImageProfile("aria-labelledby", "id", "[data-response-markdown='true']", "aria-label",
        New Dictionary(Of String, String)(StringComparer.Ordinal) From {
            {NameOf(AppSettings.NewChatSelector), "button:has(use[href='#icon-md-plus-circle-filled']):visible, a:has(use[href='#icon-md-plus-circle-filled']):visible, button[aria-label='Nuevo chat' i]:visible, button[aria-label='New chat' i]:visible, button[aria-label='Nueva conversación' i]:visible, button[aria-label='New conversation' i]:visible"},
            {NameOf(AppSettings.SidebarMenuSelector), "button:has(use[href='#icon-md-layout-sidebar-left']):visible, button[aria-label='Alternar barra lateral' i]:visible, button[aria-label='Toggle sidebar' i]:visible, button[aria-label='Open sidebar' i]:visible, button[aria-label='Abrir barra lateral' i]:visible, button[aria-label='Mostrar barra lateral' i]:visible, button[aria-label='Show sidebar' i]:visible"},
            {NameOf(AppSettings.EditorSelector), "role=textbox[name=/^(?:Enviar mensaje a Grok|Escribe un mensaje a Grok|Preg[uú]ntale a Grok|Message Grok|Send (?:a )?message to Grok|Ask Grok)$/i]"},
            {NameOf(AppSettings.AttachmentMenuSelector), "[data-testid='attach-button']:visible"},
            {NameOf(AppSettings.UploadActionSelector), "role=menuitem[name=/^(?:Subir (?:un )?archivos?|Cargar (?:un )?archivos?|Adjuntar (?:un )?archivos?|Upload (?:a )?files?|Upload from (?:device|computer)|Attach (?:a )?files?|Choose files?)$/i]"},
            {NameOf(AppSettings.AttachmentPreviewSelector), "button:is([aria-label^='Abrir ' i], [aria-label^='Open ' i]):is([aria-label$='.jpg' i], [aria-label$='.jpeg' i], [aria-label$='.png' i], [aria-label$='.webp' i], [aria-label$='.bmp' i], [aria-label$='.gif' i], [aria-label$='.avif' i], [aria-label$='.heic' i], [aria-label$='.heif' i]):not([data-testid='user-turn-attachments'] *, [data-testid='assistant-message'] *):visible"},
            {NameOf(AppSettings.SendSelector), "[data-testid='chat-submit']:visible"},
            {NameOf(AppSettings.UserTurnSelector), "[data-testid='user-message']"},
            {NameOf(AppSettings.ResponseSelector), "div[id^='response-']:has([data-testid='assistant-message'])"},
            {NameOf(AppSettings.BusySelector), "button:has(use[href='#icon-md-stop-filled']):visible, button[aria-label='Detener' i]:visible, button[aria-label='Parar' i]:visible, button[aria-label='Detener generación' i]:visible, button[aria-label='Stop' i]:visible, button[aria-label='Stop generating' i]:visible"},
            {NameOf(AppSettings.CompletionSelector), "[data-testid='response-footer-actions']"},
            {NameOf(AppSettings.GeneratedImageSelector), "[data-generated-image-tile][data-ready-indices]:not([data-ready-indices='']) img:visible"},
            {NameOf(AppSettings.DownloadSelector), $"[data-generated-image-tile] >> {DownloadNameSelector}"},
            {NameOf(AppSettings.NotificationSelector), "[role='alert']:visible, [role='status']:visible"}
        })

    ''' <summary>Previous Meta AI stock preview selector, which only accepted temporary blob URLs.</summary>
    Private Const LegacyMetaAttachmentPreviewSelector As String = "img[alt][src^='blob:']:not([data-message-item='true'] *):visible"
    ''' <summary>Identifies named image previews outside conversation messages regardless of their source URL.</summary>
    Private Const MetaAttachmentPreviewSelector As String = "img:is([alt$='.jpg' i], [alt$='.jpeg' i], [alt$='.png' i], [alt$='.webp' i], [alt$='.bmp' i], [alt$='.gif' i], [alt$='.avif' i], [alt$='.heic' i], [alt$='.heif' i]):not([data-message-item='true'] *, [data-testid='ur-image-tile']):visible"

    ''' <summary>Registers Meta AI's message, editor and streaming attributes and bilingual accessible names.</summary>
    Public Shared ReadOnly MetaAI As New DirectImageProfile("data-message-id", "data-message-id", ".markdown-content", "alt",
        New Dictionary(Of String, String)(StringComparer.Ordinal) From {
            {NameOf(AppSettings.NewChatSelector), "[data-testid='new-chat-button']:visible"},
            {NameOf(AppSettings.SidebarMenuSelector), "button[data-sidebar='trigger']:visible, button[aria-label='Abrir barra lateral' i]:visible, button[aria-label='Activar o desactivar barra lateral' i]:visible, button[aria-label='Mostrar barra lateral' i]:visible, button[aria-label='Open sidebar' i]:visible, button[aria-label='Toggle sidebar' i]:visible, button[aria-label='Show sidebar' i]:visible"},
            {NameOf(AppSettings.EditorSelector), "[data-testid='composer-input'][data-lexical-editor='true'][role='textbox']:visible"},
            {NameOf(AppSettings.AttachmentMenuSelector), "[data-testid='composer-add-attachment-button']:visible"},
            {NameOf(AppSettings.UploadActionSelector), "[data-testid='composer-attachment-dropzone']:visible"},
            {NameOf(AppSettings.AttachmentPreviewSelector), MetaAttachmentPreviewSelector},
            {NameOf(AppSettings.SendSelector), "[data-testid='composer-send-button']:visible"},
            {NameOf(AppSettings.UserTurnSelector), "[data-message-item='true'][data-message-role='user'][data-message-id]"},
            {NameOf(AppSettings.ResponseSelector), "[data-message-item='true'][data-message-role='assistant'][data-message-id]"},
            {NameOf(AppSettings.BusySelector), "[data-testid='composer-stop-button']:visible"},
            {NameOf(AppSettings.CompletionSelector), "[data-testid='assistant-message'][data-streaming-state='DONE'][data-streaming-complete='true']"},
            {NameOf(AppSettings.GeneratedImageSelector), "img[data-testid='ur-image-tile']:visible"},
            {NameOf(AppSettings.DownloadSelector), $"[class~='group/media-item']:has(img[data-testid='ur-image-tile']) >> {DownloadNameSelector}"},
            {NameOf(AppSettings.NotificationSelector), "[role='alert']:visible, [role='status']:visible"}
        })
End Class

#End Region
