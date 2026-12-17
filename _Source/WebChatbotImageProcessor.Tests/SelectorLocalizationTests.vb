#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " Imports "

Imports System
Imports System.ComponentModel
Imports System.Text.RegularExpressions

Imports WebChatbotImageProcessor

Imports Xunit

#End Region

#Region " SelectorLocalizationTests "

''' <summary>Regression coverage for bilingual selectors and safe settings migration.</summary>
Public NotInheritable Class SelectorLocalizationTests

    ''' <summary>Initializes a new instance of the <see cref="SelectorLocalizationTests"/> class.</summary>
    Public Sub New()
    End Sub

    ''' <summary>Upgrades previous stock selectors, preserves custom selectors and is idempotent.</summary>
    ''' <param name="provider">Provider whose settings are being migrated.</param>
    ''' <param name="propertyName">Selector property being upgraded.</param>
    ''' <param name="previous">Recognized historical stock value.</param>
    <Theory>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.EditorSelector), "rich-textarea [contenteditable='true']:visible, .ql-editor[contenteditable='true']:visible")>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.EditorSelector), "role=textbox[name=/Introduce una petición para|Enter a prompt|Type a prompt/i]")>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.SendSelector), "button[aria-label='Send message']:visible, button[aria-label='Send prompt']:visible, button[aria-label='Send']:visible")>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.SendSelector), "role=button[name=/^(Enviar mensaje|Send message|Send prompt|Send)$/i]")>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.ResponseSelector), "model-response")>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.AttachmentMenuSelector), "button[aria-label='Open upload file menu']:visible, button[aria-label='Add files']:visible, button[aria-label='Upload files']:visible")>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.AttachmentMenuSelector), "role=button[name=/^(Abrir menú de subida de archivos|Abrir menú para subir archivos|Añadir archivos|Adjuntar archivos|Subir archivos|Open upload file menu|Add files|Upload files|Attach files)$/i]")>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.AttachmentMenuSelector), "role=button[name=/^(Subidas y herramientas|Uploads and tools|Upload files|Add files|Attach files)$/i]")>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.UploadActionSelector), "button:has-text('Upload files'):visible, [role='menuitem']:has-text('Upload files'):visible")>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.UploadActionSelector), "button:has-text('Subir archivos'):visible, [role='menuitem']:has-text('Subir archivos'):visible, button:has-text('Upload files'):visible, [role='menuitem']:has-text('Upload files'):visible")>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.UploadActionSelector), "role=menuitem[name=/^\s*(?:Archivos|Files|Upload files|Subir archivos)\b/i]")>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.UploadActionSelector), "role=menuitem[name=/^Archivos\.\s*Documentos,\s*datos,|^Files\b|^Upload files\b/i]")>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.AttachmentPreviewSelector), "button[aria-label*='Remove file' i]:visible, button[aria-label*='Remove attachment' i]:visible, button[aria-label*='Remove image' i]:visible, button[aria-label*='Remove uploaded' i]:visible")>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.AttachmentPreviewSelector), "[data-test-id='textarea-wrapper'] button[aria-label*='Remove' i]:visible, [data-test-id='textarea-wrapper'] button[aria-label*='Quitar' i]:visible, [data-test-id='textarea-wrapper'] button[aria-label*='Eliminar' i]:visible, button[aria-label*='Remove file' i]:visible, button[aria-label*='Remove attachment' i]:visible, button[aria-label*='Remove image' i]:visible, button[aria-label*='Quitar archivo' i]:visible, button[aria-label*='Quitar imagen' i]:visible, button[aria-label*='Eliminar archivo' i]:visible, button[aria-label*='Eliminar imagen' i]:visible")>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.AttachmentPreviewSelector), "role=button[name=/^(Eliminar archivo adjunto|Remove attachment|Remove file)$/i]")>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.BusySelector), "button[aria-label='Stop response']:visible, button[aria-label='Stop generating']:visible, button[aria-label='Stop']:visible")>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.BusySelector), "role=button[name=/^(Detener respuesta|Detener generación|Detener|Parar respuesta|Stop response|Stop generating|Stop)$/i]")>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.CompletionSelector), "button[aria-label*='Good response' i]:visible, button[aria-label*='Bad response' i]:visible, button[aria-label='Copy']:visible, button[aria-label='Copy response']:visible")>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.CompletionSelector), "role=button[name=/^(Buena respuesta|Mala respuesta|Good response|Bad response)$/i]")>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.CompletionSelector), "role=button[name=/^(Buena respuesta|Mala respuesta|Respuesta buena|Respuesta mala|Me gusta|No me gusta|Copiar|Copiar respuesta|Good response|Bad response|Copy|Copy response)$/i]")>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.DownloadSelector), "button[aria-label*='Download full size' i], button[title*='Download full size' i], [role='button'][aria-label*='Download full size' i]")>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.DownloadSelector), "role=button[name=/Descargar imagen a tamaño|Download full.size/i]")>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.EditorSelector), "role=textbox[name=/^(Pregunta a ChatGPT|Ask ChatGPT)$/i]")>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.AttachmentMenuSelector), "role=button[name=/^(Añadir archivos y más|Add files and more)$/i]")>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.UploadActionSelector), "role=button[name=/^(Añadir fotos y archivos|Add photos and files)/i]")>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.SendSelector), "role=button[name=/^(Enviar|Send)$/i]")>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.DownloadDialogButtonSelector), "role=button[name=/^(Descargar|Download)$/i]")>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.DownloadDialogCloseSelector), "role=button[name=/^(Cerrar diálogo|Close dialog)$/i]")>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.BusySelector), "button[data-testid='stop-button']:visible, button[aria-label='Detener generación']:visible, button[aria-label='Stop generating']:visible")>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.ImageScopeSelector), "text=/^\s*(Esta imagen|This image)\s*$/i")>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.ImageChoiceSelector), "role=button[name=/^(Elegir imagen 1|Choose image 1|Select image 1|Pick image 1)$/i]")>
    Public Sub MigratesStockSelectors(provider As ChatProvider, propertyName As String, previous As String)
        Dim settings As AppSettings = AppSettings.Defaults(provider)
        Dim prop As PropertyDescriptor = TypeDescriptor.GetProperties(settings)(propertyName)
        Dim expected As String = DirectCast(prop.GetValue(settings), String)
        Xunit.Assert.NotEqual(previous, expected, StringComparer.OrdinalIgnoreCase)
        prop.SetValue(settings, previous)
        settings.MaxImagesPerConversation = 7
        Xunit.Assert.True(Upgrade(settings))
        Xunit.Assert.Equal(expected, DirectCast(prop.GetValue(settings), String))
        Xunit.Assert.Equal(7, settings.MaxImagesPerConversation)
        Xunit.Assert.False(Upgrade(settings))

        Const custom As String = "button[data-testid='custom-control']"
        prop.SetValue(settings, custom)
        Xunit.Assert.False(Upgrade(settings))
        Xunit.Assert.Equal(custom, DirectCast(prop.GetValue(settings), String))
    End Sub

    ''' <summary>Exercises the accessible-name patterns against supported and unrelated names.</summary>
    ''' <param name="provider">Provider whose default selector is checked.</param>
    ''' <param name="propertyName">Selector property or Gemini menu constant.</param>
    ''' <param name="accessibleName">Name of a hypothetical control.</param>
    ''' <param name="expected">Whether the name should match.</param>
    <Theory>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.EditorSelector), "Introduce una petición para Gemini", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.EditorSelector), "Enter a prompt", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.EditorSelector), "Enter your prompt", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.EditorSelector), "Type a prompt", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.EditorSelector), "TYPE YOUR PROMPT", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.EditorSelector), "Ask Gemini", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.EditorSelector), "Search conversations", False)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.AttachmentMenuSelector), "Subidas y herramientas", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.AttachmentMenuSelector), "Uploads and tools", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.AttachmentMenuSelector), "Upload and tools", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.AttachmentMenuSelector), "Abrir menú de subida de archivos", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.AttachmentMenuSelector), "Abrir menú para subir archivos", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.AttachmentMenuSelector), "Añadir archivos", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.AttachmentMenuSelector), "Adjuntar archivos", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.AttachmentMenuSelector), "Subir archivos", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.AttachmentMenuSelector), "OPEN UPLOAD FILE MENU", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.AttachmentMenuSelector), "Add files", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.AttachmentMenuSelector), "Upload files", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.AttachmentMenuSelector), "Attach files", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.AttachmentMenuSelector), "Add files and tools", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.AttachmentMenuSelector), "More options", False)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.AttachmentMenuSelector), "Upload files to another conversation", False)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.UploadActionSelector), "Archivos. Documentos, datos,", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.UploadActionSelector), "Files. Documents and data", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.UploadActionSelector), "Upload files", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.UploadActionSelector), "Subir archivos", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.UploadActionSelector), "Upload a file", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.UploadActionSelector), "Choose files", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.UploadActionSelector), "UPLOAD FROM DEVICE", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.UploadActionSelector), "Google Drive", False)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.UploadActionSelector), "Fileshare", False)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.AttachmentPreviewSelector), "Eliminar archivo adjunto", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.AttachmentPreviewSelector), "Remove attachment", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.AttachmentPreviewSelector), "Remove file", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.AttachmentPreviewSelector), "Remove attached file", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.AttachmentPreviewSelector), "Remove image", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.AttachmentPreviewSelector), "REMOVE UPLOADED FILE", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.AttachmentPreviewSelector), "Delete attachment", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.AttachmentPreviewSelector), "Remove conversation", False)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.AttachmentPreviewSelector), "Remove file history", False)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.SendSelector), "Enviar mensaje", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.SendSelector), "Send message", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.SendSelector), "Send prompt", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.SendSelector), "Send", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.SendSelector), "SUBMIT PROMPT", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.SendSelector), "Send feedback", False)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.BusySelector), "Detener respuesta", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.BusySelector), "Stop response", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.BusySelector), "Stop generating", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.BusySelector), "Stop", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.BusySelector), "STOP GENERATION", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.BusySelector), "Stop generating response", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.BusySelector), "Stop sharing", False)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.CompletionSelector), "Buena respuesta", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.CompletionSelector), "Mala respuesta", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.CompletionSelector), "Good response", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.CompletionSelector), "Bad response", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.CompletionSelector), "Thumbs up", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.CompletionSelector), "Thumbs down", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.CompletionSelector), "LIKE RESPONSE", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.CompletionSelector), "Dislike response", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.CompletionSelector), "Copy response", False)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.CompletionSelector), "Like response settings", False)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.DownloadSelector), "Descargar imagen a tamaño completo", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.DownloadSelector), "Download full size", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.DownloadSelector), "Download full-size", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.DownloadSelector), "Download image at full size", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.DownloadSelector), "Download image in full size", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.DownloadSelector), "Download the image at full size", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.DownloadSelector), "DOWNLOAD IMAGE AT FULL-SIZE", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.DownloadSelector), "Download full‑size", True)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.DownloadSelector), "Download thumbnail", False)>
    <InlineData(ChatProvider.Gemini, NameOf(AppSettings.DownloadSelector), "Download image", False)>
    <InlineData(ChatProvider.Gemini, NameOf(ChatbotWebClient.GeminiMoreOptionsSelector), "Más opciones", True)>
    <InlineData(ChatProvider.Gemini, NameOf(ChatbotWebClient.GeminiMoreOptionsSelector), "Más ajustes", True)>
    <InlineData(ChatProvider.Gemini, NameOf(ChatbotWebClient.GeminiMoreOptionsSelector), "More options", True)>
    <InlineData(ChatProvider.Gemini, NameOf(ChatbotWebClient.GeminiMoreOptionsSelector), "MORE SETTINGS", True)>
    <InlineData(ChatProvider.Gemini, NameOf(ChatbotWebClient.GeminiMoreOptionsSelector), "Image options", True)>
    <InlineData(ChatProvider.Gemini, NameOf(ChatbotWebClient.GeminiMoreOptionsSelector), "More image options", True)>
    <InlineData(ChatProvider.Gemini, NameOf(ChatbotWebClient.GeminiMoreOptionsSelector), "Show more options", False)>
    <InlineData(ChatProvider.Gemini, NameOf(ChatbotWebClient.GeminiMoreOptionsSelector), "Conversation settings", False)>
    <InlineData(ChatProvider.Gemini, NameOf(ChatbotWebClient.GeminiDownloadMenuItemSelector), "Descargar", True)>
    <InlineData(ChatProvider.Gemini, NameOf(ChatbotWebClient.GeminiDownloadMenuItemSelector), "DOWNLOAD", True)>
    <InlineData(ChatProvider.Gemini, NameOf(ChatbotWebClient.GeminiDownloadMenuItemSelector), "Download image", True)>
    <InlineData(ChatProvider.Gemini, NameOf(ChatbotWebClient.GeminiDownloadMenuItemSelector), "Download full-size image", True)>
    <InlineData(ChatProvider.Gemini, NameOf(ChatbotWebClient.GeminiDownloadMenuItemSelector), "Download image at full size", True)>
    <InlineData(ChatProvider.Gemini, NameOf(ChatbotWebClient.GeminiDownloadMenuItemSelector), "Download all images", False)>
    <InlineData(ChatProvider.Gemini, NameOf(ChatbotWebClient.GeminiDownloadMenuItemSelector), "Download conversation", False)>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.EditorSelector), "Pregunta a ChatGPT", True)>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.EditorSelector), "Ask ChatGPT", True)>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.EditorSelector), "ASK ANYTHING", True)>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.EditorSelector), "Message ChatGPT", True)>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.EditorSelector), "Search chats", False)>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.AttachmentMenuSelector), "Añadir archivos y más", True)>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.AttachmentMenuSelector), "Add files and more", True)>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.AttachmentMenuSelector), "ADD ATTACHMENTS", True)>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.AttachmentMenuSelector), "Add files and tools", True)>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.AttachmentMenuSelector), "Add attachments to another chat", False)>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.UploadActionSelector), "Añadir fotos y archivos", True)>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.UploadActionSelector), "Add photos and files", True)>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.UploadActionSelector), "Add files and photos", True)>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.UploadActionSelector), "UPLOAD FILES", True)>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.UploadActionSelector), "Add photos & files", True)>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.UploadActionSelector), "Search files", False)>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.UploadActionSelector), "Upload fileshare settings", False)>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.SendSelector), "Enviar", True)>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.SendSelector), "Send", True)>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.SendSelector), "SEND MESSAGE", True)>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.SendSelector), "Send prompt", True)>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.SendSelector), "Send feedback", False)>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.DownloadDialogButtonSelector), "Descargar", True)>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.DownloadDialogButtonSelector), "Download", True)>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.DownloadDialogButtonSelector), "DOWNLOAD IMAGE", True)>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.DownloadDialogButtonSelector), "Download all images", False)>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.DownloadDialogCloseSelector), "Cerrar diálogo", True)>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.DownloadDialogCloseSelector), "Close dialog", True)>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.DownloadDialogCloseSelector), "CLOSE", True)>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.DownloadDialogCloseSelector), "Close conversation", False)>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.ImageScopeSelector), "Esta imagen", True)>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.ImageScopeSelector), "This image", True)>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.ImageScopeSelector), "  ONLY THIS IMAGE  ", True)>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.ImageScopeSelector), "All images of the series", False)>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.ImageScopeSelector), "This image and the next one", False)>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.ImageChoiceSelector), "Elegir imagen 1", True)>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.ImageChoiceSelector), "Choose image 1", True)>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.ImageChoiceSelector), "Select image 1", True)>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.ImageChoiceSelector), "Pick image 1", True)>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.ImageChoiceSelector), "Prefer image 1", True)>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.ImageChoiceSelector), "I prefer image 1", True)>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.ImageChoiceSelector), "PREFER IMAGE 1", True)>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.ImageChoiceSelector), "Prefer image 2", False)>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.ImageChoiceSelector), "I prefer image 10", False)>
    <InlineData(ChatProvider.ChatGPT, NameOf(AppSettings.ImageChoiceSelector), "Prefer image 1 and 2", False)>
    Public Sub MatchesAccessibleNames(provider As ChatProvider, propertyName As String, accessibleName As String, expected As Boolean)
        Dim selector As String
        Select Case propertyName
            Case NameOf(ChatbotWebClient.GeminiMoreOptionsSelector)
                selector = ChatbotWebClient.GeminiMoreOptionsSelector
            Case NameOf(ChatbotWebClient.GeminiDownloadMenuItemSelector)
                selector = ChatbotWebClient.GeminiDownloadMenuItemSelector
            Case Else
                Dim settings As AppSettings = AppSettings.Defaults(provider)
                selector = DirectCast(TypeDescriptor.GetProperties(settings)(propertyName).GetValue(settings), String)
        End Select
        ' These tests cover the name regex, not Playwright role resolution or a live DOM.
        Dim start As Integer = selector.IndexOf("/", StringComparison.Ordinal) + 1
        Dim finish As Integer = selector.LastIndexOf("/i", StringComparison.Ordinal)
        Xunit.Assert.True(start > 0 AndAlso finish > start, selector)
        Dim pattern As String = selector.Substring(start, finish - start)
        Dim actual As Boolean = Regex.IsMatch(accessibleName, pattern, RegexOptions.IgnoreCase Or RegexOptions.CultureInvariant)
        Xunit.Assert.Equal(expected, actual)
    End Sub

    ''' <summary>Upgrades multiple old selectors in a single migration pass.</summary>
    ''' <param name="provider">Provider being migrated.</param>
    ''' <param name="oldSend">Previous send selector.</param>
    ''' <param name="oldEditor">Previous editor selector.</param>
    <Theory>
    <InlineData(ChatProvider.Gemini, "role=button[name=/^(Enviar mensaje|Send message|Send prompt|Send)$/i]", "role=textbox[name=/Introduce una petición para|Enter a prompt|Type a prompt/i]")>
    <InlineData(ChatProvider.ChatGPT, "role=button[name=/^(Enviar|Send)$/i]", "role=textbox[name=/^(Pregunta a ChatGPT|Ask ChatGPT)$/i]")>
    Public Sub MigratesMultipleStockValues(provider As ChatProvider, oldSend As String, oldEditor As String)
        Dim settings As AppSettings = AppSettings.Defaults(provider)
        Dim expectedSend As String = settings.SendSelector
        Dim expectedEditor As String = settings.EditorSelector
        settings.SendSelector = oldSend
        settings.EditorSelector = oldEditor
        Xunit.Assert.True(Upgrade(settings))
        Xunit.Assert.Equal(expectedSend, settings.SendSelector)
        Xunit.Assert.Equal(expectedEditor, settings.EditorSelector)
        Xunit.Assert.False(Upgrade(settings))
    End Sub

    ''' <summary>Retains the structural ChatGPT stop control and case-insensitive name alternatives.</summary>
    <Fact>
    Public Sub ChatGPTBusySelectorRetainsStructuralAndLocalizedControls()
        Dim selector As String = AppSettings.Defaults(ChatProvider.ChatGPT).BusySelector
        Xunit.Assert.Contains("button[data-testid='stop-button']:visible", selector, StringComparison.OrdinalIgnoreCase)
        For Each label As String In New String() {"Detener generación", "Stop generating", "Stop generation", "Stop response"}
            Xunit.Assert.Contains($"button[aria-label='{label}' i]:visible", selector, StringComparison.OrdinalIgnoreCase)
        Next
    End Sub

    ''' <summary>Runs the provider-specific settings migration without touching persistent user data.</summary>
    ''' <param name="settings">In-memory settings instance.</param>
    ''' <returns>True when a selector changed; otherwise, False.</returns>
    Private Shared Function Upgrade(settings As AppSettings) As Boolean
        Return If(settings.Provider = ChatProvider.Gemini, settings.UpgradeSelectors(), settings.ApplyChatGPTSelectorDefaults())
    End Function

End Class

#End Region
