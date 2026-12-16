Imports System
Imports System.Collections.Generic
Imports System.Linq
Imports System.Threading.Tasks
Imports System.ComponentModel
Imports System.Globalization
Imports System.IO
Imports System.Text.Json
Imports System.Text.Json.Serialization
Imports System.Security.Cryptography
Imports System.IO.Hashing
Imports System.Threading

''' <summary>Defines the application data root and provider-specific settings, history and profile locations.</summary>
Friend Module AppPaths
    ''' <summary>The persistent application data directory.</summary>
    Public ReadOnly Root As String = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WebChatbotImageProcessor")
    ''' <summary>The activity log file path.</summary>
    Public ReadOnly LogFile As String = Path.Combine(Root, "activity.log")
    ''' <summary>The persisted provider selection file path.</summary>
    Public ReadOnly ModeFile As String = Path.Combine(Root, "provider.json")

    ''' <summary>Resolves the dedicated local data directory for the selected provider.</summary>
    ''' <param name="provider">The chatbot provider whose settings, history or logo are required.</param>
    ''' <returns>The provider-specific application data directory path.</returns>
    '''
    ''' <exception cref="ArgumentOutOfRangeException">The supplied provider is not supported.</exception>
    Private Function ProviderDirectory(provider As ChatProvider) As String
        Select Case provider
            Case ChatProvider.Gemini
                Return Path.Combine(Root, "Gemini")
            Case ChatProvider.ChatGPT
                Return Path.Combine(Root, "ChatGPT")
            Case Else
                Throw New ArgumentOutOfRangeException(NameOf(provider))
        End Select
    End Function

    ''' <summary>Gets the settings file path for the specified provider.</summary>
    ''' <param name="provider">The selected chatbot provider.</param>
    ''' <returns>The absolute path of the provider's settings JSON file.</returns>
    Public Function SettingsFor(provider As ChatProvider) As String
        Return Path.Combine(ProviderDirectory(provider), "settings.json")
    End Function
    ''' <summary>Gets the processing history file path for the specified provider.</summary>
    ''' <param name="provider">The selected chatbot provider.</param>
    ''' <returns>The absolute path of the provider's history JSON file.</returns>
    Public Function HistoryFor(provider As ChatProvider) As String
        Return Path.Combine(ProviderDirectory(provider), "history.json")
    End Function
    ''' <summary>Gets the dedicated Chrome profile directory for the specified provider.</summary>
    ''' <param name="provider">The selected chatbot provider.</param>
    ''' <returns>The absolute path of the provider's Chrome user data directory.</returns>
    Public Function ProfileFor(provider As ChatProvider) As String
        Return Path.Combine(ProviderDirectory(provider), "ChromeProfile")
    End Function
End Module

