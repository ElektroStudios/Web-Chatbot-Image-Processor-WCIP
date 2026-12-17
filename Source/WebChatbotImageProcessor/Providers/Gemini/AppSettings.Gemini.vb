#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " Imports "

Imports System
Imports System.Collections.Generic

#End Region

#Region " AppSettings.Gemini "

''' <summary>Defines Gemini stock selectors and exact legacy selector migrations.</summary>
Partial Public Class AppSettings
    ''' <summary>The default Gemini web application URL.</summary>
    Public Const GeminiUrl As String = "https://gemini.google.com/app"

    ''' <summary>Previous Gemini stock values eligible for migration of <see cref="EditorSelector"/>.</summary>
    Private Shared ReadOnly GeminiLegacyEditorSelectorValues As String() = {
        "rich-textarea [contenteditable='true']:visible, .ql-editor[contenteditable='true']:visible",
        "role=textbox[name=/Introduce una petición para|Enter a prompt|Type a prompt/i]"
    }

    ''' <summary>Previous Gemini stock values eligible for migration of <see cref="SendSelector"/>.</summary>
    Private Shared ReadOnly GeminiLegacySendSelectorValues As String() = {
        "button[aria-label='Send message']:visible, button[aria-label='Send prompt']:visible, button[aria-label='Send']:visible",
        "role=button[name=/^(Enviar mensaje|Send message|Send prompt|Send)$/i]"
    }

    ''' <summary>Previous Gemini stock values eligible for migration of <see cref="ResponseSelector"/>.</summary>
    Private Shared ReadOnly GeminiLegacyResponseSelectorValues As String() = {
        "model-response"
    }

    ''' <summary>Previous Gemini stock values eligible for migration of <see cref="AttachmentMenuSelector"/>.</summary>
    Private Shared ReadOnly GeminiLegacyAttachmentMenuSelectorValues As String() = {
        "button[aria-label='Open upload file menu']:visible, button[aria-label='Add files']:visible, button[aria-label='Upload files']:visible",
        "role=button[name=/^(Abrir menú de subida de archivos|Abrir menú para subir archivos|Añadir archivos|Adjuntar archivos|Subir archivos|Open upload file menu|Add files|Upload files|Attach files)$/i]",
        "role=button[name=/^(Subidas y herramientas|Uploads and tools|Upload files|Add files|Attach files)$/i]"
    }

    ''' <summary>Previous Gemini stock values eligible for migration of <see cref="UploadActionSelector"/>.</summary>
    Private Shared ReadOnly GeminiLegacyUploadActionSelectorValues As String() = {
        "button:has-text('Upload files'):visible, [role='menuitem']:has-text('Upload files'):visible",
        "button:has-text('Subir archivos'):visible, [role='menuitem']:has-text('Subir archivos'):visible, button:has-text('Upload files'):visible, [role='menuitem']:has-text('Upload files'):visible",
        "role=menuitem[name=/^\s*(?:Archivos|Files|Upload files|Subir archivos)\b/i]",
        "role=menuitem[name=/^Archivos\.\s*Documentos,\s*datos,|^Files\b|^Upload files\b/i]"
    }

    ''' <summary>Previous Gemini stock values eligible for migration of <see cref="AttachmentPreviewSelector"/>.</summary>
    Private Shared ReadOnly GeminiLegacyAttachmentPreviewSelectorValues As String() = {
        "button[aria-label*='Remove file' i]:visible, button[aria-label*='Remove attachment' i]:visible, button[aria-label*='Remove image' i]:visible, button[aria-label*='Remove uploaded' i]:visible",
        "[data-test-id='textarea-wrapper'] button[aria-label*='Remove' i]:visible, [data-test-id='textarea-wrapper'] button[aria-label*='Quitar' i]:visible, [data-test-id='textarea-wrapper'] button[aria-label*='Eliminar' i]:visible, button[aria-label*='Remove file' i]:visible, button[aria-label*='Remove attachment' i]:visible, button[aria-label*='Remove image' i]:visible, button[aria-label*='Quitar archivo' i]:visible, button[aria-label*='Quitar imagen' i]:visible, button[aria-label*='Eliminar archivo' i]:visible, button[aria-label*='Eliminar imagen' i]:visible",
        "role=button[name=/^(Eliminar archivo adjunto|Remove attachment|Remove file)$/i]"
    }

    ''' <summary>Previous Gemini stock values eligible for migration of <see cref="BusySelector"/>.</summary>
    Private Shared ReadOnly GeminiLegacyBusySelectorValues As String() = {
        "button[aria-label='Stop response']:visible, button[aria-label='Stop generating']:visible, button[aria-label='Stop']:visible",
        "role=button[name=/^(Detener respuesta|Detener generación|Detener|Parar respuesta|Stop response|Stop generating|Stop)$/i]"
    }

    ''' <summary>Previous Gemini stock values eligible for migration of <see cref="CompletionSelector"/>.</summary>
    Private Shared ReadOnly GeminiLegacyCompletionSelectorValues As String() = {
        "button[aria-label*='Good response' i]:visible, button[aria-label*='Bad response' i]:visible, button[aria-label='Copy']:visible, button[aria-label='Copy response']:visible",
        "role=button[name=/^(Buena respuesta|Mala respuesta|Good response|Bad response)$/i]",
        "role=button[name=/^(Buena respuesta|Mala respuesta|Respuesta buena|Respuesta mala|Me gusta|No me gusta|Copiar|Copiar respuesta|Good response|Bad response|Copy|Copy response)$/i]"
    }

    ''' <summary>Previous Gemini stock values eligible for migration of <see cref="DownloadSelector"/>.</summary>
    Private Shared ReadOnly GeminiLegacyDownloadSelectorValues As String() = {
        "button[aria-label*='Download full size' i], button[title*='Download full size' i], [role='button'][aria-label*='Download full size' i]",
        "role=button[name=/Descargar imagen a tamaño|Download full.size/i]"
    }

    ''' <summary>Creates the Gemini selector configuration contract.</summary>
    ''' <returns>Stock selectors and recognized legacy values for this provider.</returns>
    Friend Shared Function CreateGeminiSelectorSettings() As ProviderSelectorSettings
        Dim defaults As New Dictionary(Of String, String)(StringComparer.Ordinal) From {
            {NameOf(AppSettings.NewChatSelector), "[data-test-id='overflow-container'] >> role=link[name=/Nueva conversación|New chat|New conversation/i]"},
            {NameOf(AppSettings.SidebarMenuSelector), "role=button[name=/^(Menú principal|Main menu)$/i]"},
            {NameOf(AppSettings.EditorSelector), "role=textbox[name=/Introduce una petición para|Enter (?:a|your) prompt|Type (?:a|your) prompt|Ask Gemini/i]"},
            {NameOf(AppSettings.AttachmentMenuSelector), "role=button[name=/^(Subidas y herramientas|Uploads? and tools|Abrir menú de subida de archivos|Abrir menú para subir archivos|Añadir archivos|Adjuntar archivos|Subir archivos|Open upload file menu|Add files|Upload files|Attach files|Add files and tools)$/i]"},
            {NameOf(AppSettings.UploadActionSelector), "role=menuitem[name=/^\s*(?:Archivos|Files|Upload files|Subir archivos|Upload a file|Choose files|Upload from device)\b/i]"},
            {NameOf(AppSettings.AttachmentPreviewSelector), "role=button[name=/^(Eliminar archivo adjunto|Remove attachment|Remove file|Remove attached file|Remove image|Remove uploaded file|Delete attachment)$/i]"},
            {NameOf(AppSettings.SendSelector), "role=button[name=/^(Enviar mensaje|Send message|Send prompt|Send|Submit prompt)$/i]"},
            {NameOf(AppSettings.UserTurnSelector), "user-query"},
            {NameOf(AppSettings.ResponseSelector), "model-response, [id^='model-response-message-content']:not(model-response *)"},
            {NameOf(AppSettings.BusySelector), "role=button[name=/^(Detener respuesta|Detener generación|Detener|Parar respuesta|Stop response|Stop generating|Stop|Stop generation|Stop generating response)$/i]"},
            {NameOf(AppSettings.CompletionSelector), "role=button[name=/^(Buena respuesta|Mala respuesta|Good response|Bad response|Thumbs up|Thumbs down|Like response|Dislike response)$/i]"},
            {NameOf(AppSettings.GeneratedImageSelector), "generated-image img, img.generated-image, image-generation-result img"},
            {NameOf(AppSettings.DownloadSelector), "role=button[name=/Descargar imagen a tamaño|Download (?:(?:the )?image (?:at|in) )?full[-\s\u2010\u2011]size/i]"},
            {NameOf(AppSettings.NotificationSelector), "[role='alert']:visible, [role='status']:visible, mat-snack-bar-container:visible"}
        }
        Dim legacy As New Dictionary(Of String, String())(StringComparer.Ordinal) From {
            {NameOf(AppSettings.EditorSelector), GeminiLegacyEditorSelectorValues},
            {NameOf(AppSettings.SendSelector), GeminiLegacySendSelectorValues},
            {NameOf(AppSettings.ResponseSelector), GeminiLegacyResponseSelectorValues},
            {NameOf(AppSettings.AttachmentMenuSelector), GeminiLegacyAttachmentMenuSelectorValues},
            {NameOf(AppSettings.UploadActionSelector), GeminiLegacyUploadActionSelectorValues},
            {NameOf(AppSettings.AttachmentPreviewSelector), GeminiLegacyAttachmentPreviewSelectorValues},
            {NameOf(AppSettings.BusySelector), GeminiLegacyBusySelectorValues},
            {NameOf(AppSettings.CompletionSelector), GeminiLegacyCompletionSelectorValues},
            {NameOf(AppSettings.DownloadSelector), GeminiLegacyDownloadSelectorValues}
        }
        Return New ProviderSelectorSettings(defaults, legacy, fillMissingOnUpgrade:=False)
    End Function
End Class

#End Region
