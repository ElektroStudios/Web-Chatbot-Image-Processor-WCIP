Imports System.ComponentModel
Imports System.Drawing
Imports System.Windows.Forms
Imports WebChatbotImageProcessor.Theming

''' <summary>Contains the designer-managed controls and initial layout of the main application window.</summary>
<Global.Microsoft.VisualBasic.CompilerServices.DesignerGenerated>
Partial Public Class MainForm
    ''' <summary>Owns the nonvisual components created for the form and disposes them with the form.</summary>
    Private components As IContainer
    ''' <summary>Switches between the supported chatbot providers and displays the current provider name.</summary>
    Friend WithEvents _providerButton As DarkButton
    ''' <summary>Displays the active provider's circular logo without accepting keyboard focus.</summary>
    Friend WithEvents _providerIcon As ProviderLogoPictureBox
    ''' <summary>Arranges the provider logo and mode switch button together.</summary>
    Friend WithEvents _providerGroup As FlowLayoutPanel
    ''' <summary>Edits the directory containing the source images to process.</summary>
    Friend WithEvents _source As DarkTextBox
    ''' <summary>Edits the directory where generated images are saved.</summary>
    Friend WithEvents _output As DarkTextBox
    ''' <summary>Contains the tabbed prompt editor area.</summary>
    Friend WithEvents _promptFrame As DarkTable
    ''' <summary>Edits the primary image-processing prompt.</summary>
    Friend WithEvents _prompt As DarkTextBox
    ''' <summary>Switches between the primary prompt and follow-up draft editors.</summary>
    Friend WithEvents _promptTabs As DarkTabControl
    ''' <summary>Hosts the primary image-processing prompt editor.</summary>
    Friend WithEvents _mainPromptTab As DarkTabPage
    ''' <summary>Hosts the optional follow-up draft controls.</summary>
    Friend WithEvents _followUpTab As DarkTabPage
    ''' <summary>Arranges the follow-up draft editor and its enablement option.</summary>
    Friend WithEvents _followUpLayout As DarkTable
    ''' <summary>Enables the configured follow-up draft controls.</summary>
    Friend WithEvents _enableFollowUpDraft As DarkCheckBox
    ''' <summary>Includes the original source image in an eligible automatic follow-up.</summary>
    Friend WithEvents _followUpReattachImage As DarkCheckBox
    ''' <summary>Provides the focus-sensitive border around the primary prompt editor.</summary>
    Friend WithEvents _mainPromptFrame As DarkTable
    ''' <summary>Provides the focus-sensitive border around the follow-up draft editor.</summary>
    Friend WithEvents _followUpFrame As DarkTable
    ''' <summary>Edits the optional follow-up draft text.</summary>
    Friend WithEvents _manualFollowUpDraft As DarkTextBox
    ''' <summary>Controls whether generated images are downloaded automatically.</summary>
    Friend WithEvents _autoDownload As DarkCheckBox
    ''' <summary>Controls whether Windows automatic sleep is prevented during queue processing.</summary>
    Friend WithEvents _preventSystemSleep As DarkCheckBox
    ''' <summary>Edits the destination directory for moved source images.</summary>
    Friend WithEvents _processed As DarkTextBox
    ''' <summary>Opens a folder picker for the processed originals directory.</summary>
    Friend WithEvents _processedBrowse As DarkButton
    ''' <summary>Controls whether successfully processed source images are moved to the configured destination.</summary>
    Friend WithEvents _moveOriginals As DarkCheckBox
    ''' <summary>Controls whether source image discovery includes nested directories.</summary>
    Friend WithEvents _includeSubdirectories As DarkCheckBox
    ''' <summary>Collapses or expands the setup controls.</summary>
    Friend WithEvents _toggleSetup As DarkButton
    ''' <summary>Collapses or expands the activity log area.</summary>
    Friend WithEvents _toggleLog As DarkButton
    ''' <summary>Displays the queue image independently of the selected history row.</summary>
    Friend WithEvents _preview As DarkPictureBox
    ''' <summary>Displays the file name and status information associated with the processing preview.</summary>
    Friend WithEvents _fileLabel As Label
    ''' <summary>Displays the selected history record's original, generated image or interactive comparison.</summary>
    Friend WithEvents _historyPreview As HistoryComparisonPreview
    ''' <summary>Displays only the selected record's original image.</summary>
    Friend WithEvents _historyShowOriginal As DarkButton
    ''' <summary>Displays only the selected record's downloaded generated image.</summary>
    Friend WithEvents _historyShowGenerated As DarkButton
    ''' <summary>Displays both images using the interactive reveal divider.</summary>
    Friend WithEvents _historyShowComparison As DarkButton
    ''' <summary>Arranges the history preview mode buttons beneath the image.</summary>
    Private historyPreviewActions As DarkFlow
    ''' <summary>Resizes the history preview and grid horizontally using a live vertical grip.</summary>
    Friend WithEvents _historySplitter As DarkLiveSplitter
    ''' <summary>Resizes the Processing preview and prompt editor horizontally.</summary>
    Friend WithEvents _processingSplitter As DarkLiveSplitter
    ''' <summary>Resizes the activity log and processing preview vertically using a live horizontal grip.</summary>
    Friend WithEvents _logSplitter As DarkLiveSplitter
    ''' <summary>Hosts the history preview, splitter and grid in a composited layout.</summary>
    Friend WithEvents _historyBody As DarkReviewLayout
    ''' <summary>Provides the individual focus-sensitive border around the source path editor.</summary>
    Friend WithEvents _sourceFrame As DarkTable
    ''' <summary>Provides the individual focus-sensitive border around the output path editor.</summary>
    Friend WithEvents _outputFrame As DarkTable
    ''' <summary>Provides the individual focus-sensitive border around the Chrome executable editor.</summary>
    Friend WithEvents _chromePathFrame As DarkTable
    ''' <summary>Provides the individual focus-sensitive border around the processed originals path editor.</summary>
    Friend WithEvents _processedFrame As DarkTable
    ''' <summary>Displays the current queue or operation status.</summary>
    Friend WithEvents _status As Label
    ''' <summary>Displays summary counts for the current image collection.</summary>
    Friend WithEvents _stats As Label
    ''' <summary>Displays the persistent history totals for the active provider.</summary>
    Friend WithEvents _historyStats As Label
    ''' <summary>Visualizes progress of the active queue or scan.</summary>
    Friend WithEvents _progress As DarkProgressBar
    ''' <summary>Displays color-coded activity messages in a native text editor.</summary>
    Friend WithEvents _log As DarkRichTextBox
    ''' <summary>Contains the activity log and its heading and clear action.</summary>
    Friend WithEvents _logFrame As DarkTable
    ''' <summary>Displays image history records and their selection state.</summary>
    Friend WithEvents _grid As DarkDataGridView
    ''' <summary>Provides the layout and border around the history grid.</summary>
    Friend WithEvents _gridFrame As DarkTable
    ''' <summary>Displays the current provider's editable settings in a property grid.</summary>
    Friend WithEvents _properties As DarkPropertyGrid
    ''' <summary>Starts processing eligible history records.</summary>
    Friend WithEvents _start As DarkButton
    ''' <summary>Requests cancellation of the active queue or scan.</summary>
    Friend WithEvents _stop As DarkButton
    ''' <summary>Opens or activates the automated browser session.</summary>
    Friend WithEvents _chrome As DarkButton
    ''' <summary>Opens normal Chrome for interactive sign-in using the dedicated provider profile.</summary>
    Friend WithEvents _signIn As DarkButton
    ''' <summary>Opens the Playwright selector recording workflow.</summary>
    Friend WithEvents _codegen As DarkButton
    ''' <summary>Closes the currently managed browser session.</summary>
    Friend WithEvents _closeChrome As DarkButton
    ''' <summary>Discovers source images and updates the history without starting the queue.</summary>
    Friend WithEvents _scan As DarkButton
    ''' <summary>Returns selected history records to the pending state.</summary>
    Friend WithEvents _requeue As DarkButton
    ''' <summary>Marks selected history records as completed.</summary>
    Friend WithEvents _markDone As DarkButton
    ''' <summary>Marks selected history records as rejected.</summary>
    Friend WithEvents _markRejected As DarkButton
    ''' <summary>Resets the active provider's history after confirmation and backup.</summary>
    Friend WithEvents _resetHistory As DarkButton
    ''' <summary>Opens distinct conversation URLs associated with the selected history records.</summary>
    Friend WithEvents _openChat As DarkButton
    ''' <summary>Persists the current provider's settings.</summary>
    Friend WithEvents _saveSettings As DarkButton
    ''' <summary>Restores the visible settings to their provider defaults.</summary>
    Friend WithEvents _resetSettings As DarkButton
    ''' <summary>Opens the application data directory in Explorer.</summary>
    Friend WithEvents _openData As DarkButton
    ''' <summary>Opens a folder picker for the source directory.</summary>
    Friend WithEvents _sourceBrowse As DarkButton
    ''' <summary>Opens a folder picker for the generated image directory.</summary>
    Friend WithEvents _outputBrowse As DarkButton
    ''' <summary>Opens the generated image directory in Explorer.</summary>
    Friend WithEvents _openOutput As DarkButton
    ''' <summary>Edits the path to the Chrome executable.</summary>
    Friend WithEvents _chromePath As DarkTextBox
    ''' <summary>Opens a file picker for the Chrome executable.</summary>
    Friend WithEvents _chromeBrowse As DarkButton
    ''' <summary>Arranges the setup area, toolbar and main tab control.</summary>
    Friend WithEvents _rootLayout As DarkTable
    ''' <summary>Arranges the path editors, browse buttons and related options.</summary>
    Friend WithEvents _pathsPanel As DarkTable
    ''' <summary>Labels the processed originals directory editor.</summary>
    Friend WithEvents lbl4 As Label
    ''' <summary>Labels the Chrome executable editor.</summary>
    Friend WithEvents lbl2 As Label
    ''' <summary>Labels the source directory editor.</summary>
    Friend WithEvents lbl0 As Label
    ''' <summary>Labels the generated image output directory editor.</summary>
    Friend WithEvents lbl1 As Label
    ''' <summary>Arranges browser, scan and queue action buttons.</summary>
    Friend WithEvents browserActions As DarkFlow
    ''' <summary>Arranges the setup and activity log visibility controls.</summary>
    Friend WithEvents displayActions As DarkFlow
    ''' <summary>Hosts the Processing, History and Settings pages.</summary>
    Friend WithEvents tabs As DarkTabControl
    ''' <summary>Hosts the queue preview, progress and activity log.</summary>
    Friend WithEvents queueTab As DarkTabPage
    ''' <summary>Hosts the history preview, grid and history actions.</summary>
    Friend WithEvents historyTab As DarkTabPage
    ''' <summary>Hosts the provider settings property grid and related actions.</summary>
    Friend WithEvents settingsTab As DarkTabPage
    ''' <summary>Arranges the processing preview, status and resizable activity log.</summary>
    Friend WithEvents _queueLayout As DarkTable
    ''' <summary>Displays the prompt section heading.</summary>
    Friend WithEvents _promptCaption As Label
    ''' <summary>Displays the activity log section heading.</summary>
    Friend WithEvents _logCaption As Label
    ''' <summary>Clears the visible activity log without stopping the active operation.</summary>
    Friend WithEvents _clearLog As DarkButton
    ''' <summary>Controls whether new activity messages move the visible log to its end.</summary>
    Friend WithEvents _logAutoScroll As DarkCheckBox
    ''' <summary>Arranges the auto-scroll checkbox and clear button together at the right of the log heading.</summary>
    Friend WithEvents _logActions As DarkFlow
    ''' <summary>Arranges the history toolbar and the resizable preview and grid area.</summary>
    Friend WithEvents historyLayout As DarkTable
    ''' <summary>Arranges the buttons that act on selected history records.</summary>
    Friend WithEvents historyActions As DarkFlow
    ''' <summary>Displays the source image file name in the history grid.</summary>
    Friend WithEvents colFileName As DataGridViewTextBoxColumn
    ''' <summary>Displays the stable one-based history record index.</summary>
    Friend WithEvents colIndex As DataGridViewTextBoxColumn
    ''' <summary>Displays the recorded processing state in the history grid.</summary>
    Friend WithEvents colStatus As DataGridViewTextBoxColumn
    ''' <summary>Displays the number of submission attempts in the history grid.</summary>
    Friend WithEvents colAttempts As DataGridViewTextBoxColumn
    ''' <summary>Displays the last history update timestamp.</summary>
    Friend WithEvents colUpdated As DataGridViewTextBoxColumn
    ''' <summary>Displays the recorded outcome or diagnostic detail.</summary>
    Friend WithEvents colDetail As DataGridViewTextBoxColumn
    ''' <summary>Displays the URL associated with the recorded conversation.</summary>
    Friend WithEvents colConversationUrl As DataGridViewTextBoxColumn
    ''' <summary>Displays the path of the saved generated image.</summary>
    Friend WithEvents colDownloadPath As DataGridViewTextBoxColumn
    ''' <summary>Displays the original source image path.</summary>
    Friend WithEvents colFilePath As DataGridViewTextBoxColumn
    ''' <summary>Displays the source image's versioned content fingerprint.</summary>
    Friend WithEvents colContentHash As DataGridViewTextBoxColumn
    ''' <summary>Arranges the settings property grid, explanatory note and action buttons.</summary>
    Friend WithEvents settingsLayout As DarkTable
    ''' <summary>Displays the explanatory text for the settings page.</summary>
    Friend WithEvents note As Label
    ''' <summary>Arranges the settings persistence, reset and data directory actions.</summary>
    Friend WithEvents settingsActions As DarkFlow
    ''' <summary>Provides context actions for the processing image preview.</summary>
    Friend WithEvents previewMenu As DarkContextMenu
    ''' <summary>Opens the processing preview's source image in the configured editor.</summary>
    Friend WithEvents previewEdit As DarkMenuItem
    ''' <summary>The processing preview action that selects its captured record in History.</summary>
    Friend WithEvents previewViewHistory As DarkMenuItem
    ''' <summary>Provides context actions for selected history records.</summary>
    Friend WithEvents historyMenu As DarkContextMenu
    ''' <summary>Opens the original image associated with the history selection.</summary>
    Friend WithEvents originalEdit As DarkMenuItem
    ''' <summary>Opens the downloaded image associated with the history selection.</summary>
    Friend WithEvents generatedEdit As DarkMenuItem
    ''' <summary>Reveals the source or archived image of the history row in File Explorer.</summary>
    Friend WithEvents originalExplorer As DarkMenuItem
    ''' <summary>Reveals the selected downloaded image of the history row in File Explorer.</summary>
    Friend WithEvents generatedExplorer As DarkMenuItem
    ''' <summary>Opens the distinct valid conversation URLs associated with the history selection.</summary>
    Friend WithEvents openConversation As DarkMenuItem
    ''' <summary>The history action that copies the selected rows as CSV.</summary>
    Friend WithEvents copyHistoryRows As DarkMenuItem
    ''' <summary>Reveals the captured Processing image in Explorer.</summary>
    Friend WithEvents previewExplorer As DarkMenuItem
    ''' <summary>Contains actions for the image beneath the History preview pointer.</summary>
    Friend WithEvents historyPreviewMenu As DarkContextMenu
    ''' <summary>Opens the captured History preview image in its editor.</summary>
    Friend WithEvents historyPreviewEdit As DarkMenuItem
    ''' <summary>Reveals the captured History preview image in Explorer.</summary>
    Friend WithEvents historyPreviewExplorer As DarkMenuItem
    ''' <summary>Requeues the selected history records.</summary>
    Friend WithEvents historyRequeue As DarkMenuItem
    ''' <summary>Marks the selected history records completed.</summary>
    Friend WithEvents historyMarkDone As DarkMenuItem
    ''' <summary>Marks the selected history records rejected.</summary>
    Friend WithEvents historyMarkRejected As DarkMenuItem
    ''' <summary>Removes the selected history records without deleting their image files.</summary>
    Friend WithEvents historyDelete As DarkMenuItem

    ''' <summary>Cancels preview and splitter work, releases owned images and timers, and disposes designer components before base cleanup.</summary>
    ''' <param name="disposing">True to release managed resources as well as native resources; otherwise, False.</param>
    <System.Diagnostics.DebuggerNonUserCode>
    Protected Overrides Sub Dispose(disposing As Boolean)
        Try
            If disposing AndAlso Not Me.IsDisposed Then
                Me._closing = True
                Me.DisposeHistoryPreview()
                Me.DisposeProviderLogo()
                Me.DisposeSplitterDrag()
                Me.CancelPreview()
                _previewTimer.Dispose()
                _browserStateTimer.Dispose()
                Me._historyWriteGate.Dispose()
                If _preview IsNot Nothing AndAlso _preview.Image IsNot Nothing Then
                    Dim image As Image = _preview.Image
                    _preview.Image = Nothing
                    image.Dispose()
                End If
                If components IsNot Nothing Then components.Dispose()
            End If
        Finally
            MyBase.Dispose(disposing)
        End Try
    End Sub

    ''' <summary>Creates, configures and arranges the designer-managed controls and components.</summary>
    <System.Diagnostics.DebuggerStepThrough>
    Private Sub InitializeComponent()
        Me.components = New Container()
        Me.SuspendLayout()
        Me.AutoScaleDimensions = New SizeF(96.0F, 96.0F)
        Me.AutoScaleMode = AutoScaleMode.Dpi
        Me.BackColor = DarkTheme.Window
        Me.ForeColor = DarkTheme.TextColor
        Me.Font = New Font("Segoe UI", 10.0F)
        Me.DoubleBuffered = True
        Me.Size = New Size(1050, 800)
        Me.MinimumSize = New Size(1050, 700)
        Me.StartPosition = FormStartPosition.CenterScreen
        Me.Text = "Web Chatbot Image Processor (WCIP)"
        Me.Name = "MainForm"
        Me._providerIcon = New ProviderLogoPictureBox With {
            .Name = "_providerIcon", .Size = New Size(24, 24), .SizeMode = PictureBoxSizeMode.Zoom,
            .BorderStyle = BorderStyle.None, .BackColor = Color.Transparent, .TabStop = False,
            .Anchor = AnchorStyles.Left, .Margin = New Padding(3, 0, 7, 0), .AccessibleRole = AccessibleRole.Graphic
        }
        Me._providerGroup = New FlowLayoutPanel With {
            .Name = "_providerGroup", .AutoSize = True, .AutoSizeMode = AutoSizeMode.GrowAndShrink,
            .WrapContents = False, .FlowDirection = FlowDirection.LeftToRight,
            .Anchor = AnchorStyles.Left, .Margin = Padding.Empty, .Padding = Padding.Empty,
            .BackColor = DarkTheme.Window, .TabStop = False
        }
        Me._providerButton = New DarkButton()
        Me._providerButton.Name = "_providerButton"
        Me._providerButton.Text = "&Mode: ChatGPT"
        Me._providerButton.Glyph = ButtonGlyph.Expand
        Me._providerButton.TextImageRelation = TextImageRelation.TextBeforeImage
        Me._providerButton.AccessibleRole = AccessibleRole.ButtonDropDown
        Me._providerButton.Padding = New Padding(8, 0, 8, 0)
        Me._providerButton.Margin = New Padding(3)
        Me._source = New DarkTextBox()
        Me._source.MaxLength = 0
        Me._source.Anchor = AnchorStyles.Left Or AnchorStyles.Right
        Me._source.AutoSize = True
        Me._source.AccessibleName = "Source folder"
        Me._source.Name = "_source"
        Me._output = New DarkTextBox()
        Me._output.MaxLength = 0
        Me._output.Anchor = AnchorStyles.Left Or AnchorStyles.Right
        Me._output.AutoSize = True
        Me._output.AccessibleName = "Output folder"
        Me._output.Name = "_output"
        Me._promptFrame = New DarkTable()
        Me._promptFrame.Name = "_promptFrame"
        Me._promptFrame.Dock = DockStyle.Fill
        Me._promptFrame.ShowBorder = False
        Me._promptFrame.Padding = Padding.Empty
        Me._promptFrame.Margin = New Padding(3)
        Me._promptFrame.ColumnCount = 1
        Me._promptFrame.RowCount = 1
        Me._promptFrame.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100))
        Me._promptFrame.RowStyles.Add(New RowStyle(SizeType.Percent, 100))
        Me._prompt = New DarkTextBox()
        Me._prompt.BorderStyle = BorderStyle.None
        Me._prompt.Margin = Padding.Empty
        Me._prompt.MaxLength = 0
        Me._prompt.Multiline = True
        Me._prompt.ScrollBars = ScrollBars.Both
        Me._prompt.WordWrap = True
        Me._prompt.Dock = DockStyle.Fill
        Me._prompt.AcceptsReturn = True
        Me._prompt.AcceptsTab = False
        Me._prompt.AccessibleName = "Prompt template"
        Me._prompt.Name = "_prompt"
        Me._promptTabs = New DarkTabControl()
        Me._promptTabs.Name = "_promptTabs"
        Me._promptTabs.Dock = DockStyle.Fill
        Me._promptTabs.Padding = New Point(7, 4)
        Me._promptTabs.Margin = Padding.Empty
        Me._promptTabs.ShowPageBorder = False
        Me._mainPromptTab = New DarkTabPage()
        Me._mainPromptTab.Name = "_mainPromptTab"
        Me._mainPromptTab.Text = "Prompt template"
        Me._mainPromptTab.Padding = New Padding(5)
        Me._mainPromptFrame = New DarkTable()
        Me._mainPromptFrame.Name = "_mainPromptFrame"
        Me._mainPromptFrame.Dock = DockStyle.Fill
        Me._mainPromptFrame.ShowBorder = True
        Me._mainPromptFrame.Padding = New Padding(1)
        Me._mainPromptFrame.Margin = Padding.Empty
        Me._mainPromptFrame.ColumnCount = 1
        Me._mainPromptFrame.RowCount = 1
        Me._mainPromptFrame.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100))
        Me._mainPromptFrame.RowStyles.Add(New RowStyle(SizeType.Percent, 100))
        Me._followUpTab = New DarkTabPage()
        Me._followUpTab.Name = "_followUpTab"
        Me._followUpTab.Text = "Rejection follow-up"
        Me._followUpTab.Padding = New Padding(5)
        Me._followUpLayout = New DarkTable()
        Me._followUpLayout.Name = "_followUpLayout"
        Me._followUpLayout.Dock = DockStyle.Fill
        Me._followUpLayout.ColumnCount = 1
        Me._followUpLayout.RowCount = 3
        Me._followUpLayout.Margin = Padding.Empty
        Me._followUpLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100))
        Me._followUpLayout.RowStyles.Add(New RowStyle(SizeType.AutoSize))
        Me._followUpLayout.RowStyles.Add(New RowStyle(SizeType.AutoSize))
        Me._followUpLayout.RowStyles.Add(New RowStyle(SizeType.Percent, 100))
        Me._enableFollowUpDraft = New DarkCheckBox()
        Me._enableFollowUpDraft.Name = "_enableFollowUpDraft"
        Me._enableFollowUpDraft.Text = "Send this follow-up automatically (once) after a rejection, in the same conversation"
        Me._enableFollowUpDraft.Dock = DockStyle.Fill
        Me._enableFollowUpDraft.AutoSize = True
        Me._enableFollowUpDraft.Margin = New Padding(0, 0, 0, 6)
        Me._followUpReattachImage = New DarkCheckBox()
        Me._followUpReattachImage.Name = "_followUpReattachImage"
        Me._followUpReattachImage.Text = "Reattach the original image to the follow-up message"
        Me._followUpReattachImage.Dock = DockStyle.Fill
        Me._followUpReattachImage.AutoSize = True
        Me._followUpReattachImage.Margin = New Padding(0, 0, 0, 6)
        Me._followUpReattachImage.Enabled = False
        Me._followUpFrame = New DarkTable()
        Me._followUpFrame.Name = "_followUpFrame"
        Me._followUpFrame.Dock = DockStyle.Fill
        Me._followUpFrame.ShowBorder = True
        Me._followUpFrame.Padding = New Padding(1)
        Me._followUpFrame.Margin = Padding.Empty
        Me._followUpFrame.ColumnCount = 1
        Me._followUpFrame.RowCount = 1
        Me._followUpFrame.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100))
        Me._followUpFrame.RowStyles.Add(New RowStyle(SizeType.Percent, 100))
        Me._manualFollowUpDraft = New DarkTextBox()
        Me._manualFollowUpDraft.Name = "_manualFollowUpDraft"
        Me._manualFollowUpDraft.AccessibleName = "Automatic follow-up prompt (sent once after a rejection)"
        Me._manualFollowUpDraft.BorderStyle = BorderStyle.None
        Me._manualFollowUpDraft.Margin = Padding.Empty
        Me._manualFollowUpDraft.MaxLength = 0
        Me._manualFollowUpDraft.Multiline = True
        Me._manualFollowUpDraft.ScrollBars = ScrollBars.Both
        Me._manualFollowUpDraft.WordWrap = True
        Me._manualFollowUpDraft.AcceptsReturn = True
        Me._manualFollowUpDraft.AcceptsTab = False
        Me._manualFollowUpDraft.Dock = DockStyle.Fill
        Me._manualFollowUpDraft.Enabled = False
        Me._autoDownload = New DarkCheckBox()
        Me._autoDownload.Text = "Automatically download generated AI images"
        Me._autoDownload.AutoSize = True
        Me._autoDownload.Name = "_autoDownload"
        Me._preventSystemSleep = New DarkCheckBox()
        Me._preventSystemSleep.Text = "Prevent system sleep"
        Me._preventSystemSleep.AutoSize = True
        Me._preventSystemSleep.Anchor = AnchorStyles.Left
        Me._preventSystemSleep.Name = "_preventSystemSleep"
        Me._processed = New DarkTextBox()
        Me._processed.MaxLength = 0
        Me._processed.Anchor = AnchorStyles.Left Or AnchorStyles.Right
        Me._processed.AutoSize = True
        Me._processed.AccessibleName = "Move source images to folder"
        Me._processed.Name = "_processed"
        Me._processed.Enabled = False
        Me._processedBrowse = New DarkButton()
        Me._processedBrowse.Text = "Bro&wse…"
        Me._processedBrowse.Glyph = ButtonGlyph.Folder
        Me._processedBrowse.Padding = New Padding(8, 0, 8, 0)
        Me._processedBrowse.Margin = New Padding(3, 1, 3, 1)
        Me._processedBrowse.Dock = DockStyle.Fill
        Me._processedBrowse.Name = "_processedBrowse"
        Me._processedBrowse.Enabled = False
        Me._moveOriginals = New DarkCheckBox()
        Me._moveOriginals.Text = "Move on success"
        Me._moveOriginals.AccessibleDescription = "Move source images to the configured destination folder after a successful download."
        Me._moveOriginals.AutoSize = True
        Me._moveOriginals.Anchor = AnchorStyles.Left
        Me._moveOriginals.Margin = New Padding(3, 1, 3, 1)
        Me._moveOriginals.Name = "_moveOriginals"
        Me._includeSubdirectories = New DarkCheckBox()
        Me._includeSubdirectories.Text = "Include subfolders"
        Me._includeSubdirectories.AutoSize = True
        Me._includeSubdirectories.Anchor = AnchorStyles.Left
        Me._includeSubdirectories.Margin = New Padding(3, 1, 3, 1)
        Me._includeSubdirectories.Name = "_includeSubdirectories"
        Me._toggleSetup = New DarkButton()
        Me._toggleSetup.Text = "Hide setu&p"
        Me._toggleSetup.Glyph = ButtonGlyph.Collapse
        Me._toggleSetup.Padding = New Padding(8, 0, 8, 0)
        Me._toggleSetup.Margin = New Padding(3)
        Me._toggleSetup.Name = "_toggleSetup"
        Me._toggleLog = New DarkButton()
        Me._toggleLog.Text = "Hide &log"
        Me._toggleLog.Glyph = ButtonGlyph.HideLog
        Me._toggleLog.Padding = New Padding(8, 0, 8, 0)
        Me._toggleLog.Margin = New Padding(3)
        Me._toggleLog.Name = "_toggleLog"
        Me._preview = New DarkPictureBox()
        Me._preview.Dock = DockStyle.Fill
        Me._preview.SizeMode = PictureBoxSizeMode.Zoom
        Me._preview.Name = "_preview"
        Me._fileLabel = New Label()
        Me._fileLabel.Dock = DockStyle.Fill
        Me._fileLabel.AutoEllipsis = True
        Me._fileLabel.Text = "No image selected"
        Me._fileLabel.TextAlign = ContentAlignment.MiddleLeft
        Me._fileLabel.Name = "_fileLabel"
        Me._status = New Label()
        Me._status.Dock = DockStyle.Fill
        Me._status.Text = "Ready"
        Me._status.AutoEllipsis = True
        Me._status.TextAlign = ContentAlignment.MiddleLeft
        Me._status.Name = "_status"
        Me._stats = New Label()
        Me._stats.Dock = DockStyle.Fill
        Me._stats.TextAlign = ContentAlignment.MiddleLeft
        Me._stats.AutoEllipsis = True
        Me._stats.Name = "_stats"
        Me._historyStats = New Label With {.Name = "_historyStats", .Dock = DockStyle.Fill,
            .TextAlign = ContentAlignment.MiddleLeft, .AutoEllipsis = True, .TabStop = False}
        Me._progress = New DarkProgressBar()
        Me._progress.Dock = DockStyle.Fill
        Me._progress.Maximum = 1
        Me._progress.Name = "_progress"
        Me._logFrame = New DarkTable()
        Me._logFrame.Name = "_logFrame"
        Me._logFrame.Dock = DockStyle.Fill
        Me._logFrame.ShowBorder = True
        Me._logFrame.Padding = New Padding(1)
        Me._logFrame.Margin = New Padding(3)
        Me._logFrame.ColumnCount = 1
        Me._logFrame.RowCount = 1
        Me._logFrame.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100))
        Me._logFrame.RowStyles.Add(New RowStyle(SizeType.Percent, 100))
        Me._log = New DarkRichTextBox()
        Me._log.Margin = Padding.Empty
        Me._log.MaxLength = 0
        Me._log.Dock = DockStyle.Fill
        Me._log.ReadOnly = True
        Me._log.WordWrap = False
        Me._log.Font = New Font("Consolas", 9.0F)
        Me._log.Name = "_log"
        Me._gridFrame = New DarkTable()
        Me._gridFrame.Name = "_gridFrame"
        Me._gridFrame.Dock = DockStyle.Fill
        Me._gridFrame.ShowBorder = True
        Me._gridFrame.Padding = New Padding(1)
        Me._gridFrame.Margin = New Padding(3)
        Me._gridFrame.ColumnCount = 1
        Me._gridFrame.RowCount = 1
        Me._gridFrame.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100))
        Me._gridFrame.RowStyles.Add(New RowStyle(SizeType.Percent, 100))
        Me._grid = New DarkDataGridView()
        Me._grid.Margin = Padding.Empty
        Me._grid.Dock = DockStyle.Fill
        Me._grid.ReadOnly = True
        Me._grid.StandardTab = True
        Me._grid.AllowUserToAddRows = False
        Me._grid.AllowUserToDeleteRows = False
        Me._grid.AutoGenerateColumns = False
        Me._grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect
        Me._grid.MultiSelect = True
        Me._grid.RowHeadersVisible = False
        Me._grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None
        Me._grid.AllowUserToResizeRows = False
        Me._grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing
        Me._grid.Name = "_grid"
        Me._properties = New DarkPropertyGrid()
        Me._properties.Dock = DockStyle.Fill
        Me._properties.HelpVisible = True
        Me._properties.ToolbarVisible = True
        Me._properties.Name = "_properties"
        Me._start = New DarkButton()
        Me._start.Text = "S&tart queue"
        Me._start.Glyph = ButtonGlyph.Play
        Me._start.AccentColor = DarkTheme.Green
        Me._start.Padding = New Padding(8, 0, 8, 0)
        Me._start.Margin = New Padding(3)
        Me._start.Name = "_start"
        Me._stop = New DarkButton()
        Me._stop.Text = "St&op"
        Me._stop.Glyph = ButtonGlyph.StopSquare
        Me._stop.AccentColor = Color.IndianRed
        Me._stop.Padding = New Padding(8, 0, 8, 0)
        Me._stop.Margin = New Padding(3)
        Me._stop.Enabled = False
        Me._stop.Name = "_stop"
        Me._chrome = New DarkButton()
        Me._chrome.Text = "Open &Chrome"
        Me._chrome.Glyph = ButtonGlyph.Browser
        Me._chrome.Padding = New Padding(8, 0, 8, 0)
        Me._chrome.Margin = New Padding(3)
        Me._chrome.Name = "_chrome"
        Me._signIn = New DarkButton()
        Me._signIn.Text = "&Sign in"
        Me._signIn.Glyph = ButtonGlyph.SignIn
        Me._signIn.AccentColor = DarkTheme.Blue
        Me._signIn.Padding = New Padding(8, 0, 8, 0)
        Me._signIn.Margin = New Padding(3)
        Me._signIn.Name = "_signIn"
        Me._codegen = New DarkButton()
        Me._codegen.Text = "Code&gen…"
        Me._codegen.Glyph = ButtonGlyph.Code
        Me._codegen.Padding = New Padding(8, 0, 8, 0)
        Me._codegen.Margin = New Padding(3)
        Me._codegen.Name = "_codegen"
        Me._closeChrome = New DarkButton()
        Me._closeChrome.Text = "Close C&hrome"
        Me._closeChrome.Glyph = ButtonGlyph.Close
        Me._closeChrome.AccentColor = Color.IndianRed
        Me._closeChrome.Padding = New Padding(8, 0, 8, 0)
        Me._closeChrome.Margin = New Padding(3)
        Me._closeChrome.Enabled = False
        Me._closeChrome.Name = "_closeChrome"
        Me._scan = New DarkButton()
        Me._scan.Text = "Sc&an folder"
        Me._scan.Glyph = ButtonGlyph.Search
        Me._scan.Padding = New Padding(8, 0, 8, 0)
        Me._scan.Margin = New Padding(3)
        Me._scan.Name = "_scan"
        Me._requeue = New DarkButton()
        Me._requeue.Text = "Re&queue selected"
        Me._requeue.Glyph = ButtonGlyph.Reset
        Me._requeue.AccentColor = DarkTheme.Blue
        Me._requeue.Padding = New Padding(8, 0, 8, 0)
        Me._requeue.Margin = New Padding(3)
        Me._requeue.Name = "_requeue"
        Me._markDone = New DarkButton()
        Me._markDone.Text = "Mar&k completed"
        Me._markDone.Glyph = ButtonGlyph.Accept
        Me._markDone.AccentColor = DarkTheme.Green
        Me._markDone.Padding = New Padding(8, 0, 8, 0)
        Me._markDone.Margin = New Padding(3)
        Me._markDone.Name = "_markDone"
        Me._markRejected = New DarkButton()
        Me._markRejected.Text = "Mark re&jected"
        Me._markRejected.Glyph = ButtonGlyph.Reject
        Me._markRejected.AccentColor = Color.IndianRed
        Me._markRejected.Padding = New Padding(8, 0, 8, 0)
        Me._markRejected.Margin = New Padding(3)
        Me._markRejected.Name = "_markRejected"
        Me._resetHistory = New DarkButton()
        Me._resetHistory.Text = "Reset data&base…"
        Me._resetHistory.Glyph = ButtonGlyph.Database
        Me._resetHistory.AccentColor = DarkTheme.Amber
        Me._resetHistory.Padding = New Padding(8, 0, 8, 0)
        Me._resetHistory.Margin = New Padding(3)
        Me._resetHistory.Name = "_resetHistory"
        Me._openChat = New DarkButton()
        Me._openChat.Text = "Open co&nversation in browser"
        Me._openChat.Glyph = ButtonGlyph.Conversation
        Me._openChat.Padding = New Padding(8, 0, 8, 0)
        Me._openChat.Margin = New Padding(3)
        Me._openChat.Name = "_openChat"
        Me._resetSettings = New DarkButton()
        Me._resetSettings.Name = "_resetSettings"
        Me._resetSettings.Text = "Restore defa&ults"
        Me._resetSettings.Glyph = ButtonGlyph.Reset
        Me._resetSettings.Padding = New Padding(8, 0, 8, 0)
        Me._resetSettings.Margin = New Padding(3)
        Me._saveSettings = New DarkButton()
        Me._saveSettings.Text = "Sa&ve settings"
        Me._saveSettings.Glyph = ButtonGlyph.Save
        Me._saveSettings.Padding = New Padding(8, 0, 8, 0)
        Me._saveSettings.Margin = New Padding(3)
        Me._saveSettings.Name = "_saveSettings"
        Me._openData = New DarkButton()
        Me._openData.Text = "Data &folder"
        Me._openData.Glyph = ButtonGlyph.Database
        Me._openData.Padding = New Padding(8, 0, 8, 0)
        Me._openData.Margin = New Padding(3)
        Me._openData.Name = "_openData"
        Me._sourceBrowse = New DarkButton()
        Me._sourceBrowse.Text = "&Browse…"
        Me._sourceBrowse.Glyph = ButtonGlyph.Folder
        Me._sourceBrowse.Padding = New Padding(8, 0, 8, 0)
        Me._sourceBrowse.Margin = New Padding(3, 1, 3, 1)
        Me._sourceBrowse.Dock = DockStyle.Fill
        Me._sourceBrowse.Name = "_sourceBrowse"
        Me._outputBrowse = New DarkButton()
        Me._outputBrowse.Text = "B&rowse…"
        Me._outputBrowse.Glyph = ButtonGlyph.Folder
        Me._outputBrowse.Padding = New Padding(8, 0, 8, 0)
        Me._outputBrowse.Margin = New Padding(3, 1, 3, 1)
        Me._outputBrowse.Dock = DockStyle.Fill
        Me._outputBrowse.Name = "_outputBrowse"
        Me._openOutput = New DarkButton()
        Me._openOutput.Text = "Open &downloads"
        Me._openOutput.Glyph = ButtonGlyph.Download
        Me._openOutput.Padding = New Padding(8, 0, 8, 0)
        Me._openOutput.Margin = New Padding(3, 1, 3, 1)
        Me._openOutput.Anchor = AnchorStyles.Left
        Me._openOutput.Name = "_openOutput"
        Me._chromePath = New DarkTextBox()
        Me._chromePath.MaxLength = 0
        Me._chromePath.Anchor = AnchorStyles.Left Or AnchorStyles.Right
        Me._chromePath.AutoSize = True
        Me._chromePath.AccessibleName = "Chrome executable"
        Me._chromePath.Name = "_chromePath"
        Me._chromeBrowse = New DarkButton()
        Me._chromeBrowse.Text = "Brows&e…"
        Me._chromeBrowse.Glyph = ButtonGlyph.Folder
        Me._chromeBrowse.Padding = New Padding(8, 0, 8, 0)
        Me._chromeBrowse.Margin = New Padding(3, 1, 3, 1)
        Me._chromeBrowse.Dock = DockStyle.Fill
        Me._chromeBrowse.Name = "_chromeBrowse"
        Me._rootLayout = New DarkTable()
        Me._rootLayout.Dock = DockStyle.Fill
        Me._rootLayout.ColumnCount = 1
        Me._rootLayout.RowCount = 5
        Me._rootLayout.Padding = New Padding(12)
        Me._rootLayout.Name = "_rootLayout"
        Me._pathsPanel = New DarkTable()
        Me._pathsPanel.Dock = DockStyle.Fill
        Me._pathsPanel.AutoSize = True
        Me._pathsPanel.AutoSizeMode = AutoSizeMode.GrowAndShrink
        Me._pathsPanel.ColumnCount = 4
        Me._pathsPanel.RowCount = 4
        Me._pathsPanel.Name = "_pathsPanel"
        Me._pathsPanel.BackColor = DarkTheme.Window
        Me._pathsPanel.ShowBorder = True
        Me._pathsPanel.Padding = New Padding(6)
        Me._pathsPanel.Margin = New Padding(0, 0, 0, 5)
        Me.lbl4 = New Label()
        Me.lbl4.Text = "Move source images to folder"
        Me.lbl4.Dock = DockStyle.Fill
        Me.lbl4.TextAlign = ContentAlignment.MiddleLeft
        Me.lbl4.AutoSize = True
        Me.lbl4.Padding = Padding.Empty
        Me.lbl4.Margin = New Padding(3, 1, 3, 1)
        Me.lbl4.TabStop = False
        Me.lbl4.Name = "lbl4"
        Me.lbl2 = New Label()
        Me.lbl2.Text = "Chrome executable"
        Me.lbl2.Dock = DockStyle.Fill
        Me.lbl2.TextAlign = ContentAlignment.MiddleLeft
        Me.lbl2.AutoSize = True
        Me.lbl2.Padding = Padding.Empty
        Me.lbl2.Margin = New Padding(3, 1, 3, 1)
        Me.lbl2.TabStop = False
        Me.lbl2.Name = "lbl2"
        Me.lbl0 = New Label()
        Me.lbl0.Text = "Source folder"
        Me.lbl0.Dock = DockStyle.Fill
        Me.lbl0.TextAlign = ContentAlignment.MiddleLeft
        Me.lbl0.AutoSize = True
        Me.lbl0.Padding = Padding.Empty
        Me.lbl0.Margin = New Padding(3, 1, 3, 1)
        Me.lbl0.TabStop = False
        Me.lbl0.Name = "lbl0"
        Me.lbl1 = New Label()
        Me.lbl1.Text = "Output folder"
        Me.lbl1.Dock = DockStyle.Fill
        Me.lbl1.TextAlign = ContentAlignment.MiddleLeft
        Me.lbl1.AutoSize = True
        Me.lbl1.Padding = Padding.Empty
        Me.lbl1.Margin = New Padding(3, 1, 3, 1)
        Me.lbl1.TabStop = False
        Me.lbl1.Name = "lbl1"
        Me.browserActions = New DarkFlow()
        Me.browserActions.Dock = DockStyle.Fill
        Me.browserActions.AutoSize = True
        Me.browserActions.AutoSizeMode = AutoSizeMode.GrowAndShrink
        Me.browserActions.WrapContents = True
        Me.browserActions.Padding = New Padding(0)
        Me.browserActions.FlowDirection = FlowDirection.LeftToRight
        Me.browserActions.Name = "browserActions"
        Me.browserActions.BackColor = DarkTheme.Window
        Me.browserActions.ShowBorder = True
        Me.browserActions.Padding = New Padding(6)
        Me.browserActions.Margin = New Padding(0, 0, 0, 5)
        Me.displayActions = New DarkFlow()
        Me.displayActions.Dock = DockStyle.Fill
        Me.displayActions.AutoSize = False
        Me.displayActions.WrapContents = False
        Me.displayActions.Padding = New Padding(0)
        Me.displayActions.FlowDirection = FlowDirection.LeftToRight
        Me.displayActions.Name = "displayActions"
        Me.displayActions.BackColor = DarkTheme.Window
        Me.displayActions.ShowBorder = True
        Me.displayActions.Padding = New Padding(6)
        Me.displayActions.Margin = New Padding(0, 0, 0, 5)
        Me.tabs = New DarkTabControl()
        Me.tabs.Dock = DockStyle.Fill
        Me.tabs.Name = "tabs"
        Me.queueTab = New DarkTabPage()
        Me.queueTab.Text = "Processing"
        Me.queueTab.Padding = Padding.Empty
        Me.queueTab.Name = "queueTab"
        Me.historyTab = New DarkTabPage()
        Me.historyTab.Text = "History"
        Me.historyTab.Padding = Padding.Empty
        Me.historyTab.Name = "historyTab"
        Me.settingsTab = New DarkTabPage()
        Me.settingsTab.Text = "ChatGPT settings"
        Me.settingsTab.Padding = Padding.Empty
        Me.settingsTab.Name = "settingsTab"
        Me._queueLayout = New DarkReviewLayout()
        Me._queueLayout.Dock = DockStyle.Fill
        Me._queueLayout.ColumnCount = 3
        Me._queueLayout.RowCount = 6
        Me._queueLayout.Name = "_queueLayout"
        Me._queueLayout.BackColor = DarkTheme.Window
        Me._queueLayout.ShowBorder = False
        Me._queueLayout.Padding = New Padding(4)
        Me._queueLayout.Margin = Padding.Empty
        Me._promptCaption = New Label()
        Me._promptCaption.Text = "Prompts"
        Me._promptCaption.Dock = DockStyle.Fill
        Me._promptCaption.TextAlign = ContentAlignment.MiddleLeft
        Me._promptCaption.AutoSize = True
        Me._promptCaption.Padding = New Padding(0, 4, 0, 4)
        Me._promptCaption.TabStop = False
        Me._promptCaption.Name = "_promptCaption"
        Me._logCaption = New Label()
        Me._logCaption.Text = "Activity Log"
        Me._logCaption.Dock = DockStyle.Fill
        Me._logCaption.TextAlign = ContentAlignment.MiddleLeft
        Me._logCaption.AutoSize = True
        Me._logCaption.Padding = New Padding(0, 4, 0, 4)
        Me._logCaption.TabStop = False
        Me._logCaption.Name = "_logCaption"
        Me._logActions = New DarkFlow With {.Name = "_logActions", .WrapContents = False, .Anchor = AnchorStyles.Right, .TabStop = False}
        Me._logAutoScroll = New DarkCheckBox With {.Name = "_logAutoScroll", .Text = "Auto-scroll", .Checked = True, .Anchor = AnchorStyles.Left, .Margin = New Padding(3, 1, 8, 1)}
        Me._clearLog = New DarkButton()
        Me._clearLog.Name = "_clearLog"
        Me._clearLog.Text = "Clear log"
        Me._clearLog.Glyph = ButtonGlyph.ClearLog
        Me._clearLog.Anchor = AnchorStyles.Right
        Me._clearLog.Padding = New Padding(8, 0, 8, 0)
        Me._clearLog.Margin = New Padding(3, 1, 3, 1)
        Me.historyLayout = New DarkTable()
        Me.historyLayout.Dock = DockStyle.Fill
        Me.historyLayout.ColumnCount = 1
        Me.historyLayout.RowCount = 3
        Me.historyLayout.Name = "historyLayout"
        Me.historyLayout.BackColor = DarkTheme.Window
        Me.historyLayout.ShowBorder = False
        Me.historyLayout.Padding = New Padding(4)
        Me.historyLayout.Margin = Padding.Empty
        Me.historyActions = New DarkFlow()
        Me.historyActions.Dock = DockStyle.Fill
        Me.historyActions.AutoSize = True
        Me.historyActions.AutoSizeMode = AutoSizeMode.GrowAndShrink
        Me.historyActions.WrapContents = True
        Me.historyActions.Padding = New Padding(0)
        Me.historyActions.FlowDirection = FlowDirection.LeftToRight
        Me.historyActions.Name = "historyActions"
        Me.historyActions.BackColor = DarkTheme.Window
        Me.historyActions.ShowBorder = False
        Me.historyActions.Padding = New Padding(0)
        Me.historyActions.Margin = Padding.Empty
        Me.colIndex = New DataGridViewTextBoxColumn()
        Me.colIndex.Name = "HistoryIndex"
        Me.colIndex.HeaderText = "Index"
        Me.colIndex.DataPropertyName = "HistoryIndex"
        Me.colIndex.ValueType = GetType(Integer)
        Me.colIndex.Width = 65
        Me.colIndex.SortMode = DataGridViewColumnSortMode.Programmatic
        Me.colIndex.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight
        Me.colFileName = New DataGridViewTextBoxColumn()
        Me.colFileName.Name = "FileName"
        Me.colFileName.HeaderText = "File"
        Me.colFileName.DataPropertyName = "FileName"
        Me.colFileName.Width = 210
        Me.colFileName.SortMode = DataGridViewColumnSortMode.Programmatic
        Me.colStatus = New DataGridViewTextBoxColumn()
        Me.colStatus.Name = "Status"
        Me.colStatus.HeaderText = "Status"
        Me.colStatus.DataPropertyName = "Status"
        Me.colStatus.Width = 115
        Me.colStatus.SortMode = DataGridViewColumnSortMode.Programmatic
        Me.colAttempts = New DataGridViewTextBoxColumn()
        Me.colAttempts.Name = "Attempts"
        Me.colAttempts.HeaderText = "Attempts"
        Me.colAttempts.DataPropertyName = "Attempts"
        Me.colAttempts.Width = 75
        Me.colAttempts.SortMode = DataGridViewColumnSortMode.Programmatic
        Me.colUpdated = New DataGridViewTextBoxColumn()
        Me.colUpdated.Name = "Updated"
        Me.colUpdated.HeaderText = "Updated"
        Me.colUpdated.DataPropertyName = "Updated"
        Me.colUpdated.Width = 165
        Me.colUpdated.SortMode = DataGridViewColumnSortMode.Programmatic
        Me.colDetail = New DataGridViewTextBoxColumn()
        Me.colDetail.Name = "Detail"
        Me.colDetail.HeaderText = "Details"
        Me.colDetail.DataPropertyName = "Detail"
        Me.colDetail.Width = 320
        Me.colDetail.SortMode = DataGridViewColumnSortMode.Programmatic
        Me.colConversationUrl = New DataGridViewTextBoxColumn()
        Me.colConversationUrl.Name = "ConversationUrl"
        Me.colConversationUrl.HeaderText = "Conversation URL"
        Me.colConversationUrl.DataPropertyName = "ConversationUrl"
        Me.colConversationUrl.Width = 250
        Me.colConversationUrl.SortMode = DataGridViewColumnSortMode.Programmatic
        Me.colDownloadPath = New DataGridViewTextBoxColumn()
        Me.colDownloadPath.Name = "DownloadPath"
        Me.colDownloadPath.HeaderText = "Downloaded file"
        Me.colDownloadPath.DataPropertyName = "DownloadPath"
        Me.colDownloadPath.Width = 240
        Me.colDownloadPath.SortMode = DataGridViewColumnSortMode.Programmatic
        Me.colFilePath = New DataGridViewTextBoxColumn()
        Me.colFilePath.Name = "FilePath"
        Me.colFilePath.HeaderText = "Original path"
        Me.colFilePath.DataPropertyName = "FilePath"
        Me.colFilePath.Width = 300
        Me.colFilePath.SortMode = DataGridViewColumnSortMode.Programmatic
        Me.colContentHash = New DataGridViewTextBoxColumn()
        Me.colContentHash.Name = "ContentHash"
        Me.colContentHash.HeaderText = "Content hash"
        Me.colContentHash.DataPropertyName = "ContentHash"
        Me.colContentHash.Width = 270
        Me.colContentHash.SortMode = DataGridViewColumnSortMode.Programmatic
        Me.settingsLayout = New DarkTable()
        Me.settingsLayout.Dock = DockStyle.Fill
        Me.settingsLayout.ColumnCount = 1
        Me.settingsLayout.RowCount = 3
        Me.settingsLayout.Name = "settingsLayout"
        Me.settingsLayout.BackColor = DarkTheme.Window
        Me.settingsLayout.ShowBorder = False
        Me.settingsLayout.Padding = New Padding(4)
        Me.settingsLayout.Margin = Padding.Empty
        Me.note = New Label()
        Me.note.Dock = DockStyle.Top
        Me.note.AutoSize = True
        Me.note.MaximumSize = New Size(1050, 0)
        Me.note.Text = "Chatbot selectors and processing timeouts. Use Codegen to record missing selectors."
        Me.note.Name = "note"
        Me.settingsActions = New DarkFlow()
        Me.settingsActions.Dock = DockStyle.Fill
        Me.settingsActions.AutoSize = True
        Me.settingsActions.AutoSizeMode = AutoSizeMode.GrowAndShrink
        Me.settingsActions.WrapContents = True
        Me.settingsActions.Padding = New Padding(0)
        Me.settingsActions.FlowDirection = FlowDirection.LeftToRight
        Me.settingsActions.Name = "settingsActions"
        Me.settingsActions.BackColor = DarkTheme.Window
        Me.settingsActions.ShowBorder = False
        Me.settingsActions.Padding = New Padding(0)
        Me.settingsActions.Margin = Padding.Empty
        Me.previewMenu = New DarkContextMenu(Me.components)
        Me.previewMenu.Name = "previewMenu"
        Me.previewEdit = New DarkMenuItem()
        Me.previewEdit.Name = "previewEdit"
        Me.previewEdit.Text = "&Open image in default editor"
        Me.previewEdit.Glyph = ButtonGlyph.Edit
        Me.previewMenu.Items.Add(Me.previewEdit)
        Me.previewExplorer = New DarkMenuItem()
        Me.previewExplorer.Name = "previewExplorer"
        Me.previewExplorer.Text = "Show image in File &Explorer"
        Me.previewExplorer.Glyph = ButtonGlyph.RevealFile
        Me.previewMenu.Items.Add(Me.previewExplorer)
        Me.previewViewHistory = New DarkMenuItem()
        Me.previewViewHistory.Name = "previewViewHistory"
        Me.previewViewHistory.Text = "&View in history"
        Me.previewViewHistory.Glyph = ButtonGlyph.ViewHistory
        Me.previewMenu.Items.Add(Me.previewViewHistory)
        Me.historyMenu = New DarkContextMenu(Me.components)
        Me.historyMenu.Name = "historyMenu"
        Me.originalEdit = New DarkMenuItem()
        Me.originalEdit.Name = "originalEdit"
        Me.originalEdit.Text = "Open &source image in default editor"
        Me.originalEdit.Glyph = ButtonGlyph.Edit
        Me.historyMenu.Items.Add(Me.originalEdit)
        Me.generatedEdit = New DarkMenuItem()
        Me.generatedEdit.Name = "generatedEdit"
        Me.generatedEdit.Text = "Open &downloaded image in default editor"
        Me.generatedEdit.Glyph = ButtonGlyph.Generated
        Me.historyMenu.Items.Add(Me.generatedEdit)
        Me.originalExplorer = New DarkMenuItem()
        Me.originalExplorer.Name = "originalExplorer"
        Me.originalExplorer.Text = "Show source image in File Explorer"
        Me.originalExplorer.Glyph = ButtonGlyph.RevealFile
        Me.historyMenu.Items.Add(Me.originalExplorer)
        Me.generatedExplorer = New DarkMenuItem()
        Me.generatedExplorer.Name = "generatedExplorer"
        Me.generatedExplorer.Text = "Show downloaded image in File Explorer"
        Me.generatedExplorer.Glyph = ButtonGlyph.RevealFile
        Me.historyMenu.Items.Add(Me.generatedExplorer)
        Me.openConversation = New DarkMenuItem()
        Me.openConversation.Name = "openConversation"
        Me.openConversation.Text = "Open &conversation in default browser"
        Me.openConversation.Glyph = ButtonGlyph.Conversation
        Me.historyMenu.Items.Add(Me.openConversation)
        Me.copyHistoryRows = New DarkMenuItem()
        Me.copyHistoryRows.Name = "copyHistoryRows"
        Me.copyHistoryRows.Text = "Copy selected &rows as CSV"
        Me.copyHistoryRows.Glyph = ButtonGlyph.Copy
        Me.historyMenu.Items.Add(Me.copyHistoryRows)
        Me.historyMenu.Items.Add(New ToolStripSeparator())
        Me.historyRequeue = New DarkMenuItem()
        Me.historyRequeue.Name = "historyRequeue"
        Me.historyRequeue.Text = "Re&queue selected"
        Me.historyRequeue.Glyph = ButtonGlyph.Reset
        Me.historyMarkDone = New DarkMenuItem()
        Me.historyMarkDone.Name = "historyMarkDone"
        Me.historyMarkDone.Text = "Mark &completed"
        Me.historyMarkDone.Glyph = ButtonGlyph.Accept
        Me.historyMarkRejected = New DarkMenuItem()
        Me.historyMarkRejected.Name = "historyMarkRejected"
        Me.historyMarkRejected.Text = "Mark re&jected"
        Me.historyMarkRejected.Glyph = ButtonGlyph.Reject
        Me.historyMenu.Items.AddRange(New ToolStripItem() {Me.historyRequeue, Me.historyMarkDone, Me.historyMarkRejected})
        Me.historyDelete = New DarkMenuItem()
        Me.historyDelete.Name = "historyDelete"
        Me.historyDelete.Text = "Delete selected history records"
        Me.historyDelete.ShortcutKeyDisplayString = "Del"
        Me.historyDelete.Glyph = ButtonGlyph.ClearLog
        Me.historyMenu.Items.Add(Me.historyDelete)
        Me.historyPreviewMenu = New DarkContextMenu(Me.components)
        Me.historyPreviewMenu.Name = "historyPreviewMenu"
        Me.historyPreviewEdit = New DarkMenuItem()
        Me.historyPreviewEdit.Name = "historyPreviewEdit"
        Me.historyPreviewEdit.Text = "&Open image in default editor"
        Me.historyPreviewEdit.Glyph = ButtonGlyph.Edit
        Me.historyPreviewExplorer = New DarkMenuItem()
        Me.historyPreviewExplorer.Name = "historyPreviewExplorer"
        Me.historyPreviewExplorer.Text = "Show image in File &Explorer"
        Me.historyPreviewExplorer.Glyph = ButtonGlyph.RevealFile
        Me.historyPreviewMenu.Items.AddRange(New ToolStripItem() {Me.historyPreviewEdit, Me.historyPreviewExplorer})
        Me._rootLayout.SuspendLayout()
        Me._pathsPanel.SuspendLayout()
        Me.browserActions.SuspendLayout()
        Me.displayActions.SuspendLayout()
        Me.tabs.SuspendLayout()
        Me.queueTab.SuspendLayout()
        Me.historyTab.SuspendLayout()
        Me.settingsTab.SuspendLayout()
        Me._queueLayout.SuspendLayout()
        Me.historyLayout.SuspendLayout()
        Me.historyActions.SuspendLayout()
        Me.settingsLayout.SuspendLayout()
        Me.settingsActions.SuspendLayout()
        CType(Me._grid, ISupportInitialize).BeginInit()
        CType(Me._preview, ISupportInitialize).BeginInit()
        Me._rootLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100))
        Me._rootLayout.RowStyles.Add(New RowStyle(SizeType.AutoSize))
        Me._rootLayout.RowStyles.Add(New RowStyle(SizeType.AutoSize))
        Me._rootLayout.RowStyles.Add(New RowStyle(SizeType.AutoSize))
        Me._rootLayout.RowStyles.Add(New RowStyle(SizeType.Percent, 100))
        Me._rootLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 26))
        Me.Controls.Add(Me._rootLayout)
        Me._pathsPanel.ColumnStyles.Add(New ColumnStyle(SizeType.AutoSize))
        Me._pathsPanel.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100))
        Me._pathsPanel.ColumnStyles.Add(New ColumnStyle(SizeType.AutoSize))
        Me._pathsPanel.ColumnStyles.Add(New ColumnStyle(SizeType.AutoSize))
        Me._pathsPanel.RowStyles.Add(New RowStyle(SizeType.AutoSize))
        Me._pathsPanel.RowStyles.Add(New RowStyle(SizeType.AutoSize))
        Me._pathsPanel.RowStyles.Add(New RowStyle(SizeType.AutoSize))
        Me._pathsPanel.RowStyles.Add(New RowStyle(SizeType.AutoSize))
        Me._pathsPanel.Controls.Add(Me.lbl4, 0, 3)
        Me._processedFrame = New DarkTable()
        Me._processedFrame.Name = "_processedFrame"
        Me._processedFrame.ShowBorder = True
        Me._processedFrame.BackColor = DarkTheme.Field
        Me._processedFrame.Dock = DockStyle.Fill
        Me._processedFrame.AutoSize = True
        Me._processedFrame.AutoSizeMode = AutoSizeMode.GrowAndShrink
        Me._processedFrame.Margin = New Padding(3, 1, 3, 1)
        Me._processedFrame.Padding = New Padding(3, 2, 3, 2)
        Me._processedFrame.ColumnCount = 1
        Me._processedFrame.RowCount = 1
        Me._processedFrame.TabIndex = 12
        Me._processedFrame.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100))
        Me._processedFrame.RowStyles.Add(New RowStyle(SizeType.AutoSize))
        Me._processed.BorderStyle = BorderStyle.None
        Me._processed.Margin = Padding.Empty
        Me._processedFrame.Controls.Add(Me._processed, 0, 0)
        Me._pathsPanel.Controls.Add(Me._processedFrame, 1, 3)
        Me._pathsPanel.Controls.Add(Me._processedBrowse, 2, 3)
        Me._pathsPanel.Controls.Add(Me._moveOriginals, 3, 3)
        Me._pathsPanel.Controls.Add(Me.lbl2, 0, 0)
        Me._chromePathFrame = New DarkTable()
        Me._chromePathFrame.Name = "_chromePathFrame"
        Me._chromePathFrame.ShowBorder = True
        Me._chromePathFrame.BackColor = DarkTheme.Field
        Me._chromePathFrame.Dock = DockStyle.Fill
        Me._chromePathFrame.AutoSize = True
        Me._chromePathFrame.AutoSizeMode = AutoSizeMode.GrowAndShrink
        Me._chromePathFrame.Margin = New Padding(3, 1, 3, 1)
        Me._chromePathFrame.Padding = New Padding(3, 2, 3, 2)
        Me._chromePathFrame.ColumnCount = 1
        Me._chromePathFrame.RowCount = 1
        Me._chromePathFrame.TabIndex = 1
        Me._chromePathFrame.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100))
        Me._chromePathFrame.RowStyles.Add(New RowStyle(SizeType.AutoSize))
        Me._chromePath.BorderStyle = BorderStyle.None
        Me._chromePath.Margin = Padding.Empty
        Me._chromePathFrame.Controls.Add(Me._chromePath, 0, 0)
        Me._pathsPanel.Controls.Add(Me._chromePathFrame, 1, 0)
        Me._pathsPanel.Controls.Add(Me._chromeBrowse, 2, 0)
        Me._pathsPanel.Controls.Add(Me.lbl0, 0, 1)
        Me._sourceFrame = New DarkTable()
        Me._sourceFrame.Name = "_sourceFrame"
        Me._sourceFrame.ShowBorder = True
        Me._sourceFrame.BackColor = DarkTheme.Field
        Me._sourceFrame.Dock = DockStyle.Fill
        Me._sourceFrame.AutoSize = True
        Me._sourceFrame.AutoSizeMode = AutoSizeMode.GrowAndShrink
        Me._sourceFrame.Margin = New Padding(3, 1, 3, 1)
        Me._sourceFrame.Padding = New Padding(3, 2, 3, 2)
        Me._sourceFrame.ColumnCount = 1
        Me._sourceFrame.RowCount = 1
        Me._sourceFrame.TabIndex = 4
        Me._sourceFrame.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100))
        Me._sourceFrame.RowStyles.Add(New RowStyle(SizeType.AutoSize))
        Me._source.BorderStyle = BorderStyle.None
        Me._source.Margin = Padding.Empty
        Me._sourceFrame.Controls.Add(Me._source, 0, 0)
        Me._pathsPanel.Controls.Add(Me._sourceFrame, 1, 1)
        Me._pathsPanel.Controls.Add(Me._sourceBrowse, 2, 1)
        Me._pathsPanel.Controls.Add(Me._includeSubdirectories, 3, 1)
        Me._pathsPanel.Controls.Add(Me.lbl1, 0, 2)
        Me._outputFrame = New DarkTable()
        Me._outputFrame.Name = "_outputFrame"
        Me._outputFrame.ShowBorder = True
        Me._outputFrame.BackColor = DarkTheme.Field
        Me._outputFrame.Dock = DockStyle.Fill
        Me._outputFrame.AutoSize = True
        Me._outputFrame.AutoSizeMode = AutoSizeMode.GrowAndShrink
        Me._outputFrame.Margin = New Padding(3, 1, 3, 1)
        Me._outputFrame.Padding = New Padding(3, 2, 3, 2)
        Me._outputFrame.ColumnCount = 1
        Me._outputFrame.RowCount = 1
        Me._outputFrame.TabIndex = 8
        Me._outputFrame.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100))
        Me._outputFrame.RowStyles.Add(New RowStyle(SizeType.AutoSize))
        Me._output.BorderStyle = BorderStyle.None
        Me._output.Margin = Padding.Empty
        Me._outputFrame.Controls.Add(Me._output, 0, 0)
        Me._pathsPanel.Controls.Add(Me._outputFrame, 1, 2)
        Me._pathsPanel.Controls.Add(Me._outputBrowse, 2, 2)
        Me._pathsPanel.Controls.Add(Me._openOutput, 3, 2)
        Me._rootLayout.Controls.Add(Me._pathsPanel, 0, 0)
        Me.browserActions.Controls.AddRange(New Control() {Me._signIn, Me._chrome, Me._closeChrome, Me._codegen, Me._scan, Me._start, Me._stop})
        Me._rootLayout.Controls.Add(Me.browserActions, 0, 1)
        Me._autoDownload.Anchor = AnchorStyles.Left
        Me._providerGroup.Controls.AddRange(New Control() {Me._providerIcon, Me._providerButton})
        Me.displayActions.Controls.AddRange(New Control() {Me._providerGroup, Me._autoDownload, Me._preventSystemSleep, Me._toggleSetup, Me._toggleLog})
        Me._rootLayout.Controls.Add(Me.displayActions, 0, 2)
        Me._rootLayout.Controls.Add(Me.tabs, 0, 3)
        Me._rootLayout.Controls.Add(Me._status, 0, 4)
        Me.tabs.TabPages.AddRange(New TabPage() {Me.queueTab, Me.historyTab, Me.settingsTab})
        Me._queueLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 50))
        Me._queueLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 8))
        Me._queueLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 50))
        Me._queueLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 27))
        Me._queueLayout.RowStyles.Add(New RowStyle(SizeType.Percent, 100))
        Me._queueLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 24))
        Me._queueLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 8))
        Me._queueLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 32))
        Me._queueLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, MinimumLogHeight))
        Me.queueTab.Controls.Add(Me._queueLayout)
        Me._queueLayout.Controls.Add(Me._fileLabel, 0, 0)
        Me._queueLayout.Controls.Add(Me._promptCaption, 2, 0)
        Me._queueLayout.Controls.Add(Me._preview, 0, 1)
        Me._processingSplitter = New DarkLiveSplitter With {.Name = "_processingSplitter", .Dock = DockStyle.Fill,
            .GripOrientation = Orientation.Vertical, .AccessibleName = "Resize processing image preview and prompt editor"}
        Me._queueLayout.Controls.Add(Me._processingSplitter, 1, 0)
        Me._queueLayout.SetRowSpan(Me._processingSplitter, 2)
        Me._mainPromptFrame.Controls.Add(Me._prompt, 0, 0)
        Me._mainPromptTab.Controls.Add(Me._mainPromptFrame)
        Me._followUpFrame.Controls.Add(Me._manualFollowUpDraft, 0, 0)
        Me._followUpLayout.Controls.Add(Me._enableFollowUpDraft, 0, 0)
        Me._followUpLayout.Controls.Add(Me._followUpReattachImage, 0, 1)
        Me._followUpLayout.Controls.Add(Me._followUpFrame, 0, 2)
        Me._followUpTab.Controls.Add(Me._followUpLayout)
        Me._promptTabs.TabPages.AddRange(New TabPage() {Me._mainPromptTab, Me._followUpTab})
        Me._promptFrame.Controls.Add(Me._promptTabs, 0, 0)
        Me._queueLayout.Controls.Add(Me._promptFrame, 2, 1)
        Me._queueLayout.Controls.Add(Me._stats, 0, 2)
        Me._queueLayout.SetColumnSpan(Me._stats, 2)
        Me._queueLayout.Controls.Add(Me._progress, 2, 2)
        Me._logSplitter = New DarkLiveSplitter With {.Dock = DockStyle.Fill, .AccessibleName = "Resize activity log", .Name = "_logSplitter"}
        Me._queueLayout.Controls.Add(Me._logSplitter, 0, 3)
        Me._queueLayout.SetColumnSpan(Me._logSplitter, 3)
        Me._queueLayout.Controls.Add(Me._logCaption, 0, 4)
        Me._logActions.Controls.AddRange(New Control() {Me._logAutoScroll, Me._clearLog})
        Me._queueLayout.Controls.Add(Me._logActions, 2, 4)
        Me._logFrame.Controls.Add(Me._log, 0, 0)
        Me._queueLayout.Controls.Add(Me._logFrame, 0, 5)
        Me._queueLayout.SetColumnSpan(Me._logFrame, 3)
        Me.historyLayout.RowStyles.Add(New RowStyle(SizeType.AutoSize))
        Me.historyLayout.RowStyles.Add(New RowStyle(SizeType.Percent, 100))
        Me.historyLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 24))
        Me.historyTab.Controls.Add(Me.historyLayout)
        Me.historyActions.Controls.AddRange(New Control() {Me._requeue, Me._markDone, Me._markRejected, Me._openChat, Me._resetHistory})
        Me.historyLayout.Controls.Add(Me.historyActions, 0, 0)
        Me._gridFrame.Controls.Add(Me._grid, 0, 0)
        Me._historyBody = New DarkReviewLayout With {.Name = "_historyBody", .Dock = DockStyle.Fill, .ColumnCount = 3, .RowCount = 2, .Margin = Padding.Empty}
        Me._historyBody.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 50))
        Me._historyBody.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 8))
        Me._historyBody.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 50))
        Me._historyBody.RowStyles.Add(New RowStyle(SizeType.Percent, 100))
        Me._historyBody.RowStyles.Add(New RowStyle(SizeType.AutoSize))
        Me._historyPreview = New HistoryComparisonPreview With {.Name = "_historyPreview", .Dock = DockStyle.Fill, .Margin = New Padding(3), .AccessibleName = "Selected history image comparison"}
        Me.historyPreviewActions = New DarkFlow With {.Dock = DockStyle.Fill, .AutoSize = True, .AutoSizeMode = AutoSizeMode.GrowAndShrink, .WrapContents = True, .Margin = Padding.Empty, .TabStop = False}
        Me._historyShowOriginal = New DarkButton With {.Name = "_historyShowOriginal", .Text = "Original", .Glyph = ButtonGlyph.OriginalImage, .Padding = New Padding(6, 0, 6, 0), .Margin = New Padding(3), .Enabled = False, .TabIndex = 0}
        Me._historyShowGenerated = New DarkButton With {.Name = "_historyShowGenerated", .Text = "AI-generated", .Glyph = ButtonGlyph.Generated, .Padding = New Padding(6, 0, 6, 0), .Margin = New Padding(3), .Enabled = False, .TabIndex = 1}
        Me._historyShowComparison = New DarkButton With {.Name = "_historyShowComparison", .Text = "Compare", .Glyph = ButtonGlyph.CompareImages, .Padding = New Padding(6, 0, 6, 0), .Margin = New Padding(3), .Enabled = False, .TabIndex = 2}
        Me.historyPreviewActions.Controls.AddRange(New Control() {Me._historyShowOriginal, Me._historyShowGenerated, Me._historyShowComparison})
        Me._historySplitter = New DarkLiveSplitter With {.Name = "_historySplitter", .Dock = DockStyle.Fill, .GripOrientation = Orientation.Vertical, .AccessibleName = "Resize history image preview"}
        Me._historyBody.Controls.Add(Me._historyPreview, 0, 0)
        Me._historyBody.Controls.Add(Me.historyPreviewActions, 0, 1)
        Me._historyBody.Controls.Add(Me._historySplitter, 1, 0)
        Me._historyBody.SetRowSpan(Me._historySplitter, 2)
        Me._historyBody.Controls.Add(Me._gridFrame, 2, 0)
        Me._historyBody.SetRowSpan(Me._gridFrame, 2)
        Me.historyLayout.Controls.Add(Me._historyBody, 0, 1)
        Me.historyLayout.Controls.Add(Me._historyStats, 0, 2)
        Me._grid.Columns.Add(Me.colIndex)
        Me._grid.Columns.Add(Me.colFileName)
        Me._grid.Columns.Add(Me.colStatus)
        Me._grid.Columns.Add(Me.colAttempts)
        Me._grid.Columns.Add(Me.colUpdated)
        Me.colUpdated.DefaultCellStyle.Format = "yyyy-MM-dd HH:mm:ss"
        Me._grid.Columns.Add(Me.colDetail)
        Me._grid.Columns.Add(Me.colConversationUrl)
        Me._grid.Columns.Add(Me.colDownloadPath)
        Me._grid.Columns.Add(Me.colFilePath)
        Me._grid.Columns.Add(Me.colContentHash)
        Me.settingsLayout.RowStyles.Add(New RowStyle(SizeType.AutoSize))
        Me.settingsLayout.RowStyles.Add(New RowStyle(SizeType.AutoSize))
        Me.settingsLayout.RowStyles.Add(New RowStyle(SizeType.Percent, 100))
        Me.settingsTab.Controls.Add(Me.settingsLayout)
        Me.settingsLayout.Controls.Add(Me.note, 0, 0)
        Me.settingsActions.Controls.AddRange(New Control() {Me._saveSettings, Me._resetSettings, Me._openData})
        Me.settingsLayout.Controls.Add(Me.settingsActions, 0, 1)
        Me.settingsLayout.Controls.Add(Me._properties, 0, 2)
        Me._preview.ContextMenuStrip = Me.previewMenu
        Me._historyPreview.ContextMenuStrip = Me.historyPreviewMenu
        Me._grid.ContextMenuStrip = Me.historyMenu
        Me._rootLayout.TabIndex = 0
        Me._pathsPanel.TabIndex = 0
        Me.browserActions.TabIndex = 1
        Me.displayActions.TabIndex = 2
        Me.tabs.TabIndex = 3
        Me._status.TabIndex = 4
        Me.lbl0.TabIndex = 3
        Me._source.TabIndex = 0
        Me._sourceBrowse.TabIndex = 5
        Me._includeSubdirectories.TabIndex = 6
        Me.lbl1.TabIndex = 7
        Me._output.TabIndex = 0
        Me._outputBrowse.TabIndex = 9
        Me._openOutput.TabIndex = 10
        Me.lbl2.TabIndex = 0
        Me._chromePath.TabIndex = 0
        Me._chromeBrowse.TabIndex = 2
        Me.lbl4.TabIndex = 11
        Me._processed.TabIndex = 0
        Me._processedBrowse.TabIndex = 13
        Me._moveOriginals.TabIndex = 14
        Me._signIn.TabIndex = 0
        Me._chrome.TabIndex = 1
        Me._closeChrome.TabIndex = 2
        Me._codegen.TabIndex = 3
        Me._scan.TabIndex = 4
        Me._start.TabIndex = 5
        Me._stop.TabIndex = 6
        Me._providerGroup.TabIndex = 0
        Me._providerIcon.TabIndex = 0
        Me._providerButton.TabIndex = 1
        Me._autoDownload.TabIndex = 1
        Me._preventSystemSleep.TabIndex = 2
        Me._toggleSetup.TabIndex = 3
        Me._toggleLog.TabIndex = 4
        Me.queueTab.TabIndex = 0
        Me.historyTab.TabIndex = 1
        Me.settingsTab.TabIndex = 2
        Me._queueLayout.TabIndex = 0
        Me._fileLabel.TabIndex = 0
        Me._promptCaption.TabIndex = 1
        Me._preview.TabIndex = 2
        Me._processingSplitter.TabIndex = 3
        Me._promptFrame.TabIndex = 4
        Me._prompt.TabIndex = 0
        Me._promptTabs.TabIndex = 0
        Me._mainPromptTab.TabIndex = 0
        Me._followUpTab.TabIndex = 1
        Me._mainPromptFrame.TabIndex = 0
        Me._followUpLayout.TabIndex = 0
        Me._enableFollowUpDraft.TabIndex = 0
        Me._followUpReattachImage.TabIndex = 1
        Me._followUpFrame.TabIndex = 2
        Me._manualFollowUpDraft.TabIndex = 0
        Me._stats.TabIndex = 5
        Me._progress.TabIndex = 6
        Me._logSplitter.TabIndex = 7
        Me._logCaption.TabIndex = 8
        Me._logActions.TabIndex = 9
        Me._logAutoScroll.TabIndex = 0
        Me._clearLog.TabIndex = 1
        Me._logFrame.TabIndex = 10
        Me._log.TabIndex = 0
        Me.historyLayout.TabIndex = 0
        Me.historyActions.TabIndex = 0
        Me._historyBody.TabIndex = 1
        Me._historyStats.TabIndex = 2
        Me._historyPreview.TabIndex = 0
        Me.historyPreviewActions.TabIndex = 1
        Me._historySplitter.TabIndex = 2
        Me._gridFrame.TabIndex = 3
        Me._grid.TabIndex = 0
        Me._requeue.TabIndex = 0
        Me._markDone.TabIndex = 1
        Me._markRejected.TabIndex = 2
        Me._resetHistory.TabIndex = 4
        Me._openChat.TabIndex = 3
        Me.settingsLayout.TabIndex = 0
        Me.note.TabIndex = 0
        Me.settingsActions.TabIndex = 1
        Me._properties.TabIndex = 2
        Me._saveSettings.TabIndex = 0
        Me._resetSettings.TabIndex = 1
        Me._openData.TabIndex = 2
        Me._fileLabel.TabStop = False
        Me._promptCaption.TabStop = False
        Me._stats.TabStop = False
        Me._progress.TabStop = False
        Me._logCaption.TabStop = False
        Me._status.TabStop = False
        Me.note.TabStop = False
        Me._preview.TabStop = False
        CType(Me._grid, ISupportInitialize).EndInit()
        CType(Me._preview, ISupportInitialize).EndInit()
        Me.settingsActions.ResumeLayout(True)
        Me.settingsLayout.ResumeLayout(True)
        Me.historyActions.ResumeLayout(True)
        Me.historyLayout.ResumeLayout(True)
        Me._queueLayout.ResumeLayout(True)
        Me.settingsTab.ResumeLayout(True)
        Me.historyTab.ResumeLayout(True)
        Me.queueTab.ResumeLayout(True)
        Me.tabs.ResumeLayout(True)
        Me.displayActions.ResumeLayout(True)
        Me.browserActions.ResumeLayout(True)
        Me._pathsPanel.ResumeLayout(True)
        Me._rootLayout.ResumeLayout(True)
        Me.ResumeLayout(True)
    End Sub
End Class
