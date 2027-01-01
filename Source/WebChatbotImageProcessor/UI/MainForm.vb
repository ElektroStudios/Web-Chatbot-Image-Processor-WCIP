Imports System
Imports System.Collections.Generic
Imports System.Linq
Imports System.Threading.Tasks
Imports System.Runtime.ExceptionServices
Imports System.Drawing
Imports System.IO
Imports System.Diagnostics
Imports System.Threading
Imports System.Windows.Forms
Imports System.ComponentModel
Imports WebChatbotImageProcessor.Theming

''' <summary>Provides the main WinForms interface for settings, the queue, history and image previews.</summary>
Partial Public Class MainForm
    Inherits Form

    ''' <summary>Identifies the active chatbot and determines which provider-specific settings, history and browser profile are used.</summary>
    Private _provider As ChatProvider = ProviderCatalog.DefaultProvider
    ''' <summary>The active provider settings used to resolve selectors, timeouts and output paths.</summary>
    Private _settings As AppSettings
    ''' <summary>The history store for the currently selected provider.</summary>
    Private _history As HistoryStore
    ''' <summary>The browser client used by the form to control the dedicated Chrome session.</summary>
    Private _web As ChatbotWebClient
    ''' <summary>Prevents repeated runtime initialization when the form loads or is opened in the designer.</summary>
    Private _runtimeInitialized As Boolean
    ''' <summary>Indicates whether the setup area is collapsed.</summary>
    Private _setupHidden As Boolean
    ''' <summary>Indicates whether the activity log area is collapsed.</summary>
    Private _logHidden As Boolean
    ''' <summary>Suppresses selection-driven updates while the history grid is being synchronized.</summary>
    Private _refreshingHistory As Boolean
    ''' <summary>Records whether the history context menu was invoked over blank grid space rather than a record.</summary>
    Private _historyContextBlank As Boolean
    ''' <summary>Prevents overlapping requests to open selected history conversations.</summary>
    Private _openingConversations As Boolean
    ''' <summary>The history record property used as the current grid sort key.</summary>
    Private _sortProperty As String = "FileName"
    ''' <summary>Indicates whether the history sort order is descending.</summary>
    Private _sortDescending As Boolean
    ''' <summary>Maps history record keys to display versions so unchanged rows do not need to be rebuilt.</summary>
    Private _boundVersions As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)
    ''' <summary>Debounces processing preview regeneration after a file or viewport change.</summary>
    Private ReadOnly _previewTimer As New System.Windows.Forms.Timer()
    ''' <summary>The source path associated with the current processing preview request.</summary>
    Private _previewPath As String = ""
    ''' <summary>The history identity of the source currently assigned to the processing preview.</summary>
    Private _previewJobKey As String = ""
    ''' <summary>The provider captured when the processing preview context menu was opened.</summary>
    Private _previewMenuProvider As ChatProvider
    ''' <summary>The immutable history identity captured when the processing preview context menu was opened.</summary>
    Private _previewMenuJobKey As String = ""
    ''' <summary>Identifies the latest processing preview request so obsolete worker results can be discarded.</summary>
    Private _previewRevision As Integer
    ''' <summary>The viewport dimensions used for the last processing preview request.</summary>
    Private _previewBounds As Size
    ''' <summary>Cancels the current asynchronous processing preview load when it becomes obsolete.</summary>
    Private _previewCancellation As CancellationTokenSource
    ''' <summary>Indicates that interactive form resizing is underway and preview regeneration should be deferred.</summary>
    Private _previewResizing As Boolean
    ''' <summary>The shared theme color used as the activity log background.</summary>
    Private ReadOnly LogBackground As Color = DarkTheme.Field
    ''' <summary>The shared theme color used as the default activity log foreground.</summary>
    Private ReadOnly LogForeground As Color = DarkTheme.TextColor
    ''' <summary>Indicates that the form is executing an operation that requires exclusive access to its mutable state.</summary>
    Private _active As Boolean
    ''' <summary>Indicates that the active operation is processing the image queue.</summary>
    Private _queueActive As Boolean
    ''' <summary>Indicates that the active operation is a standalone cancellable source scan.</summary>
    Private _scanActive As Boolean
    ''' <summary>Indicates that explicit image discovery is currently underway.</summary>
    Private _scanning As Boolean
    ''' <summary>Indicates that an interactive browser sign-in operation is in progress.</summary>
    Private _signingIn As Boolean
    ''' <summary>Polls the managed browser state every 500 milliseconds to refresh action availability.</summary>
    Private ReadOnly _browserStateTimer As New System.Windows.Forms.Timer() With {.Interval = 500}
    ''' <summary>Indicates that form shutdown has begun, preventing new UI work and preview updates.</summary>
    Private _closing As Boolean
    ''' <summary>Allows the final close event to proceed after asynchronous cleanup has finished.</summary>
    Private _allowClose As Boolean
    ''' <summary>The cancellation source for the currently running operation.</summary>
    Private _cts As CancellationTokenSource
    ''' <summary>The task representing the current operation, used to coordinate cancellation and shutdown.</summary>
    Private _operation As Task = Task.CompletedTask
    ''' <summary>The history records belonging to the current source collection.</summary>
    Private _currentJobs As New List(Of ImageJob)()
    ''' <summary>Tracks unique jobs admitted to a queue during this application session, separately for each provider.</summary>
    Private ReadOnly _sessionJobKeys As New Dictionary(Of ChatProvider, HashSet(Of String))()
    ''' <summary>Tracks the jobs admitted to the current or most recent queue run.</summary>
    Private ReadOnly _queueJobKeys As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
    ''' <summary>Indicates that the Playwright selector inspector is active.</summary>
    Private _inspecting As Boolean
    ''' <summary>The number of submitted messages in the current conversation, including follow-ups, used to detect unexpected turn changes.</summary>
    Private _turns As Integer
    ''' <summary>The number of image requests submitted in the current conversation, used to enforce the configured image limit independently of follow-ups.</summary>
    Private _imageRequests As Integer
    ''' <summary>The number of finally rejected images in the current conversation.</summary>
    Private _rejectedImages As Integer
    ' Set when the chat ended in a state the next image must not inherit
    ' (for example an inconclusive reply to a follow-up).
    ''' <summary>Forces a fresh conversation before the next image when the previous conversation cannot safely be reused.</summary>
    Private _forceNewConversation As Boolean

    ''' <summary>Initializes a new instance of the <see cref="MainForm"/> class.</summary>
    ''' <remarks>Initializes the main form controls.</remarks>
    Public Sub New()
        Me.InitializeComponent()
        Me.ConfigureButtonToolTips()
        Me.ConfigureLiveLayout()
        Me.ConfigureToolbarMinimumWidth()
        Me.ConfigureHistoryPreview()
        Me.ConfigurePromptSequenceEditor()
        Me.ConfigureHistoryResultSelector()
        Me.SetProviderLogo(Me._provider)
        Me.ConfigureTabFocusMemory()
        AddHandler Me._grid.SelectionChanged, AddressOf Me.HistorySelectionChanged
        AddHandler Me._grid.NavigationCommand, AddressOf Me.HistoryNavigationKey
        Me.UpdateHistoryActions()
    End Sub

    ' The designer only needs InitializeComponent. Persistent data and browser services
    ' belong to runtime initialization, not the form constructor.
    ''' <summary>Initializes provider data, browser services and runtime events once, avoiding runtime work in the designer.</summary>
    ''' <param name="e">The event data.</param>
    Protected Overrides Sub OnLoad(e As EventArgs)
        MyBase.OnLoad(e)
        If Me._runtimeInitialized OrElse LicenseManager.UsageMode = LicenseUsageMode.Designtime OrElse Me.DesignMode Then Return
        Me._runtimeInitialized = True
        Me.Text = $"Web Chatbot Image Processor (WCIP) v{My.Application.Info.Version.ToString(3)} ({If(Environment.Is64BitProcess, "64-bit", "32-bit")})"
        Me.Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath)
        Directory.CreateDirectory(AppPaths.Root)
        Try
            Dim savedMode As String = JsonStore.Read(AppPaths.ModeFile, ProviderCatalog.DefaultProvider.ToString())
            If Not [Enum].TryParse(savedMode, True, Me._provider) OrElse Not [Enum].IsDefined(GetType(ChatProvider), Me._provider) Then Me._provider = ProviderCatalog.DefaultProvider
            Me.LoadProviderData(Me._provider)
        Catch ex As Exception
            MessageBox.Show("Cannot load application data. Existing files were not reset." & Environment.NewLine & ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
            Throw
        End Try
        Me._web = New ChatbotWebClient(AddressOf Me.Log)
        Me.ApplyProviderSettings()
        Me.ApplyInitialWindowSize()
        Me.CenterToScreen()
        ConfigureTextBoxLimits(Me)
        Me.WireEvents()
        Me.UpdateBrowserActions()
        Me._browserStateTimer.Start()
        Me.RefreshHistory()
        Me.Log("Ready. Persistent data: " & AppPaths.Root)
        Me.Log("If not signed in, click Sign in. Close that browser before Open Chrome or Start queue.")
        If Not Me._settings.Definition.SupportsQueue Then
            Me._status.Text = Me._settings.Definition.CalibrationMessage
            Me.Log(Me._status.Text)
        End If
    End Sub

    ''' <summary>Loads and upgrades the selected provider's settings and history from their dedicated files.</summary>
    ''' <param name="provider">The chatbot provider whose settings, history or logo are required.</param>
    Private Sub LoadProviderData(provider As ChatProvider)
        Dim loaded As AppSettings = JsonStore.ReadSettings(AppPaths.SettingsFor(provider), provider)
        loaded.NormalizeSelectors()
        If String.IsNullOrWhiteSpace(loaded.Prompt) Then loaded.Prompt = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Prompt.txt"), New System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier:=False))
        Dim selectorsChanged As Boolean = loaded.Definition.UpgradeSelectors(loaded)
        If selectorsChanged Then JsonStore.Write(AppPaths.SettingsFor(provider), loaded)
        Dim history As New HistoryStore(provider)
        Me._settings = loaded
        Me._history = history
        Me._provider = provider
        Me._queueJobKeys.Clear()
    End Sub

    ''' <summary>Synchronizes the form controls and provider label with the current settings object.</summary>
    Private Sub ApplyProviderSettings()
        Me._chromePath.Text = Me._settings.ChromePath
        Me._source.Text = Me._settings.SourceDirectory
        Me._output.Text = Me._settings.OutputDirectory
        Me.LoadPromptSequenceEditor()
        Me._processed.Text = Me._settings.ProcessedDirectory
        Me._moveOriginals.Checked = Me._settings.MoveOriginals
        Me._includeSubdirectories.Checked = Me._settings.IncludeSubdirectories
        Me.UpdateMoveControls()
        Me._autoDownload.Checked = Me._settings.AutoDownload
        Me._preventSystemSleep.Checked = Me._settings.PreventSystemSleep
        Me._settings.MaxImagesPerConversation = Math.Clamp(Me._settings.MaxImagesPerConversation, 1, 100)
        Me.ClearSettingsSelectionMemory()
        Me._properties.SelectedObject = Me._settings
        Me._previewTimer.Interval = Math.Clamp(Me._settings.PreviewDebounceMilliseconds, 1, 600000)
        Me._historyPreviewTimer.Interval = Me._previewTimer.Interval
        Dim definition As ProviderDefinition = Me._settings.Definition
        Me._providerButton.Text = $"&Mode: {definition.DisplayName}"
        Me.SetProviderLogo(Me._provider)
        Me.note.Text = If(definition.SupportsQueue,
            definition.DisplayName & " settings. Use Codegen to record selectors. (Not configured) means a selector has not been set.",
            definition.CalibrationMessage)
    End Sub

    ''' <summary>Saves the outgoing settings, closes the managed browser and loads the selected provider's independent state.</summary>
    ''' <param name="provider">The provider selected from the provider menu.</param>
    ''' <param name="token">The cancellation token used to observe a request to stop the operation.</param>
    ''' <returns>A task that represents completion of the asynchronous operation.</returns>
    '''
    ''' <exception cref="OperationCanceledException">Cancellation has been requested.</exception>
    Private Async Function SwitchProviderAsync(provider As ChatProvider, token As CancellationToken) As Task
        Me.SaveSettings()
        Await Me._web.CloseAsync().ConfigureAwait(True)
        token.ThrowIfCancellationRequested()
        Me.LoadProviderData(provider)
        JsonStore.Write(AppPaths.ModeFile, Me._provider.ToString())
        Me._currentJobs.Clear()
        Me.CancelPreview()
        Me._previewPath = ""
        Me._preview.AccessibleDescription = ""
        Me._fileLabel.Text = "No image selected."
        Me.SetPreviewImage(Nothing)
        Me.ResetHistoryBinding()
        Me.ApplyProviderSettings()
        Dim definition As ProviderDefinition = Me._settings.Definition
        Me._status.Text = If(definition.SupportsQueue,
            definition.DisplayName & " mode selected. Use Sign in if needed, then Open Chrome or Codegen.",
            definition.CalibrationMessage)
        Me.Log(Me._status.Text)
        Me.RefreshHistory()
    End Function

    ''' <summary>Removes text length limits from text boxes in the control hierarchy and monitors dynamically added controls.</summary>
    ''' <param name="container">The root control whose descendants receive the text editor configuration.</param>
    Private Shared Sub ConfigureTextBoxLimits(container As Control)
        Dim pending As New Stack(Of Control)()
        pending.Push(container)
        While pending.Count > 0
            Dim current As Control = pending.Pop()
            Dim editor As TextBoxBase = TryCast(current, TextBoxBase)
            If editor IsNot Nothing Then editor.MaxLength = 0
            AddHandler current.ControlAdded, AddressOf OnTextBoxContainerControlAdded
            For index As Integer = current.Controls.Count - 1 To 0 Step -1
                pending.Push(current.Controls(index))
            Next
        End While
    End Sub

    ''' <summary>Applies the text length configuration to controls inserted into a monitored container.</summary>
    ''' <param name="sender">The monitored container that received a new child control.</param>
    ''' <param name="e">The event data identifying the child control that was added or removed.</param>
    Private Shared Sub OnTextBoxContainerControlAdded(sender As Object, e As ControlEventArgs)
        ConfigureTextBoxLimits(e.Control)
    End Sub

    ''' <summary>Normalizes line terminators in text loaded into the Windows editors.</summary>
    ''' <param name="value">The input text whose line endings must be normalized for Windows editors.</param>
    ''' <returns>The text with Windows-style line endings.</returns>
    Private Shared Function NormalizeLineEndings(value As String) As String
        Return If(value, "").Replace(vbCrLf, vbLf, StringComparison.Ordinal).Replace(vbCr, vbLf, StringComparison.Ordinal).Replace(vbLf, vbCrLf, StringComparison.Ordinal)
    End Function

    ''' <summary>Assigns descriptive tooltips to the main form action buttons.</summary>
    Private Sub ConfigureButtonToolTips()
        Dim help As New ToolTip(Me.components) With {.ShowAlways = True}
        help.SetToolTip(Me._providerButton, "Select a chatbot. Each provider has separate settings, history and Chrome profile.")
        help.SetToolTip(Me._chromeBrowse, "Browse for the Google Chrome executable.")
        help.SetToolTip(Me._sourceBrowse, "Browse for the folder containing source images.")
        help.SetToolTip(Me._outputBrowse, "Browse for the folder where generated images are downloaded.")
        help.SetToolTip(Me._processedBrowse, "Browse for the folder where processed source images are moved.")
        help.SetToolTip(Me._moveOriginals, "Move source images to the configured destination folder after a successful download.")
        help.SetToolTip(Me._openOutput, "Open the download folder in File Explorer.")
        help.SetToolTip(Me._followUpReattachImage, "Attach the same original image and the follow-up prompt in one message after an eligible reply. Recognized refusals are not resubmitted.")
        help.SetToolTip(Me._saveSettings, "Save the current settings for the selected chatbot.")
        help.SetToolTip(Me._resetSettings, "Restore the default settings without changing folders, prompts, history or profiles.")
        help.SetToolTip(Me._openData, "Open the application data folder in File Explorer.")
        help.SetToolTip(Me._signIn, "Open normal Chrome for signing in to the selected chatbot.")
        help.SetToolTip(Me._chrome, "Open the chatbot in the controlled Chrome session.")
        help.SetToolTip(Me._closeChrome, "Close the Chrome session used by WCIP.")
        help.SetToolTip(Me._codegen, "Open Playwright Codegen and its instructions to inspect chatbot controls.")
        help.SetToolTip(Me._scan, "Discover new or changed images in the selected source folder and refresh history. No requests are submitted.")
        help.SetToolTip(Me._preventSystemSleep, "Keep Windows awake while the queue is active, including quota waits. The display can still turn off. Does not block manual sleep or shutdown.")
        help.SetToolTip(Me._start, "Process eligible history records for the selected source folder without scanning. Use Scan folder to discover images.")
        help.SetToolTip(Me._stop, "Cancel the current scan or stop queue processing safely.")
        help.SetToolTip(Me._requeue, "Return the selected history entries to the pending queue.")
        help.SetToolTip(Me._markDone, "Mark the selected history entries as completed.")
        help.SetToolTip(Me._markRejected, "Mark the selected history entries as rejected.")
        help.SetToolTip(Me._resetHistory, "Back up and clear the current chatbot's history. Settings and files are preserved.")
        help.SetToolTip(Me._openChat, "Open each distinct conversation URL registered for the selected history rows.")
        help.SetToolTip(Me._toggleSetup, "Show or hide the setup panels.")
        help.SetToolTip(Me._toggleLog, "Show or hide the activity log.")
        help.SetToolTip(Me._logAutoScroll, "Follow new activity messages automatically. Turn off to read or select earlier messages without losing your position.")
        help.SetToolTip(Me._clearLog, "Clear the displayed activity log. The diagnostic log file is preserved.")
        help.SetToolTip(Me._historyShowOriginal, "Show the original image, including a moved original when available.")
        help.SetToolTip(Me._historyShowGenerated, "Show the downloaded AI-generated image.")
        help.SetToolTip(Me._historyShowComparison, "Compare the original and AI-generated images by dragging the reveal divider.")
    End Sub

    ''' <summary>Updates the history actions and preview when the actual selected rows change.</summary>
    ''' <param name="sender">The history DataGridView whose selected rows changed.</param>
    ''' <param name="e">The event data.</param>
    Private Sub HistorySelectionChanged(sender As Object, e As EventArgs)
        If Me._refreshingHistory OrElse Me.Disposing OrElse Me.IsDisposed Then Return
        Me.UpdateHistoryActions()
        Me.UpdateHistoryPreview()
    End Sub

    ''' <summary>Recalculates the enabled state of history actions from selection, conversation URLs and application activity.</summary>
    Private Sub UpdateHistoryActions()
        ' A current cell alone is not a selection. Use the actual selected row state.
        Dim canChange As Boolean = Me.CanChangeHistorySelection(Me.SelectedJobs())
        Me._requeue.Enabled = canChange
        Me._markDone.Enabled = canChange
        Me._markRejected.Enabled = canChange
        Me.historyRequeue.Enabled = canChange
        Me.historyMarkDone.Enabled = canChange
        Me.historyMarkRejected.Enabled = canChange
        Me.historyDelete.Enabled = canChange
        Me._openChat.Enabled = Not Me._closing AndAlso Not Me._openingConversations AndAlso Me.HasSelectedConversationUrl()
    End Sub

    ''' <summary>Connects runtime UI events to their queue, browser, settings and history handlers.</summary>
    Private Sub WireEvents()
        AddHandler Me._chromeBrowse.Click, Sub() Me.GuardSync(AddressOf Me.ChooseChrome)
        AddHandler Me._sourceBrowse.Click, Sub() Me.ChooseFolder(Me._source)
        AddHandler Me._outputBrowse.Click, Sub() Me.ChooseFolder(Me._output)
        AddHandler Me._processedBrowse.Click, Sub() Me.ChooseFolder(Me._processed)
        AddHandler Me._openOutput.Click, Sub() Me.GuardSync(AddressOf Me.OpenOutputFolder)
        AddHandler Me._saveSettings.Click, Sub() Me.GuardSync(AddressOf Me.SaveSettings)
        AddHandler Me._resetSettings.Click, Sub() Me.GuardSync(AddressOf Me.RestoreSettingsDefaults)
        AddHandler Me._openData.Click, Sub() Me.GuardSync(Sub() OpenExternal(AppPaths.Root))
        AddHandler Me._signIn.Click, Sub() Me.BeginOperation(AddressOf Me.SignInAsync)
        AddHandler Me._chrome.Click, Sub() Me.BeginOperation(AddressOf Me.OpenBrowserAsync)
        AddHandler Me._closeChrome.Click, Sub() Me.CloseChrome()
        AddHandler Me._browserStateTimer.Tick, Sub() Me.UpdateBrowserActions()
        AddHandler Me._providerButton.Click, AddressOf Me.BeginProviderSwitch
        AddHandler Me._codegen.Click, Sub() Me.BeginOperation(AddressOf Me.RunCodegenAsync)
        AddHandler Me._scan.Click, Sub() Me.BeginOperation(Async Function(token As CancellationToken)
                                                               Me.SaveSettings()
                                                               Await Me.ScanAsync(token).ConfigureAwait(True)
                                                           End Function, isScan:=True)
        AddHandler Me._start.Click, Sub() Me.BeginOperation(AddressOf Me.RunQueueAsync, showErrorDialog:=False, isQueue:=True)
        AddHandler Me._stop.Click, Sub() Me.StopQueue()
        AddHandler Me._requeue.Click, Sub() Me.ChangeSelected(JobStatus.Pending)
        AddHandler Me._markDone.Click, Sub() Me.ChangeSelected(JobStatus.Completed)
        AddHandler Me._markRejected.Click, Sub() Me.ChangeSelected(JobStatus.Rejected)
        AddHandler Me._resetHistory.Click, AddressOf Me.ResetHistoryClick
        Me.ConfigurePathDrops()
        AddHandler Me._openChat.Click, AddressOf Me.OpenSelectedConversationsClick
        AddHandler Me._enableFollowUpDraft.CheckedChanged, Sub() Me.UpdateFollowUpDraftControls()
        AddHandler Me._moveOriginals.CheckedChanged, Sub() Me.UpdateMoveControls()
        AddHandler Me._toggleSetup.Click, Sub() Me.TogglePanels()
        AddHandler Me._toggleLog.Click, Sub() Me.ToggleLog()
        AddHandler Me._clearLog.Click, Sub() Me.ClearActivityLog()
        AddHandler Me._logAutoScroll.CheckedChanged, AddressOf Me.LogAutoScrollChanged
        AddHandler Me._grid.ColumnHeaderMouseClick, AddressOf Me.HistoryHeaderClick
        Me.colIndex.DefaultCellStyle.Format = "N0"
        Me.colIndex.DefaultCellStyle.FormatProvider = System.Globalization.CultureInfo.InvariantCulture
        Me.colAttempts.DefaultCellStyle.Format = "N0"
        Me.colAttempts.DefaultCellStyle.FormatProvider = System.Globalization.CultureInfo.InvariantCulture
        AddHandler Me._grid.KeyPress, AddressOf Me.HistoryFileKeyPress
        AddHandler Me._grid.CellFormatting, AddressOf Me.HistoryCellFormatting
        AddHandler Me._grid.MouseDown, AddressOf Me.HistoryMouseDown
        AddHandler Me._preview.SizeChanged, Sub() Me.SchedulePreviewRefresh()
        AddHandler Me._preview.VisibleChanged, Sub() Me.SchedulePreviewRefresh()
        AddHandler Me._previewTimer.Tick, AddressOf Me.RefreshPreviewTick
        AddHandler Me.tabs.SelectedIndexChanged, Sub()
                                                     If Me.tabs.SelectedTab Is Me.queueTab Then
                                                         Me._log.Invalidate(True)
                                                         Me._logFrame.Invalidate(True)
                                                     End If
                                                 End Sub
        Me.ConfigureContextMenus()
        AddHandler Me._preview.MouseDoubleClick, Sub(sender As Object, e As MouseEventArgs)
                                                     If e.Button = MouseButtons.Left AndAlso File.Exists(Me._previewPath) Then Me.GuardSync(Sub() OpenImageEditor(Me._previewPath))
                                                 End Sub
        AddHandler FormClosing, AddressOf Me.OnFormClosingAsync
    End Sub

    ''' <summary>Displays a folder picker and applies the chosen directory to the supplied path editor.</summary>
    ''' <param name="target">The text box that receives the selected directory path.</param>
    Private Sub ChooseFolder(target As TextBox)
        Using dialog As New FolderBrowserDialog With {.Description = "Select folder", .UseDescriptionForTitle = True}
            If Directory.Exists(target.Text) Then dialog.SelectedPath = target.Text
            If dialog.ShowDialog(Me) = DialogResult.OK Then target.Text = dialog.SelectedPath
        End Using
    End Sub

    ''' <summary>Copies control values to the active settings object, validates paths and timing, and persists the provider settings.</summary>
    '''
    ''' <exception cref="InvalidOperationException">The source or output directory is not absolute, or the output directory would be inside the source directory.</exception>
    Private Sub SaveSettings()
        Me._settings.SourceDirectory = Me._source.Text.Trim()
        Me._settings.OutputDirectory = Me._output.Text.Trim()
        Me._settings.ChromePath = Me._chromePath.Text.Trim()
        Me.SavePromptSequenceEditor()
        Me._settings.ProcessedDirectory = Me._processed.Text.Trim()
        Me._settings.MoveOriginals = Me._moveOriginals.Checked
        Me._settings.IncludeSubdirectories = Me._includeSubdirectories.Checked
        Me._settings.AutoDownload = Me._autoDownload.Checked
        Me._settings.PreventSystemSleep = Me._preventSystemSleep.Checked
        Me._settings.NormalizeSelectors()
        Me._settings.ValidateTiming()
        Me._previewTimer.Interval = Me._settings.PreviewDebounceMilliseconds
        Me._historyPreviewTimer.Interval = Me._previewTimer.Interval
        If String.IsNullOrWhiteSpace(Me._settings.OutputDirectory) OrElse Not Path.IsPathFullyQualified(Me._settings.OutputDirectory) Then Throw New InvalidOperationException("Choose an absolute output directory.")
        If String.IsNullOrWhiteSpace(Me._settings.SourceDirectory) OrElse Not Path.IsPathFullyQualified(Me._settings.SourceDirectory) Then Throw New InvalidOperationException("Choose an absolute source directory.")
        Dim source As String = Path.GetFullPath(Me._settings.SourceDirectory).TrimEnd(Path.DirectorySeparatorChar)
        Dim output As String = Path.GetFullPath(Me._settings.OutputDirectory).TrimEnd(Path.DirectorySeparatorChar)
        If String.Equals(source, output, StringComparison.OrdinalIgnoreCase) OrElse output.StartsWith(source & Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) Then
            Throw New InvalidOperationException("Output must be outside the source directory to prevent reprocessing downloaded images.")
        End If
        JsonStore.Write(AppPaths.SettingsFor(Me._provider), Me._settings)
        Me.Log("Settings saved.")
    End Sub

    ''' <summary>Restores the visible settings to defaults and refreshes the UI.</summary>
    Private Sub RestoreSettingsDefaults()
        If MessageBox.Show(Me, "Restore all properties in Settings for " & Me._provider.ToString() & " to their defaults? Your prompt, folders, history and Chrome profile will remain unchanged.", "Restore default settings", MessageBoxButtons.YesNo, MessageBoxIcon.Question) <> DialogResult.Yes Then Return
        Me._settings.RestoreVisibleDefaults()
        Me._properties.Refresh()
        Me.SaveSettings()
    End Sub

    ''' <summary>Checks the source directory, prompt, original move requirements and required browser selectors before processing.</summary>
    '''
    ''' <exception cref="DirectoryNotFoundException">The configured source directory does not exist.</exception>
    ''' <exception cref="InvalidOperationException">The selected paths or other required queue settings are invalid.</exception>
    Private Sub ValidateQueueSettings()
        Me._settings.Definition.EnsureQueueSupported()
        If Not Directory.Exists(Me._settings.SourceDirectory) Then Throw New DirectoryNotFoundException(Me._settings.SourceDirectory)
        Dim steps As List(Of PromptStep) = PromptSequenceSettings.ReadActiveSteps(Me._settings)
        If steps.Count = 1 Then
            If String.IsNullOrWhiteSpace(Me._settings.Prompt) Then Throw New InvalidOperationException("Prompt is empty.")
        Else
            PromptSequenceSettings.Validate(steps, Me._settings.MaxImagesPerConversation)
        End If
        If Me._settings.MoveOriginals Then
            If Not Me._settings.AutoDownload Then Throw New InvalidOperationException("Enable automatic downloads before moving processed originals. Originals are moved only after a successful download.")
            If String.IsNullOrWhiteSpace(Me._settings.ProcessedDirectory) OrElse Not Path.IsPathFullyQualified(Me._settings.ProcessedDirectory) Then Throw New InvalidOperationException("Choose a valid folder for processed originals.")
            Dim destination As String = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Me._settings.ProcessedDirectory))
            Dim source As String = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Me._settings.SourceDirectory))
            Dim output As String = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Me._settings.OutputDirectory))
            If String.Equals(destination, source, StringComparison.OrdinalIgnoreCase) OrElse String.Equals(destination, output, StringComparison.OrdinalIgnoreCase) Then Throw New InvalidOperationException("The processed originals folder must differ from the source and download folders.")
            Directory.CreateDirectory(destination)
        End If
        For Each selector As String In New String() {Me._settings.EditorSelector, Me._settings.AttachmentPreviewSelector, Me._settings.SendSelector, Me._settings.UserTurnSelector, Me._settings.ResponseSelector, Me._settings.BusySelector, Me._settings.CompletionSelector, Me._settings.GeneratedImageSelector, Me._settings.DownloadSelector}
            If Not AppSettings.SelectorConfigured(selector) Then Throw New InvalidOperationException("Required selector missing for " & Me._provider.ToString() & ". Use Codegen and Settings before starting the queue.")
        Next
        If Not AppSettings.SelectorConfigured(Me._settings.DirectFileInputSelector) AndAlso (Not AppSettings.SelectorConfigured(Me._settings.AttachmentMenuSelector) OrElse Not AppSettings.SelectorConfigured(Me._settings.UploadActionSelector)) Then Throw New InvalidOperationException("Configure the file input or the attachment menu and upload action in Settings.")
        If Me._settings.Definition.Workflow = ProviderWorkflow.ChatGPT AndAlso Me._settings.AutoDownload Then
            For Each selector As String In New String() {Me._settings.DownloadDialogSelector, Me._settings.DownloadDialogButtonSelector, Me._settings.DownloadDialogCloseSelector}
                If Not AppSettings.SelectorConfigured(selector) Then Throw New InvalidOperationException("Configure the ChatGPT image download dialog controls in Settings.")
            Next
        End If
    End Sub

    ''' <summary>Runs a synchronous UI action with the form's standard diagnostic and error handling.</summary>
    ''' <param name="action">The synchronous UI action to invoke with error reporting.</param>
    Private Sub GuardSync(action As Action)
        Try
            action()
        Catch ex As Exception
            Me.Log("ERROR: " & ex.ToString())
            MessageBox.Show(Me, ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

    ''' <summary>Starts an exclusive cancellable operation, recording whether it represents queue processing or a standalone scan.</summary>
    ''' <param name="action">The asynchronous operation accepting the form's cancellation token.</param>
    ''' <param name="showErrorDialog">True to display an error dialog in addition to recording operation failures.</param>
    ''' <param name="isQueue">True if the operation represents image queue processing.</param>
    ''' <param name="isScan">True if the operation represents a standalone source folder scan.</param>
    Private Sub BeginOperation(action As Func(Of CancellationToken, Task), Optional showErrorDialog As Boolean = True, Optional isQueue As Boolean = False, Optional isScan As Boolean = False)
        If Me._active OrElse Me._closing Then Return
        Me._cts = New CancellationTokenSource()
        Me._queueActive = isQueue
        If isQueue Then Me._queueJobKeys.Clear()
        Me._scanActive = isScan
        Me.SetBusy(True)
        Me._operation = Me.ExecuteAsync(action, Me._cts, showErrorDialog)
    End Sub

    ''' <summary>Runs the supplied operation, reports cancellation or failure, and restores the form's idle state in all cases.</summary>
    ''' <param name="action">The asynchronous operation accepting the supplied cancellation source's token.</param>
    ''' <param name="cts">The cancellation source owned by the running operation.</param>
    ''' <param name="showErrorDialog">True to display an error dialog in addition to recording operation failures.</param>
    ''' <returns>A task that represents completion of the asynchronous operation.</returns>
    Private Async Function ExecuteAsync(action As Func(Of CancellationToken, Task), cts As CancellationTokenSource, showErrorDialog As Boolean) As Task
        Try
            Try
                If Me._queueActive AndAlso Me._preventSystemSleep.Checked Then
                    Await QueueSleepPrevention.RunAsync(action, cts.Token, AddressOf Me.Log).ConfigureAwait(True)
                Else
                    Await action(cts.Token).ConfigureAwait(True)
                End If
            Catch ex As OperationCanceledException
                Me.Log("Operation cancelled.")
                Me._status.Text = Me.CancelledQueueStatus()
            Catch ex As Microsoft.Playwright.PlaywrightException When cts.IsCancellationRequested AndAlso Not Me._web.IsOpen
                Me.Log("Operation cancelled; browser closed during a Playwright operation. " & ex.Message)
                Me._status.Text = Me.CancelledQueueStatus()
            Catch ex As Exception
                Me.Log("ERROR: " & ex.ToString())
                Me._status.Text = "Stopped: " & ex.Message
                If Not Me._closing AndAlso showErrorDialog Then MessageBox.Show(Me, ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Warning)
            End Try
            If Me._queueActive Then
                Me._queueHistoryReady = False
                Await Me.WaitForManualHistoryAsync().ConfigureAwait(True)
            End If
        Finally
            cts.Dispose()
            Me._cts = Nothing
            Dim wasQueue As Boolean = Me._queueActive
            Me._queueActive = False
            Me._queueHistoryReady = False
            Me._activeHistoryJobKey = ""
            Me._admittedHistoryJobs = Nothing
            Me._scanActive = False
            If wasQueue AndAlso Not String.IsNullOrEmpty(Me._previewPath) AndAlso Not Me._fileLabel.Text.StartsWith("Last queue image: ", StringComparison.Ordinal) Then
                Me._fileLabel.Text = "Last queue image: " & Me._fileLabel.Text
            End If
            Try
                ' An abandoned monitor may still unwind on its original client.
                ' Never let it access a new browser session or the next queue.
                If Me._web IsNot Nothing AndAlso Me._web.SessionRetired Then
                    Me._web = New ChatbotWebClient(AddressOf Me.Log)
                End If
                Me.SetBusy(False)
                Me.RefreshHistory()
            Finally
                Me._switchingProvider = False
            End Try
        End Try
    End Function

    ''' <summary>Updates operation availability and enables or disables controls consistently with the current activity.</summary>
    ''' <param name="value">True while an exclusive operation is active; False when it has finished.</param>
    Friend Sub SetBusy(value As Boolean)
        Me._active = value
        For Each ctl As Control In New Control() {Me._providerButton, Me._start, Me._signIn, Me._chrome, Me._codegen, Me._scan, Me._source, Me._output, Me._processed, Me._processedBrowse, Me._moveOriginals, Me._prompt, Me._autoDownload, Me._preventSystemSleep, Me._properties, Me._sourceBrowse, Me._includeSubdirectories, Me._outputBrowse, Me._chromePath, Me._chromeBrowse, Me._saveSettings, Me._resetSettings, Me._resetHistory}
            ctl.Enabled = Not value
        Next
        Me.UpdateFollowUpDraftControls()
        Me.UpdatePromptSequenceControls()
        Me.UpdateMoveControls()
        Me.UpdateBrowserActions()
        Me.UpdateHistoryActions()
    End Sub

    ''' <summary>Determines whether the current operation supports cancellation through the Stop button.</summary>
    ''' <returns>True if Stop can cancel an active queue or scan; otherwise, False.</returns>
    Private Function CanStopQueue() As Boolean
        Return Me._active AndAlso (Me._queueActive OrElse Me._scanActive) AndAlso Not Me._closing AndAlso
               Me._cts IsNot Nothing AndAlso Not Me._cts.IsCancellationRequested
    End Function

    ''' <summary>Requests cooperative cancellation of the active queue or scan and updates the status.</summary>
    Private Sub StopQueue()
        If Not Me.CanStopQueue() Then Return
        Me._cts.Cancel()
        Me.UpdateBrowserActions()
        Me._status.Text = "Stopping safely…"
        Me.Log(If(Me._scanning OrElse Me._scanActive, "Scan cancellation requested.", "Stop requested. An already-submitted generation may continue in Chrome."))
    End Sub

    ''' <summary>Refreshes browser and operation button availability from the managed Chrome state.</summary>
    Private Sub UpdateBrowserActions()
        Me._stop.Enabled = Me.CanStopQueue()
        If Me._web Is Nothing OrElse Me._closing Then
            Me._closeChrome.Enabled = False
            Return
        End If
        Dim manualOpen As Boolean = Me._web.HasManualChrome
        Dim canStart As Boolean = Not Me._active AndAlso Not manualOpen
        Me._providerButton.Enabled = canStart
        Me._start.Enabled = canStart AndAlso Me._settings IsNot Nothing AndAlso Me._settings.Definition.SupportsQueue
        Me._signIn.Enabled = canStart
        Me._chrome.Enabled = canStart
        Me._codegen.Enabled = canStart
        ' During sign-in only, closing the tracked normal Chrome is safe while
        ' the active operation waits for its process to exit.
        Me._closeChrome.Enabled = If(Me._active,
                                     Me._signingIn AndAlso manualOpen,
                                     manualOpen OrElse Me._web.HasAutomatedChrome)
    End Sub

    ''' <summary>Requests closure of the managed Chrome session through the appropriate UI operation.</summary>
    Private Sub CloseChrome()
        If Me._closing OrElse (Me._active AndAlso Not Me._signingIn) Then Return
        If Me._web.HasManualChrome Then
            Me.GuardSync(Sub()
                             If Me._web.RequestManualChromeClose() Then
                                 Me.Log("Requested normal Chrome to close. Close any remaining windows of this profile manually.")
                             Else
                                 Me.Log("WARNING: Normal Chrome has no closable main window. Close its remaining windows manually.")
                             End If
                         End Sub)
        ElseIf Not Me._active AndAlso Me._web.HasAutomatedChrome Then
            Me.BeginOperation(AddressOf Me.CloseBrowserAsync)
        End If
        Me.UpdateBrowserActions()
    End Sub

    ''' <summary>Closes the automated browser session and updates its UI state.</summary>
    ''' <param name="token">The cancellation token used to observe a request to stop the operation.</param>
    ''' <returns>A task that represents completion of the asynchronous operation.</returns>
    '''
    ''' <exception cref="OperationCanceledException">Cancellation has been requested.</exception>
    Private Async Function CloseBrowserAsync(token As CancellationToken) As Task
        token.ThrowIfCancellationRequested()
        Await Me._web.CloseAsync().ConfigureAwait(True)
        Me._status.Text = "Chrome closed."
        Me.Log(Me._status.Text)
    End Function

    ''' <summary>Synchronizes the enabled state of the follow-up draft editor with its option and current activity.</summary>
    Private Sub UpdateFollowUpDraftControls()
        Me._enableFollowUpDraft.Enabled = Not Me._active
        Me._followUpReattachImage.Enabled = Not Me._active AndAlso Me._enableFollowUpDraft.Checked
        Me._manualFollowUpDraft.Enabled = Me._followUpReattachImage.Enabled
    End Sub

    ''' <summary>Displays a file picker for the Chrome executable and updates the corresponding setting.</summary>
    Private Sub ChooseChrome()
        Using dialog As New OpenFileDialog With {.Title = "Select Google Chrome or Chrome Portable", .Filter = "Chrome executables (*.exe)|*.exe", .CheckFileExists = True}
            If dialog.ShowDialog(Me) <> DialogResult.OK Then Return
            Dim resolved As String = ChromeLocator.ResolveCandidate(dialog.FileName)
            If resolved Is Nothing Then
                MessageBox.Show(Me, "The Chrome browser executable could not be found next to the selected file. Select chrome.exe inside the Chrome installation folder.", Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Information)
                Return
            End If
            Me._chromePath.Text = resolved
            Me.SaveSettings()
        End Using
    End Sub

    ''' <summary>Runs the interactive sign-in workflow with the selected provider's dedicated Chrome profile.</summary>
    ''' <param name="token">The cancellation token used to observe a request to stop the operation.</param>
    ''' <returns>A task that represents completion of the asynchronous operation.</returns>
    Private Async Function SignInAsync(token As CancellationToken) As Task
        Me.SaveSettings()
        Me._status.Text = "Sign in using normal Chrome or install extensions. Close its windows when finished."
        Me._signingIn = True
        Try
            Await Me._web.SignInNormallyAsync(Me._settings, token).ConfigureAwait(True)
            Me._status.Text = "Normal Chrome closed. Click Open Chrome to check access to the selected chatbot."
        Finally
            Me._signingIn = False
            Me.UpdateBrowserActions()
        End Try
    End Function

    ''' <summary>Opens or activates the automated browser for the active provider.</summary>
    ''' <param name="token">The cancellation token used to observe a request to stop the operation.</param>
    ''' <returns>A task that represents completion of the asynchronous operation.</returns>
    Private Async Function OpenBrowserAsync(token As CancellationToken) As Task
        Me.SaveSettings()
        Await Me._web.OpenAsync(Me._settings, token, activateExisting:=True).ConfigureAwait(True)
        Me._status.Text = "Chrome opened. For sign-in or extension installation, use Sign in."
    End Function

    ''' <summary>Displays the selector recording instructions and opens the Playwright inspector.</summary>
    ''' <param name="token">The cancellation token used to observe a request to stop the operation.</param>
    ''' <returns>A task that represents completion of the asynchronous operation.</returns>
    '''
    ''' <exception cref="OperationCanceledException">Cancellation has been requested.</exception>
    Private Async Function RunCodegenAsync(token As CancellationToken) As Task
        Me.SaveSettings()
        Await Me._web.OpenAsync(Me._settings, token).ConfigureAwait(True)
        token.ThrowIfCancellationRequested()
        Me._inspecting = True
        Me._status.Text = "Codegen: record in Chrome, copy the code, then click Resume in Inspector."
        Me.Log("Codegen started. Copy the recording before clicking Resume in Inspector.")
        Using instructions As New CodegenInstructionsForm()
            Try
                instructions.Show(Me)
                Await Me._web.InspectAsync().ConfigureAwait(True)
            Finally
                Me._inspecting = False
                If Not instructions.IsDisposed Then instructions.Close()
            End Try
        End Using
        Me._status.Text = "Codegen finished. Selectors were not changed. Clear the test prompt before starting the queue."
        Me.Log("Codegen finished. Selectors were not changed.")
    End Function

    ''' <summary>Discovers source images in the background, updates the history and refreshes the current collection.</summary>
    ''' <param name="token">The cancellation token used to observe a request to stop the operation.</param>
    ''' <returns>A task that represents completion of the asynchronous operation.</returns>
    '''
    ''' <exception cref="DirectoryNotFoundException">The configured source directory does not exist.</exception>
    Private Async Function ScanAsync(token As CancellationToken) As Task
        If Not Directory.Exists(Me._settings.SourceDirectory) Then Throw New DirectoryNotFoundException(Me._settings.SourceDirectory)
        Me._status.Text = "Scanning and hashing images…"
        Me._scanning = True
        Try
            Me._currentJobs = Await Task.Run(Function() Me._history.Discover(Me._settings, AddressOf Me.ReportScanProgress, token), token).ConfigureAwait(True)
        Finally
            Me._scanning = False
        End Try
        Me.Log($"Scan completed: {DisplayFormatting.Number(Me._currentJobs.Count)} image(s) found. Review History before starting the queue.")
        Me._status.Text = "Scan completed."
    End Function

    ''' <summary>Marshals source discovery progress to the UI and activity log.</summary>
    ''' <param name="message">The diagnostic or activity message text.</param>
    Private Sub ReportScanProgress(message As String)
        If Not message.StartsWith("Scanning ", StringComparison.Ordinal) Then
            Me.Log(message)
            Return
        End If
        If Me.IsDisposed OrElse Me.Disposing Then Return
        If Me.InvokeRequired Then
            Try
                Me.BeginInvoke(New Action(Of String)(AddressOf Me.ReportScanProgress), message)
            Catch ex As InvalidOperationException When Me.IsDisposed OrElse Me.Disposing OrElse Me._closing
                ' The form is closing; no progress display remains.
            End Try
            Return
        End If
        If Me._scanning AndAlso Me._cts IsNot Nothing AndAlso Not Me._cts.IsCancellationRequested Then Me._status.Text = message
    End Sub

    ''' <summary>Starts a fresh provider conversation and resets its per-conversation request counters.</summary>
    ''' <param name="token">The cancellation token used to observe a request to stop the operation.</param>
    ''' <returns>A task that represents completion of the asynchronous operation.</returns>
    Private Async Function NewConversationAsync(token As CancellationToken) As Task
        Await Me._web.StartConversationAsync(token).ConfigureAwait(True)
        Me._turns = 0
        Me._imageRequests = 0
        Me._rejectedImages = 0
        Me._forceNewConversation = False
    End Function

    ''' <summary>Keeps an unavailable or changed source record in history and removes it from the current run without submitting a request.</summary>
    ''' <param name="job">The history record associated with the source image.</param>
    ''' <param name="reason">The diagnostic reason why the source image cannot be processed.</param>
    ''' <returns>A task that completes after the history update.</returns>
    Private Async Function SkipUnavailableSourceAsync(job As ImageJob, reason As String) As Task
        ' Retain the recorded status and earlier outputs; no submission was made.
        ' Remove it only from this run's collection.
        Await Me.PersistHistoryJobAsync(job, job.Status, reason).ConfigureAwait(True)
        Me._currentJobs.Remove(job)
        If String.Equals(Me._preview.AccessibleDescription, job.ProcessingPath, StringComparison.OrdinalIgnoreCase) Then
            Me.CancelPreview()
            Me._previewPath = ""
            Me._preview.AccessibleDescription = ""
            Me.SetPreviewImage(Nothing)
            Me._fileLabel.Text = job.FileName & " — skipped"
        End If
        Me.Log($"SKIPPED: {job.ProcessingPath} — {reason}")
        Me.RefreshHistory()
    End Function

    ''' <summary>Checks an individual source before recovering a move or starting a prompt sequence.</summary>
    ''' <param name="job">The reserved history job.</param>
    ''' <param name="token">The operation cancellation token.</param>
    ''' <returns>True when the file is readable and matches history; otherwise, False after recording a skip.</returns>
    Private Async Function VerifyQueuedSourceAsync(job As ImageJob, token As CancellationToken) As Task(Of Boolean)
        Dim reason As String = Nothing
        Try
            If Not Await Task.Run(Function() HistoryStore.MatchesFingerprint(job.ProcessingPath, job.ContentHash, token), token).ConfigureAwait(True) Then
                reason = "Source changed since discovery. Use Scan folder to register the new content. No request sent."
            End If
        Catch ex As IOException
            reason = "Source file is missing or unreadable. No request sent. " & ex.Message
        Catch ex As UnauthorizedAccessException
            reason = "Access to source file denied. No request sent."
        End Try
        If reason Is Nothing Then Return True
        Await Me.SkipUnavailableSourceAsync(job, reason).ConfigureAwait(True)
        Return False
    End Function

    ''' <summary>Loads eligible history jobs and coordinates preparation, submission, response monitoring, download and optional original moves until the queue ends or stops.</summary>
    ''' <param name="token">The cancellation token used to observe a request to stop the operation.</param>
    ''' <returns>A task that represents completion of the asynchronous operation.</returns>
    '''
    ''' <exception cref="OperationCanceledException">Cancellation has been requested.</exception>
    ''' <exception cref="InvalidOperationException">Conversation state changed unexpectedly or the expected response is not available for download.</exception>
    Private Async Function RunQueueAsync(token As CancellationToken) As Task
        Me._settings.Definition.EnsureQueueSupported()
        Me.CancelPreview()
        Me._previewPath = ""
        Me._preview.AccessibleDescription = ""
        Me._fileLabel.Text = "No image selected."
        Me.SetPreviewImage(Nothing)
        Me.SaveSettings()
        Me._status.Text = "Loading queue from history…"
        Me._currentJobs = Await Task.Run(Function() Me._history.GetSourceJobs(Me._settings, token), token).ConfigureAwait(True)
        token.ThrowIfCancellationRequested()
        Dim quotaJobs As List(Of ImageJob) = Await Task.Run(Function() Me._currentJobs.Where(Function(j As ImageJob) j.Status = JobStatus.QuotaExceeded AndAlso Not j.SequenceRequiresReview).ToList(), token).ConfigureAwait(True)
        Dim pending As List(Of ImageJob) = Await Task.Run(Function() HistoryStore.GetQueueJobs(Me._currentJobs, Me._settings.AutoDownload, Me._settings.RetryFailedJobsOnQueueStart), token).ConfigureAwait(True)
        token.ThrowIfCancellationRequested()
        If pending.Count > 0 OrElse quotaJobs.Count > 0 Then Me.ValidateQueueSettings()
        If quotaJobs.Count > 0 Then
            Dim replacements As Dictionary(Of ImageJob, ImageJob) = Await Task.Run(Function() Me._history.UpdateMany(quotaJobs, JobStatus.Pending, "Quota reset confirmed by user.", clearSequenceState:=False), token).ConfigureAwait(True)
            Me.ApplyHistoryReplacements(replacements)
            pending = Await Task.Run(Function() HistoryStore.GetQueueJobs(Me._currentJobs, Me._settings.AutoDownload, Me._settings.RetryFailedJobsOnQueueStart), token).ConfigureAwait(True)
        End If
        token.ThrowIfCancellationRequested()
        Dim skippedFailures As Integer = 0
        If Not Me._settings.RetryFailedJobsOnQueueStart Then
            skippedFailures = Await Task.Run(Function() Enumerable.Count(Me._currentJobs, Function(job As ImageJob) job.IsQueueEligible(Me._settings.AutoDownload, True) AndAlso Not job.IsQueueEligible(Me._settings.AutoDownload)), token).ConfigureAwait(True)
            If skippedFailures > 0 Then Me.Log($"Skipped {DisplayFormatting.Number(skippedFailures)} previously failed image(s). Requeue them in History or enable Retry failed jobs on queue start.")
        End If
        token.ThrowIfCancellationRequested()
        Me._admittedHistoryJobs = pending
        Me.RegisterQueueStatistics(pending)
        Me._queueHistoryReady = True
        Me.RefreshHistory()
        If pending.Count = 0 Then
            Dim reviewCount As Integer = Enumerable.Count(Me._currentJobs, Function(j As ImageJob) j.SequenceRequiresReview AndAlso j.Status <> JobStatus.Completed AndAlso j.Status <> JobStatus.Rejected)
            If reviewCount > 0 Then
                Me._status.Text = $"No pending images. {DisplayFormatting.Number(reviewCount)} sequences require review in History."
            ElseIf skippedFailures > 0 Then
                Me._status.Text = $"No pending images. {DisplayFormatting.Number(skippedFailures)} failed image(s) skipped. Requeue them in History."
            Else
                Me._status.Text = "No pending images in history for the selected source folder. Use Scan folder to discover images."
            End If
            Me.Log(Me._status.Text)
            Return
        End If
        Me.Log($"Loaded {DisplayFormatting.Number(pending.Count)} eligible image(s) from history. No folder scan performed.")
        Me.Log(Me._provider.ToString() & " automatic downloads: " & If(Me._settings.AutoDownload, "enabled.", "disabled. Generated images will not be downloaded automatically."))
        Dim steps As List(Of PromptStep) = PromptSequenceSettings.ReadActiveSteps(Me._settings)
        If steps.Count > 1 Then
            Await Me.RunPromptSequencesAsync(pending, steps, token).ConfigureAwait(True)
            Return
        End If
        Dim firstJob As Boolean = True
        For index As Integer = 0 To pending.Count - 1
            token.ThrowIfCancellationRequested()
            Await Me.WaitForManualHistoryAsync().ConfigureAwait(True)
            token.ThrowIfCancellationRequested()
            Dim job As ImageJob = pending(index)
            If job Is Nothing OrElse Not job.IsQueueEligible(Me._settings.AutoDownload, Me._settings.RetryFailedJobsOnQueueStart) Then Continue For
            Me._activeHistoryJobKey = JobKey(job)
            Me.UpdateHistoryActions()
            ' Temporary errors and response timeouts consume the same per-image retry budget.
            Dim retries As Integer = 0
            ' The automatic follow-up is sent at most once per image and run.
            Dim followUpUsed As Boolean = False
            Dim rejectionDetail As String = ""
            Do
                token.ThrowIfCancellationRequested()
                Dim sourcePath As String = job.ProcessingPath
                Dim needsMove As Boolean = job.RequiresOriginalMove(Me._settings.MoveOriginals)
                If Not File.Exists(sourcePath) Then
                    Await Me.SkipUnavailableSourceAsync(job, "Source file is missing or inaccessible. No request sent.").ConfigureAwait(True)
                    Exit Do
                End If
                If job.Status = JobStatus.MovePending Then
                    If Not Await Me.VerifyQueuedSourceAsync(job, token).ConfigureAwait(True) Then Exit Do
                    If HasSavedDownload(job) AndAlso SequenceDownloadsAvailable(job) Then
                        If needsMove Then
                            Dim moved As Boolean = Await Me.TryMoveOriginalAsync(job, token).ConfigureAwait(True)
                            If Not moved Then Return
                        End If
                        Await Me.PersistHistoryJobAsync(job, JobStatus.Completed, "Downloaded.").ConfigureAwait(True)
                        Me.RefreshHistory()
                        Exit Do
                    End If
                    If job.SequenceResults IsNot Nothing AndAlso job.SequenceResults.Count > 0 Then
                        job.SequenceRequiresReview = True
                        Await Me.PersistHistoryJobAsync(job, JobStatus.Failed, "Sequence download is missing. Review the conversation before requeueing.").ConfigureAwait(True)
                        Me.RefreshHistory()
                        Exit Do
                    End If
                    Await Me.PersistHistoryJobAsync(job, JobStatus.Pending, "Previously downloaded file is missing; retrying processing.").ConfigureAwait(True)
                End If
                Dim quotaBeforeAttachment As Boolean
                Dim beforeResponses As Integer
                Dim beforeUsers As Integer
                Dim sourceStream As FileStream = Nothing
                Dim sourceError As String = Nothing
                ' File.Exists alone is not sufficient: the file can disappear before OpenRead.
                Try
                    sourceStream = New FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read)
                Catch ex As FileNotFoundException
                    sourceError = "Source file no longer exists. No request sent."
                Catch ex As DirectoryNotFoundException
                    sourceError = "Source directory no longer exists. No request sent."
                Catch ex As IOException
                    sourceError = "Cannot read source file. No request sent. " & ex.Message
                Catch ex As UnauthorizedAccessException
                    sourceError = "Access to source file denied. No request sent."
                End Try
                If sourceError IsNot Nothing Then
                    Await Me.SkipUnavailableSourceAsync(job, sourceError).ConfigureAwait(True)
                    Exit Do
                End If
                ' On Windows, keep a read-only handle (no write/delete sharing) until
                ' Playwright has attached the file. Release it before sending/waiting.
                Using sourceStream
                    Dim matches As Boolean
                    Try
                        matches = Await Task.Run(Function() HistoryStore.MatchesFingerprint(sourceStream, job.ContentHash, token), token).ConfigureAwait(True)
                    Catch ex As IOException
                        sourceError = "Cannot hash source file. No request sent. " & ex.Message
                    Catch ex As UnauthorizedAccessException
                        sourceError = "Access to source file denied. No request sent."
                    End Try
                    If sourceError IsNot Nothing Then
                        Await Me.SkipUnavailableSourceAsync(job, sourceError).ConfigureAwait(True)
                        Exit Do
                    End If
                    If Not matches Then
                        Await Me.SkipUnavailableSourceAsync(job, "Source changed since discovery. Use Scan folder to register the new content. No request sent.").ConfigureAwait(True)
                        Exit Do
                    End If
                    If needsMove Then
                        Dim target As String = Path.Combine(Path.GetFullPath(Me._settings.ProcessedDirectory), job.FileName)
                        If File.Exists(target) OrElse Directory.Exists(target) Then
                            Await Me.PersistHistoryJobAsync(job, JobStatus.Failed, "Cannot move original: destination already exists: " & target).ConfigureAwait(True)
                            Me.Log("ERROR: " & job.Detail)
                            Me._status.Text = "Queue stopped: " & job.Detail
                            Return
                        End If
                    End If
                    Me.ShowProcessingPreview(job)
                    token.ThrowIfCancellationRequested()
                    If firstJob Then
                        Await Me._web.OpenAsync(Me._settings, token).ConfigureAwait(True)
                        token.ThrowIfCancellationRequested()
                        Await Me.NewConversationAsync(token).ConfigureAwait(True)
                        firstJob = False
                    ElseIf Me._forceNewConversation OrElse Me._imageRequests >= Me._settings.MaxImagesPerConversation Then
                        Await Me.NewConversationAsync(token).ConfigureAwait(True)
                    End If
                    quotaBeforeAttachment = Await Me._web.CheckQuotaAsync().ConfigureAwait(True)
                    If Not quotaBeforeAttachment Then
                        Me._status.Text = "Preparing " & job.FileName
                        Me.Log($"Preparing {job.FileName} ({DisplayFormatting.Number(Me._imageRequests + 1)}/{DisplayFormatting.Number(Me._settings.MaxImagesPerConversation)} in conversation).")
                        beforeResponses = Await Me._web.ResponseCountAsync().ConfigureAwait(True)
                        beforeUsers = Await Me._web.UserTurnCountAsync().ConfigureAwait(True)
                        ' ChatGPT response keys are checked independently of its unverified user-turn markup.
                        Dim unexpectedUsers As Boolean = If(Me._settings.Definition.Workflow = ProviderWorkflow.ChatGPT, beforeUsers > Me._turns, beforeUsers <> Me._turns)
                        If beforeResponses <> Me._turns OrElse unexpectedUsers Then Throw New InvalidOperationException("Conversation changed unexpectedly. Do not send messages manually while queue is running.")
                        ' No send has occurred yet: an attachment failure leaves the job pending.
                        Await Me._web.PrepareAsync(sourcePath, Me._settings.Prompt, token).ConfigureAwait(True)
                    End If
                End Using
                If quotaBeforeAttachment Then
                    Await Me.PersistHistoryJobAsync(job, JobStatus.QuotaExceeded, "Visible quota message before submission.").ConfigureAwait(True)
                    Me.Log("QUOTAEXCEEDED: " & job.FileName & " — " & job.Detail)
                    Await Me.WaitForQuotaRetryAsync(token).ConfigureAwait(True)
                    Continue Do
                End If
                If Await Me._web.CheckQuotaAsync().ConfigureAwait(True) Then
                    Await Me.PersistHistoryJobAsync(job, JobStatus.QuotaExceeded, "Visible quota message after attachment, before submission.").ConfigureAwait(True)
                    Me.Log("QUOTAEXCEEDED: " & job.FileName & " — " & job.Detail)
                    Await Me.WaitForQuotaRetryAsync(token).ConfigureAwait(True)
                    Continue Do
                End If
                job.DownloadPath = ""
                job.Attempts += 1
                job.ConversationUrl = Me._web.CurrentUrl
                ' Record submission before sending; interrupted jobs become Failed and are subject to the queue-start retry setting.
                Await Me.PersistHistoryJobAsync(job, JobStatus.Sending, "About to submit to " & Me._provider.ToString() & ".").ConfigureAwait(True)
                Me.RefreshHistory()
                Dim result As GenerationResult = Nothing
                Dim submissionError As ExceptionDispatchInfo = Nothing
                Try
                    Await Me._web.SendAsync(token).ConfigureAwait(True)
                    Me._turns += 1
                    Me._imageRequests += 1
                    job.ConversationUrl = Me._web.CurrentUrl
                    Await Me.PersistHistoryJobAsync(job, JobStatus.Submitted, "Waiting for " & Me._provider.ToString() & ".").ConfigureAwait(True)
                    Me.RefreshHistory()
                    Me._status.Text = $"Generating {job.FileName} — conversation {DisplayFormatting.Number(Me._imageRequests)}/{DisplayFormatting.Number(Me._settings.MaxImagesPerConversation)}"
                    Me.Log("Prompt submitted. Monitoring latest response.")
                    result = Await Me._web.WaitForResultAsync(beforeResponses, beforeUsers, token).ConfigureAwait(True)
                    job.ConversationUrl = Me._web.CurrentUrl
                    Await Me.RecordResultAsync(job, result).ConfigureAwait(True)
                Catch ex As Exception
                    submissionError = ExceptionDispatchInfo.Capture(ex)
                End Try
                If submissionError IsNot Nothing Then
                    job.ConversationUrl = Me._web.CurrentUrl
                    Await Me.PersistHistoryJobAsync(job, JobStatus.Failed, $"Submission or response failed: {submissionError.SourceException.Message}").ConfigureAwait(True)
                    submissionError.Throw()
                End If
                Me.Log(ResultLabel(result) & ": " & job.FileName & " — " & result.Detail)
                Me.RefreshHistory()
                ' Automatic follow-up: one extra message with the user's own instructions,
                ' in the same conversation, only after a recognized rejection.
                If result.State = JobStatus.Rejected AndAlso Not followUpUsed Then
                    Dim skipReason As String = result.FollowUpSkipReason(Me._settings)
                    If skipReason.Length = 0 Then
                        followUpUsed = True
                        rejectionDetail = result.Detail
                        result = Await Me.SendFollowUpAsync(job, sourcePath, token).ConfigureAwait(True)
                        Me.Log("FOLLOW-UP " & ResultLabel(result) & ": " & job.FileName & " — " & result.Detail)
                        Me.RefreshHistory()
                    ElseIf Me._settings.FollowUpDraftEnabled Then
                        Me.Log("FOLLOW-UP skipped: " & skipReason)
                    End If
                End If
                Select Case result.State
                    Case JobStatus.QuotaExceeded
                        If followUpUsed Then
                            ' A quota warning after a rejection does not authorize resending the rejected image.
                            Await Me.PersistHistoryJobAsync(job, JobStatus.Rejected, rejectionDetail & Environment.NewLine & "Quota exhausted during follow-up: " & result.Detail).ConfigureAwait(True)
                            Await Me.WaitForQuotaRetryAsync(token).ConfigureAwait(True)
                            Exit Do
                        End If
                        Await Me.WaitForQuotaRetryAsync(token).ConfigureAwait(True)
                        Continue Do
                    Case JobStatus.TemporaryError, JobStatus.Failed
                        If Not result.IsRecoverableResponseFailure() Then
                            Me._status.Text = "Queue stopped: " & job.FileName & " — " & result.Detail
                            Return
                        End If
                        ' Isolate unresolved or failed responses from subsequent requests, even when no retries remain.
                        Me._forceNewConversation = True
                        Dim failureReason As String = If(result.ResponseTimedOut, "response timeout", "temporary chatbot error")
                        If result.CanRetryResponseFailure(retries, Me._settings.MaxTemporaryRetries, followUpUsed) Then
                            retries += 1
                            Me.Log($"RETRY: {job.FileName} ({DisplayFormatting.Number(retries)}/{DisplayFormatting.Number(Me._settings.MaxTemporaryRetries)}) — {failureReason}; retrying in a new conversation.")
                            Me._status.Text = $"Retrying after {failureReason} ({DisplayFormatting.Number(retries)}/{DisplayFormatting.Number(Me._settings.MaxTemporaryRetries)})…"
                            Await Task.Delay(Me._settings.InterRequestDelayMilliseconds, token).ConfigureAwait(True)
                            Continue Do
                        End If
                        Dim exhaustionDetail As String = If(followUpUsed,
                            "No original request retry after a follow-up.",
                            $"Retry limit reached ({DisplayFormatting.Number(retries)}/{DisplayFormatting.Number(Me._settings.MaxTemporaryRetries)}).")
                        Await Me.PersistHistoryJobAsync(job, JobStatus.Failed, exhaustionDetail & " " & result.Detail).ConfigureAwait(True)
                        Me.Log($"FAILED: {job.FileName} — {failureReason}; {exhaustionDetail} Continuing with the next image.")
                    Case JobStatus.Rejected
                        ' Never resend the rejected image. Rotate the conversation only before a subsequent image.
                        Me._rejectedImages += 1
                        If Me._settings.RejectionLimitReached(Me._rejectedImages) Then
                            Me._forceNewConversation = True
                            Me.Log($"Rejected image limit reached ({DisplayFormatting.Number(Me._rejectedImages)}/{DisplayFormatting.Number(Me._settings.MaxRejectsPerConversation)}). The next image will start a new conversation.")
                        End If
                    Case JobStatus.Completed
                        If Me._settings.AutoDownload Then
                            Dim downloadError As Exception = Nothing
                            Try
                                If result.Response Is Nothing Then Throw New InvalidOperationException("The generated response is not available for download.")
                                Me.Log("Starting automatic download: " & job.FileName)
                                job.DownloadPath = Await Me._web.DownloadFullSizeAsync(result.Response, job.FilePath, token).ConfigureAwait(True)
                                If Not HasSavedDownload(job) Then Throw New IOException("The downloaded file is missing or empty.")
                                Await Me.PersistHistoryJobAsync(job, If(needsMove, JobStatus.MovePending, JobStatus.Completed), "Downloaded.").ConfigureAwait(True)
                                Me.Log("DOWNLOADED: " & job.FileName)
                            Catch ex As Exception
                                downloadError = ex
                            End Try
                            If downloadError IsNot Nothing Then
                                Await Me.PersistHistoryJobAsync(job, JobStatus.Failed, $"Automatic download failed or cancelled: {downloadError.Message}").ConfigureAwait(True)
                                Me.Log("ERROR: " & job.FileName & " — " & job.Detail)
                                Me._status.Text = "Download failed. Queue stopped: " & job.FileName
                                Return
                            End If
                            If needsMove Then
                                Dim moved As Boolean = Await Me.TryMoveOriginalAsync(job, token).ConfigureAwait(True)
                                If Not moved Then Return
                                Await Me.PersistHistoryJobAsync(job, JobStatus.Completed, "Downloaded.").ConfigureAwait(True)
                            End If
                        Else
                            Me.Log("Automatic download disabled: " & job.FileName & " remains Generated, not Completed.")
                        End If
                End Select
                Me.RefreshHistory()
                ' Wait only after a definitive result, not from the previous submission.
                ' An optional download must finish before the next request can start.
                If job IsNot pending(pending.Count - 1) Then
                    Me._status.Text = "Response finished. Preparing next image…"
                    Await Task.Delay(Me._settings.InterRequestDelayMilliseconds, token).ConfigureAwait(True)
                End If
                Exit Do
            Loop
        Next
        Me._status.Text = If(Me._web.IsOpen, "Queue completed. Chrome remains open for manual downloads.", "Queue completed.")
        Me.Log(Me._status.Text)
    End Function

    ' Keep the queue busy and cancellable while the provider's quota is unavailable.
    ' The interval is a retry delay, not a guarantee of quota renewal.
    ''' <summary>Waits for the configured quota retry interval while allowing cancellation and reporting status.</summary>
    ''' <param name="token">The cancellation token used to observe a request to stop the operation.</param>
    ''' <returns>A task that represents completion of the asynchronous operation.</returns>
    '''
    ''' <exception cref="OperationCanceledException">Cancellation has been requested.</exception>
    Private Async Function WaitForQuotaRetryAsync(token As CancellationToken) As Task
        Me.RefreshHistory()
        Dim interval As TimeSpan = TimeSpan.FromMinutes(Me._settings.QuotaRetryIntervalMinutes)
        Dim timer As Stopwatch = Stopwatch.StartNew()
        Dim retryAt As DateTimeOffset = DateTimeOffset.Now.Add(interval)
        Dim retryLabel As String = retryAt.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture)
        Me.Log($"QUOTA: {Me._provider} quota exhausted. Waiting {DisplayFormatting.Number(Me._settings.QuotaRetryIntervalMinutes)} minute(s). Next retry: {retryLabel}.")
        Do
            token.ThrowIfCancellationRequested()
            Dim remaining As TimeSpan = interval - timer.Elapsed
            If remaining <= TimeSpan.Zero Then Exit Do
            Dim remainingSeconds As Long = CLng(Math.Ceiling(remaining.TotalSeconds))
            Dim countdown As String = $"{(remainingSeconds \ 3600):00}:{((remainingSeconds \ 60) Mod 60):00}:{(remainingSeconds Mod 60):00}"
            Me._status.Text = $"Quota exceeded ({Me._provider}). Next retry in {countdown} ({retryLabel})."
            Dim delay As TimeSpan = If(remaining > TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1), remaining)
            Await Task.Delay(delay, token).ConfigureAwait(True)
        Loop
        token.ThrowIfCancellationRequested()
        ' A fresh composer avoids reusing stale attachments or response turns. The
        ' ordinary pre-submission quota/verification checks remain in effect.
        Me._forceNewConversation = True
        Me._status.Text = "Quota wait finished. Checking quota before the next request."
        Me.Log("QUOTA: retry interval elapsed; checking provider availability before continuing.")
    End Function

    ''' <summary>Copies a classified browser generation outcome into the job's persistent history state.</summary>
    ''' <param name="job">The history record associated with the source image.</param>
    ''' <param name="result">The classified generation outcome and associated response information.</param>
    ''' <returns>A task that completes after the history update.</returns>
    Private Async Function RecordResultAsync(job As ImageJob, result As GenerationResult) As Task
        If result.State = JobStatus.Completed AndAlso Me._settings.AutoDownload Then
            ' Do not persist Completed before a requested download actually succeeds.
            Await Me.PersistHistoryJobAsync(job, JobStatus.Generated, "Image generated; waiting for automatic download.").ConfigureAwait(True)
        ElseIf result.State = JobStatus.Completed Then
            Await Me.PersistHistoryJobAsync(job, JobStatus.Generated, "Image generated; not downloaded automatically.").ConfigureAwait(True)
        ElseIf result.State = JobStatus.TemporaryError Then
            ' Persist technical failures as Failed while retaining the classified result for retry decisions.
            Await Me.PersistHistoryJobAsync(job, JobStatus.Failed, result.Detail).ConfigureAwait(True)
        Else
            Await Me.PersistHistoryJobAsync(job, result.State, result.Detail).ConfigureAwait(True)
        End If
    End Function

    ''' <summary>Converts a generation outcome into the corresponding activity log label.</summary>
    ''' <param name="result">The classified generation outcome and associated response information.</param>
    ''' <returns>The display label for the generation state.</returns>
    Private Shared Function ResultLabel(result As GenerationResult) As String
        Select Case result.State
            Case JobStatus.Completed
                Return "GENERATED"
            Case JobStatus.Failed, JobStatus.TemporaryError
                Return "ERROR"
            Case Else
                Return result.State.ToString().ToUpperInvariant()
        End Select
    End Function

    ' Sends the user's follow-up once in the same chat, optionally with the original image.
    ''' <summary>Handles the configured follow-up workflow for the supplied job and records the resulting generation outcome.</summary>
    ''' <param name="job">The history record associated with the source image.</param>
    ''' <param name="sourcePath">The actual original or archived source used for the initial submission.</param>
    ''' <param name="token">The cancellation token used to observe a request to stop the operation.</param>
    ''' <returns>A task whose result is the resulting generation outcome.</returns>
    '''
    ''' <exception cref="InvalidOperationException">The conversation changed unexpectedly before the follow-up could be submitted.</exception>
    ''' <exception cref="IOException">The original image cannot be read or its fingerprint has changed.</exception>
    Private Async Function SendFollowUpAsync(job As ImageJob, sourcePath As String, token As CancellationToken) As Task(Of GenerationResult)
        Dim text As String = NormalizeLineEndings(Me._settings.ManualFollowUpDraft).Trim()
        Dim reattach As Boolean = Me._settings.FollowUpReattachImage
        Me.Log($"FOLLOW-UP: sending your extra instructions once for {job.FileName}{If(reattach, " with the original image.", ".")}")
        Me._status.Text = $"Rejected. Sending follow-up for {job.FileName}…"
        Dim conversationUrl As String = Me._web.CurrentUrl
        Dim beforeResponses As Integer = Await Me._web.ResponseCountAsync().ConfigureAwait(True)
        Dim beforeUsers As Integer = Await Me._web.UserTurnCountAsync().ConfigureAwait(True)
        Dim unexpectedUsers As Boolean = If(Me._settings.Definition.Workflow = ProviderWorkflow.ChatGPT, beforeUsers > Me._turns, beforeUsers <> Me._turns)
        If beforeResponses <> Me._turns OrElse unexpectedUsers Then Throw New InvalidOperationException("Conversation changed unexpectedly. Do not send messages manually while queue is running.")
        Dim followUpResult As GenerationResult = Nothing
        Dim followUpError As ExceptionDispatchInfo = Nothing
        Try
            If Await Me._web.CheckQuotaAsync().ConfigureAwait(True) Then
                Return New GenerationResult With {.State = JobStatus.QuotaExceeded, .Detail = "Visible quota message before preparing the follow-up."}
            End If
            If reattach Then
                ' Revalidate the same source and prevent write/delete sharing until it has been attached.
                Using sourceStream As New FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read)
                    If Not Await Task.Run(Function() HistoryStore.MatchesFingerprint(sourceStream, job.ContentHash, token), token).ConfigureAwait(True) Then Throw New IOException("Source changed after the initial submission. The follow-up was not sent.")
                    Me.Log($"FOLLOW-UP: reattaching {job.FileName}.")
                    Await Me._web.PrepareAsync(sourcePath, text, token, requireEmptyDraft:=True).ConfigureAwait(True)
                End Using
            Else
                Await Me._web.PrepareFollowUpAsync(text, token).ConfigureAwait(True)
            End If
            If Await Me._web.CheckQuotaAsync().ConfigureAwait(True) Then
                Return New GenerationResult With {.State = JobStatus.QuotaExceeded, .Detail = "Visible quota message before the follow-up."}
            End If
            If reattach Then
                ' Uploading may take time. Do not send into a different conversation or turn.
                If Not String.Equals(conversationUrl, Me._web.CurrentUrl, StringComparison.Ordinal) OrElse
                    Await Me._web.ResponseCountAsync().ConfigureAwait(True) <> beforeResponses OrElse
                    (Me._settings.Definition.Workflow = ProviderWorkflow.Gemini AndAlso Await Me._web.UserTurnCountAsync().ConfigureAwait(True) <> beforeUsers) Then
                    Throw New InvalidOperationException("Conversation changed during follow-up preparation. No follow-up was sent.")
                End If
            End If
            token.ThrowIfCancellationRequested()
            job.Attempts += 1
            Await Me.PersistHistoryJobAsync(job, JobStatus.Sending, "About to submit the follow-up to " & Me._provider.ToString() & ".").ConfigureAwait(True)
            Me.RefreshHistory()
            Await Me._web.SendAsync(token, textOnlyFollowUp:=Not reattach, expectedImagePath:=If(reattach, sourcePath, Nothing)).ConfigureAwait(True)
            Me._turns += 1
            job.ConversationUrl = Me._web.CurrentUrl
            Await Me.PersistHistoryJobAsync(job, JobStatus.Submitted, "Follow-up sent. Waiting for " & Me._provider.ToString() & ".").ConfigureAwait(True)
            Me.RefreshHistory()
            Me._status.Text = "Waiting for the follow-up response — " & job.FileName
            followUpResult = Await Me._web.WaitForResultAsync(beforeResponses, beforeUsers, token).ConfigureAwait(True)
            job.ConversationUrl = Me._web.CurrentUrl
        Catch ex As Exception
            followUpError = ExceptionDispatchInfo.Capture(ex)
        End Try
        If followUpError IsNot Nothing Then
            job.ConversationUrl = Me._web.CurrentUrl
            Await Me.PersistHistoryJobAsync(job, JobStatus.Failed, $"Follow-up preparation, submission or response failed: {followUpError.SourceException.Message}").ConfigureAwait(True)
            followUpError.Throw()
        End If
        ' Preserve the technical failure classification. The queue handles it as Failed
        ' without resubmitting the original image after a rejection follow-up.
        Await Me.RecordResultAsync(job, followUpResult).ConfigureAwait(True)
        Return followUpResult
    End Function

    ''' <summary>Checks whether the job references an existing saved generated image.</summary>
    ''' <param name="job">The history record associated with the source image.</param>
    ''' <returns>True if the saved download is available; otherwise, False.</returns>
    Private Shared Function HasSavedDownload(job As ImageJob) As Boolean
        Try
            Return Not String.IsNullOrWhiteSpace(job.DownloadPath) AndAlso File.Exists(job.DownloadPath) AndAlso New FileInfo(job.DownloadPath).Length > 0
        Catch ex As IOException
            Return False
        Catch ex As UnauthorizedAccessException
            Return False
        End Try
    End Function

    ''' <summary>Moves a successfully processed source image to the configured destination and records the result.</summary>
    ''' <param name="job">The history record associated with the source image.</param>
    ''' <param name="token">The cancellation token used to observe a request to stop the operation.</param>
    ''' <returns>A task whose result indicates whether the move requirement was satisfied.</returns>
    Private Async Function TryMoveOriginalAsync(job As ImageJob, token As CancellationToken) As Task(Of Boolean)
        Dim moveError As Exception = Nothing
        Try
            If Not HasSavedDownload(job) Then Throw New IOException("The downloaded image is missing or empty.")
            Dim target As String = Path.Combine(Path.GetFullPath(Me._settings.ProcessedDirectory), job.FileName)
            If File.Exists(target) OrElse Directory.Exists(target) Then Throw New IOException("Destination already exists: " & target)
            Await Task.Run(Sub()
                               If Not HistoryStore.MatchesFingerprint(job.FilePath, job.ContentHash, token) Then Throw New IOException("The source image changed after submission. It was not moved.")
                               token.ThrowIfCancellationRequested()
                               ' Do not overwrite or cancel after committing the move.
                               File.Move(job.FilePath, target, False)
                           End Sub, token).ConfigureAwait(True)
            job.MovedPath = target
            If String.Equals(Me._previewPath, job.FilePath, StringComparison.OrdinalIgnoreCase) Then
                Me.CancelPreview()
                Me._previewPath = target
                Me._preview.AccessibleDescription = target
                Me.SchedulePreviewRefresh()
            End If
            Me.Log("Moved original: " & target)
            Return True
        Catch ex As OperationCanceledException
            Throw
        Catch ex As Exception
            moveError = ex
        End Try
        Await Me.PersistHistoryJobAsync(job, JobStatus.MovePending, $"Downloaded, but could not move original: {moveError.Message}").ConfigureAwait(True)
        Me.Log("ERROR: " & job.FileName & " — " & job.Detail)
        Me._status.Text = "Queue stopped: " & job.Detail
        Return False
    End Function

    ''' <summary>Refreshes the history grid, aggregate counts and history action state.</summary>
    Private Sub RefreshHistory()
        Me.RefreshHistoryRows()
        Dim allJobs As List(Of ImageJob) = Me._history.Jobs
        Dim sessionKeys As HashSet(Of String) = Nothing
        Me._sessionJobKeys.TryGetValue(Me._provider, sessionKeys)
        Dim sessionJobs As IEnumerable(Of ImageJob) = If(sessionKeys Is Nothing, Enumerable.Empty(Of ImageJob)(),
            allJobs.Where(Function(job As ImageJob) sessionKeys.Contains(JobKey(job))))
        Dim session As New QueueStatistics(sessionJobs)
        Dim history As New QueueStatistics(allJobs)
        Dim queue As New QueueStatistics(allJobs.Where(Function(job As ImageJob) Me._queueJobKeys.Contains(JobKey(job))))
        Me._stats.Text = session.FormatLine("Session")
        Me._historyStats.Text = history.FormatLine("History")
        Me._progress.Maximum = Math.Max(1, queue.Total)
        Me._progress.Value = Math.Min(Me._progress.Maximum, queue.Done + queue.Rejected)
    End Sub

    ''' <summary>Registers the admitted jobs for session and current queue statistics without counting earlier completed history.</summary>
    ''' <param name="jobs">The eligible jobs selected for the new queue.</param>
    Private Sub RegisterQueueStatistics(jobs As IEnumerable(Of ImageJob))
        Dim sessionKeys As HashSet(Of String) = Nothing
        If Not Me._sessionJobKeys.TryGetValue(Me._provider, sessionKeys) Then
            sessionKeys = New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
            Me._sessionJobKeys.Add(Me._provider, sessionKeys)
        End If
        Me._queueJobKeys.Clear()
        For Each job As ImageJob In jobs
            Dim key As String = JobKey(job)
            Me._queueJobKeys.Add(key)
            sessionKeys.Add(key)
        Next
    End Sub

    ''' <summary>Collects the image jobs represented by actually selected history rows.</summary>
    ''' <returns>A list of the selected history records.</returns>
    Private Function SelectedJobs() As List(Of ImageJob)
        Return Me._grid.SelectedRows.Cast(Of DataGridViewRow)().Select(Function(row As DataGridViewRow) TryCast(row.DataBoundItem, ImageJob)).Where(Function(job As ImageJob) job IsNot Nothing).Distinct().ToList()
    End Function

    ''' <summary>Begins a batch history state update for the selected records without blocking the UI thread.</summary>
    ''' <param name="state">The processing state, or Nothing to remove the selected history records.</param>
    Private Sub ChangeSelected(state As JobStatus?)
        Me.GuardSync(Sub()
                         Dim jobs As List(Of ImageJob) = Me.SelectedJobs()
                         If Not Me.CanChangeHistorySelection(jobs) Then Return
                         Dim store As HistoryStore = Me._history
                         If store Is Nothing Then Return
                         If state.HasValue AndAlso state.Value = JobStatus.Pending AndAlso jobs.Exists(Function(j As ImageJob) j.Status = JobStatus.QuotaExceeded) Then
                             If MessageBox.Show(Me, "Only requeue after your chatbot quota has reset. Confirm quota is available?", Me.Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) <> DialogResult.Yes Then Return
                         End If
                         If state.HasValue AndAlso state.Value = JobStatus.Pending Then
                             Dim sequenceNote As String = If(jobs.Exists(Function(j As ImageJob) j.SequenceResults IsNot Nothing AndAlso j.SequenceResults.Count > 0), Environment.NewLine & "A multi-prompt job restarts at prompt 1. Previous result records are cleared; downloaded files are kept.", "")
                             If MessageBox.Show(Me, $"Requeue {DisplayFormatting.Number(jobs.Count)} selected files? A previously submitted request may already have consumed quota." & sequenceNote, Me.Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) <> DialogResult.Yes Then Return
                         End If
                         If Not state.HasValue AndAlso MessageBox.Show(Me, $"Remove {DisplayFormatting.Number(jobs.Count)} selected records from History? Original and downloaded image files will not be deleted. A history backup will be created. Removed records stay out of the queue unless rediscovered by Scan folder.", "Remove history records", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) <> DialogResult.Yes Then Return
                         ' Confirmation dialogs pump messages; the queue may have advanced meanwhile.
                         Dim committed As New HashSet(Of ImageJob)(store.Jobs)
                         If store IsNot Me._history OrElse Not Me.CanChangeHistorySelection(jobs) OrElse Not committed.IsSupersetOf(jobs) Then
                             Me.Log("WARNING: History selection changed or includes the active job. No history changes applied.")
                             Return
                         End If
                         If Me._queueActive Then
                             Me._manualHistoryTask = Me.ApplyManualHistoryChangeAsync(store, jobs, state)
                         Else
                             Me.BeginOperation(Function(token As CancellationToken) Me.ApplyManualHistoryChangeAsync(store, jobs, state))
                         End If
                     End Sub)
    End Sub

    ''' <summary>Replaces references to updated history records after the batch persistence operation succeeds.</summary>
    ''' <param name="replacements">The mapping from previous history records to their committed replacement records.</param>
    Private Sub ApplyHistoryReplacements(replacements As Dictionary(Of ImageJob, ImageJob))
        SynchronizeQueueSlots(Me._admittedHistoryJobs, replacements, Nothing)
        For index As Integer = 0 To Me._currentJobs.Count - 1
            Dim replacement As ImageJob = Nothing
            If replacements.TryGetValue(Me._currentJobs(index), replacement) Then Me._currentJobs(index) = replacement
        Next
    End Sub

    ''' <summary>Confirms and starts a reset of the active provider's history with a backup.</summary>
    ''' <param name="sender">The object that raised the event.</param>
    ''' <param name="e">The event data.</param>
    Private Sub ResetHistoryClick(sender As Object, e As EventArgs)
        If Me._active OrElse Me._closing Then Return
        If MessageBox.Show(Me, $"Reset all {Me._provider} history entries? A backup will be created. Settings, Chrome profiles, source images and downloads will not be changed. Previously processed source images can be discovered again using Scan folder.", "Reset database", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) <> DialogResult.Yes Then Return
        Me.BeginOperation(Async Function(token As CancellationToken) As Task
                              Me._status.Text = "Resetting history database…"
                              Dim backup As String = Await Task.Run(Function() Me._history.Reset()).ConfigureAwait(True)
                              Me._currentJobs.Clear()
                              Me._queueJobKeys.Clear()
                              Me._sessionJobKeys.Remove(Me._provider)
                              Me._previewMenuJobKey = ""
                              Me.CancelPreview()
                              Me._previewPath = ""
                              Me._preview.AccessibleDescription = ""
                              Me._fileLabel.Text = "No image selected."
                              Me.SetPreviewImage(Nothing)
                              Me._status.Text = "History reset. Use Scan folder to discover images."
                              If backup IsNot Nothing Then Me.Log($"History backup: {backup}")
                              Me.Log(Me._status.Text)
                          End Function)
    End Sub

    ''' <summary>Enables and connects drag-and-drop validation on the directory and Chrome executable editors.</summary>
    Private Sub ConfigurePathDrops()
        For Each editor As TextBox In New TextBox() {Me._source, Me._output, Me._processed, Me._chromePath}
            editor.AllowDrop = True
            AddHandler editor.DragEnter, AddressOf Me.PathDragOver
            AddHandler editor.DragOver, AddressOf Me.PathDragOver
            AddHandler editor.DragDrop, AddressOf Me.PathDragDrop
        Next
    End Sub

    ''' <summary>Validates a single dropped path against the target editor's expected directory or executable type.</summary>
    ''' <param name="editor">The path editor that determines whether a folder or Chrome executable is required.</param>
    ''' <param name="data">The data supplied by the drag-and-drop operation.</param>
    ''' <returns>The accepted path, or Nothing if the drop is invalid or editing is not allowed.</returns>
    Private Function GetDroppedPath(editor As TextBox, data As IDataObject) As String
        If Me._active OrElse Me._closing OrElse Not editor.Enabled OrElse editor.ReadOnly OrElse data Is Nothing Then Return Nothing
        If Not data.GetDataPresent(DataFormats.FileDrop) Then Return Nothing
        Dim paths As String() = TryCast(data.GetData(DataFormats.FileDrop), String())
        If paths Is Nothing OrElse paths.Length <> 1 Then Return Nothing
        Dim candidate As String = paths(0)
        If editor Is Me._chromePath Then
            If Not File.Exists(candidate) OrElse Not String.Equals(Path.GetExtension(candidate), ".exe", StringComparison.OrdinalIgnoreCase) Then Return Nothing
            Return ChromeLocator.ResolveCandidate(candidate)
        End If
        Return If(Directory.Exists(candidate), candidate, Nothing)
    End Function

    ''' <summary>Displays the appropriate drag effect for a valid single path.</summary>
    ''' <param name="sender">The path editor receiving drag feedback.</param>
    ''' <param name="e">The drag event data, including the supplied data and permitted effects.</param>
    Private Sub PathDragOver(sender As Object, e As DragEventArgs)
        e.Effect = If((e.AllowedEffect And DragDropEffects.Copy) <> DragDropEffects.None AndAlso Me.GetDroppedPath(DirectCast(sender, TextBox), e.Data) IsNot Nothing, DragDropEffects.Copy, DragDropEffects.None)
    End Sub

    ''' <summary>Applies an accepted dropped path to its editor.</summary>
    ''' <param name="sender">The path editor receiving the dropped file system path.</param>
    ''' <param name="e">The drag event data, including the supplied data and permitted effects.</param>
    Private Sub PathDragDrop(sender As Object, e As DragEventArgs)
        Dim editor As TextBox = DirectCast(sender, TextBox)
        Dim candidate As String = Me.GetDroppedPath(editor, e.Data)
        If candidate IsNot Nothing AndAlso (e.AllowedEffect And DragDropEffects.Copy) <> DragDropEffects.None Then editor.Text = candidate
    End Sub

    ''' <summary>Enables the processed originals path controls only when moving originals is configured and editing is allowed.</summary>
    Private Sub UpdateMoveControls()
        Me._processed.Enabled = Not Me._active AndAlso Me._moveOriginals.Checked
        Me._processedBrowse.Enabled = Me._processed.Enabled
    End Sub

    ''' <summary>Collapses or restores the setup area and updates the corresponding toolbar caption and glyph.</summary>
    Private Sub TogglePanels()
        Me._setupHidden = Not Me._setupHidden
        If Me._dragSplitter Is Me._processingSplitter Then Me._processingSplitter.Capture = False
        Me._rootLayout.SuspendLayout()
        Me._queueLayout.SuspendLayout()
        Try
            Me._pathsPanel.Visible = Not Me._setupHidden
            Me._rootLayout.RowStyles(0).SizeType = If(Me._setupHidden, SizeType.Absolute, SizeType.AutoSize)
            If Me._setupHidden Then Me._rootLayout.RowStyles(0).Height = 0
            Me._promptFrame.Visible = Not Me._setupHidden
            Me._promptCaption.Visible = Not Me._setupHidden
            Me._processingSplitter.Visible = Not Me._setupHidden
            Me._queueLayout.ColumnStyles(1).Width = If(Me._setupHidden, 0, DarkTheme.Scale(Me, 8))
            Me._queueLayout.SetColumnSpan(Me._preview, If(Me._setupHidden, 3, 1))
            Me._queueLayout.SetColumnSpan(Me._fileLabel, If(Me._setupHidden, 3, 1))
            If Not Me._setupHidden Then Me.ConstrainProcessingSplitter()
            Me._toggleSetup.Text = If(Me._setupHidden, "Show setu&p", "Hide setu&p")
            Me._toggleSetup.Glyph = If(Me._setupHidden, ButtonGlyph.Expand, ButtonGlyph.Collapse)
        Finally
            Me._queueLayout.ResumeLayout(True)
            Me._rootLayout.ResumeLayout(True)
        End Try
        Me.SchedulePreviewRefresh()
    End Sub

    ''' <summary>Collapses or restores the activity log while preserving its configured layout proportion.</summary>
    Private Sub ToggleLog()
        Me._logHidden = Not Me._logHidden
        If Me._dragSplitter Is Me._logSplitter Then Me._logSplitter.Capture = False
        Me._queueLayout.SuspendLayout()
        Try
            Me._logSplitter.Visible = Not Me._logHidden
            Me._logCaption.Visible = Not Me._logHidden
            Me._logActions.Visible = Not Me._logHidden
            Me._logFrame.Visible = Not Me._logHidden
            Me._queueLayout.RowStyles(Me._queueLayout.GetRow(Me._logSplitter)).Height = If(Me._logHidden, 0, DarkTheme.Scale(Me, 8))
            Me._queueLayout.RowStyles(Me._queueLayout.GetRow(Me._logCaption)).Height = If(Me._logHidden, 0, DarkTheme.Scale(Me, 32))
            Me._queueLayout.RowStyles(Me._queueLayout.GetRow(Me._logFrame)).SizeType = If(Me._logHidden OrElse Me._logAtMinimum, SizeType.Absolute, SizeType.Percent)
            Me._queueLayout.RowStyles(Me._queueLayout.GetRow(Me._logFrame)).Height = If(Me._logHidden, 0.0F, If(Me._logAtMinimum, CSng(DarkTheme.Scale(Me, MinimumLogHeight)), Me._logPercent))
            Me._queueLayout.RowStyles(1).Height = If(Me._logHidden OrElse Me._logAtMinimum, 100.0F, 100.0F - Me._logPercent)
            Me._toggleLog.Text = If(Me._logHidden, "Show &log", "Hide &log")
            Me._toggleLog.Glyph = If(Me._logHidden, ButtonGlyph.ShowLog, ButtonGlyph.HideLog)
        Finally
            Me._queueLayout.ResumeLayout(True)
        End Try
        DirectCast(Me._queueLayout, DarkReviewLayout).RepaintChildren()
        If Not Me._logHidden AndAlso Me._logAutoScroll.Checked Then Me._log.RestorePendingActivityScroll()
        Me.SchedulePreviewRefresh()
    End Sub

    ''' <summary>Builds the history identity used to correlate displayed rows with their image records.</summary>
    ''' <param name="job">The history record associated with the source image.</param>
    ''' <returns>The history record key.</returns>
    Private Shared Function JobKey(job As ImageJob) As String
        Return If(job Is Nothing, "", job.FilePath & ChrW(0) & job.ContentHash)
    End Function

    ''' <summary>Retrieves the current selected history record, falling back to the first selected row.</summary>
    ''' <returns>The selected history record, or Nothing if no selected row contains a record.</returns>
    Private Function CurrentHistoryJob() As ImageJob
        If Me._grid.CurrentRow IsNot Nothing AndAlso Me._grid.CurrentRow.Selected Then Return TryCast(Me._grid.CurrentRow.DataBoundItem, ImageJob)
        Dim index As Integer = Me._grid.Rows.GetFirstRow(DataGridViewElementStates.Selected)
        If index < 0 Then Return Nothing
        Return TryCast(Me._grid.Rows(index).DataBoundItem, ImageJob)
    End Function

    ''' <summary>Changes the history sort property or reverses its direction when a sortable column header is clicked.</summary>
    ''' <param name="sender">The history DataGridView raising the header click event.</param>
    ''' <param name="e">The mouse event data identifying the grid cell or column header.</param>
    Private Sub HistoryHeaderClick(sender As Object, e As DataGridViewCellMouseEventArgs)
        If (Me._active AndAlso Not Me._queueActive) OrElse Me._refreshingHistory OrElse e.ColumnIndex < 0 OrElse e.Button <> MouseButtons.Left Then Return
        Dim propertyName As String = Me._grid.Columns(e.ColumnIndex).DataPropertyName
        If Me._sortProperty = propertyName Then
            Me._sortDescending = Not Me._sortDescending
        Else
            Me._sortProperty = propertyName
            Me._sortDescending = False
        End If
        Me.RefreshHistoryRows()
    End Sub

    ''' <summary>Compares history records using the current sort property, direction and tie-breaking rules.</summary>
    ''' <param name="a">The first image history record.</param>
    ''' <param name="b">The second image history record.</param>
    ''' <returns>A negative, zero or positive comparison result.</returns>
    Private Function CompareHistoryJobs(a As ImageJob, b As ImageJob) As Integer
        Dim natural As WindowsNaturalComparer = WindowsNaturalComparer.Instance
        Dim result As Integer
        Select Case Me._sortProperty
            Case "FilePath" : result = natural.Compare(a.FilePath, b.FilePath)
            Case "DownloadPath" : result = natural.Compare(a.DownloadPath, b.DownloadPath)
            Case "HistoryIndex" : result = a.HistoryIndex.CompareTo(b.HistoryIndex)
            Case "Attempts" : result = a.Attempts.CompareTo(b.Attempts)
            Case "Updated" : result = a.Updated.CompareTo(b.Updated)
            Case "Status" : result = StringComparer.CurrentCultureIgnoreCase.Compare(a.Status.ToString(), b.Status.ToString())
            Case "Detail" : result = StringComparer.CurrentCultureIgnoreCase.Compare(a.Detail, b.Detail)
            Case "ConversationUrl" : result = StringComparer.OrdinalIgnoreCase.Compare(a.ConversationUrl, b.ConversationUrl)
            Case "ContentHash" : result = StringComparer.OrdinalIgnoreCase.Compare(a.ContentHash, b.ContentHash)
            Case Else : result = natural.Compare(a.FileName, b.FileName)
        End Select
        If result <> 0 Then Return If(Me._sortDescending, -Math.Sign(result), Math.Sign(result))
        result = natural.Compare(a.FilePath, b.FilePath)
        If result <> 0 Then Return result
        result = b.Updated.CompareTo(a.Updated)
        If result <> 0 Then Return result
        Return StringComparer.Ordinal.Compare(a.ContentHash, b.ContentHash)
    End Function

    ''' <summary>Builds a display-state fingerprint to detect history rows whose contents need refreshing.</summary>
    ''' <param name="job">The history record associated with the source image.</param>
    ''' <returns>The version string for the displayed history values.</returns>
    Private Shared Function HistoryVersion(job As ImageJob) As String
        Return String.Join(ChrW(0).ToString(), job.Updated.ToString("O"), job.Status.ToString(), job.Attempts.ToString(), job.HistoryIndex.ToString(System.Globalization.CultureInfo.InvariantCulture), job.Detail, job.ConversationUrl, job.DownloadPath, job.MovedPath)
    End Function

    ''' <summary>Detaches the outgoing provider's history without mutating its bound collection or restoring its selection in another provider.</summary>
    Friend Sub ResetHistoryBinding()
        Me._previewMenuJobKey = ""
        Me._historyMenuJobs = Nothing
        Me._historyMenuStore = Nothing
        Me._historyMenuImagePath = ""
        Me._historyResultKey = ""
        Me._refreshingHistory = True
        Me._grid.SuspendLayout()
        Try
            ' A BindingList wraps the supplied List; clearing that List directly
            ' bypasses ListChanged and leaves the grid's row indices out of sync.
            Me._grid.DataSource = Nothing
            Me._boundVersions.Clear()
        Finally
            Me._grid.ResumeLayout(True)
            Me._refreshingHistory = False
        End Try
        Me.UpdateHistoryActions()
        Me.UpdateHistoryPreview()
    End Sub

    ''' <summary>Refreshes the displayed records from the active provider's committed history.</summary>
    Private Sub RefreshHistoryRows()
        Me.SynchronizeHistoryRows(Me._history.Jobs)
    End Sub

    ''' <summary>Synchronizes an independent snapshot of the history records while preserving selection and scroll state within the same provider.</summary>
    ''' <param name="records">The committed history records to display.</param>
    ''' <exception cref="ArgumentNullException"><paramref name="records"/> is Nothing.</exception>
    Friend Sub SynchronizeHistoryRows(records As IEnumerable(Of ImageJob))
        ArgumentNullException.ThrowIfNull(records)
        If Me._refreshingHistory Then Return
        Dim selected As New HashSet(Of String)(Me.SelectedJobs().Select(Function(j As ImageJob) JobKey(j)), StringComparer.OrdinalIgnoreCase)
        Dim currentKey As String = JobKey(Me.CurrentHistoryJob())
        Dim oldCurrentIndex As Integer = If(Me._grid.CurrentRow Is Nothing, -1, Me._grid.CurrentRow.Index)
        Dim oldColumn As Integer = If(Me._grid.CurrentCell Is Nothing, 0, Me._grid.CurrentCell.ColumnIndex)
        Dim oldFirst As Integer = Me._grid.FirstDisplayedScrollingRowIndex
        Dim firstKey As String = If(oldFirst >= 0 AndAlso oldFirst < Me._grid.Rows.Count, JobKey(TryCast(Me._grid.Rows(oldFirst).DataBoundItem, ImageJob)), "")
        Dim currentWasVisible As Boolean = oldCurrentIndex >= 0 AndAlso Me._grid.Rows(oldCurrentIndex).Displayed
        Dim oldOffset As Integer = Me._grid.HorizontalScrollingOffset
        Dim jobs As List(Of ImageJob) = records.ToList()
        For index As Integer = 0 To jobs.Count - 1
            jobs(index).HistoryIndex = index + 1
        Next
        jobs.Sort(AddressOf Me.CompareHistoryJobs)
        Me._refreshingHistory = True
        Me._grid.SuspendLayout()
        Try
            ' Rebind only when order or membership changes. Otherwise repaint updated values.
            Dim binding As BindingList(Of ImageJob) = TryCast(Me._grid.DataSource, BindingList(Of ImageJob))
            If binding IsNot Nothing AndAlso jobs.Count = binding.Count AndAlso jobs.SequenceEqual(binding) Then
                For index As Integer = 0 To binding.Count - 1
                    Dim key As String = JobKey(binding(index))
                    Dim version As String = Nothing
                    If Not Me._boundVersions.TryGetValue(key, version) OrElse version <> HistoryVersion(binding(index)) Then binding.ResetItem(index)
                Next
                Me._grid.Invalidate()
            Else
                Me._grid.DataSource = New BindingList(Of ImageJob)(jobs)
                Dim currentIndex As Integer = -1
                Dim firstIndex As Integer = -1
                For Each row As DataGridViewRow In Me._grid.Rows
                    Dim key As String = JobKey(TryCast(row.DataBoundItem, ImageJob))
                    If String.Equals(key, currentKey, StringComparison.OrdinalIgnoreCase) Then currentIndex = row.Index
                    If String.Equals(key, firstKey, StringComparison.OrdinalIgnoreCase) Then firstIndex = row.Index
                Next
                If currentIndex < 0 AndAlso oldCurrentIndex >= 0 AndAlso Me._grid.Rows.Count > 0 Then currentIndex = Math.Min(oldCurrentIndex, Me._grid.Rows.Count - 1)
                If currentIndex >= 0 Then Me._grid.CurrentCell = Me._grid.Rows(currentIndex).Cells(Math.Clamp(oldColumn, 0, Me._grid.Columns.Count - 1))
                Me._grid.ClearSelection()
                If jobs.Count > 0 AndAlso jobs.TrueForAll(Function(job As ImageJob) selected.Contains(JobKey(job))) Then
                    Me._grid.SelectAll()
                Else
                    For Each row As DataGridViewRow In Me._grid.Rows
                        If selected.Contains(JobKey(TryCast(row.DataBoundItem, ImageJob))) Then row.Selected = True
                    Next
                End If
                If selected.Count > 0 AndAlso Me._grid.SelectedRows.Count = 0 AndAlso currentIndex >= 0 Then Me._grid.Rows(currentIndex).Selected = True
                If currentWasVisible AndAlso currentIndex >= 0 AndAlso oldFirst >= 0 Then
                    firstIndex = Math.Max(0, currentIndex - Math.Max(0, oldCurrentIndex - oldFirst))
                End If
                If Me._grid.Rows.Count > 0 AndAlso oldFirst >= 0 Then
                    Me._grid.FirstDisplayedScrollingRowIndex = Math.Clamp(If(firstIndex >= 0, firstIndex, oldFirst), 0, Me._grid.Rows.Count - 1)
                End If
                Me._grid.HorizontalScrollingOffset = oldOffset
            End If
            Me._boundVersions.Clear()
            For Each job As ImageJob In jobs
                Me._boundVersions(JobKey(job)) = HistoryVersion(job)
            Next
            For Each column As DataGridViewColumn In Me._grid.Columns
                column.HeaderCell.SortGlyphDirection = If(column.DataPropertyName = Me._sortProperty, If(Me._sortDescending, SortOrder.Descending, SortOrder.Ascending), SortOrder.None)
            Next
            Me._grid.Invalidate()
        Finally
            Me._grid.ResumeLayout(True)
            Me._refreshingHistory = False
            Me.UpdateHistoryActions()
            Me.UpdateHistoryPreview()
        End Try
    End Sub

    ''' <summary>Formats the history update timestamp in the user's local time using a consistent display format.</summary>
    ''' <param name="sender">The history DataGridView raising the formatting event.</param>
    ''' <param name="e">The cell formatting event data, including the column index and display value.</param>
    Private Sub HistoryCellFormatting(sender As Object, e As DataGridViewCellFormattingEventArgs)
        If e.ColumnIndex >= 0 AndAlso Me._grid.Columns(e.ColumnIndex).DataPropertyName = "Updated" AndAlso TypeOf e.Value Is DateTimeOffset Then
            e.Value = CType(e.Value, DateTimeOffset).ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture)
            e.FormattingApplied = True
        End If
    End Sub

    ''' <summary>Resolves the available original image path, including the recorded moved path when necessary.</summary>
    ''' <param name="job">The history record associated with the source image.</param>
    ''' <returns>The existing original or archived path, or an empty string if no image can be located.</returns>
    Private Shared Function OriginalPath(job As ImageJob) As String
        If job Is Nothing Then Return ""
        If File.Exists(job.FilePath) Then Return job.FilePath
        If File.Exists(job.MovedPath) Then Return job.MovedPath
        Return ""
    End Function

    ''' <summary>Checks whether a URL is an allowed absolute chatbot conversation URL.</summary>
    ''' <param name="url">The absolute conversation URL to validate.</param>
    ''' <returns>True if the URL passes the conversation validation; otherwise, False.</returns>
    Private Shared Function ValidConversation(url As String) As Boolean
        Dim parsed As Uri = Nothing
        If Not Uri.TryCreate(url, UriKind.Absolute, parsed) OrElse parsed.Scheme <> Uri.UriSchemeHttps Then Return False
        Dim conversationPath As String = parsed.AbsolutePath.TrimEnd("/"c)
        Return If(String.Equals(parsed.Host, "gemini.google.com", StringComparison.OrdinalIgnoreCase),
            conversationPath.Length > 0 AndAlso Not String.Equals(conversationPath, "/app", StringComparison.OrdinalIgnoreCase),
            String.Equals(parsed.Host, "chatgpt.com", StringComparison.OrdinalIgnoreCase) AndAlso conversationPath.Length > 0)
    End Function

    ''' <summary>Checks whether at least one selected history record has a valid conversation URL.</summary>
    ''' <returns>True if a selected record contains an allowed conversation URL; otherwise, False.</returns>
    Private Function HasSelectedConversationUrl() As Boolean
        Dim index As Integer = Me._grid.Rows.GetFirstRow(DataGridViewElementStates.Selected)
        While index >= 0
            Dim job As ImageJob = TryCast(Me._grid.Rows(index).DataBoundItem, ImageJob)
            If job IsNot Nothing AndAlso ValidConversation(job.ConversationUrl) Then Return True
            index = Me._grid.Rows.GetNextRow(index, DataGridViewElementStates.Selected)
        End While
        Return False
    End Function

    ''' <summary>Returns the distinct registered conversation URLs from the selected history rows.</summary>
    ''' <returns>A list of distinct valid URLs from the actual row selection.</returns>
    Friend Function SelectedConversationUrls() As List(Of String)
        Return Me.SelectedJobs().Select(Function(job As ImageJob) job.ConversationUrl).Where(AddressOf ValidConversation).Distinct(StringComparer.Ordinal).ToList()
    End Function

    ''' <summary>Opens distinct valid conversation URLs from the history selection without blocking the UI thread.</summary>
    ''' <param name="sender">The object that raised the event.</param>
    ''' <param name="e">The event data.</param>
    Private Async Sub OpenSelectedConversationsClick(sender As Object, e As EventArgs)
        If Me._closing OrElse Me._openingConversations Then Return
        Dim urls As List(Of String) = Me.SelectedConversationUrls()
        If urls.Count = 0 Then Return
        Me._openingConversations = True
        Me.UpdateHistoryActions()
        Try
            Dim errors As List(Of String) = Await Task.Run(Function() OpenConversationUrls(urls)).ConfigureAwait(True)
            If Not Me._closing AndAlso Not Me.IsDisposed AndAlso errors.Count > 0 Then
                Dim message As String = String.Join(Environment.NewLine, errors)
                Me.Log("ERROR: Could not open conversation(s): " & message)
                MessageBox.Show(Me, message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
            End If
        Catch ex As Exception
            If Not Me._closing AndAlso Not Me.IsDisposed AndAlso Not Me.Disposing Then
                Me.Log("ERROR: Could not open conversations: " & ex.Message)
                MessageBox.Show(Me, ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
            End If
        Finally
            Me._openingConversations = False
            If Not Me._closing AndAlso Not Me.IsDisposed AndAlso Not Me.Disposing Then Me.UpdateHistoryActions()
        End Try
    End Sub

    ''' <summary>Opens the supplied conversation URLs in the system browser and collects any failures.</summary>
    ''' <param name="urls">The distinct conversation URLs to open in the registered browser.</param>
    ''' <returns>A list of diagnostic messages for URLs that could not be opened.</returns>
    Private Shared Function OpenConversationUrls(urls As List(Of String)) As List(Of String)
        Dim errors As New List(Of String)()
        For Each url As String In urls
            Try
                OpenExternal(url)
            Catch ex As Exception
                errors.Add(url & ": " & ex.Message)
            End Try
        Next
        Return errors
    End Function

    ''' <summary>Opens the image with the registered Windows edit verb when available, otherwise with its default shell association.</summary>
    ''' <param name="filePath">The path of the existing image file to open with its registered shell verb.</param>
    '''
    ''' <exception cref="FileNotFoundException">The image file no longer exists.</exception>
    Private Shared Sub OpenImageEditor(filePath As String)
        If Not File.Exists(filePath) Then Throw New FileNotFoundException("The image no longer exists.", filePath)
        ' Use the Windows edit association. If the file type has no edit verb, use its default open association.
        Dim info As New ProcessStartInfo With {.FileName = filePath, .UseShellExecute = True}
        If Array.Exists(info.Verbs, Function(v As String) String.Equals(v, "edit", StringComparison.OrdinalIgnoreCase)) Then info.Verb = "edit"
        Process.Start(info)
    End Sub

    ''' <summary>Updates the history context selection when the user right-clicks a row or empty grid space.</summary>
    ''' <param name="sender">The history DataGridView receiving the mouse press.</param>
    ''' <param name="e">The mouse event data, including the button and client coordinates.</param>
    Private Sub HistoryMouseDown(sender As Object, e As MouseEventArgs)
        If e.Button <> MouseButtons.Right Then Return
        Dim hit As DataGridView.HitTestInfo = Me._grid.HitTest(e.X, e.Y)
        Me._historyContextBlank = hit.RowIndex < 0
        If Me._historyContextBlank Then Return
        ' A right-click inside the current selection must not discard the other selected rows.
        If Not Me._grid.Rows(hit.RowIndex).Selected Then
            Me._grid.ClearSelection()
            Me._grid.CurrentCell = Me._grid.Rows(hit.RowIndex).Cells(Math.Max(0, hit.ColumnIndex))
            Me._grid.Rows(hit.RowIndex).Selected = True
        End If
    End Sub

    ''' <summary>Finds the displayed history row for a stable source identity, independently of sorting or row index changes.</summary>
    ''' <param name="key">The source path and content fingerprint key to locate.</param>
    ''' <returns>The matching bound row, or Nothing if the record is no longer present.</returns>
    Private Function FindHistoryRow(key As String) As DataGridViewRow
        If String.IsNullOrEmpty(key) Then Return Nothing
        For Each row As DataGridViewRow In Me._grid.Rows
            If String.Equals(JobKey(TryCast(row.DataBoundItem, ImageJob)), key, StringComparison.OrdinalIgnoreCase) Then Return row
        Next
        Return Nothing
    End Function

    ''' <summary>Captures the displayed image identity before the context menu can remain open while the queue advances.</summary>
    Friend Sub CaptureProcessingPreviewMenu()
        Me._previewMenuProvider = Me._provider
        Me._previewMenuJobKey = If(Me._preview.Image IsNot Nothing AndAlso Not String.IsNullOrEmpty(Me._previewPath), Me._previewJobKey, "")
        Dim row As DataGridViewRow = Me.CapturedProcessingHistoryRow()
        Me.previewViewHistory.Enabled = row IsNot Nothing
        Me.previewEdit.Enabled = row IsNot Nothing AndAlso File.Exists(Me.CapturedProcessingImagePath())
        Me.previewExplorer.Enabled = Me.previewEdit.Enabled
    End Sub

    ''' <summary>Resolves the captured record in the active provider without substituting a newer processing image.</summary>
    ''' <returns>The captured row, or Nothing when the provider or record is no longer available.</returns>
    Private Function CapturedProcessingHistoryRow() As DataGridViewRow
        If Me._closing OrElse Me._switchingProvider OrElse Me._refreshingHistory OrElse Me._previewMenuProvider <> Me._provider Then Return Nothing
        Return Me.FindHistoryRow(Me._previewMenuJobKey)
    End Function

    ''' <summary>Resolves the captured original at activation time, including a file moved after the menu was opened.</summary>
    ''' <returns>The existing original or moved path, or an empty string when the captured record or file is unavailable.</returns>
    Friend Function CapturedProcessingImagePath() As String
        Dim row As DataGridViewRow = Me.CapturedProcessingHistoryRow()
        If row Is Nothing Then Return ""
        Dim job As ImageJob = DirectCast(row.DataBoundItem, ImageJob)
        ' A recorded move takes precedence over a new file at the former source path.
        If Not String.IsNullOrEmpty(job.MovedPath) Then Return If(File.Exists(job.MovedPath), job.MovedPath, "")
        Return If(File.Exists(job.FilePath), job.FilePath, "")
    End Function

    ''' <summary>Activates History and selects only the captured processing image record.</summary>
    ''' <returns>True if the captured record was selected; otherwise, False.</returns>
    Friend Function SelectCapturedProcessingHistory() As Boolean
        If Me.CapturedProcessingHistoryRow() Is Nothing Then Return False
        ' Restore the grid rather than a previously focused history toolbar button.
        Me._lastTabControls(Me.historyTab) = Me._grid
        Me.tabs.SelectedTab = Me.historyTab
        Me._grid.Focus()
        ' Tab activation and focus can recreate bound rows. Resolve the captured
        ' identity only after those operations, never reuse the previous row.
        Dim row As DataGridViewRow = Me.CapturedProcessingHistoryRow()
        If row Is Nothing Then Return False
        Me._refreshingHistory = True
        Try
            Me._grid.CurrentCell = row.Cells(Me.colFileName.Index)
            Me._grid.ClearSelection()
            row.Selected = True
        Finally
            Me._refreshingHistory = False
        End Try
        Me.UpdateHistoryActions()
        Me.UpdateHistoryPreview()
        Return True
    End Function

    ''' <summary>Navigates to the captured history record or reports that it no longer exists.</summary>
    ''' <exception cref="InvalidOperationException">The captured record is no longer available in the active provider.</exception>
    Private Sub ViewCapturedProcessingHistory()
        If Not Me.SelectCapturedProcessingHistory() Then Throw New InvalidOperationException("The selected processing image no longer has a history record in the active provider.")
    End Sub

    ''' <summary>Escapes a CSV field, retaining commas, quotation marks, empty values and embedded line breaks.</summary>
    ''' <param name="value">The field's original text.</param>
    ''' <returns>A quoted CSV field with embedded quotation marks doubled.</returns>
    Private Shared Function QuoteCsvField(value As String) As String
        Return """" & If(value, "").Replace("""", """""", StringComparison.Ordinal) & """"
    End Function

    ''' <summary>Serializes selected history rows in grid order using the visible columns, their displayed order and formatted cell values.</summary>
    ''' <returns>Comma-separated text with column headings and CRLF record separators, or an empty string when there is no selection.</returns>
    Friend Function BuildSelectedHistoryCsv() As String
        Dim rows As List(Of DataGridViewRow) = Me._grid.SelectedRows.Cast(Of DataGridViewRow)().Where(Function(row As DataGridViewRow) TypeOf row.DataBoundItem Is ImageJob).OrderBy(Function(row As DataGridViewRow) row.Index).ToList()
        Dim columns As List(Of DataGridViewColumn) = Me._grid.Columns.Cast(Of DataGridViewColumn)().Where(Function(column As DataGridViewColumn) column.Visible).OrderBy(Function(column As DataGridViewColumn) column.DisplayIndex).ToList()
        If rows.Count = 0 OrElse columns.Count = 0 Then Return ""
        Dim csv As New System.Text.StringBuilder()
        csv.Append(String.Join(","c, columns.Select(Function(column As DataGridViewColumn) QuoteCsvField(column.HeaderText))))
        For Each row As DataGridViewRow In rows
            csv.Append(vbCrLf)
            csv.Append(String.Join(","c, columns.Select(Function(column As DataGridViewColumn) QuoteCsvField(Convert.ToString(row.Cells(column.Index).FormattedValue, System.Globalization.CultureInfo.InvariantCulture)))))
        Next
        Return csv.ToString()
    End Function

    ''' <summary>Copies the selected history rows to the Windows clipboard as both CSV and Unicode text.</summary>
    Private Sub CopySelectedHistoryRows()
        Dim csv As String = Me.BuildSelectedHistoryCsv()
        If csv.Length = 0 Then Return
        Dim data As New DataObject()
        data.SetData(DataFormats.CommaSeparatedValue, csv)
        data.SetText(csv, TextDataFormat.UnicodeText)
        Clipboard.SetDataObject(data, True, 5, 50)
    End Sub

    ''' <summary>Connects the preview and history context menu actions and their availability checks.</summary>
    Private Sub ConfigureContextMenus()
        AddHandler Me.previewEdit.Click, Sub() Me.GuardSync(Sub() OpenImageEditor(Me.CapturedProcessingImagePath()))
        AddHandler Me.previewExplorer.Click, Sub() Me.GuardSync(Sub() OpenImageInExplorer(Me.CapturedProcessingImagePath()))
        AddHandler Me.historyPreviewEdit.Click, Sub() Me.GuardSync(Sub() OpenImageEditor(Me._historyMenuImagePath))
        AddHandler Me.historyPreviewExplorer.Click, Sub() Me.GuardSync(Sub() OpenImageInExplorer(Me._historyMenuImagePath))
        AddHandler Me.historyPreviewMenu.Opening, AddressOf Me.HistoryPreviewMenuOpening
        AddHandler Me.historyRequeue.Click, Sub() Me.ChangeCapturedHistorySelection(JobStatus.Pending)
        AddHandler Me.historyMarkDone.Click, Sub() Me.ChangeCapturedHistorySelection(JobStatus.Completed)
        AddHandler Me.historyMarkRejected.Click, Sub() Me.ChangeCapturedHistorySelection(JobStatus.Rejected)
        AddHandler Me.historyDelete.Click, Sub() Me.ChangeCapturedHistorySelection(Nothing)
        AddHandler Me.previewViewHistory.Click, Sub() Me.GuardSync(AddressOf Me.ViewCapturedProcessingHistory)
        AddHandler Me.previewMenu.Opening, Sub(sender As Object, e As CancelEventArgs) Me.CaptureProcessingPreviewMenu()
        AddHandler Me.copyHistoryRows.Click, Sub() Me.GuardSync(AddressOf Me.CopySelectedHistoryRows)
        AddHandler Me.originalEdit.Click, Sub() Me.GuardSync(Sub() OpenImageEditor(OriginalPath(Me.CurrentHistoryJob())))
        AddHandler Me.generatedEdit.Click, Sub() Me.GuardSync(Sub()
                                                                  Dim job As ImageJob = Me.CurrentHistoryJob()
                                                                  If job IsNot Nothing Then OpenImageEditor(Me.SelectedHistoryDownload(job))
                                                              End Sub)
        AddHandler Me.originalExplorer.Click, Sub() Me.GuardSync(Sub() OpenImageInExplorer(DirectCast(Me.originalExplorer.Tag, String)))
        AddHandler Me.generatedExplorer.Click, Sub() Me.GuardSync(Sub() OpenImageInExplorer(DirectCast(Me.generatedExplorer.Tag, String)))
        AddHandler Me.openConversation.Click, AddressOf Me.OpenSelectedConversationsClick
        AddHandler Me.historyMenu.Opening, Sub(sender As Object, e As CancelEventArgs)
                                               Me._historyMenuJobs = Nothing
                                               Me._historyMenuStore = Nothing
                                               Me.originalExplorer.Tag = ""
                                               Me.generatedExplorer.Tag = ""
                                               If (Me._active AndAlso Not Me._queueActive) OrElse Me._historyContextBlank Then
                                                   Me._historyContextBlank = False
                                                   e.Cancel = True
                                                   Return
                                               End If
                                               Dim job As ImageJob = Me.CurrentHistoryJob()
                                               If job Is Nothing Then
                                                   e.Cancel = True
                                                   Return
                                               End If
                                               Me._historyMenuJobs = Me.SelectedJobs()
                                               Me._historyMenuStore = Me._history
                                               Me.UpdateHistoryActions()
                                               Me.copyHistoryRows.Enabled = Not Me._closing AndAlso Me._grid.SelectedRows.Count > 0
                                               Dim original As String = OriginalPath(job)
                                               Dim generated As String = Me.SelectedHistoryDownload(job)
                                               Me.originalExplorer.Tag = original
                                               Me.generatedExplorer.Tag = generated
                                               Me.originalEdit.Enabled = File.Exists(original)
                                               Me.generatedEdit.Enabled = File.Exists(generated)
                                               Me.originalExplorer.Enabled = Me.originalEdit.Enabled
                                               Me.generatedExplorer.Enabled = Me.generatedEdit.Enabled
                                               Me.openConversation.Enabled = Not Me._closing AndAlso Not Me._openingConversations AndAlso Me.HasSelectedConversationUrl()
                                           End Sub
    End Sub

    ''' <summary>Replaces the processing preview image and disposes the previously owned bitmap.</summary>
    ''' <param name="image">The replacement preview image whose ownership transfers to the control, or Nothing to clear it.</param>
    Private Sub SetPreviewImage(image As Image)
        Dim old As Image = Me._preview.Image
        Me._preview.Image = image
        If old IsNot Nothing Then old.Dispose()
    End Sub

    ''' <summary>Cancels and invalidates the outstanding processing preview load.</summary>
    Private Sub CancelPreview()
        Me._previewRevision += 1
        Me._previewTimer.Stop()
        If Me._previewCancellation IsNot Nothing Then Me._previewCancellation.Cancel()
    End Sub

    ''' <summary>Assigns the processing preview and records the stable identity of its history record.</summary>
    ''' <param name="job">The source image record to display.</param>
    ''' <exception cref="ArgumentNullException">The job is Nothing.</exception>
    Friend Sub ShowProcessingPreview(job As ImageJob)
        ArgumentNullException.ThrowIfNull(job)
        Dim key As String = JobKey(job)
        Dim sourcePath As String = job.ProcessingPath
        If Not String.Equals(Me._previewJobKey, key, StringComparison.OrdinalIgnoreCase) AndAlso String.Equals(Me._previewPath, sourcePath, StringComparison.OrdinalIgnoreCase) Then
            Me.CancelPreview()
            Me.SetPreviewImage(Nothing)
        End If
        Me.ShowPreview(sourcePath)
        Me._previewJobKey = If(String.IsNullOrEmpty(Me._previewPath), "", key)
    End Sub

    ''' <summary>Updates the processing preview source and schedules a fitted image load.</summary>
    ''' <param name="filePath">The source image path to display in the processing preview.</param>
    Private Sub ShowPreview(filePath As String)
        If String.IsNullOrEmpty(filePath) OrElse Not File.Exists(filePath) Then
            Me._previewJobKey = ""
            Me.CancelPreview()
            Me._previewPath = ""
            Me._preview.AccessibleDescription = ""
            Me.SetPreviewImage(Nothing)
            Me._fileLabel.Text = "Source image is no longer available."
            Return
        End If
        If String.Equals(Me._previewPath, filePath, StringComparison.OrdinalIgnoreCase) AndAlso Me._preview.Image IsNot Nothing Then
            Me.SchedulePreviewRefresh()
            Return
        End If
        Me.CancelPreview()
        Me._previewPath = filePath
        Me._preview.AccessibleDescription = filePath
        Me._previewBounds = System.Drawing.Size.Empty
        Me._fileLabel.Text = Path.GetFileName(filePath)
        Me.SetPreviewImage(Nothing)
        Me.SchedulePreviewRefresh()
    End Sub

    ''' <summary>Suspends processing preview regeneration during interactive window resizing.</summary>
    ''' <param name="e">The event data.</param>
    Protected Overrides Sub OnResizeBegin(e As EventArgs)
        MyBase.OnResizeBegin(e)
        Me._previewResizing = True
        Me.CancelPreview()
        Me.CancelHistoryPreview()
    End Sub

    ''' <summary>Resumes preview regeneration for the final window dimensions.</summary>
    ''' <param name="e">The event data.</param>
    Protected Overrides Sub OnResizeEnd(e As EventArgs)
        MyBase.OnResizeEnd(e)
        Me._previewResizing = False
        Me.SchedulePreviewRefresh()
        Me.ScheduleHistoryPreview()
    End Sub

    ''' <summary>Debounces processing preview regeneration until the viewport is suitable and resizing has settled.</summary>
    Private Sub SchedulePreviewRefresh()
        If Me._closing OrElse Me.IsDisposed OrElse Me._previewResizing OrElse Me._dragSplitter IsNot Nothing OrElse Not Me._preview.Visible OrElse String.IsNullOrEmpty(Me._previewPath) OrElse Me.WindowState = FormWindowState.Minimized Then Return
        If Not File.Exists(Me._previewPath) Then
            Me.ShowPreview("")
            Return
        End If
        If Me._preview.Image IsNot Nothing AndAlso Me._preview.ClientSize = Me._previewBounds Then Return
        Me._previewTimer.Stop()
        Me._previewTimer.Start()
    End Sub

    ''' <summary>Loads a fitted processing preview on a worker and applies it only if the request is still current.</summary>
    ''' <param name="sender">The timer that debounces processing preview loading.</param>
    ''' <param name="e">The event data.</param>
    Private Async Sub RefreshPreviewTick(sender As Object, e As EventArgs)
        Me._previewTimer.Stop()
        If Me._closing OrElse Me.IsDisposed OrElse Me._previewResizing OrElse Me._dragSplitter IsNot Nothing OrElse Not Me._preview.Visible OrElse Me.WindowState = FormWindowState.Minimized Then Return
        Dim bounds As Size = Me._preview.ClientSize
        If bounds.Width <= 0 OrElse bounds.Height <= 0 OrElse String.IsNullOrEmpty(Me._previewPath) Then Return
        If Not File.Exists(Me._previewPath) Then
            Me.ShowPreview("")
            Return
        End If
        If Me._preview.Image IsNot Nothing AndAlso bounds = Me._previewBounds Then Return
        Me.CancelPreview()
        Dim revision As Integer = Me._previewRevision
        Dim filePath As String = Me._previewPath
        Dim cancellation As New CancellationTokenSource()
        Me._previewCancellation = cancellation
        Dim rendered As PreviewFrame = Nothing
        Try
            If Not File.Exists(filePath) Then
                If revision = Me._previewRevision Then Me.ShowPreview("")
                Return
            End If
            rendered = Await Task.Run(Function() PreviewRenderer.Load(filePath, bounds, cancellation.Token), cancellation.Token).ConfigureAwait(True)
            If Me._closing OrElse Me.IsDisposed OrElse revision <> Me._previewRevision OrElse cancellation.IsCancellationRequested Then Return
            If rendered Is Nothing Then
                Me.ShowPreview("")
                Return
            End If
            Me.SetPreviewImage(rendered.Bitmap)
            rendered.Bitmap = Nothing
            Me._previewBounds = bounds
            Me._fileLabel.Text = If(Me._queueActive, "", "Last queue image: ") & $"{Path.GetFileName(filePath)}  |  {rendered.OriginalSize.Width} × {rendered.OriginalSize.Height}"
            If bounds <> Me._preview.ClientSize Then Me.SchedulePreviewRefresh()
        Catch ex As OperationCanceledException
        Catch ex As Exception
            If revision = Me._previewRevision AndAlso Not Me._closing Then Me._fileLabel.Text = If(Me._queueActive, "", "Last queue image: ") & Path.GetFileName(filePath) & " — preview unavailable"
        Finally
            If rendered IsNot Nothing AndAlso rendered.Bitmap IsNot Nothing Then rendered.Bitmap.Dispose()
            If Object.ReferenceEquals(Me._previewCancellation, cancellation) Then Me._previewCancellation = Nothing
            cancellation.Dispose()
        End Try
    End Sub

    ''' <summary>Returns to the most recent activity message when automatic scrolling is re-enabled.</summary>
    ''' <param name="sender">The auto-scroll checkbox that changed state.</param>
    ''' <param name="e">The event data.</param>
    Private Sub LogAutoScrollChanged(sender As Object, e As EventArgs)
        If Me._logAutoScroll.Checked Then
            Me._log.RequestActivityScroll()
        Else
            Me._log.CancelPendingActivityScroll()
        End If
    End Sub

    ''' <summary>Clears the visible activity log without removing persistent diagnostics or interrupting processing.</summary>
    Private Sub ClearActivityLog()
        Me._log.CancelPendingActivityScroll()
        Me._log.Clear()
    End Sub

    ''' <summary>Appends an activity message on the UI thread, updates its visible representation and writes the persistent diagnostic log.</summary>
    ''' <param name="message">The diagnostic or activity message text.</param>
    Private Sub Log(message As String)
        If Me.IsDisposed OrElse Me.Disposing Then Return
        If Me.InvokeRequired Then
            Try
                Me.BeginInvoke(New Action(Of String)(AddressOf Me.Log), message)
            Catch ex As InvalidOperationException
            End Try
            Return
        End If
        Dim line As String = Date.Now.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture) & "  " & message & Environment.NewLine
        Me._log.BackColor = Me.LogBackground
        Dim messageColor As Color = ActivityLogColors.ForMessage(message)
        Me._log.AppendActivityLine(line, messageColor, Me.LogForeground, Me._logAutoScroll.Checked)
        Try
            ActivityLogWriter.Append(AppPaths.LogFile, line)
        Catch ex As IOException
            ' UI log remains available if persistent log is temporarily locked.
        Catch ex As UnauthorizedAccessException
        End Try
    End Sub

    ''' <summary>Ensures the configured output directory is available and opens it in Explorer.</summary>
    '''
    ''' <exception cref="InvalidOperationException">The configured output directory is not an absolute path.</exception>
    Private Sub OpenOutputFolder()
        Dim target As String = If(Me._active, Me._settings.OutputDirectory, Me._output.Text.Trim())
        If String.IsNullOrWhiteSpace(target) OrElse Not Path.IsPathFullyQualified(target) Then
            Throw New InvalidOperationException("Choose a valid absolute output folder first.")
        End If
        target = Path.GetFullPath(target)
        Directory.CreateDirectory(target)
        OpenExternal(target)
    End Sub

    ''' <summary>Opens the supplied path or URL using the operating system's registered shell handler.</summary>
    ''' <param name="target">The file system path or URL to open with the shell.</param>
    Private Shared Sub OpenExternal(target As String)
        Dim launched As Process = System.Diagnostics.Process.Start(New ProcessStartInfo With {.FileName = target, .UseShellExecute = True})
        If launched IsNot Nothing Then launched.Dispose()
    End Sub

    ''' <summary>Applies the dark native title bar when the form's window handle is created.</summary>
    ''' <param name="e">The event data.</param>
    Protected Overrides Sub OnHandleCreated(e As EventArgs)
        MyBase.OnHandleCreated(e)
        If System.ComponentModel.LicenseManager.UsageMode <> System.ComponentModel.LicenseUsageMode.Designtime Then DarkTheme.ApplyTitleBar(Me.Handle)
    End Sub

    ''' <summary>Cancels outstanding work and coordinates browser cleanup before allowing the form to close.</summary>
    ''' <param name="sender">The main form that is attempting to close.</param>
    ''' <param name="e">The close reason and cancellation flag for the form closing event.</param>
    Private Async Sub OnFormClosingAsync(sender As Object, e As FormClosingEventArgs)
        If Me._allowClose Then Return
        e.Cancel = True
        If Me._closing Then Return
        If Me._inspecting Then
            MessageBox.Show(Me, "Click Resume in Playwright Inspector (or close the inspected Chrome window) before closing the application.", Me.Text)
            Return
        End If
        Me._closing = True
        Me.UpdateHistoryActions()
        Me._browserStateTimer.Stop()
        Me.UpdateBrowserActions()
        Me.CancelPreview()
        Me.CancelHistoryPreview()
        If Me._cts IsNot Nothing Then Me._cts.Cancel()
        Try
            Await Me._operation.ConfigureAwait(True)
            Await Task.WhenAll(Me._historyPreviewTasks.ToArray()).ConfigureAwait(True)
            Me.SaveSettings()
        Catch ex As Exception
            Me.Log("Closing: " & ex.Message)
        End Try
        Try
            Await Me._web.CloseAsync().ConfigureAwait(True)
        Catch ex As Exception
            Me.Log("Chrome close: " & ex.Message)
        End Try
        Me._allowClose = True
        Me.Close()
    End Sub
End Class
