#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " Imports "

Imports System
Imports System.Collections.Generic
Imports System.ComponentModel
Imports System.Linq

#End Region

#Region " AppSettings.ChatGPT "

''' <summary>Maintains the stock ChatGPT selectors and their compatibility migrations.</summary>
Partial Public Class AppSettings
    ''' <summary>Stock ChatGPT series scope selector, including counted and composite menu labels.</summary>
    Friend Const ChatGPTDefaultSeriesScopeSelector As String = "text=/(?:\bimágenes\s+de\s+esta\s+serie\s*\(todas\)|\bimages\s+(?:in|of|from)\s+(?:this|the)\s+series\s*\(all\)|^\s*(?:\d+\s+)?(?:(?:todas\s+las\s+|las\s+)?imágenes\s+de\s+esta\s+serie|(?:all\s+)?images\s+(?:in|of|from)\s+(?:this|the)\s+series)\s*$)/i"

    ''' <summary>Populates missing ChatGPT selectors and upgrades recognized stock defaults.</summary>
    ''' <returns>True when a selector was updated; otherwise, False.</returns>
    Friend Function ApplyChatGPTSelectorDefaults() As Boolean
        If Me.Provider <> ChatProvider.ChatGPT Then Return False
        Dim defaults As New Dictionary(Of String, String)(StringComparer.Ordinal) From {
            {NameOf(NewChatSelector), "role=button[name=/^(Nuevo chat|New chat)$/i]"},
            {NameOf(SidebarMenuSelector), "role=button[name=/^(Mostrar barra lateral|Show sidebar|Open sidebar)$/i]"},
            {NameOf(EditorSelector), "role=textbox[name=/^(Pregunta a ChatGPT|Ask ChatGPT|Ask anything|Message ChatGPT)$/i]"},
            {NameOf(AttachmentMenuSelector), "role=button[name=/^(Añadir archivos y más|Add files and more|Add attachments|Add files and tools)$/i]"},
            {NameOf(UploadActionSelector), "role=button[name=/^(Añadir fotos y archivos|Add photos (?:and|&) files|Add files and photos|Upload files)\b/i]"},
            {NameOf(SendSelector), "role=button[name=/^(Enviar|Send|Send message|Send prompt)$/i]"},
            {NameOf(GeneratedImageSelector), "[data-testid='generated-image-preview'] img"},
            {NameOf(DownloadSelector), "[data-testid='generated-image-gallery'] button[aria-label^='Compartir imagen generada' i], [data-testid='generated-image-gallery'] button[aria-label^='Share generated image' i], [role='menu'][aria-label='Compartir imagen generada' i]:not(:has(button[aria-label^='Compartir imagen generada' i])), [role='menu'][aria-label='Share generated image' i]:not(:has(button[aria-label^='Share generated image' i])), [data-testid='generated-image-gallery'] [role='menu'][aria-label^='Compartir imagen generada ' i]:not(:has(button[aria-label^='Compartir imagen generada' i])), [data-testid='generated-image-gallery'] [role='menu'][aria-label^='Share generated image ' i]:not(:has(button[aria-label^='Share generated image' i]))"},
            {NameOf(DownloadDialogSelector), "role=dialog"},
            {NameOf(DownloadDialogButtonSelector), "role=button[name=/^(Descargar|Download|Download image)$/i]"},
            {NameOf(DownloadDialogCloseSelector), "role=button[name=/^(Cerrar diálogo|Close dialog|Close)$/i]"},
            {NameOf(UserTurnSelector), "[data-testid^='conversation-turn-'][data-turn='user'], [data-testid^='conversation-turn-']:not([data-turn]):has([data-message-author-role='user']), article[data-turn='user']:not([data-testid^='conversation-turn-'], [data-testid^='conversation-turn-'] *):not(:has([data-testid^='conversation-turn-'])), article:not([data-turn], [data-testid^='conversation-turn-'], [data-testid^='conversation-turn-'] *):has([data-message-author-role='user']):not(:has([data-message-author-role='assistant'], [data-testid^='conversation-turn-']))"},
            {NameOf(ResponseSelector), "[data-turn-key]:has([data-turn-transcript] [data-response-body])"},
            {NameOf(AttachmentPreviewSelector), "button[aria-label^='Eliminar archivo' i]:visible, button[aria-label^='Quitar archivo' i]:visible, button[aria-label^='Eliminar imagen' i]:visible, button[aria-label^='Remove file' i]:visible, button[aria-label^='Remove attachment' i]:visible, button[aria-label^='Remove image' i]:visible, button[aria-label^='Eliminar adjunto' i]:visible, button[aria-label^='Quitar adjunto' i]:visible, button[aria-label^='Eliminar imagen adjunta' i]:visible, button[data-testid='remove-attachment-button']:visible, button[data-testid='remove-file-button']:visible"},
            {NameOf(BusySelector), "button[data-testid='stop-button']:visible, button[aria-label='Detener generación' i]:visible, button[aria-label='Stop generating' i]:visible, button[aria-label='Stop generation' i]:visible, button[aria-label='Stop response' i]:visible"},
            {NameOf(CompletionSelector), "[data-talvt-turn-state='complete']"},
            {NameOf(NotificationSelector), "[role='alert']:visible, [role='status']:visible"},
            {NameOf(ImageScopeSelector), "text=/^\s*(Esta imagen|This image|Only this image)\s*$/i"},
            {NameOf(ImageSeriesScopeSelector), ChatGPTDefaultSeriesScopeSelector},
            {NameOf(ImageChoiceSelector), "role=button[name=/^(Elegir imagen 1|Choose image 1|Select image 1|Pick image 1|(?:I )?Prefer image 1)$/i]"}
        }
        Dim changed As Boolean = False
        ' Replace the inherited Gemini default in older ChatGPT settings only.
        If String.Equals(Me.SidebarMenuSelector, "role=button[name=/^(Menú principal|Main menu)$/i]", StringComparison.Ordinal) Then
            Me.SidebarMenuSelector = defaults(NameOf(SidebarMenuSelector))
            changed = True
        End If
        ' Upgrade the previous stock selector only; do not overwrite user calibration.
        Const previousPreview As String = "button[aria-label^='Eliminar archivo' i]:visible, button[aria-label^='Quitar archivo' i]:visible, button[aria-label^='Eliminar imagen' i]:visible, button[aria-label^='Remove file' i]:visible, button[aria-label^='Remove attachment' i]:visible, button[aria-label^='Remove image' i]:visible"
        If String.Equals(Me.AttachmentPreviewSelector, previousPreview, StringComparison.Ordinal) Then
            Me.AttachmentPreviewSelector = defaults(NameOf(AttachmentPreviewSelector))
            changed = True
        End If
        If String.Equals(Me.UserTurnSelector, "[data-testid^='conversation-turn-'][data-turn='user'], [data-testid^='conversation-turn-']:not([data-turn]):has([data-message-author-role='user'])", StringComparison.Ordinal) Then
            Me.UserTurnSelector = defaults(NameOf(UserTurnSelector))
            changed = True
        End If
        If String.Equals(Me.ResponseSelector, "[data-testid^='conversation-turn-'][data-turn='assistant'], [data-testid^='conversation-turn-']:not([data-turn]):has([data-message-author-role='assistant'])", StringComparison.Ordinal) Then
            Me.ResponseSelector = defaults(NameOf(ResponseSelector))
            changed = True
        End If
        ' Migrate the previous stock ChatGPT selectors; preserve custom calibrations.
        If String.Equals(Me.GeneratedImageSelector, "role=img[name=/^(Imagen generada|Generated image)/i]", StringComparison.Ordinal) Then
            Me.GeneratedImageSelector = defaults(NameOf(GeneratedImageSelector))
            changed = True
        End If
        If String.Equals(Me.DownloadSelector, "role=button[name=/^(Compartir imagen generada|Share generated image)$/i]", StringComparison.Ordinal) Then
            Me.DownloadSelector = defaults(NameOf(DownloadSelector))
            changed = True
        End If
        If String.Equals(Me.ResponseSelector, "[data-testid^='conversation-turn-'][data-turn='assistant'], [data-testid^='conversation-turn-']:not([data-turn]):has([data-message-author-role='assistant']), article[data-turn='assistant']:not([data-testid^='conversation-turn-'], [data-testid^='conversation-turn-'] *):not(:has([data-testid^='conversation-turn-'])), article:not([data-turn], [data-testid^='conversation-turn-'], [data-testid^='conversation-turn-'] *):has([data-message-author-role='assistant']):not(:has([data-message-author-role='user'], [data-testid^='conversation-turn-']))", StringComparison.Ordinal) Then
            Me.ResponseSelector = defaults(NameOf(ResponseSelector))
            changed = True
        End If
        If String.Equals(Me.CompletionSelector, "button[data-testid='copy-turn-action-button']:visible, button[aria-label='Copiar']:visible, button[aria-label='Copy']:visible, button[aria-label='Buena respuesta']:visible, button[aria-label='Good response']:visible", StringComparison.Ordinal) Then
            Me.CompletionSelector = defaults(NameOf(CompletionSelector))
            changed = True
        End If
        ' Migrate only exact previous stock values, not user-calibrated selectors.
        Dim previousDefaults As New Dictionary(Of String, String)(StringComparer.Ordinal) From {
            {NameOf(EditorSelector), "role=textbox[name=/^(Pregunta a ChatGPT|Ask ChatGPT)$/i]"},
            {NameOf(DownloadSelector), "[data-testid='generated-image-gallery'] button[aria-label^='Compartir imagen generada' i], [data-testid='generated-image-gallery'] button[aria-label^='Share generated image' i]"},
            {NameOf(AttachmentMenuSelector), "role=button[name=/^(Añadir archivos y más|Add files and more)$/i]"},
            {NameOf(UploadActionSelector), "role=button[name=/^(Añadir fotos y archivos|Add photos and files)/i]"},
            {NameOf(SendSelector), "role=button[name=/^(Enviar|Send)$/i]"},
            {NameOf(DownloadDialogButtonSelector), "role=button[name=/^(Descargar|Download)$/i]"},
            {NameOf(DownloadDialogCloseSelector), "role=button[name=/^(Cerrar diálogo|Close dialog)$/i]"},
            {NameOf(BusySelector), "button[data-testid='stop-button']:visible, button[aria-label='Detener generación']:visible, button[aria-label='Stop generating']:visible"},
            {NameOf(ImageScopeSelector), "text=/^\s*(Esta imagen|This image)\s*$/i"},
            {NameOf(ImageSeriesScopeSelector), "text=/^\s*(?:(?:Todas las |Las )?imágenes de esta serie(?:\s*\(todas\))?|(?:All )?images (?:in|of|from) (?:this|the) series(?:\s*\(all\))?)\s*$/i"},
            {NameOf(ImageChoiceSelector), "role=button[name=/^(Elegir imagen 1|Choose image 1|Select image 1|Pick image 1)$/i]"}
        }
        For Each entry As KeyValuePair(Of String, String) In defaults
            Dim prop As PropertyDescriptor = TypeDescriptor.GetProperties(Me)(entry.Key)
            Dim current As String = TryCast(prop.GetValue(Me), String)
            Dim previous As String = Nothing
            If Not SelectorConfigured(current) OrElse
                (previousDefaults.TryGetValue(entry.Key, previous) AndAlso String.Equals(current, previous, StringComparison.Ordinal)) Then
                prop.SetValue(Me, entry.Value)
                changed = True
            End If
        Next
        Return changed
    End Function
End Class

#End Region
