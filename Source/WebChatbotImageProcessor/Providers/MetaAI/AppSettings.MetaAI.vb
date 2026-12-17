#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " Imports "

Imports System
Imports System.Collections.Generic

#End Region

#Region " AppSettings.MetaAI "

''' <summary>Defines MetaAI stock selectors and exact legacy selector migrations.</summary>
Partial Public Class AppSettings
    ''' <summary>Previous Meta AI stock preview selector, which only accepted temporary blob URLs.</summary>
    Private Const LegacyMetaAttachmentPreviewSelector As String = "img[alt][src^='blob:']:not([data-message-item='true'] *):visible"
    ''' <summary>Identifies named image previews outside conversation messages regardless of their source URL.</summary>
    Private Const MetaAttachmentPreviewSelector As String = "img:is([alt$='.jpg' i], [alt$='.jpeg' i], [alt$='.png' i], [alt$='.webp' i], [alt$='.bmp' i], [alt$='.gif' i], [alt$='.avif' i], [alt$='.heic' i], [alt$='.heif' i]):not([data-message-item='true'] *, [data-testid='ur-image-tile']):visible"

    ''' <summary>Creates the MetaAI selector configuration contract.</summary>
    ''' <returns>Stock selectors and recognized legacy values for this provider.</returns>
    Friend Shared Function CreateMetaAISelectorSettings() As ProviderSelectorSettings
        Dim defaults As New Dictionary(Of String, String)(StringComparer.Ordinal) From {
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
            {NameOf(AppSettings.DownloadSelector), $"[class~='group/media-item']:has(img[data-testid='ur-image-tile']) >> {ProviderSelectorSettings.DirectDownloadNameSelector}"},
            {NameOf(AppSettings.NotificationSelector), "[role='alert']:visible, [role='status']:visible"}
        }
        Dim legacy As New Dictionary(Of String, String())(StringComparer.Ordinal) From {
            {NameOf(AppSettings.AttachmentPreviewSelector), New String() {
                LegacyMetaAttachmentPreviewSelector}}
        }
        Return New ProviderSelectorSettings(defaults, legacy, fillMissingOnUpgrade:=True)
    End Function
End Class

#End Region