''' <summary>Identifies the selected chatbot provider.</summary>
Public Enum ChatProvider
    ''' <summary>Uses Google Gemini and its dedicated application data.</summary>
    Gemini
    ''' <summary>Uses OpenAI ChatGPT and its dedicated application data.</summary>
    ChatGPT
End Enum

''' <summary>Validates and trims selectors entered through the property grid.</summary>
Public NotInheritable Class NonEmptySelectorConverter
    Inherits StringConverter

    ''' <summary>Initializes a new instance of the <see cref="NonEmptySelectorConverter"/> class.</summary>
    ''' <remarks>Initializes the selector converter.</remarks>
    Public Sub New()
    End Sub

    ''' <summary>Validates text supplied for a selector property and delegates conversion to the base string converter.</summary>
    ''' <param name="context">The property descriptor context for the type conversion, if available.</param>
    ''' <param name="culture">The culture supplied by the caller for type conversion.</param>
    ''' <param name="value">The source object to convert to a selector value.</param>
    ''' <returns>The trimmed nonempty selector text, or the result of the base converter for a non-string value.</returns>
    '''
    ''' <exception cref="ArgumentException">The supplied selector string is empty or consists only of whitespace.</exception>
    Public Overrides Function ConvertFrom(context As ITypeDescriptorContext, culture As CultureInfo, value As Object) As Object
        Dim textValue As String = TryCast(value, String)
        If textValue IsNot Nothing Then
            If String.IsNullOrWhiteSpace(textValue) Then Throw New ArgumentException("A selector cannot be empty. Enter a verified selector, or use (Not configured) for an unavailable control.")
            Return textValue.Trim()
        End If
        Return MyBase.ConvertFrom(context, culture, value)
    End Function
End Class

''' <summary>Stores provider-specific configuration, selectors and queue preferences.</summary>
Public Class AppSettings
    ''' <summary>Initializes a new instance of the <see cref="AppSettings"/> class.</summary>
    ''' <remarks>Initializes the default application settings.</remarks>
    Public Sub New()
    End Sub

    ''' <summary>The sentinel used for a selector that has not been configured.</summary>
    Public Const UnconfiguredSelector As String = "(Not configured)"

    ''' <summary>Stock ChatGPT series scope selector, including counted and composite menu labels.</summary>
    Friend Const ChatGPTDefaultSeriesScopeSelector As String = "text=/(?:\bimágenes\s+de\s+esta\s+serie\s*\(todas\)|\bimages\s+(?:in|of|from)\s+(?:this|the)\s+series\s*\(all\)|^\s*(?:\d+\s+)?(?:(?:todas\s+las\s+|las\s+)?imágenes\s+de\s+esta\s+serie|(?:all\s+)?images\s+(?:in|of|from)\s+(?:this|the)\s+series)\s*$)/i"

    ''' <summary>Determines whether a selector contains an actual configured value rather than the unconfigured marker.</summary>
    ''' <param name="value">The selector value to test, including Nothing or the unconfigured marker.</param>
    ''' <returns>True if the selector is configured; otherwise, False.</returns>
    Friend Shared Function SelectorConfigured(value As String) As Boolean
        Return Not String.IsNullOrWhiteSpace(value) AndAlso Not String.Equals(value.Trim(), UnconfiguredSelector, StringComparison.OrdinalIgnoreCase)
    End Function

    ''' <summary>Normalizes empty selector values to the explicit unconfigured marker.</summary>
    Friend Sub NormalizeSelectors()
        For Each prop As PropertyDescriptor In TypeDescriptor.GetProperties(Me)
            If prop.Name.EndsWith("Selector", StringComparison.Ordinal) AndAlso Not prop.IsReadOnly AndAlso Not SelectorConfigured(TryCast(prop.GetValue(Me), String)) Then
                prop.SetValue(Me, UnconfiguredSelector)
            End If
        Next
    End Sub

    ''' <summary>Restores editable settings to their defaults for the current provider.</summary>
    Friend Sub RestoreVisibleDefaults()
        Dim defaults As AppSettings = AppSettings.Defaults(Me.Provider)
        For Each prop As PropertyDescriptor In TypeDescriptor.GetProperties(Me)
            If prop.IsBrowsable AndAlso Not prop.IsReadOnly Then prop.SetValue(Me, prop.GetValue(defaults))
        Next
    End Sub
    ''' <summary>Gets or sets the chatbot provider associated with these settings.</summary>
    <Browsable(False), JsonIgnore>
    Public Property Provider As ChatProvider = ChatProvider.Gemini
    ''' <summary>Gets the home URL for the selected chatbot.</summary>
    <Browsable(False), JsonIgnore>
    Public ReadOnly Property HomeUrl As String
        Get
            Return If(Me.Provider = ChatProvider.ChatGPT, "https://chatgpt.com/", GeminiUrl)
        End Get
    End Property
    ''' <summary>Checks whether a URL belongs to the active chatbot provider.</summary>
    ''' <param name="value">The URL to validate against the current provider.</param>
    ''' <returns>True if the URL is accepted for the current provider; otherwise, False.</returns>
    Friend Function IsProviderUrl(value As String) As Boolean
        Dim uri As Uri = Nothing
        Return Uri.TryCreate(value, UriKind.Absolute, uri) AndAlso uri.Scheme = Uri.UriSchemeHttps AndAlso String.Equals(uri.Host, New Uri(Me.HomeUrl).Host, StringComparison.OrdinalIgnoreCase)
    End Function
    ''' <summary>Creates the default settings object for the specified provider.</summary>
    ''' <param name="provider">The chatbot provider whose settings, history or logo are required.</param>
    ''' <returns>A new settings object initialized with the provider's defaults.</returns>
    Friend Shared Function Defaults(provider As ChatProvider) As AppSettings
        Dim result As New AppSettings With {.Provider = provider}
        If provider = ChatProvider.ChatGPT Then
            For Each prop As System.Reflection.PropertyInfo In GetType(AppSettings).GetProperties()
                If prop.Name.EndsWith("Selector", StringComparison.Ordinal) AndAlso prop.CanWrite Then prop.SetValue(result, UnconfiguredSelector)
            Next
            result.ApplyChatGPTSelectorDefaults()
            result.OutputDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "ChatGPT Generated Images")
        End If
        result.NormalizeSelectors()
        Return result
    End Function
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

    ''' <summary>The default Gemini web application URL.</summary>
    Public Const GeminiUrl As String = "https://gemini.google.com/app"
    ''' <summary>Gets or sets the folder containing input images.</summary>
    <Browsable(False)>
    Public Property SourceDirectory As String = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Source Images")
    ''' <summary>Gets or sets the destination folder for downloaded images.</summary>
    <Browsable(False)>
    Public Property OutputDirectory As String = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Generated AI Images")
    ''' <summary>Gets or sets the main image-generation request.</summary>
    <Browsable(False)>
    Public Property Prompt As String = ""
    ''' <summary>Gets or sets whether the follow-up setting is enabled.</summary>
    <Browsable(False)>
    Public Property FollowUpDraftEnabled As Boolean = False
    ''' <summary>Gets or sets whether an eligible automatic follow-up includes the original source image.</summary>
    <Browsable(False)>
    Public Property FollowUpReattachImage As Boolean = False
    ''' <summary>Gets or sets the configured follow-up text.</summary>
    <Browsable(False)>
    Public Property ManualFollowUpDraft As String = ""
    ''' <summary>Gets or sets whether generated images are downloaded automatically.</summary>
    <Browsable(False)>
    Public Property AutoDownload As Boolean = False
    ''' <summary>Gets or sets whether the conversation is scrolled to its end after a submitted prompt.</summary>
    <Category("Browser"), Description("Scroll the conversation to the bottom after submitting a prompt, without activating Chrome or sending keyboard input."), DisplayName("Auto-scroll after submission"), DefaultValue(True)>
    Public Property AutoScrollAfterSubmit As Boolean = True
    ''' <summary>Gets or sets the minimum delay before scrolling to the newest conversation content, in milliseconds.</summary>
    <Category("Browser"), Description("Minimum delay after submitting a prompt before scrolling the conversation to the bottom (ms). Applied on the next response-monitor poll."), DisplayName("Post-submit scroll delay (ms)"), DefaultValue(3000)>
    Public Property PostSubmitScrollDelayMilliseconds As Integer = 3000
    ''' <summary>Gets or sets whether originals are moved after a confirmed download.</summary>
    <Browsable(False)>
    Public Property MoveOriginals As Boolean = False
    ''' <summary>Gets or sets the destination folder for processed originals.</summary>
    <Browsable(False)>
    Public Property ProcessedDirectory As String = ""
    ''' <summary>Gets or sets the configured Chrome executable or directory.</summary>
    <Browsable(False)>
    Public Property ChromePath As String = "C:\Program Files\Google Chrome\GoogleChromePortable.exe"
    ''' <summary>Gets or sets the maximum number of images requested in one conversation.</summary>
    <Category("Queue"), Description("Maximum image requests per conversation (1–100). A new conversation starts when this limit is reached."), DisplayName("Image requests per conversation"), DefaultValue(20)>
    <JsonPropertyName("MaxWallpapersPerConversation")>
    Public Property MaxImagesPerConversation As Integer = 20
    ''' <summary>Maximum waiting time for one response, in seconds.</summary>
    <Category("Queue"), Description("Maximum waiting time for one response, in seconds."), DisplayName("Response Timeout (seconds)")>
    Public Property ResponseTimeoutSeconds As Integer = 300
    ''' <summary>Maximum time to launch Chrome. Seconds.</summary>
    <Category("Timing"), Description("Maximum time to launch Chrome. Seconds."), DisplayName("Browser Startup Timeout (seconds)")>
    Public Property BrowserStartupTimeoutSeconds As Integer = 30
    ''' <summary>Maximum time for standard web control actions and navigation, including ChatGPT composer readiness checks. Seconds.</summary>
    <Category("Timing"), Description("Maximum time for standard web control actions and navigation, including ChatGPT composer readiness checks. Seconds."), DisplayName("Action Timeout (seconds)")>
    Public Property ActionTimeoutSeconds As Integer = 15
    ''' <summary>Maximum time for a Chrome window state command. Seconds.</summary>
    <Category("Timing"), Description("Maximum time for a Chrome window state command. Seconds."), DisplayName("Window Check Timeout (seconds)")>
    Public Property WindowCheckTimeoutSeconds As Integer = 5
    ''' <summary>Maximum time to confirm an empty new conversation (ChatGPT also waits for its composer to become ready). Seconds.</summary>
    <Category("Timing"), Description("Maximum time to confirm an empty new conversation (ChatGPT also waits for its composer to become ready). Seconds."), DisplayName("New Conversation Timeout (seconds)")>
    Public Property NewConversationTimeoutSeconds As Integer = 60
    ''' <summary>Maximum time per attempt to find the upload action. Seconds.</summary>
    <Category("Timing"), Description("Maximum time per attempt to find the upload action. Seconds."), DisplayName("Upload Menu Timeout (seconds)")>
    Public Property UploadMenuTimeoutSeconds As Integer = 10
    ''' <summary>Maximum time for the file chooser to open. Seconds.</summary>
    <Category("Timing"), Description("Maximum time for the file chooser to open. Seconds."), DisplayName("File Chooser Timeout (seconds)")>
    Public Property FileChooserTimeoutSeconds As Integer = 20
    ''' <summary>Maximum time for Playwright to attach the local file. Seconds.</summary>
    <Category("Timing"), Description("Maximum time for Playwright to attach the local file. Seconds."), DisplayName("File Upload Timeout (seconds)")>
    Public Property FileUploadTimeoutSeconds As Integer = 30
    ''' <summary>Maximum time for the attachment preview to become ready (ChatGPT also waits for processing to finish). Seconds.</summary>
    <Category("Timing"), Description("Maximum time for the attachment preview to become ready (ChatGPT also waits for processing to finish). Seconds."), DisplayName("Attachment Preview Timeout (seconds)")>
    Public Property AttachmentPreviewTimeoutSeconds As Integer = 30
    ''' <summary>Maximum time for the Send button to become enabled (ChatGPT also rechecks attachment readiness). Seconds.</summary>
    <Category("Timing"), Description("Maximum time for the Send button to become enabled (ChatGPT also rechecks attachment readiness). Seconds."), DisplayName("Send Enabled Timeout (seconds)")>
    Public Property SendEnabledTimeoutSeconds As Integer = 30
    ''' <summary>Maximum time to locate the full-size download button. Seconds.</summary>
    <Category("Timing"), Description("Maximum time to locate the full-size download button. Seconds."), DisplayName("Download Button Timeout (seconds)")>
    Public Property DownloadButtonTimeoutSeconds As Integer = 20
    ''' <summary>Maximum time for the download event to begin. Seconds.</summary>
    <Category("Timing"), Description("Maximum time for the download event to begin. Seconds."), DisplayName("Download Start Timeout (seconds)")>
    Public Property DownloadStartTimeoutSeconds As Integer = 120
    ''' <summary>Maximum time to save the downloaded bytes. Seconds.</summary>
    <Category("Timing"), Description("Maximum time to save the downloaded bytes. Seconds."), DisplayName("Download Save Timeout (seconds)")>
    Public Property DownloadSaveTimeoutSeconds As Integer = 180
    ''' <summary>Maximum time for reading a diagnostic menu item. Seconds.</summary>
    <Category("Timing"), Description("Maximum time for reading a diagnostic menu item. Seconds."), DisplayName("Menu Diagnostic Timeout (seconds)")>
    Public Property MenuDiagnosticTimeoutSeconds As Integer = 1
    ''' <summary>Delay between checks for a response. Milliseconds.</summary>
    <Category("Timing"), Description("Delay between checks for a response. Milliseconds."), DisplayName("Response Poll (ms)")>
    Public Property ResponsePollMilliseconds As Integer = 2000
    ''' <summary>Delay between checks for an empty conversation. Milliseconds.</summary>
    <Category("Timing"), Description("Delay between checks for an empty conversation. Milliseconds."), DisplayName("Conversation Poll (ms)")>
    Public Property ConversationPollMilliseconds As Integer = 250
    ''' <summary>Delay between checks for the upload action and the attachment preview. Milliseconds.</summary>
    <Category("Timing"), Description("Delay between checks for the upload action and the attachment preview. Milliseconds."), DisplayName("Upload Menu Poll (ms)")>
    Public Property UploadMenuPollMilliseconds As Integer = 200
    ''' <summary>Settling time after restoring a minimized Chrome window. Milliseconds.</summary>
    <Category("Timing"), Description("Settling time after restoring a minimized Chrome window. Milliseconds."), DisplayName("Window Restore Delay (ms)")>
    Public Property WindowRestoreDelayMilliseconds As Integer = 500
    ''' <summary>Delay after a finished request before the next image or retry. Milliseconds.</summary>
    <Category("Queue"), Description("Delay after a finished request before the next image or retry. Milliseconds."), DisplayName("Delay between requests (ms)")>
    Public Property InterRequestDelayMilliseconds As Integer = 1000
    ''' <summary>Time to wait before retrying after image quota exhaustion. Minutes.</summary>
    <Category("Queue"), Description("Time to wait before retrying after image quota exhaustion. Minutes (1-1440)."), DisplayName("Quota retry interval (minutes)")>
    Public Property QuotaRetryIntervalMinutes As Integer = 60
    ''' <summary>Consecutive identical response observations before classifying a result. </summary>
    <Category("Timing"), Description("Consecutive identical response observations before classifying a result. "), DisplayName("Response Stable Samples")>
    Public Property ResponseStableSamples As Integer = 3
    ''' <summary>Consecutive observations allowed for an image download control to appear. </summary>
    <Category("Timing"), Description("Consecutive observations allowed for an image download control to appear. "), DisplayName("Download Grace Samples")>
    Public Property DownloadGraceSamples As Integer = 8
    ''' <summary>Maximum combined retries per image after recoverable response failures, including timeouts and recognized chatbot capability errors, excluding the initial attempt.</summary>
    <Category("Queue"), Description("Shared retry limit per image for temporary chatbot errors, recognized capability failures and response timeouts. Zero disables these retries; exhausted jobs remain Failed and the queue advances."), DisplayName("Maximum temporary error retries")>
    Public Property MaxTemporaryRetries As Integer = 2
    ''' <summary>Maximum attempts to open the upload menu before stopping. </summary>
    <Category("Timing"), Description("Maximum attempts to open the upload menu before stopping. "), DisplayName("Upload Menu Attempts")>
    Public Property UploadMenuAttempts As Integer = 2
    ''' <summary>Delay before refreshing the preview after a resize. Milliseconds.</summary>
    <Category("Preview"), Description("Delay before refreshing the preview after a resize. Milliseconds."), DisplayName("Preview Debounce (ms)")>
    Public Property PreviewDebounceMilliseconds As Integer = 180
    ''' <summary>Legacy new-conversation selector retained for settings compatibility. Navigation now uses HomeUrl.</summary>
    <Browsable(False)>
    Public Property NewChatSelector As String = "[data-test-id='overflow-container'] >> role=link[name=/Nueva conversación|New chat|New conversation/i]"
    ''' <summary>Legacy sidebar selector retained for settings compatibility. No sidebar interaction is required.</summary>
    <Browsable(False)>
    Public Property SidebarMenuSelector As String = "role=button[name=/^(Menú principal|Main menu)$/i]"
    ''' <summary>Optional unique input[type=file] for direct attachment; if not configured, use the captured file chooser via the upload menu.</summary>
    <Category("Selectors"), Description("Optional unique input[type=file] for direct attachment; if not configured, use the captured file chooser via the upload menu."), DisplayName("Direct file input selector"), TypeConverter(GetType(NonEmptySelectorConverter))>
    Public Property DirectFileInputSelector As String = UnconfiguredSelector

    ''' <summary>Validates timeout, polling, retry and stability settings before they are used by browser operations.</summary>
    '''
    ''' <exception cref="InvalidOperationException">A timing, retry or stability setting is outside its permitted range.</exception>
    Friend Sub ValidateTiming()
        For Each prop As System.Reflection.PropertyInfo In GetType(AppSettings).GetProperties()
            Dim name As String = prop.Name
            If prop.PropertyType IsNot GetType(Integer) Then Continue For
            Dim minimum As Integer = 1
            Dim maximum As Integer = 3600
            If name.EndsWith("Milliseconds", StringComparison.Ordinal) Then
                maximum = 600000
                If name = NameOf(InterRequestDelayMilliseconds) OrElse name = NameOf(WindowRestoreDelayMilliseconds) OrElse name = NameOf(PostSubmitScrollDelayMilliseconds) Then minimum = 0
            ElseIf name = NameOf(QuotaRetryIntervalMinutes) Then
                maximum = 1440
            ElseIf name = NameOf(MaxImagesPerConversation) Then
                maximum = 100
            ElseIf name = NameOf(MaxTemporaryRetries) Then
                minimum = 0
                maximum = 100
            ElseIf name.EndsWith("Samples", StringComparison.Ordinal) OrElse name = NameOf(UploadMenuAttempts) Then
                maximum = 100
            ElseIf Not name.EndsWith("Seconds", StringComparison.Ordinal) Then
                Continue For
            End If
            Dim value As Integer = CInt(prop.GetValue(Me))
            If value < minimum OrElse value > maximum Then Throw New InvalidOperationException($"{name} must be between {minimum} and {maximum}.")
        Next
        If Me.DownloadGraceSamples < Me.ResponseStableSamples Then Throw New InvalidOperationException("DownloadGraceSamples must be at least ResponseStableSamples.")
    End Sub

    ''' <summary>Converts a timeout expressed in seconds to Playwright's millisecond representation.</summary>
    ''' <param name="seconds">The timeout expressed in seconds.</param>
    ''' <returns>The timeout in milliseconds as a single-precision value.</returns>
    Friend Shared Function Milliseconds(seconds As Integer) As Single
        Return CSng(TimeSpan.FromSeconds(seconds).TotalMilliseconds)
    End Function
    ''' <summary>Gets or sets whether source subdirectories are included in the scan.</summary>
    <Browsable(False)>
    Public Property IncludeSubdirectories As Boolean = False
    ''' <summary>Optional control to enable the image creation tool after opening a new chat. Use only a verified selector.</summary>
    <Category("Selectors"), Description("Optional control to enable the image creation tool after opening a new chat. Use only a verified selector."), DisplayName("Image creation mode selector"), TypeConverter(GetType(NonEmptySelectorConverter))>
    Public Property ImageModeSelector As String = UnconfiguredSelector
    ''' <summary>Unique visible prompt editor.</summary>
    <Category("Selectors"), Description("Unique visible prompt editor."), DisplayName("Prompt editor selector"), TypeConverter(GetType(NonEmptySelectorConverter))>
    Public Property EditorSelector As String = "role=textbox[name=/Introduce una petición para|Enter (?:a|your) prompt|Type (?:a|your) prompt|Ask Gemini/i]"
    ''' <summary>Attachment menu button (recorded: Subidas y herramientas).</summary>
    <Category("Selectors"), Description("Attachment menu button (recorded: Subidas y herramientas)."), DisplayName("Attachment menu selector"), TypeConverter(GetType(NonEmptySelectorConverter))>
    Public Property AttachmentMenuSelector As String = "role=button[name=/^(Subidas y herramientas|Uploads? and tools|Abrir menú de subida de archivos|Abrir menú para subir archivos|Añadir archivos|Adjuntar archivos|Subir archivos|Open upload file menu|Add files|Upload files|Attach files|Add files and tools)$/i]"
    ''' <summary>File upload menu action (recorded: Archivos. Documentos, datos,).</summary>
    <Category("Selectors"), Description("File upload menu action (recorded: Archivos. Documentos, datos,)."), DisplayName("Upload action selector"), TypeConverter(GetType(NonEmptySelectorConverter))>
    Public Property UploadActionSelector As String = "role=menuitem[name=/^\s*(?:Archivos|Files|Upload files|Subir archivos|Upload a file|Choose files|Upload from device)\b/i]"
    ''' <summary>Visible attachment confirmation control. ChatGPT also checks attachment evidence inside the prompt composer. No request is sent without confirmation.</summary>
    <Category("Selectors"), Description("Visible attachment confirmation control. ChatGPT also checks attachment evidence inside the prompt composer. No request is sent without confirmation."), DisplayName("Attachment preview selector"), TypeConverter(GetType(NonEmptySelectorConverter))>
    Public Property AttachmentPreviewSelector As String = "role=button[name=/^(Eliminar archivo adjunto|Remove attachment|Remove file|Remove attached file|Remove image|Remove uploaded file|Delete attachment)$/i]"
    ''' <summary>Gets or sets the Playwright selector for the send control.</summary>
    <Category("Selectors"), DisplayName("Send button selector"), TypeConverter(GetType(NonEmptySelectorConverter))>
    Public Property SendSelector As String = "role=button[name=/^(Enviar mensaje|Send message|Send prompt|Send|Submit prompt)$/i]"
    ''' <summary>Each submitted user turn, not the composer. ChatGPT: supplementary check; the new assistant response is tracked by its own key.</summary>
    <Category("Selectors"), Description("Each submitted user turn, not the composer. ChatGPT: supplementary check; the new assistant response is tracked by its own key."), DisplayName("User message selector"), TypeConverter(GetType(NonEmptySelectorConverter))>
    Public Property UserTurnSelector As String = "user-query"
    ''' <summary>One container per assistant response. ChatGPT requires the container to carry data-turn-key for safe response identity tracking.</summary>
    <Category("Selectors"), Description("One container per assistant response. ChatGPT requires the container to carry data-turn-key for safe response identity tracking."), DisplayName("Chatbot response selector"), TypeConverter(GetType(NonEmptySelectorConverter))>
    Public Property ResponseSelector As String = "model-response, [id^='model-response-message-content']:not(model-response *)"
    ''' <summary>Visible control indicating generation is still underway.</summary>
    <Category("Selectors"), Description("Visible control indicating generation is still underway."), DisplayName("Generating indicator selector"), TypeConverter(GetType(NonEmptySelectorConverter))>
    Public Property BusySelector As String = "role=button[name=/^(Detener respuesta|Detener generación|Detener|Parar respuesta|Stop response|Stop generating|Stop|Stop generation|Stop generating response)$/i]"
    ''' <summary>Relative to a single assistant response. ChatGPT: completed turn marker. Gemini: existing completion control, never clicked.</summary>
    <Category("Selectors"), Description("Relative to a single assistant response. ChatGPT: completed turn marker. Gemini: existing completion control, never clicked."), DisplayName("Response completion selector"), TypeConverter(GetType(NonEmptySelectorConverter))>
    Public Property CompletionSelector As String = "role=button[name=/^(Buena respuesta|Mala respuesta|Good response|Bad response|Thumbs up|Thumbs down|Like response|Dislike response)$/i]"
    ''' <summary>Relative to the latest response. A generated image or its image container; used to reveal download controls.</summary>
    <Category("Selectors"), Description("Relative to the latest response. A generated image or its image container; used to reveal download controls."), DisplayName("Generated image selector"), TypeConverter(GetType(NonEmptySelectorConverter))>
    Public Property GeneratedImageSelector As String = "generated-image img, img.generated-image, image-generation-result img"
    ''' <summary>Relative to the latest response. Gemini: full-size download button. ChatGPT: opens the generated image's share/download dialog.</summary>
    <Category("Selectors"), Description("Relative to the latest response. Gemini: full-size download button. ChatGPT: opens the generated image's share/download dialog."), DisplayName("Generated image download control"), TypeConverter(GetType(NonEmptySelectorConverter))>
    Public Property DownloadSelector As String = "role=button[name=/Descargar imagen a tamaño|Download (?:(?:the )?image (?:at|in) )?full[-\s\u2010\u2011]size/i]"
    ''' <summary>ChatGPT only: visible dialog opened by the generated image's share control.</summary>
    <Category("Selectors"), Description("ChatGPT only: visible dialog opened by the generated image's share control."), DisplayName("Image download dialog selector"), TypeConverter(GetType(NonEmptySelectorConverter))>
    Public Property DownloadDialogSelector As String = UnconfiguredSelector
    ''' <summary>ChatGPT only: download button inside the generated image dialog.</summary>
    <Category("Selectors"), Description("ChatGPT only: download button inside the generated image dialog."), DisplayName("Dialog download button selector"), TypeConverter(GetType(NonEmptySelectorConverter))>
    Public Property DownloadDialogButtonSelector As String = UnconfiguredSelector
    ''' <summary>ChatGPT only: closes the generated image dialog after downloading.</summary>
    <Category("Selectors"), Description("ChatGPT only: closes the generated image dialog after downloading."), DisplayName("Dialog close button selector"), TypeConverter(GetType(NonEmptySelectorConverter))>
    Public Property DownloadDialogCloseSelector As String = UnconfiguredSelector
    ''' <summary>ChatGPT only: option shown after the share control when the response has several images (This image / All images of the series). Used when downloading one image or as a fallback if the series option is unavailable. Not configured = do nothing.</summary>
    <Category("Selectors"), Description("ChatGPT only: option shown after the share control when the response has several images (This image / All images of the series). Used when downloading one image or as a fallback if the series option is unavailable. Not configured = do nothing."), DisplayName("Share scope: this image selector"), TypeConverter(GetType(NonEmptySelectorConverter))>
    Public Property ImageScopeSelector As String = UnconfiguredSelector
    ''' <summary>ChatGPT only: option for downloading all generated images in the current series.</summary>
    <Category("Selectors"), Description("ChatGPT only: option for downloading all generated images in the current series."), DisplayName("Share scope: all images in series selector"), TypeConverter(GetType(NonEmptySelectorConverter))>
    Public Property ImageSeriesScopeSelector As String = UnconfiguredSelector
    ''' <summary>ChatGPT only: button that picks the first image when ChatGPT offers two images to choose from (Which image do you like more?). The app waits for a complete response and confirms the preference before downloading. Not configured = do nothing.</summary>
    <Category("Selectors"), Description("ChatGPT only: button that picks the first image when ChatGPT offers two images to choose from (Which image do you like more?). The app waits for a complete response and confirms the preference before downloading. Not configured = do nothing."), DisplayName("Image choice (first image) selector"), TypeConverter(GetType(NonEmptySelectorConverter))>
    Public Property ImageChoiceSelector As String = UnconfiguredSelector
    ''' <summary>Visible live notifications, not the conversation body.</summary>
    <Category("Selectors"), Description("Visible live notifications, not the conversation body."), DisplayName("Notification selector"), TypeConverter(GetType(NonEmptySelectorConverter))>
    Public Property NotificationSelector As String = "[role='alert']:visible, [role='status']:visible, mat-snack-bar-container:visible"

    ''' <summary>Upgrades known Gemini selector defaults while retaining custom values.</summary>
    ''' <returns>True when a stored selector was updated; otherwise, False.</returns>
    Friend Function UpgradeSelectors() As Boolean
        Dim defaults As New AppSettings()
        Dim changed As Boolean = False
        changed = Me.UpgradeStockSelector(NameOf(EditorSelector), defaults.EditorSelector,
            "rich-textarea [contenteditable='true']:visible, .ql-editor[contenteditable='true']:visible",
            "role=textbox[name=/Introduce una petición para|Enter a prompt|Type a prompt/i]") OrElse changed
        changed = Me.UpgradeStockSelector(NameOf(SendSelector), defaults.SendSelector,
            "button[aria-label='Send message']:visible, button[aria-label='Send prompt']:visible, button[aria-label='Send']:visible",
            "role=button[name=/^(Enviar mensaje|Send message|Send prompt|Send)$/i]") OrElse changed
        changed = Me.UpgradeStockSelector(NameOf(ResponseSelector), defaults.ResponseSelector,
            "model-response") OrElse changed
        changed = Me.UpgradeStockSelector(NameOf(AttachmentMenuSelector), defaults.AttachmentMenuSelector,
            "button[aria-label='Open upload file menu']:visible, button[aria-label='Add files']:visible, button[aria-label='Upload files']:visible",
            "role=button[name=/^(Abrir menú de subida de archivos|Abrir menú para subir archivos|Añadir archivos|Adjuntar archivos|Subir archivos|Open upload file menu|Add files|Upload files|Attach files)$/i]",
            "role=button[name=/^(Subidas y herramientas|Uploads and tools|Upload files|Add files|Attach files)$/i]") OrElse changed
        changed = Me.UpgradeStockSelector(NameOf(UploadActionSelector), defaults.UploadActionSelector,
            "button:has-text('Upload files'):visible, [role='menuitem']:has-text('Upload files'):visible",
            "button:has-text('Subir archivos'):visible, [role='menuitem']:has-text('Subir archivos'):visible, button:has-text('Upload files'):visible, [role='menuitem']:has-text('Upload files'):visible",
            "role=menuitem[name=/^\s*(?:Archivos|Files|Upload files|Subir archivos)\b/i]",
            "role=menuitem[name=/^Archivos\.\s*Documentos,\s*datos,|^Files\b|^Upload files\b/i]") OrElse changed
        changed = Me.UpgradeStockSelector(NameOf(AttachmentPreviewSelector), defaults.AttachmentPreviewSelector,
            "button[aria-label*='Remove file' i]:visible, button[aria-label*='Remove attachment' i]:visible, button[aria-label*='Remove image' i]:visible, button[aria-label*='Remove uploaded' i]:visible",
            "[data-test-id='textarea-wrapper'] button[aria-label*='Remove' i]:visible, [data-test-id='textarea-wrapper'] button[aria-label*='Quitar' i]:visible, [data-test-id='textarea-wrapper'] button[aria-label*='Eliminar' i]:visible, button[aria-label*='Remove file' i]:visible, button[aria-label*='Remove attachment' i]:visible, button[aria-label*='Remove image' i]:visible, button[aria-label*='Quitar archivo' i]:visible, button[aria-label*='Quitar imagen' i]:visible, button[aria-label*='Eliminar archivo' i]:visible, button[aria-label*='Eliminar imagen' i]:visible",
            "role=button[name=/^(Eliminar archivo adjunto|Remove attachment|Remove file)$/i]") OrElse changed
        changed = Me.UpgradeStockSelector(NameOf(BusySelector), defaults.BusySelector,
            "button[aria-label='Stop response']:visible, button[aria-label='Stop generating']:visible, button[aria-label='Stop']:visible",
            "role=button[name=/^(Detener respuesta|Detener generación|Detener|Parar respuesta|Stop response|Stop generating|Stop)$/i]") OrElse changed
        changed = Me.UpgradeStockSelector(NameOf(CompletionSelector), defaults.CompletionSelector,
            "button[aria-label*='Good response' i]:visible, button[aria-label*='Bad response' i]:visible, button[aria-label='Copy']:visible, button[aria-label='Copy response']:visible",
            "role=button[name=/^(Buena respuesta|Mala respuesta|Good response|Bad response)$/i]",
            "role=button[name=/^(Buena respuesta|Mala respuesta|Respuesta buena|Respuesta mala|Me gusta|No me gusta|Copiar|Copiar respuesta|Good response|Bad response|Copy|Copy response)$/i]") OrElse changed
        changed = Me.UpgradeStockSelector(NameOf(DownloadSelector), defaults.DownloadSelector,
            "button[aria-label*='Download full size' i], button[title*='Download full size' i], [role='button'][aria-label*='Download full size' i]",
            "role=button[name=/Descargar imagen a tamaño|Download full.size/i]") OrElse changed
        Return changed
    End Function

    ''' <summary>Replaces a stored selector only when it exactly matches a recognized stock value.</summary>
    ''' <param name="propertyName">Name of the selector property.</param>
    ''' <param name="replacement">Current stock selector.</param>
    ''' <param name="previousValues">Known previous stock selectors.</param>
    ''' <returns>True when the property was updated; otherwise, False.</returns>
    Private Function UpgradeStockSelector(propertyName As String, replacement As String, ParamArray previousValues As String()) As Boolean
        Dim prop As PropertyDescriptor = TypeDescriptor.GetProperties(Me)(propertyName)
        Dim current As String = TryCast(prop.GetValue(Me), String)
        If Not previousValues.Contains(current, StringComparer.Ordinal) Then Return False
        prop.SetValue(Me, replacement)
        Return True
    End Function
