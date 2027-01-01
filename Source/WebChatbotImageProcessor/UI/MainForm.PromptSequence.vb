#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " Imports "

Imports System
Imports System.Collections.Generic
Imports System.Drawing
Imports System.Linq
Imports System.Windows.Forms
Imports WebChatbotImageProcessor.Theming

#End Region

#Region " MainForm "

''' <summary>Edits prompt sequences and selects the corresponding history preview output.</summary>
Partial Public Class MainForm
    ''' <summary>The editable provider-local steps, independent of the persisted snapshot.</summary>
    Private _promptSteps As New List(Of PromptStep) From {New PromptStep With {.ReattachOriginalImage = True}}
    ''' <summary>The index currently represented by both prompt tabs.</summary>
    Private _promptStepIndex As Integer
    ''' <summary>Suppresses selection callbacks while loading a different step.</summary>
    Private _loadingPromptStep As Boolean
    ''' <summary>Selects the step whose text and follow-up are displayed.</summary>
    Private _promptStepPicker As DarkSelectionButton
    ''' <summary>Enables the full sequence instead of processing only the first prompt.</summary>
    Private _sequentialPrompting As DarkCheckBox
    ''' <summary>Edits the selected step's optional name.</summary>
    Private _promptStepName As DarkTextBox
    ''' <summary>Controls attachment of the original for the selected normal prompt.</summary>
    Private _promptStepAttach As DarkCheckBox
    ''' <summary>Controls automatic saving of intermediate generated images.</summary>
    Private _downloadIntermediate As DarkCheckBox
    ''' <summary>Adds a prompt to the sequence.</summary>
    Private _addPromptStep As DarkButton
    ''' <summary>Removes the selected prompt.</summary>
    Private _removePromptStep As DarkButton
    ''' <summary>Moves the selected prompt earlier.</summary>
    Private _upPromptStep As DarkButton
    ''' <summary>Moves the selected prompt later.</summary>
    Private _downPromptStep As DarkButton
    ''' <summary>Selects a recorded output in the history preview.</summary>
    Private _historyResultPicker As DarkSelectionButton
    ''' <summary>Tracks the selection whose output list is displayed.</summary>
    Private _historyResultKey As String = ""
    ''' <summary>Suppresses callbacks while the history output list is rebuilt.</summary>
    Private _loadingHistoryResults As Boolean
    ''' <summary>The paths corresponding to entries in the history output picker.</summary>
    Private _historyResultPaths As String() = Array.Empty(Of String)()
    ''' <summary>The displayed stage labels corresponding to the output paths.</summary>
    Private _historyResultLabels As String() = Array.Empty(Of String)()
    ''' <summary>Whether the user explicitly selected a stage instead of following the latest output.</summary>
    Private _historyResultUserSelected As Boolean

    ''' <summary>Creates a compact dark, non-editable selection control.</summary>
    ''' <param name="controlName">The control identity.</param>
    ''' <param name="accessibleName">The purpose announced by accessibility tools.</param>
    ''' <returns>The configured themed selection button.</returns>
    Private Function CreateSequencePicker(controlName As String, accessibleName As String) As DarkSelectionButton
        Return New DarkSelectionButton With {.Name = controlName, .AccessibleName = accessibleName, .Dock = DockStyle.Fill,
            .Size = New Size(DarkTheme.Scale(Me, 180), DarkTheme.CompactControlHeight(Me))}
    End Function

    ''' <summary>Creates one compact sequence action button.</summary>
    ''' <param name="caption">The displayed action.</param>
    ''' <param name="controlName">The stable control name.</param>
    ''' <param name="glyph">The vector icon for the action.</param>
    ''' <returns>The configured button.</returns>
    Private Shared Function CreateSequenceButton(caption As String, controlName As String, glyph As ButtonGlyph) As DarkButton
        Return New DarkButton With {.Name = controlName, .Text = caption, .Glyph = glyph, .AutoSize = True,
            .Margin = New Padding(2), .Padding = New Padding(4, 0, 4, 0), .Anchor = AnchorStyles.Left}
    End Function

    ''' <summary>Adds a shared step selector above the existing prompt and follow-up tabs.</summary>
    Private Sub ConfigurePromptSequenceEditor()
        Me._promptStepPicker = CreateSequencePicker("_promptStepPicker", "Prompt sequence step")
        Me._sequentialPrompting = New DarkCheckBox With {.Name = "_sequentialPrompting", .Text = "Enable sequential prompting", .AutoSize = True, .Anchor = AnchorStyles.Left}
        Me._promptStepName = New DarkTextBox With {.Name = "_promptStepName", .AccessibleName = "Prompt title (optional)",
            .BorderStyle = BorderStyle.None, .Anchor = AnchorStyles.Left Or AnchorStyles.Right, .AutoSize = True, .Margin = Padding.Empty}
        Me._promptStepAttach = New DarkCheckBox With {.Name = "_promptStepAttach", .Text = "Attach original image", .AutoSize = True, .Anchor = AnchorStyles.Left}
        Me._downloadIntermediate = New DarkCheckBox With {.Name = "_downloadIntermediate", .Text = "Download intermediate images", .AutoSize = True, .Anchor = AnchorStyles.Left, .Checked = True}
        Me._addPromptStep = CreateSequenceButton("Add", "_addPromptStep", ButtonGlyph.Add)
        Me._removePromptStep = CreateSequenceButton("Remove", "_removePromptStep", ButtonGlyph.Remove)
        Me._upPromptStep = CreateSequenceButton("Up", "_upPromptStep", ButtonGlyph.MoveUp)
        Me._downPromptStep = CreateSequenceButton("Down", "_downPromptStep", ButtonGlyph.MoveDown)
        Dim help As New ToolTip(Me.components)
        help.SetToolTip(Me._sequentialPrompting, "When unchecked, only prompt 1 and its follow-up are used. All other prompts remain saved.")
        help.SetToolTip(Me._promptStepPicker, "Select a prompt; both tabs edit the selected step.")
        help.SetToolTip(Me._promptStepName, "Optional label shown in the sequence and saved result history.")
        help.SetToolTip(Me._promptStepAttach, "The first step always attaches the original. Later steps may use the conversation context instead.")
        help.SetToolTip(Me._downloadIntermediate, "When automatic downloads are enabled, save every step instead of only the final result.")
        help.SetToolTip(Me._addPromptStep, "Add a new prompt at the end of the sequence.")
        help.SetToolTip(Me._removePromptStep, "Remove the selected prompt and its follow-up.")
        help.SetToolTip(Me._upPromptStep, "Move the selected prompt and its follow-up earlier.")
        help.SetToolTip(Me._downPromptStep, "Move the selected prompt and its follow-up later.")
        Dim actions As New DarkTable With {.Dock = DockStyle.Fill, .AutoSize = True, .AutoSizeMode = AutoSizeMode.GrowAndShrink,
            .ColumnCount = 5, .RowCount = 1, .Margin = Padding.Empty}
        actions.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100))
        For index As Integer = 1 To 4
            actions.ColumnStyles.Add(New ColumnStyle(SizeType.AutoSize))
        Next
        actions.RowStyles.Add(New RowStyle(SizeType.AutoSize))
        actions.Controls.Add(Me._promptStepPicker, 0, 0)
        actions.Controls.Add(Me._addPromptStep, 1, 0)
        actions.Controls.Add(Me._removePromptStep, 2, 0)
        actions.Controls.Add(Me._upPromptStep, 3, 0)
        actions.Controls.Add(Me._downPromptStep, 4, 0)
        ' Give the name editor the same dedicated buffered frame as the path editors.
        Dim nameLabel As New Label With {.Name = "_promptStepNameLabel", .Text = "Prompt title (optional):", .AutoSize = True,
            .Anchor = AnchorStyles.Left, .TextAlign = ContentAlignment.MiddleLeft, .TabStop = False, .TabIndex = 0}
        Dim nameFrame As New DarkTable With {.Name = "_promptStepNameFrame", .ShowBorder = True, .BackColor = DarkTheme.Field,
            .Anchor = AnchorStyles.Left Or AnchorStyles.Right, .AutoSize = True, .AutoSizeMode = AutoSizeMode.GrowAndShrink,
            .Margin = New Padding(3, 4, 3, 4), .Padding = New Padding(3, 2, 3, 2), .ColumnCount = 1, .RowCount = 1, .TabIndex = 1}
        nameFrame.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100))
        nameFrame.RowStyles.Add(New RowStyle(SizeType.AutoSize))
        nameFrame.Controls.Add(Me._promptStepName, 0, 0)
        Dim options As New DarkTable With {.Dock = DockStyle.Fill, .AutoSize = True, .AutoSizeMode = AutoSizeMode.GrowAndShrink,
            .ColumnCount = 2, .RowCount = 2, .Margin = Padding.Empty, .TabIndex = 2}
        options.ColumnStyles.Add(New ColumnStyle(SizeType.AutoSize))
        options.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100))
        For row As Integer = 0 To 1
            options.RowStyles.Add(New RowStyle(SizeType.AutoSize))
        Next
        options.Controls.Add(nameLabel, 0, 0)
        options.Controls.Add(nameFrame, 1, 0)
        Me._promptStepAttach.TabIndex = 2
        Me._downloadIntermediate.TabIndex = 3
        Dim checkOptions As New DarkFlow With {.Name = "_promptSequenceOptions", .Dock = DockStyle.Fill,
            .WrapContents = False, .Margin = Padding.Empty, .Padding = Padding.Empty, .TabIndex = 2}
        checkOptions.Controls.Add(Me._promptStepAttach)
        checkOptions.Controls.Add(Me._downloadIntermediate)
        options.Controls.Add(checkOptions, 0, 1)
        options.SetColumnSpan(checkOptions, 2)
        Me._sequentialPrompting.TabIndex = 0
        actions.TabIndex = 1
        Me._promptStepPicker.TabIndex = 0
        Me._addPromptStep.TabIndex = 1
        Me._removePromptStep.TabIndex = 2
        Me._upPromptStep.TabIndex = 3
        Me._downPromptStep.TabIndex = 4
        Me._promptTabs.TabIndex = 3
        Me._promptFrame.SuspendLayout()
        Try
            Me._promptFrame.Controls.Remove(Me._promptTabs)
            Me._promptFrame.RowCount = 4
            Me._promptFrame.RowStyles.Clear()
            Me._promptFrame.RowStyles.Add(New RowStyle(SizeType.AutoSize))
            Me._promptFrame.RowStyles.Add(New RowStyle(SizeType.AutoSize))
            Me._promptFrame.RowStyles.Add(New RowStyle(SizeType.AutoSize))
            Me._promptFrame.RowStyles.Add(New RowStyle(SizeType.Percent, 100))
            Me._promptFrame.Controls.Add(Me._sequentialPrompting, 0, 0)
            Me._promptFrame.Controls.Add(actions, 0, 1)
            Me._promptFrame.Controls.Add(options, 0, 2)
            Me._promptFrame.Controls.Add(Me._promptTabs, 0, 3)
        Finally
            Me._promptFrame.ResumeLayout(True)
        End Try
        Me._promptCaption.Text = "Prompt editor"
        Me._mainPromptTab.Text = "Prompt"
        Me._enableFollowUpDraft.Text = "Send follow-up once after rejection"
        Me._followUpReattachImage.Text = "Reattach original image to follow-up"
        help.SetToolTip(Me._enableFollowUpDraft, "Send the selected prompt's follow-up automatically once after an eligible rejection, in the same conversation.")
        AddHandler Me._sequentialPrompting.CheckedChanged, AddressOf Me.SequentialPromptingChanged
        AddHandler Me._promptStepPicker.SelectedIndexChanged, AddressOf Me.PromptStepSelectionChanged
        AddHandler Me._promptStepName.Leave, Sub() Me.RefreshPromptStepLabel()
        AddHandler Me._addPromptStep.Click, Sub() Me.AddPromptStep()
        AddHandler Me._removePromptStep.Click, Sub() Me.RemovePromptStep()
        AddHandler Me._upPromptStep.Click, Sub() Me.MovePromptStep(-1)
        AddHandler Me._downPromptStep.Click, Sub() Me.MovePromptStep(1)
        AddHandler Me._autoDownload.CheckedChanged, Sub() Me.UpdatePromptSequenceControls()
        Me.RebuildPromptStepPicker(0)
        Me.ConstrainProcessingSplitter()
    End Sub

    ''' <summary>Loads the active provider's sequence or migrates its existing single prompt.</summary>
    Private Sub LoadPromptSequenceEditor()
        Me._loadingPromptStep = True
        Try
            Me._promptSteps = PromptSequenceSettings.ReadSteps(Me._settings)
            Me._sequentialPrompting.Checked = PromptSequenceSettings.IsSequentialEnabled(Me._settings)
            Me._downloadIntermediate.Checked = Me._settings.DownloadIntermediateImages
        Finally
            Me._loadingPromptStep = False
        End Try
        Me.RebuildPromptStepPicker(0)
    End Sub

    ''' <summary>Captures the selected step and saves an independent settings snapshot.</summary>
    Private Sub SavePromptSequenceEditor()
        Me.CapturePromptStep()
        PromptSequenceSettings.WriteSteps(Me._settings, Me._promptSteps)
        Me._settings.SequentialPromptingEnabled = Me._sequentialPrompting.Checked
        Me._settings.DownloadIntermediateImages = Me._downloadIntermediate.Checked
    End Sub

    ''' <summary>Captures both tabs into the currently selected model object.</summary>
    Private Sub CapturePromptStep()
        If Me._loadingPromptStep OrElse Me._promptStepIndex < 0 OrElse Me._promptStepIndex >= Me._promptSteps.Count Then Return
        Dim item As PromptStep = Me._promptSteps(Me._promptStepIndex)
        item.Name = Me._promptStepName.Text.Trim()
        item.Prompt = NormalizeLineEndings(Me._prompt.Text)
        item.ReattachOriginalImage = Me._promptStepIndex = 0 OrElse Me._promptStepAttach.Checked
        item.FollowUpDraftEnabled = Me._enableFollowUpDraft.Checked
        item.FollowUpReattachImage = Me._followUpReattachImage.Checked
        item.ManualFollowUpDraft = NormalizeLineEndings(Me._manualFollowUpDraft.Text)
    End Sub

    ''' <summary>Displays the active step in both editor tabs.</summary>
    Private Sub DisplayPromptStep()
        Dim item As PromptStep = Me._promptSteps(Me._promptStepIndex)
        Me._promptStepName.Text = If(item.Name, "")
        Me._prompt.Text = NormalizeLineEndings(If(item.Prompt, ""))
        Me._promptStepAttach.Checked = Me._promptStepIndex = 0 OrElse item.ReattachOriginalImage
        Me._enableFollowUpDraft.Checked = item.FollowUpDraftEnabled
        Me._followUpReattachImage.Checked = item.FollowUpReattachImage
        Me._manualFollowUpDraft.Text = NormalizeLineEndings(If(item.ManualFollowUpDraft, ""))
        Me.UpdateFollowUpDraftControls()
        Me.UpdatePromptSequenceControls()
    End Sub

    ''' <summary>Builds a short numbered label for a step.</summary>
    ''' <param name="index">The zero-based step index.</param>
    ''' <returns>The display label.</returns>
    Private Function PromptStepLabel(index As Integer) As String
        Dim label As String = Me._promptSteps(index).Name
        Dim suffix As String = If(String.IsNullOrWhiteSpace(label), "", $" — {label}")
        Return $"Prompt {DisplayFormatting.Number(index + 1)}{suffix}"
    End Function

    ''' <summary>Rebuilds the step list after structural edits without recapturing stale controls.</summary>
    ''' <param name="index">The index to select.</param>
    Private Sub RebuildPromptStepPicker(index As Integer)
        Me._loadingPromptStep = True
        Try
            Me._promptSteps(0).ReattachOriginalImage = True
            Me._promptStepIndex = index
            Me._promptStepPicker.SetChoices(Enumerable.Range(0, Me._promptSteps.Count).Select(AddressOf Me.PromptStepLabel), index)
            Me.DisplayPromptStep()
        Finally
            Me._loadingPromptStep = False
        End Try
    End Sub

    ''' <summary>Switches execution mode without removing any saved step or discarding editor changes.</summary>
    ''' <param name="sender">The mode checkbox.</param>
    ''' <param name="e">The change event.</param>
    Private Sub SequentialPromptingChanged(sender As Object, e As EventArgs)
        If Me._loadingPromptStep Then Return
        Me.CapturePromptStep()
        If Not Me._sequentialPrompting.Checked Then
            Me.RebuildPromptStepPicker(0)
        Else
            Me.UpdatePromptSequenceControls()
        End If
    End Sub

    ''' <summary>Saves the outgoing editors before switching to the selected prompt.</summary>
    ''' <param name="sender">The step picker.</param>
    ''' <param name="e">The selection event.</param>
    Private Sub PromptStepSelectionChanged(sender As Object, e As EventArgs)
        If Me._loadingPromptStep OrElse Me._promptStepPicker.SelectedIndex < 0 Then Return
        Dim nextIndex As Integer = Me._promptStepPicker.SelectedIndex
        Me.CapturePromptStep()
        Me.RebuildPromptStepPicker(nextIndex)
    End Sub

    ''' <summary>Updates the selected item's caption after editing its name.</summary>
    Private Sub RefreshPromptStepLabel()
        If Me._loadingPromptStep Then Return
        Me.CapturePromptStep()
        Me._loadingPromptStep = True
        Try
            Me._promptStepPicker.SetChoices(Enumerable.Range(0, Me._promptSteps.Count).Select(AddressOf Me.PromptStepLabel), Me._promptStepIndex)
        Finally
            Me._loadingPromptStep = False
        End Try
    End Sub

    ''' <summary>Appends a blank step with no attachment or follow-up by default.</summary>
    Private Sub AddPromptStep()
        If Me._active OrElse Me._promptSteps.Count >= 100 Then Return
        Me.CapturePromptStep()
        Me._promptSteps.Add(New PromptStep())
        Me.RebuildPromptStepPicker(Me._promptSteps.Count - 1)
    End Sub

    ''' <summary>Removes a step while retaining at least one prompt.</summary>
    Private Sub RemovePromptStep()
        If Me._active OrElse Me._promptSteps.Count <= 1 Then Return
        Me.CapturePromptStep()
        Me._promptSteps.RemoveAt(Me._promptStepIndex)
        Me.RebuildPromptStepPicker(Math.Min(Me._promptStepIndex, Me._promptSteps.Count - 1))
    End Sub

    ''' <summary>Moves a step together with all of its settings.</summary>
    ''' <param name="offset">The direction of the move.</param>
    Private Sub MovePromptStep(offset As Integer)
        Dim target As Integer = Me._promptStepIndex + offset
        If Me._active OrElse target < 0 OrElse target >= Me._promptSteps.Count Then Return
        Me.CapturePromptStep()
        Dim item As PromptStep = Me._promptSteps(Me._promptStepIndex)
        Me._promptSteps.RemoveAt(Me._promptStepIndex)
        Me._promptSteps.Insert(target, item)
        Me.RebuildPromptStepPicker(target)
    End Sub

    ''' <summary>Locks sequence edits during processing and enforces the first attachment.</summary>
    Private Sub UpdatePromptSequenceControls()
        If Me._promptStepPicker Is Nothing Then Return
        Dim editableSequence As Boolean = Not Me._active AndAlso Me._sequentialPrompting.Checked
        Me._sequentialPrompting.Enabled = Not Me._active
        Me._promptStepPicker.Enabled = editableSequence
        Me._promptStepName.Enabled = Not Me._active
        Me._promptStepAttach.Enabled = editableSequence AndAlso Me._promptStepIndex > 0
        Me._downloadIntermediate.Enabled = editableSequence AndAlso Me._promptSteps.Count > 1 AndAlso Me._autoDownload.Checked
        Me._addPromptStep.Enabled = editableSequence AndAlso Me._promptSteps.Count < 100
        Me._removePromptStep.Enabled = editableSequence AndAlso Me._promptSteps.Count > 1
        Me._upPromptStep.Enabled = editableSequence AndAlso Me._promptStepIndex > 0
        Me._downPromptStep.Enabled = editableSequence AndAlso Me._promptStepIndex < Me._promptSteps.Count - 1
    End Sub

    ''' <summary>Adds a compact selector for saved sequence outputs to the existing history preview toolbar.</summary>
    Private Sub ConfigureHistoryResultSelector()
        Me._historyResultPicker = CreateSequencePicker("_historyResultPicker", "Generated image from prompt step")
        Me._historyResultPicker.Dock = DockStyle.None
        Me._historyResultPicker.Width = DarkTheme.Scale(Me, 180)
        Me._historyResultPicker.Anchor = AnchorStyles.Left
        Me._historyResultPicker.TabIndex = 3
        Me._historyResultPicker.Visible = False
        Me.historyPreviewActions.Controls.Add(Me._historyResultPicker)
        AddHandler Me._historyResultPicker.SelectedIndexChanged, Sub()
                                                                   If Not Me._loadingHistoryResults Then
                                                                       Me._historyResultUserSelected = True
                                                                       Me.UpdateHistoryPreview()
                                                                   End If
                                                               End Sub
    End Sub

    ''' <summary>Collects saved outputs, including a standalone download not represented by sequence stages.</summary>
    ''' <param name="job">The history record, or Nothing.</param>
    ''' <returns>Stage captions and nonempty output paths, in their recorded order.</returns>
    Friend Shared Function HistoryResultChoices(job As ImageJob) As List(Of KeyValuePair(Of String, String))
        Dim choices As New List(Of KeyValuePair(Of String, String))()
        If job Is Nothing Then Return choices
        If job.SequenceResults IsNot Nothing Then
            For Each item As PromptStepResult In job.SequenceResults
                If item Is Nothing OrElse String.IsNullOrWhiteSpace(item.DownloadPath) Then Continue For
                Dim caption As String = $"Prompt {DisplayFormatting.Number(item.StepNumber)} [{item.Status}]" & If(String.IsNullOrWhiteSpace(item.Name), "", " — " & item.Name)
                choices.Add(New KeyValuePair(Of String, String)(caption, item.DownloadPath))
            Next
        End If
        If Not String.IsNullOrWhiteSpace(job.DownloadPath) AndAlso
            Not choices.Exists(Function(item As KeyValuePair(Of String, String)) String.Equals(item.Value, job.DownloadPath, StringComparison.OrdinalIgnoreCase)) Then
            choices.Add(New KeyValuePair(Of String, String)("Generated image", job.DownloadPath))
        End If
        Return choices
    End Function

    ''' <summary>Resolves the latest recorded output when no stage has been explicitly selected.</summary>
    ''' <param name="job">The history record, or Nothing.</param>
    ''' <returns>The job download path, the last saved stage path, or an empty string.</returns>
    Friend Shared Function DefaultHistoryDownload(job As ImageJob) As String
        If job Is Nothing Then Return ""
        If Not String.IsNullOrWhiteSpace(job.DownloadPath) Then Return job.DownloadPath
        Dim choices As List(Of KeyValuePair(Of String, String)) = HistoryResultChoices(job)
        Return If(choices.Count > 0, choices(choices.Count - 1).Value, "")
    End Function

    ''' <summary>Synchronizes saved outputs without losing an explicitly selected result during history refreshes.</summary>
    ''' <param name="job">The singly selected history job, or Nothing.</param>
    Private Sub SyncHistoryResultSelector(job As ImageJob)
        If Me._historyResultPicker Is Nothing Then Return
        Dim key As String = If(job Is Nothing, "", JobKey(job))
        Dim choices As List(Of KeyValuePair(Of String, String)) = HistoryResultChoices(job)
        Dim paths As String() = choices.Select(Function(item As KeyValuePair(Of String, String)) item.Value).ToArray()
        Dim labels As String() = choices.Select(Function(item As KeyValuePair(Of String, String)) item.Key).ToArray()
        Dim sameJob As Boolean = String.Equals(key, Me._historyResultKey, StringComparison.Ordinal)
        Dim oldIndex As Integer = Me._historyResultPicker.SelectedIndex
        Dim defaultPath As String = DefaultHistoryDownload(job)
        Dim defaultIndex As Integer = Array.FindLastIndex(paths, Function(path As String) String.Equals(path, defaultPath, StringComparison.OrdinalIgnoreCase))
        If sameJob AndAlso paths.SequenceEqual(Me._historyResultPaths, StringComparer.Ordinal) AndAlso labels.SequenceEqual(Me._historyResultLabels, StringComparer.Ordinal) AndAlso
            (Me._historyResultUserSelected OrElse oldIndex = defaultIndex) Then Return
        Dim selectedIndex As Integer = -1
        If sameJob AndAlso Me._historyResultUserSelected AndAlso oldIndex >= 0 AndAlso oldIndex < Me._historyResultPaths.Length Then
            Dim previousPath As String = Me._historyResultPaths(oldIndex)
            selectedIndex = Array.FindIndex(paths, Function(path As String) String.Equals(path, previousPath, StringComparison.OrdinalIgnoreCase))
        End If
        If selectedIndex < 0 Then
            Me._historyResultUserSelected = False
            selectedIndex = defaultIndex
        End If
        Me._loadingHistoryResults = True
        Try
            Me._historyResultKey = key
            Me._historyResultPaths = paths
            Me._historyResultLabels = labels
            Me._historyResultPicker.SetChoices(labels, selectedIndex)
            Me._historyResultPicker.Visible = paths.Length > 1
        Finally
            Me._loadingHistoryResults = False
        End Try
    End Sub

    ''' <summary>Resolves the chosen saved output, retaining the current job download as the default.</summary>
    ''' <param name="job">The selected history record.</param>
    ''' <returns>The recorded path or an empty string.</returns>
    Private Function SelectedHistoryDownload(job As ImageJob) As String
        If job Is Nothing Then Return ""
        If Me._historyResultUserSelected AndAlso Me._historyResultPicker IsNot Nothing AndAlso String.Equals(Me._historyResultKey, JobKey(job), StringComparison.Ordinal) Then
            Dim index As Integer = Me._historyResultPicker.SelectedIndex
            If index >= 0 AndAlso index < Me._historyResultPaths.Length Then
                Dim selectedPath As String = Me._historyResultPaths(index)
                If HistoryResultChoices(job).Exists(Function(item As KeyValuePair(Of String, String)) String.Equals(item.Value, selectedPath, StringComparison.OrdinalIgnoreCase)) Then Return selectedPath
            End If
        End If
        Return DefaultHistoryDownload(job)
    End Function
End Class

#End Region
