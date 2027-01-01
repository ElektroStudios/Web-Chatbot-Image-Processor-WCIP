#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " Imports "

Imports System
Imports System.Collections.Generic
Imports System.ComponentModel
Imports System.IO
Imports System.Text.Json.Serialization

#End Region

#Region " AppSettings "

''' <summary>Stores provider-specific configuration, selectors and queue preferences.</summary>
Partial Public Class AppSettings
    ''' <summary>Initializes a new instance of the <see cref="AppSettings"/> class.</summary>
    ''' <remarks>Initializes Gemini settings for compatibility with the parameterless constructor.</remarks>
    Public Sub New()
        Me.New(ChatProvider.Gemini)
    End Sub

    ''' <summary>Initializes the common settings with the selected provider's stock values.</summary>
    ''' <param name="provider">The provider owning this settings instance.</param>
    Private Sub New(provider As ChatProvider)
        Me.Provider = provider
        Dim definition As ProviderDefinition = Me.Definition
        definition.SelectorSettings.Initialize(Me)
        Me.OutputDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), definition.OutputDirectoryName)
    End Sub

    ''' <summary>The sentinel used for a selector that has not been configured.</summary>
    Public Const UnconfiguredSelector As String = "(Not configured)"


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
    ''' <summary>Gets the registered definition for the current provider.</summary>
    <Browsable(False), JsonIgnore>
    Friend ReadOnly Property Definition As ProviderDefinition
        Get
            Return ProviderCatalog.ForProvider(Me.Provider)
        End Get
    End Property
    ''' <summary>Gets the home URL for the selected chatbot.</summary>
    <Browsable(False), JsonIgnore>
    Public ReadOnly Property HomeUrl As String
        Get
            Return Me.Definition.HomeUrl
        End Get
    End Property
    ''' <summary>Checks whether a URL belongs to the active chatbot provider.</summary>
    ''' <param name="value">The URL to validate against the current provider.</param>
    ''' <returns>True if the URL is accepted for the current provider; otherwise, False.</returns>
    Friend Function IsProviderUrl(value As String) As Boolean
        Return Me.Definition.IsProviderUrl(value)
    End Function
    ''' <summary>Creates the default settings object for the specified provider.</summary>
    ''' <param name="provider">The provider whose default settings are required.</param>
    ''' <returns>A new settings object initialized with the provider's defaults.</returns>
    Friend Shared Function Defaults(provider As ChatProvider) As AppSettings
        Return New AppSettings(provider)
    End Function

    ''' <summary>Gets or sets the folder containing input images.</summary>
    <Browsable(False)>
    Public Property SourceDirectory As String = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Source Images")
    ''' <summary>Gets or sets the destination folder for downloaded images.</summary>
    <Browsable(False)>
    Public Property OutputDirectory As String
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
    ''' <summary>Gets or sets the provider-local ordered prompt steps; empty retains legacy settings.</summary>
    <Browsable(False)>
    Public Property PromptSequence As New List(Of PromptStep)()
    ''' <summary>Gets or sets the prompt mode; missing values retain the previous automatic mode selection.</summary>
    <Browsable(False)>
    Public Property SequentialPromptingEnabled As Boolean?
    ''' <summary>Gets or sets whether intermediate results are downloaded when automatic downloads are enabled.</summary>
    <Browsable(False)>
    Public Property DownloadIntermediateImages As Boolean = True
    ''' <summary>Gets or sets whether generated images are downloaded automatically.</summary>
    <Browsable(False)>
    Public Property AutoDownload As Boolean = False
    ''' <summary>Gets or sets whether Windows automatic sleep is prevented while the queue is active.</summary>
    <Browsable(False)>
    Public Property PreventSystemSleep As Boolean = False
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
    ''' <summary>Gets or sets the maximum number of finally rejected images in one conversation; zero disables this limit.</summary>
    <Category("Queue"), Description("Maximum rejected images per conversation (0–100). When reached, the next image starts in a new conversation. Zero disables this limit. Sequential prompting already starts a new conversation for each image."), DisplayName("Maximum rejects per conversation"), DefaultValue(1)>
    Public Property MaxRejectsPerConversation As Integer = 1
    ''' <summary>Gets or sets whether previously failed jobs that do not require sequence review may be admitted when starting a queue.</summary>
    <Category("Queue"), Description("Process previously failed jobs when Start queue is clicked. Off skips them until explicitly requeued. Interrupted sequences requiring review must still be explicitly requeued."), DisplayName("Retry failed jobs on queue start"), DefaultValue(False)>
    Public Property RetryFailedJobsOnQueueStart As Boolean = False
    ''' <summary>Determines whether the configured rejection limit requires a fresh conversation for the next image.</summary>
    ''' <param name="rejectedImages">The number of finally rejected images in the current conversation.</param>
    ''' <returns>True when the enabled limit has been reached.</returns>
    ''' <exception cref="ArgumentOutOfRangeException">The rejection count is negative.</exception>
    Friend Function RejectionLimitReached(rejectedImages As Integer) As Boolean
        If rejectedImages < 0 Then Throw New ArgumentOutOfRangeException(NameOf(rejectedImages))
        Return Me.MaxRejectsPerConversation > 0 AndAlso rejectedImages >= Me.MaxRejectsPerConversation
    End Function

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
    ''' <summary>Optional new conversation control used if direct navigation cannot confirm a fresh conversation.</summary>
    <Category("Selectors"), Description("Fallback new conversation control used when direct navigation fails."), DisplayName("New conversation selector"), TypeConverter(GetType(NonEmptySelectorConverter))>
    Public Property NewChatSelector As String = UnconfiguredSelector
    ''' <summary>Optional control that opens the sidebar when the new conversation control is hidden.</summary>
    <Category("Selectors"), Description("Fallback control used to open the sidebar when necessary."), DisplayName("Sidebar menu selector"), TypeConverter(GetType(NonEmptySelectorConverter))>
    Public Property SidebarMenuSelector As String = UnconfiguredSelector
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
            ElseIf name = NameOf(MaxTemporaryRetries) OrElse name = NameOf(MaxRejectsPerConversation) Then
                minimum = 0
                maximum = 100
            ElseIf name.EndsWith("Samples", StringComparison.Ordinal) OrElse name = NameOf(UploadMenuAttempts) Then
                maximum = 100
            ElseIf Not name.EndsWith("Seconds", StringComparison.Ordinal) Then
                Continue For
            End If
            Dim value As Integer = CInt(prop.GetValue(Me))
            If value < minimum OrElse value > maximum Then Throw New InvalidOperationException($"{name} must be between {DisplayFormatting.Number(minimum)} and {DisplayFormatting.Number(maximum)}.")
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
    Public Property EditorSelector As String = UnconfiguredSelector
    ''' <summary>Attachment menu button (recorded: Subidas y herramientas).</summary>
    <Category("Selectors"), Description("Attachment menu button (recorded: Subidas y herramientas)."), DisplayName("Attachment menu selector"), TypeConverter(GetType(NonEmptySelectorConverter))>
    Public Property AttachmentMenuSelector As String = UnconfiguredSelector
    ''' <summary>File upload menu action (recorded: Archivos. Documentos, datos,).</summary>
    <Category("Selectors"), Description("File upload menu action (recorded: Archivos. Documentos, datos,)."), DisplayName("Upload action selector"), TypeConverter(GetType(NonEmptySelectorConverter))>
    Public Property UploadActionSelector As String = UnconfiguredSelector
    ''' <summary>Visible attachment confirmation control. ChatGPT also checks attachment evidence inside the prompt composer. No request is sent without confirmation.</summary>
    <Category("Selectors"), Description("Visible attachment confirmation control. ChatGPT also checks attachment evidence inside the prompt composer. No request is sent without confirmation."), DisplayName("Attachment preview selector"), TypeConverter(GetType(NonEmptySelectorConverter))>
    Public Property AttachmentPreviewSelector As String = UnconfiguredSelector
    ''' <summary>Gets or sets the Playwright selector for the send control.</summary>
    <Category("Selectors"), DisplayName("Send button selector"), TypeConverter(GetType(NonEmptySelectorConverter))>
    Public Property SendSelector As String = UnconfiguredSelector
    ''' <summary>Each submitted user turn, not the composer. ChatGPT: supplementary check; the new assistant response is tracked by its own key.</summary>
    <Category("Selectors"), Description("Each submitted user turn, not the composer. ChatGPT: supplementary check; the new assistant response is tracked by its own key."), DisplayName("User message selector"), TypeConverter(GetType(NonEmptySelectorConverter))>
    Public Property UserTurnSelector As String = UnconfiguredSelector
    ''' <summary>One container per assistant response. ChatGPT requires the container to carry data-turn-key for safe response identity tracking.</summary>
    <Category("Selectors"), Description("One container per assistant response. ChatGPT requires the container to carry data-turn-key for safe response identity tracking."), DisplayName("Chatbot response selector"), TypeConverter(GetType(NonEmptySelectorConverter))>
    Public Property ResponseSelector As String = UnconfiguredSelector
    ''' <summary>Visible control indicating generation is still underway.</summary>
    <Category("Selectors"), Description("Visible control indicating generation is still underway."), DisplayName("Generating indicator selector"), TypeConverter(GetType(NonEmptySelectorConverter))>
    Public Property BusySelector As String = UnconfiguredSelector
    ''' <summary>Relative to a single assistant response. ChatGPT: completed turn marker. Gemini: existing completion control, never clicked.</summary>
    <Category("Selectors"), Description("Relative to a single assistant response. ChatGPT: completed turn marker. Gemini: existing completion control, never clicked."), DisplayName("Response completion selector"), TypeConverter(GetType(NonEmptySelectorConverter))>
    Public Property CompletionSelector As String = UnconfiguredSelector
    ''' <summary>Relative to the latest response. A generated image or its image container; used to reveal download controls.</summary>
    <Category("Selectors"), Description("Relative to the latest response. A generated image or its image container; used to reveal download controls."), DisplayName("Generated image selector"), TypeConverter(GetType(NonEmptySelectorConverter))>
    Public Property GeneratedImageSelector As String = UnconfiguredSelector
    ''' <summary>Relative to the latest response. Gemini: full-size download button. ChatGPT: opens the generated image's share/download dialog.</summary>
    <Category("Selectors"), Description("Relative to the latest response. Gemini: full-size download button. ChatGPT: opens the generated image's share/download dialog."), DisplayName("Generated image download control"), TypeConverter(GetType(NonEmptySelectorConverter))>
    Public Property DownloadSelector As String = UnconfiguredSelector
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
    Public Property NotificationSelector As String = UnconfiguredSelector

End Class

#End Region