End Class

''' <summary>Represents the processing state of an image job.</summary>
Public Enum JobStatus
    ''' <summary>The image is eligible for queue processing.</summary>
    Pending
    ''' <summary>The request is being submitted to the chatbot.</summary>
    Sending
    ''' <summary>The request was sent and its response is being monitored.</summary>
    Submitted
    ''' <summary>Processing has completed successfully.</summary>
    Completed
    ''' <summary>The chatbot declined the image request.</summary>
    Rejected
    ''' <summary>The provider reported that the applicable usage quota was exhausted.</summary>
    QuotaExceeded
    ''' <summary>Legacy state retained for JSON compatibility and converted to Failed when loaded.</summary>
    NeedsReview ' Legacy JSON compatibility; converted to Failed on load.
    ''' <summary>Processing failed and requires review or an explicit retry.</summary>
    Failed
    ''' <summary>The provider reported an error that may be temporary.</summary>
    TemporaryError
    ''' <summary>An image was generated but the remaining download or completion steps have not finished.</summary>
    Generated
    ''' <summary>The generated image was saved but the original still needs to be moved.</summary>
    MovePending
End Enum

''' <summary>Records the processing state and file information for a source image.</summary>
Public Class ImageJob
    ''' <summary>Initializes a new instance of the <see cref="ImageJob"/> class.</summary>
    ''' <remarks>Initializes a pending image job.</remarks>
    Public Sub New()
    End Sub

    ''' <summary>Gets or sets the original image path.</summary>
    Public Property FilePath As String = ""
    ''' <summary>Gets or sets the versioned content fingerprint of the original image.</summary>
    Public Property ContentHash As String = ""

    ''' <summary>Reads the legacy JSON property without writing it in new history files.</summary>
    <JsonIgnore(Condition:=JsonIgnoreCondition.WhenWritingNull)>
    Public Property Sha256 As String
        Get
            Return Nothing
        End Get
        Set(value As String)
            If String.IsNullOrEmpty(Me.ContentHash) Then Me.ContentHash = If(value, "")
        End Set
    End Property

    ''' <summary>Creates a shallow copy of the image job for staged history updates.</summary>
    ''' <returns>A separate image job containing the current record values.</returns>
    Friend Function Copy() As ImageJob
        Return DirectCast(Me.MemberwiseClone(), ImageJob)
    End Function
    ''' <summary>Gets or sets the current processing state.</summary>
    Public Property Status As JobStatus = JobStatus.Pending
    ''' <summary>Gets or sets the number of submission attempts.</summary>
    Public Property Attempts As Integer
    ''' <summary>Gets or sets whether an alternative image was generated.</summary>
    Public Property SafeAlternativeGenerated As Boolean
    ''' <summary>Gets or sets the associated conversation URL.</summary>
    Public Property ConversationUrl As String = ""
    ''' <summary>Gets or sets the timestamp of the last history update.</summary>
    Public Property Updated As DateTimeOffset = DateTimeOffset.Now
    ''' <summary>Gets or sets the diagnostic details of the outcome.</summary>
    Public Property Detail As String = ""
    ''' <summary>Gets or sets the path to the downloaded generated image.</summary>
    Public Property DownloadPath As String = ""
    ''' <summary>Gets or sets the archive path of the original image.</summary>
    Public Property MovedPath As String = ""
    ''' <summary>Gets the file name of the source image.</summary>
    <JsonIgnore>
    Public ReadOnly Property FileName As String
        Get
            Return Path.GetFileName(Me.FilePath)
        End Get
    End Property
End Class

''' <summary>Provides shared JSON serialization and atomic file persistence for application settings and history.</summary>
Friend Module JsonStore
    ''' <summary>The shared JSON serialization options used for compatible application data reads and writes.</summary>
    Private ReadOnly Options As JsonSerializerOptions = CreateOptions()

    ''' <summary>Creates the JSON serializer configuration used by the application data store.</summary>
    ''' <returns>The configured JSON serializer options.</returns>
    Private Function CreateOptions() As JsonSerializerOptions
        Dim result As New JsonSerializerOptions With {.WriteIndented = True, .PropertyNameCaseInsensitive = True}
        result.Converters.Add(New JsonStringEnumConverter())
        Return result
    End Function

    ''' <summary>Loads a JSON value, returning the supplied fallback if the file does not exist.</summary>
    ''' <typeparam name="T">The serialized value type.</typeparam>
    ''' <param name="filePath">The path of the file.</param>
    ''' <param name="fallback">The value returned when the file is absent.</param>
    ''' <returns>The deserialized value, or the supplied fallback when the file does not exist.</returns>
    '''
    ''' <exception cref="InvalidDataException">The JSON file does not contain a valid non-null value of the expected type.</exception>
    Public Function Read(Of T As Class)(filePath As String, fallback As T) As T
        If Not File.Exists(filePath) Then Return fallback
        Dim result As T = JsonSerializer.Deserialize(Of T)(File.ReadAllText(filePath, New Text.UTF8Encoding(encoderShouldEmitUTF8Identifier:=False)), Options)
        If result Is Nothing Then Throw New InvalidDataException("Invalid JSON: " & filePath)
        Return result
    End Function

    ''' <summary>Serializes a value through a temporary file before replacing the destination.</summary>
    ''' <typeparam name="T">The serialized value type.</typeparam>
    ''' <param name="filePath">The path of the file.</param>
    ''' <param name="value">The value to serialize.</param>
    Public Sub Write(Of T)(filePath As String, value As T)
        Directory.CreateDirectory(Path.GetDirectoryName(filePath))
        Dim temp As String = filePath & ".tmp"
        Using stream As New FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None)
            JsonSerializer.Serialize(stream, value, Options)
            stream.Flush(True)
        End Using
        File.Move(temp, filePath, True)
    End Sub
