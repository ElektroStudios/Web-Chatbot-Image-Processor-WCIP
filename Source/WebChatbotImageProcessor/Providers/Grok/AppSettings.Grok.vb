#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " Imports "

Imports System
Imports System.Collections.Generic

#End Region

#Region " AppSettings.Grok "

''' <summary>Defines Grok stock selectors and exact legacy selector migrations.</summary>
Partial Public Class AppSettings
    ''' <summary>Creates the Grok selector configuration contract.</summary>
    ''' <returns>Stock selectors and recognized legacy values for this provider.</returns>
    Friend Shared Function CreateGrokSelectorSettings() As ProviderSelectorSettings
        Dim defaults As New Dictionary(Of String, String)(StringComparer.Ordinal) From {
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
            {NameOf(AppSettings.DownloadSelector), $"[data-generated-image-tile] >> {ProviderSelectorSettings.DirectDownloadNameSelector}"},
            {NameOf(AppSettings.NotificationSelector), "[role='alert']:visible, [role='status']:visible"}
        }
        Dim legacy As New Dictionary(Of String, String())(StringComparer.Ordinal)
        Return New ProviderSelectorSettings(defaults, legacy, fillMissingOnUpgrade:=True)
    End Function
End Class

#End Region
