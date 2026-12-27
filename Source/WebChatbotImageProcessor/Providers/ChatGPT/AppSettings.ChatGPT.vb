#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " Imports "

Imports System
Imports System.Collections.Generic

#End Region

#Region " AppSettings.ChatGPT "

''' <summary>Defines ChatGPT stock selectors and exact legacy selector migrations.</summary>
Partial Public Class AppSettings
    ''' <summary>Stock ChatGPT series scope selector, including counted and composite menu labels.</summary>
    Friend Const ChatGPTDefaultSeriesScopeSelector As String = "text=/(?:\bimágenes\s+de\s+esta\s+serie\s*\(todas\)|\bimages\s+(?:in|of|from)\s+(?:this|the)\s+series\s*\(all\)|^\s*(?:\d+\s+)?(?:(?:todas\s+las\s+|las\s+)?imágenes\s+de\s+esta\s+serie|(?:all\s+)?images\s+(?:in|of|from)\s+(?:this|the)\s+series)\s*$)/i"

    ''' <summary>Previous ChatGPT stock values eligible for migration of <see cref="SidebarMenuSelector"/>.</summary>
    Private Shared ReadOnly ChatGPTLegacySidebarMenuSelectorValues As String() = {
        "role=button[name=/^(Menú principal|Main menu)$/i]"
    }

    ''' <summary>Previous ChatGPT stock values eligible for migration of <see cref="AttachmentPreviewSelector"/>.</summary>
    Private Shared ReadOnly ChatGPTLegacyAttachmentPreviewSelectorValues As String() = {
        "button[aria-label^='Eliminar archivo' i]:visible, button[aria-label^='Quitar archivo' i]:visible, button[aria-label^='Eliminar imagen' i]:visible, button[aria-label^='Remove file' i]:visible, button[aria-label^='Remove attachment' i]:visible, button[aria-label^='Remove image' i]:visible"
    }

    ''' <summary>Previous ChatGPT stock values eligible for migration of <see cref="UserTurnSelector"/>.</summary>
    Private Shared ReadOnly ChatGPTLegacyUserTurnSelectorValues As String() = {
        "[data-testid^='conversation-turn-'][data-turn='user'], [data-testid^='conversation-turn-']:not([data-turn]):has([data-message-author-role='user'])"
    }

    ''' <summary>Previous ChatGPT stock values eligible for migration of <see cref="ResponseSelector"/>.</summary>
    Private Shared ReadOnly ChatGPTLegacyResponseSelectorValues As String() = {
        "[data-testid^='conversation-turn-'][data-turn='assistant'], [data-testid^='conversation-turn-']:not([data-turn]):has([data-message-author-role='assistant'])",
        "[data-testid^='conversation-turn-'][data-turn='assistant'], [data-testid^='conversation-turn-']:not([data-turn]):has([data-message-author-role='assistant']), article[data-turn='assistant']:not([data-testid^='conversation-turn-'], [data-testid^='conversation-turn-'] *):not(:has([data-testid^='conversation-turn-'])), article:not([data-turn], [data-testid^='conversation-turn-'], [data-testid^='conversation-turn-'] *):has([data-message-author-role='assistant']):not(:has([data-message-author-role='user'], [data-testid^='conversation-turn-']))"
    }

    ''' <summary>Previous ChatGPT stock values eligible for migration of <see cref="GeneratedImageSelector"/>.</summary>
    Private Shared ReadOnly ChatGPTLegacyGeneratedImageSelectorValues As String() = {
        "role=img[name=/^(Imagen generada|Generated image)/i]"
    }

    ''' <summary>Previous ChatGPT stock values eligible for migration of <see cref="DownloadSelector"/>.</summary>
    Private Shared ReadOnly ChatGPTLegacyDownloadSelectorValues As String() = {
        "role=button[name=/^(Compartir imagen generada|Share generated image)$/i]",
        "[data-testid='generated-image-gallery'] button[aria-label^='Compartir imagen generada' i], [data-testid='generated-image-gallery'] button[aria-label^='Share generated image' i]"
    }

    ''' <summary>Previous ChatGPT stock values eligible for migration of <see cref="CompletionSelector"/>.</summary>
    Private Shared ReadOnly ChatGPTLegacyCompletionSelectorValues As String() = {
        "button[data-testid='copy-turn-action-button']:visible, button[aria-label='Copiar']:visible, button[aria-label='Copy']:visible, button[aria-label='Buena respuesta']:visible, button[aria-label='Good response']:visible"
    }

    ''' <summary>Previous ChatGPT stock values eligible for migration of <see cref="EditorSelector"/>.</summary>
    Private Shared ReadOnly ChatGPTLegacyEditorSelectorValues As String() = {
        "role=textbox[name=/^(Pregunta a ChatGPT|Ask ChatGPT)$/i]"
    }

    ''' <summary>Previous ChatGPT stock values eligible for migration of <see cref="AttachmentMenuSelector"/>.</summary>
    Private Shared ReadOnly ChatGPTLegacyAttachmentMenuSelectorValues As String() = {
        "role=button[name=/^(Añadir archivos y más|Add files and more)$/i]"
    }

    ''' <summary>Previous ChatGPT stock values eligible for migration of <see cref="UploadActionSelector"/>.</summary>
    Private Shared ReadOnly ChatGPTLegacyUploadActionSelectorValues As String() = {
        "role=button[name=/^(Añadir fotos y archivos|Add photos and files)/i]"
    }

    ''' <summary>Previous ChatGPT stock values eligible for migration of <see cref="SendSelector"/>.</summary>
    Private Shared ReadOnly ChatGPTLegacySendSelectorValues As String() = {
        "role=button[name=/^(Enviar|Send)$/i]"
    }

    ''' <summary>Previous ChatGPT stock values eligible for migration of <see cref="DownloadDialogButtonSelector"/>.</summary>
    Private Shared ReadOnly ChatGPTLegacyDownloadDialogButtonSelectorValues As String() = {
        "role=button[name=/^(Descargar|Download)$/i]"
    }

    ''' <summary>Previous ChatGPT stock values eligible for migration of <see cref="DownloadDialogCloseSelector"/>.</summary>
    Private Shared ReadOnly ChatGPTLegacyDownloadDialogCloseSelectorValues As String() = {
        "role=button[name=/^(Cerrar diálogo|Close dialog)$/i]"
    }

    ''' <summary>Previous ChatGPT stock values eligible for migration of <see cref="BusySelector"/>.</summary>
    Private Shared ReadOnly ChatGPTLegacyBusySelectorValues As String() = {
        "button[data-testid='stop-button']:visible, button[aria-label='Detener generación']:visible, button[aria-label='Stop generating']:visible"
    }

    ''' <summary>Previous ChatGPT stock values eligible for migration of <see cref="ImageScopeSelector"/>.</summary>
    Private Shared ReadOnly ChatGPTLegacyImageScopeSelectorValues As String() = {
        "text=/^\s*(Esta imagen|This image)\s*$/i"
    }

    ''' <summary>Previous ChatGPT stock values eligible for migration of <see cref="ImageSeriesScopeSelector"/>.</summary>
    Private Shared ReadOnly ChatGPTLegacyImageSeriesScopeSelectorValues As String() = {
        "text=/^\s*(?:(?:Todas las |Las )?imágenes de esta serie(?:\s*\(todas\))?|(?:All )?images (?:in|of|from) (?:this|the) series(?:\s*\(all\))?)\s*$/i"
    }

    ''' <summary>Previous ChatGPT stock values eligible for migration of <see cref="ImageChoiceSelector"/>.</summary>
    Private Shared ReadOnly ChatGPTLegacyImageChoiceSelectorValues As String() = {
        "role=button[name=/^(Elegir imagen 1|Choose image 1|Select image 1|Pick image 1)$/i]"
    }

    ''' <summary>Creates the ChatGPT selector configuration contract.</summary>
    ''' <returns>Stock selectors and recognized legacy values for this provider.</returns>
    Friend Shared Function CreateChatGPTSelectorSettings() As ProviderSelectorSettings
        Dim defaults As New Dictionary(Of String, String)(StringComparer.Ordinal) From {
            {NameOf(AppSettings.NewChatSelector), "role=button[name=/^(Nuevo chat|New chat)$/i]"},
            {NameOf(AppSettings.SidebarMenuSelector), "role=button[name=/^(Mostrar barra lateral|Show sidebar|Open sidebar)$/i]"},
            {NameOf(AppSettings.EditorSelector), "role=textbox[name=/^(Pregunta a ChatGPT|Ask ChatGPT|Ask anything|Message ChatGPT|Trabaja con ChatGPT|Work with ChatGPT)$/i]"},
            {NameOf(AppSettings.AttachmentMenuSelector), "role=button[name=/^(Añadir archivos y más|Add files and more|Add attachments|Add files and tools)$/i]"},
            {NameOf(AppSettings.UploadActionSelector), "role=button[name=/^(Añadir fotos y archivos|Add photos (?:and|&) files|Add files and photos|Upload files)\b/i]"},
            {NameOf(AppSettings.SendSelector), "role=button[name=/^(Enviar|Send|Send message|Send prompt)$/i]"},
            {NameOf(AppSettings.GeneratedImageSelector), "[data-testid='generated-image-preview'] img"},
            {NameOf(AppSettings.DownloadSelector), "[data-testid='generated-image-gallery'] button[aria-label^='Compartir imagen generada' i], [data-testid='generated-image-gallery'] button[aria-label^='Share generated image' i], [role='menu'][aria-label='Compartir imagen generada' i]:not(:has(button[aria-label^='Compartir imagen generada' i])), [role='menu'][aria-label='Share generated image' i]:not(:has(button[aria-label^='Share generated image' i])), [data-testid='generated-image-gallery'] [role='menu'][aria-label^='Compartir imagen generada ' i]:not(:has(button[aria-label^='Compartir imagen generada' i])), [data-testid='generated-image-gallery'] [role='menu'][aria-label^='Share generated image ' i]:not(:has(button[aria-label^='Share generated image' i]))"},
            {NameOf(AppSettings.DownloadDialogSelector), "role=dialog"},
            {NameOf(AppSettings.DownloadDialogButtonSelector), "role=button[name=/^(Descargar|Download|Download image)$/i]"},
            {NameOf(AppSettings.DownloadDialogCloseSelector), "role=button[name=/^(Cerrar diálogo|Close dialog|Close)$/i]"},
            {NameOf(AppSettings.UserTurnSelector), "[data-testid^='conversation-turn-'][data-turn='user'], [data-testid^='conversation-turn-']:not([data-turn]):has([data-message-author-role='user']), article[data-turn='user']:not([data-testid^='conversation-turn-'], [data-testid^='conversation-turn-'] *):not(:has([data-testid^='conversation-turn-'])), article:not([data-turn], [data-testid^='conversation-turn-'], [data-testid^='conversation-turn-'] *):has([data-message-author-role='user']):not(:has([data-message-author-role='assistant'], [data-testid^='conversation-turn-']))"},
            {NameOf(AppSettings.ResponseSelector), "[data-turn-key]:has([data-turn-transcript] [data-response-body])"},
            {NameOf(AppSettings.AttachmentPreviewSelector), "button[aria-label^='Eliminar archivo' i]:visible, button[aria-label^='Quitar archivo' i]:visible, button[aria-label^='Eliminar imagen' i]:visible, button[aria-label^='Remove file' i]:visible, button[aria-label^='Remove attachment' i]:visible, button[aria-label^='Remove image' i]:visible, button[aria-label^='Eliminar adjunto' i]:visible, button[aria-label^='Quitar adjunto' i]:visible, button[aria-label^='Eliminar imagen adjunta' i]:visible, button[data-testid='remove-attachment-button']:visible, button[data-testid='remove-file-button']:visible"},
            {NameOf(AppSettings.BusySelector), "button[data-testid='stop-button']:visible, button[aria-label='Detener generación' i]:visible, button[aria-label='Stop generating' i]:visible, button[aria-label='Stop generation' i]:visible, button[aria-label='Stop response' i]:visible"},
            {NameOf(AppSettings.CompletionSelector), "[data-talvt-turn-state='complete']"},
            {NameOf(AppSettings.NotificationSelector), "[role='alert']:visible, [role='status']:visible"},
            {NameOf(AppSettings.ImageScopeSelector), "text=/^\s*(Esta imagen|This image|Only this image)\s*$/i"},
            {NameOf(AppSettings.ImageSeriesScopeSelector), ChatGPTDefaultSeriesScopeSelector},
            {NameOf(AppSettings.ImageChoiceSelector), "role=button[name=/^(Elegir imagen 1|Choose image 1|Select image 1|Pick image 1|(?:I )?Prefer image 1)$/i]"}
        }
        Dim legacy As New Dictionary(Of String, String())(StringComparer.Ordinal) From {
            {NameOf(AppSettings.SidebarMenuSelector), ChatGPTLegacySidebarMenuSelectorValues},
            {NameOf(AppSettings.AttachmentPreviewSelector), ChatGPTLegacyAttachmentPreviewSelectorValues},
            {NameOf(AppSettings.UserTurnSelector), ChatGPTLegacyUserTurnSelectorValues},
            {NameOf(AppSettings.ResponseSelector), ChatGPTLegacyResponseSelectorValues},
            {NameOf(AppSettings.GeneratedImageSelector), ChatGPTLegacyGeneratedImageSelectorValues},
            {NameOf(AppSettings.DownloadSelector), ChatGPTLegacyDownloadSelectorValues},
            {NameOf(AppSettings.CompletionSelector), ChatGPTLegacyCompletionSelectorValues},
            {NameOf(AppSettings.EditorSelector), ChatGPTLegacyEditorSelectorValues},
            {NameOf(AppSettings.AttachmentMenuSelector), ChatGPTLegacyAttachmentMenuSelectorValues},
            {NameOf(AppSettings.UploadActionSelector), ChatGPTLegacyUploadActionSelectorValues},
            {NameOf(AppSettings.SendSelector), ChatGPTLegacySendSelectorValues},
            {NameOf(AppSettings.DownloadDialogButtonSelector), ChatGPTLegacyDownloadDialogButtonSelectorValues},
            {NameOf(AppSettings.DownloadDialogCloseSelector), ChatGPTLegacyDownloadDialogCloseSelectorValues},
            {NameOf(AppSettings.BusySelector), ChatGPTLegacyBusySelectorValues},
            {NameOf(AppSettings.ImageScopeSelector), ChatGPTLegacyImageScopeSelectorValues},
            {NameOf(AppSettings.ImageSeriesScopeSelector), ChatGPTLegacyImageSeriesScopeSelectorValues},
            {NameOf(AppSettings.ImageChoiceSelector), ChatGPTLegacyImageChoiceSelectorValues}
        }
        Return New ProviderSelectorSettings(defaults, legacy, fillMissingOnUpgrade:=True)
    End Function
End Class

#End Region