End Module

''' <summary>Owns one provider's image history, discovery, content fingerprints and atomic persistence operations.</summary>
Friend Class HistoryStore
    ''' <summary>Gets the in-memory collection of persisted image jobs.</summary>
    Public ReadOnly Property Jobs As List(Of ImageJob)
        Get
            Return Me._jobs
        End Get
    End Property

    ''' <summary>The committed in-memory collection of image history records.</summary>
    Private _jobs As List(Of ImageJob)

    ''' <summary>The JSON file containing this history store's persistent records.</summary>
    Private ReadOnly _filePath As String

    ''' <summary>Initializes a new instance of the <see cref="HistoryStore"/> class.</summary>
    ''' <param name="provider">The selected chatbot provider.</param>
    ''' <remarks>Loads and normalizes the persisted history for the selected provider.</remarks>
    Public Sub New(Optional provider As ChatProvider = ChatProvider.Gemini)
        Me.New(AppPaths.HistoryFor(provider), provider)
    End Sub

    ''' <summary>Initializes a new instance of the <see cref="HistoryStore"/> class.</summary>
    ''' <param name="filePath">The JSON file containing the provider's persistent image history.</param>
    ''' <param name="provider">The chatbot provider whose settings, history or logo are required.</param>
    ''' <remarks>Loads history records from the selected provider's history file, applying compatibility conversions during initialization.</remarks>
    Friend Sub New(filePath As String, provider As ChatProvider)
        Me._filePath = filePath
        Me._jobs = JsonStore.Read(Me._filePath, New List(Of ImageJob)())
        Dim changed As Boolean = False
        For Each job As ImageJob In Me.Jobs
            If job.Status = JobStatus.Rejected OrElse job.Status = JobStatus.QuotaExceeded OrElse job.Status = JobStatus.NeedsReview Then
                Dim cleaned As String = ResponseClassifier.CleanResponseText(job.Detail)
                Const unknownPrefix As String = "Unrecognized final response: "
                If cleaned.StartsWith(unknownPrefix, StringComparison.Ordinal) Then
                    cleaned = unknownPrefix & ResponseClassifier.CleanResponseText(cleaned.Substring(unknownPrefix.Length))
                End If
                If Not String.Equals(job.Detail, cleaned, StringComparison.Ordinal) Then
                    job.Detail = cleaned
                    changed = True
                End If
            End If
            If job.Status = JobStatus.Sending OrElse job.Status = JobStatus.Submitted OrElse job.Status = JobStatus.NeedsReview Then
                job.Status = JobStatus.Failed
                Const previousPrefix As String = "Full-size download button not found and no recognized refusal. Review the conversation. Response: "
                If job.Detail.StartsWith(previousPrefix, StringComparison.Ordinal) Then
                    Dim responseText As String = ResponseClassifier.CleanResponseText(job.Detail.Substring(previousPrefix.Length))
                    If ResponseClassifier.IsQuota(responseText) Then
                        job.Status = JobStatus.QuotaExceeded
                        job.Detail = responseText
                    ElseIf ResponseClassifier.IsTemporaryError(responseText) Then
                        job.Detail = responseText
                    ElseIf ResponseClassifier.IsRefusal(responseText) Then
                        job.Status = JobStatus.Rejected
                        job.Detail = responseText
                    End If
                ElseIf String.IsNullOrWhiteSpace(job.Detail) Then
                    job.Detail = "Previous processing did not finish."
                End If
                job.Updated = DateTimeOffset.Now
                changed = True
            End If
            If provider = ChatProvider.ChatGPT AndAlso job.Status = JobStatus.Failed AndAlso Not String.IsNullOrEmpty(job.Detail) Then
                Const unverifiedTurnPrefix As String = "Completed ChatGPT turn without a generated image; the user turn could not be verified. Queue stopped. Response: "
                If job.Detail.StartsWith(unverifiedTurnPrefix, StringComparison.Ordinal) Then
                    Dim responseText As String = ResponseClassifier.CleanChatGPTResponseBody(job.Detail.Substring(unverifiedTurnPrefix.Length))
                    If Not String.IsNullOrWhiteSpace(responseText) AndAlso Not ResponseClassifier.IsQuota(responseText) Then
                        If ResponseClassifier.IsTemporaryError(responseText) Then
                            job.Detail = responseText
                            changed = True
                        ElseIf ResponseClassifier.IsRefusal(responseText) Then
                            job.Status = JobStatus.Rejected
                            job.Detail = responseText
                            changed = True
                        End If
                    End If
                End If
            End If
            If job.Status = JobStatus.Failed AndAlso Not String.IsNullOrEmpty(job.Detail) Then
                For Each prefix As String In New String() {
                    "Full-size download button not found and no recognized refusal or temporary error. Response: ",
                    "Full-size download button not found and no recognized refusal. Review the conversation. Response: "}
                    If Not job.Detail.StartsWith(prefix, StringComparison.Ordinal) Then Continue For
                    Dim responseText As String = ResponseClassifier.CleanResponseText(job.Detail.Substring(prefix.Length))
                    If ResponseClassifier.IsTemporaryError(responseText) Then
                        job.Detail = responseText
                        changed = True
                    ElseIf ResponseClassifier.IsContentUnavailable(responseText) AndAlso Not ResponseClassifier.IsQuota(responseText) Then
                        job.Status = JobStatus.Rejected
                        job.Detail = responseText
                        changed = True
                    End If
                    Exit For
                Next
            End If
            If job.Status = JobStatus.Completed AndAlso String.IsNullOrWhiteSpace(job.DownloadPath) AndAlso job.Detail.StartsWith("Generated image detected:", StringComparison.Ordinal) Then
                job.Status = JobStatus.Generated
                job.Detail = "Image generated; not downloaded automatically."
                changed = True
            End If
        Next
        If changed Then Me.Save()
    End Sub

    ''' <summary>Persists the current history to disk.</summary>
    Public Sub Save()
        JsonStore.Write(Me._filePath, Me.Jobs)
    End Sub

    ''' <summary>Updates a job state, details and timestamp and persists the history.</summary>
    ''' <param name="job">The image job to update.</param>
    ''' <param name="state">The new processing state.</param>
    ''' <param name="detail">The associated diagnostic text.</param>
    Public Sub Update(job As ImageJob, state As JobStatus, detail As String)
        job.Status = state
        job.Detail = detail
        job.Updated = DateTimeOffset.Now
        Me.Save()
    End Sub

    ' Batch changes are staged on independent records, persisted once, then published.
    ' The UI can keep displaying the previous snapshot while the worker writes JSON.
    ''' <summary>Stages state changes for the selected history records, persists the new snapshot once and publishes it only after saving succeeds.</summary>
    ''' <param name="selected">The history records selected for the batch update.</param>
    ''' <param name="state">The processing state to assign to the selected history records.</param>
    ''' <param name="detail">The diagnostic detail to store with the new history state.</param>
    ''' <param name="clearAlternative">True to clear the alternative-generation flag when the selected records are returned to Pending.</param>
    ''' <returns>A mapping from the previous records to their committed replacement records.</returns>
    Friend Function UpdateMany(selected As IEnumerable(Of ImageJob), state As JobStatus, detail As String, Optional clearAlternative As Boolean = True) As Dictionary(Of ImageJob, ImageJob)
        Dim wanted As New HashSet(Of ImageJob)(selected)
        Dim replacements As New Dictionary(Of ImageJob, ImageJob)()
        Dim staged As New List(Of ImageJob)(Me._jobs.Count)
        Dim now As DateTimeOffset = DateTimeOffset.Now
        For Each job As ImageJob In Me._jobs
            Dim current As ImageJob = job
            If wanted.Contains(job) Then
                current = job.Copy()
                current.Status = state
                current.Detail = detail
                current.Updated = now
                If state = JobStatus.Pending AndAlso clearAlternative Then current.SafeAlternativeGenerated = False
                replacements.Add(job, current)
            End If
            staged.Add(current)
        Next
        If replacements.Count > 0 Then
            JsonStore.Write(Me._filePath, staged)
            Me._jobs = staged
        End If
        Return replacements
    End Function

    ' Keep a separate backup before replacing only this provider's history.
    ''' <summary>Creates a backup of the existing provider history before replacing it with an empty committed history.</summary>
    ''' <returns>The path of the history backup, or Nothing if the history file did not exist.</returns>
    Friend Function Reset() As String
        Dim backup As String = Nothing
        If File.Exists(Me._filePath) Then
            Dim folder As String = Path.Combine(Path.GetDirectoryName(Me._filePath), "backups")
            Directory.CreateDirectory(folder)
            backup = Path.Combine(folder, $"history-{Date.UtcNow:yyyyMMdd-HHmmssfff}-{Guid.NewGuid():N}.json")
            File.Copy(Me._filePath, backup, False)
        End If
        Dim empty As New List(Of ImageJob)()
        JsonStore.Write(Me._filePath, empty)
        Me._jobs = empty
        Return backup
    End Function

    ''' <summary>Computes the XXH3-128 content fingerprint of a file.</summary>
    ''' <param name="filePath">The path of the file.</param>
    ''' <param name="token">Cancellation token checked during reading.</param>
    ''' <returns>The XXH3-128 fingerprint prefixed with xxh128:.</returns>
    Public Shared Function Hash(filePath As String, Optional token As CancellationToken = Nothing) As String
        Using stream As New FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, FileOptions.SequentialScan)
            Return Hash(stream, token)
        End Using
    End Function

    ''' <summary>Computes the XXH3-128 content fingerprint of a stream.</summary>
    ''' <param name="stream">The stream containing the data to hash.</param>
    ''' <param name="token">Cancellation token checked during reading.</param>
    ''' <returns>The XXH3-128 fingerprint prefixed with xxh128:.</returns>
    Public Shared Function Hash(stream As Stream, Optional token As CancellationToken = Nothing) As String
        Dim unused As String = Nothing
        Return HashContent(stream, False, unused, token)
    End Function

    ''' <summary>Identifies an unversioned SHA-256 digest that requires legacy history matching.</summary>
    ''' <param name="value">The stored content fingerprint to classify.</param>
    ''' <returns>True if the value is a legacy SHA-256 fingerprint; otherwise, False.</returns>
    Private Shared Function IsLegacyHash(value As String) As Boolean
        Return value IsNot Nothing AndAlso value.Length = 64 AndAlso value.All(Function(c As Char) Uri.IsHexDigit(c))
    End Function

    ''' <summary>Streams the input through XXH3-128, optionally calculating a legacy SHA-256 digest during the same read.</summary>
    ''' <param name="stream">The readable stream positioned at the content to hash.</param>
    ''' <param name="includeLegacy">True to calculate the legacy SHA-256 digest in addition to the current fingerprint.</param>
    ''' <param name="legacyDigest">Receives the legacy SHA-256 digest when requested; otherwise, Nothing.</param>
    ''' <param name="token">The cancellation token used to observe a request to stop the operation.</param>
    ''' <returns>The version-prefixed XXH3-128 content fingerprint.</returns>
    '''
    ''' <exception cref="OperationCanceledException">Cancellation has been requested.</exception>
    Private Shared Function HashContent(stream As Stream, includeLegacy As Boolean, ByRef legacyDigest As String, token As CancellationToken) As String
        Dim algorithm As New XxHash128()
        Using legacy As IncrementalHash = If(includeLegacy, IncrementalHash.CreateHash(HashAlgorithmName.SHA256), Nothing)
            Dim buffer(65535) As Byte
            Do
                token.ThrowIfCancellationRequested()
                Dim count As Integer = stream.Read(buffer, 0, buffer.Length)
                If count = 0 Then Exit Do
                If legacy IsNot Nothing Then legacy.AppendData(buffer, 0, count)
                If count = buffer.Length Then
                    algorithm.Append(buffer)
                Else
                    Dim tail(count - 1) As Byte
                    Global.System.Buffer.BlockCopy(buffer, 0, tail, 0, count)
                    algorithm.Append(tail)
                End If
            Loop
            token.ThrowIfCancellationRequested()
            legacyDigest = If(legacy Is Nothing, Nothing, Convert.ToHexString(legacy.GetHashAndReset()))
            Return "xxh128:" & Convert.ToHexString(algorithm.GetCurrentHash())
        End Using
    End Function

    ''' <summary>Indexes a validated nonempty path for a record whose legacy fingerprint may need migration.</summary>
    ''' <param name="index">The dictionary mapping candidate file paths to records with legacy fingerprints.</param>
    ''' <param name="filePath">The nonempty original or archived path to index for legacy fingerprint matching.</param>
    ''' <param name="job">The history record associated with the source image.</param>
    '''
    ''' <exception cref="ArgumentException">The candidate file path is empty or consists only of whitespace.</exception>
    ''' <exception cref="ArgumentNullException">The candidate file path is Nothing.</exception>
    Private Shared Sub AddLegacyCandidate(index As Dictionary(Of String, List(Of ImageJob)), filePath As String, job As ImageJob)
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath)
        Dim candidates As List(Of ImageJob) = Nothing
        If Not index.TryGetValue(filePath, candidates) Then
            candidates = New List(Of ImageJob)()
            index.Add(filePath, candidates)
        End If
        If Not candidates.Contains(job) Then candidates.Add(job)
    End Sub

    ''' <summary>Adds a history record and its archived path to the discovery indexes.</summary>
    ''' <param name="job">The history record associated with the source image.</param>
    ''' <param name="map">The history index keyed by original path and content fingerprint.</param>
    ''' <param name="archived">The set of archived path and fingerprint keys used to exclude moved originals from discovery.</param>
    Private Shared Sub IndexJob(job As ImageJob, map As Dictionary(Of String, ImageJob), archived As HashSet(Of String))
        map(job.FilePath & "|" & job.ContentHash) = job
        If Not String.IsNullOrWhiteSpace(job.MovedPath) Then archived.Add(job.MovedPath & "|" & job.ContentHash)
    End Sub

    ''' <summary>Scans and hashes images, committing history only after successful discovery.</summary>
    ''' <param name="settings">The settings for the selected provider.</param>
    ''' <param name="report">The callback that receives diagnostic messages.</param>
    ''' <param name="token">The cancellation token for the operation.</param>
    ''' <returns>The discovered image jobs for the current source collection.</returns>
    '''
    ''' <exception cref="OperationCanceledException">Cancellation has been requested.</exception>
    Public Function Discover(settings As AppSettings, report As Action(Of String), token As CancellationToken) As List(Of ImageJob)
        Dim extensions As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase) From {".jpg", ".jpeg", ".png", ".webp", ".bmp", ".gif", ".avif", ".heic", ".heif"}
        Dim options As New EnumerationOptions With {.RecurseSubdirectories = False, .IgnoreInaccessible = False, .AttributesToSkip = FileAttributes.ReparsePoint}
        Dim map As New Dictionary(Of String, ImageJob)(StringComparer.OrdinalIgnoreCase)
        Dim archived As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
        Dim legacyIndex As New Dictionary(Of String, List(Of ImageJob))(StringComparer.OrdinalIgnoreCase)
        Dim staged As New List(Of ImageJob)(Me._jobs.Count)
        For Each oldJob As ImageJob In Me._jobs
            token.ThrowIfCancellationRequested()
            Dim job As ImageJob = oldJob.Copy()
            staged.Add(job)
            IndexJob(job, map, archived)
            If IsLegacyHash(job.ContentHash) Then
                If Not String.IsNullOrWhiteSpace(job.FilePath) Then AddLegacyCandidate(legacyIndex, job.FilePath, job)
                If Not String.IsNullOrWhiteSpace(job.MovedPath) Then AddLegacyCandidate(legacyIndex, job.MovedPath, job)
            End If
        Next
        Dim result As New List(Of ImageJob)()
        Dim archivePrefix As String = ""
        If Not String.IsNullOrWhiteSpace(settings.ProcessedDirectory) AndAlso Path.IsPathFullyQualified(settings.ProcessedDirectory) Then
            Try
                Dim archive As String = Path.GetFullPath(settings.ProcessedDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                Dim source As String = Path.GetFullPath(settings.SourceDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                If archive.StartsWith(source & Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) Then archivePrefix = archive & Path.DirectorySeparatorChar
            Catch ex As ArgumentException When Not settings.MoveOriginals
                ' An unused folder setting must not prevent scanning.
            Catch ex As NotSupportedException When Not settings.MoveOriginals
                ' An unused folder setting must not prevent scanning.
            End Try
        End If
        ' Do not use OrderBy on the enumerator: it buffers the entire tree before
        ' yielding the first file, preventing timely cancellation during discovery.
        Dim files As New List(Of String)()
        Dim folders As New Stack(Of DirectoryInfo)()
        folders.Push(New DirectoryInfo(settings.SourceDirectory))
        Dim lastReport As Diagnostics.Stopwatch = Diagnostics.Stopwatch.StartNew()
        While folders.Count > 0
            token.ThrowIfCancellationRequested()
            Dim folder As DirectoryInfo = folders.Pop()
            For Each entry As FileSystemInfo In folder.EnumerateFileSystemInfos("*", options)
#If DEBUG Then
                Thread.CurrentThread.Join(0) ' Pumps pending messages to prevent ContextSwitchDeadlock during long-running file system enumerations.
#End If
                token.ThrowIfCancellationRequested()
                If archivePrefix.Length > 0 AndAlso (entry.FullName & Path.DirectorySeparatorChar).StartsWith(archivePrefix, StringComparison.OrdinalIgnoreCase) Then Continue For
                If TypeOf entry Is DirectoryInfo Then
                    If settings.IncludeSubdirectories Then folders.Push(DirectCast(entry, DirectoryInfo))
                ElseIf extensions.Contains(entry.Extension) Then
                    files.Add(entry.FullName)
                End If
                If lastReport.ElapsedMilliseconds >= 500 Then
                    report($"Scanning folders: {files.Count:N0} image(s) found…")
                    lastReport.Restart()
                End If
            Next
        End While
        token.ThrowIfCancellationRequested()
        files.Sort(WindowsNaturalComparer.Instance)
        Dim processed As Integer = 0
        lastReport.Restart()
        For Each filePath As String In files
            token.ThrowIfCancellationRequested()
            processed += 1
            If lastReport.ElapsedMilliseconds >= 500 OrElse processed = files.Count Then
                report($"Scanning images: {processed:N0} / {files.Count:N0}")
                lastReport.Restart()
            End If
            Dim digest As String
            Dim legacyDigest As String = Nothing
            Dim candidates As List(Of ImageJob) = Nothing
            Dim needsLegacy As Boolean = legacyIndex.TryGetValue(filePath, candidates) AndAlso candidates.Exists(Function(item As ImageJob) IsLegacyHash(item.ContentHash))
            Try
                Using stream As New FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, FileOptions.SequentialScan)
                    digest = HashContent(stream, needsLegacy, legacyDigest, token)
                End Using
            Catch ex As IOException
                report($"Skipped unreadable or missing file: {filePath} — {ex.Message}")
                Continue For
            Catch ex As UnauthorizedAccessException
                report($"Skipped inaccessible file: {filePath} — {ex.Message}")
                Continue For
            End Try
            If needsLegacy Then
                For Each candidate As ImageJob In candidates
                    If String.Equals(candidate.ContentHash, legacyDigest, StringComparison.OrdinalIgnoreCase) Then
                        candidate.ContentHash = digest
                        IndexJob(candidate, map, archived)
                    End If
                Next
            End If
            Dim key As String = filePath & "|" & digest
            If archived.Contains(Path.GetFullPath(filePath) & "|" & digest) Then Continue For
            Dim job As ImageJob = Nothing
            If Not map.TryGetValue(key, job) Then
                job = New ImageJob With {.FilePath = filePath, .ContentHash = digest}
                staged.Add(job)
                map.Add(key, job)
            End If
            result.Add(job)
        Next
        token.ThrowIfCancellationRequested()
        ' Atomic replacement is a commit point: do not cancel halfway through it.
        JsonStore.Write(Me._filePath, staged)
        Me._jobs = staged
        Return result
    End Function
End Class
