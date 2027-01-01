Option Strict On
Option Explicit On
Option Infer Off

Imports System
Imports System.Drawing
Imports System.Windows.Forms
Imports WebChatbotImageProcessor.Theming

''' <summary>Implements live splitter dragging and keyboard resizing for the processing preview, history preview and activity log.</summary>
Partial Public Class MainForm
    ''' <summary>Coalesces pending splitter layout updates at 25-millisecond intervals.</summary>
    Private ReadOnly _splitterTimer As New System.Windows.Forms.Timer With {.Interval = 25}
    ''' <summary>The splitter currently captured for a live drag, or Nothing when idle.</summary>
    Private _dragSplitter As DarkLiveSplitter
    ''' <summary>The screen coordinate of the pointer along the splitter's movement axis at drag start.</summary>
    Private _dragStart As Integer
    ''' <summary>The initial controlled panel extent in pixels at drag start.</summary>
    Private _dragInitial As Integer
    ''' <summary>The latest requested panel extent in pixels, awaiting the next layout update.</summary>
    Private _dragPending As Integer
    ''' <summary>Indicates that an unapplied splitter extent is pending.</summary>
    Private _dragDirty As Boolean
    ''' <summary>The activity log's share of the resizable vertical area, retained across visibility changes.</summary>
    Private _logPercent As Single
    ''' <summary>The existing minimum log height, in logical pixels.</summary>
    Private Const MinimumLogHeight As Integer = 70
    ''' <summary>Keeps the log at its minimum until the user increases its height.</summary>
    Private _logAtMinimum As Boolean = True

    ''' <summary>Wires mouse, capture, keyboard and timer events for the live splitters.</summary>
    Private Sub ConfigureLiveLayout()
        For Each grip As DarkLiveSplitter In New DarkLiveSplitter() {Me._historySplitter, Me._processingSplitter, Me._logSplitter}
            AddHandler grip.MouseDown, AddressOf Me.SplitterMouseDown
            AddHandler grip.MouseMove, AddressOf Me.SplitterMouseMove
            AddHandler grip.MouseUp, AddressOf Me.SplitterMouseUp
            AddHandler grip.MouseCaptureChanged, AddressOf Me.SplitterCaptureChanged
            AddHandler grip.KeyDown, AddressOf Me.SplitterKeyDown
        Next
        AddHandler Me._splitterTimer.Tick, AddressOf Me.SplitterTick
        AddHandler Me._queueLayout.SizeChanged, Sub() Me.ConstrainProcessingSplitter()
        AddHandler Me._promptFrame.Layout, Sub() Me.AlignProcessingProgress()
        AddHandler Me._promptTabs.Layout, Sub() Me.AlignProcessingProgress()
        AddHandler Me._promptTabs.SelectedIndexChanged, Sub() Me.AlignProcessingProgress()
        AddHandler Me._prompt.SizeChanged, Sub() Me.AlignProcessingProgress()
        AddHandler Me._manualFollowUpDraft.SizeChanged, Sub() Me.AlignProcessingProgress()
        Dim help As New ToolTip(Me.components)
        help.SetToolTip(Me._historySplitter, "Drag to resize the image preview, or use Left/Right.")
        help.SetToolTip(Me._processingSplitter, "Drag to resize the image preview and prompt editor, or use Left/Right.")
        help.SetToolTip(Me._logSplitter, "Drag to resize the activity log, or use Up/Down.")
    End Sub

    ''' <summary>Connects toolbar sizing to caption, font, handle and DPI changes.</summary>
    Private Sub ConfigureToolbarMinimumWidth()
        AddHandler Me._providerButton.TextChanged, Sub() Me.UpdateToolbarMinimumWidth()
        AddHandler Me._toggleSetup.TextChanged, Sub() Me.UpdateToolbarMinimumWidth()
        AddHandler Me._toggleLog.TextChanged, Sub() Me.UpdateToolbarMinimumWidth()
        AddHandler Me.HandleCreated, Sub() Me.UpdateToolbarMinimumWidth()
        AddHandler Me.FontChanged, Sub() Me.UpdateToolbarMinimumWidth()
        AddHandler Me.DpiChanged, Sub() Me.BeginInvoke(New MethodInvoker(AddressOf Me.UpdateToolbarMinimumWidth))
        Me.UpdateToolbarMinimumWidth()
    End Sub

    ''' <summary>Measures an unwrapped toolbar using both preferred and actual child dimensions, including nested groups, margins and padding.</summary>
    ''' <param name="panel">The flow layout panel whose children must fit horizontally.</param>
    ''' <returns>The unconstrained row dimensions in device pixels.</returns>
    Private Shared Function MeasureToolbarSize(panel As FlowLayoutPanel) As Size
        Dim width As Integer = panel.Padding.Horizontal
        Dim height As Integer = 0
        For Each child As Control In panel.Controls
            Dim group As FlowLayoutPanel = TryCast(child, FlowLayoutPanel)
            Dim preferred As Size
            If group IsNot Nothing AndAlso Not group.WrapContents Then
                preferred = MeasureToolbarSize(group)
            ElseIf child.AutoSize Then
                preferred = child.GetPreferredSize(Size.Empty)
            Else
                preferred = child.Size
            End If
            width += Math.Max(Math.Max(preferred.Width, child.Width), child.MinimumSize.Width) + child.Margin.Horizontal
            height = Math.Max(height, Math.Max(Math.Max(preferred.Height, child.Height), child.MinimumSize.Height) + child.Margin.Vertical)
        Next
        Return New Size(width, height + panel.Padding.Vertical)
    End Function

    ''' <summary>Prevents toolbar wrapping and allows horizontal scrolling only when the screen cannot accommodate the required minimum window width.</summary>
    Private Sub UpdateToolbarMinimumWidth()
        If Me._closing OrElse Me.IsDisposed OrElse Me.Disposing Then Return
        Dim row As Size = MeasureToolbarSize(Me.displayActions)
        ' Reserve a small DPI-scaled margin for layout rounding and scrollbar padding.
        Dim rowWidth As Integer = row.Width + DarkTheme.Scale(Me, 12)
        Dim clientWidth As Integer = rowWidth + Me.displayActions.Margin.Horizontal + Me._rootLayout.Padding.Horizontal
        Dim frameWidth As Integer = Math.Max(Me.Width - Me.ClientSize.Width, Me.SizeFromClientSize(New Size(clientWidth, Me.ClientSize.Height)).Width - clientWidth)
        Dim requiredWidth As Integer = clientWidth + Math.Max(0, frameWidth)
        Dim minimum As New Size(Math.Max(DarkTheme.Scale(Me, 1050), requiredWidth), Me.MinimumSize.Height)

        Me._rootLayout.SuspendLayout()
        Me.displayActions.SuspendLayout()
        Try
            If Me.MinimumSize <> minimum Then Me.MinimumSize = minimum

            ' WinForms constrains MinimumSize to the screen working area. A narrow
            ' desktop must still make every control accessible without a second row.
            Dim scrollRequired As Boolean = Me.MinimumSize.Width < requiredWidth
            Me.displayActions.AutoScrollMinSize = If(scrollRequired, New Size(rowWidth, 0), Size.Empty)
            Me.displayActions.AutoScroll = scrollRequired
            Dim scrollbarHeight As Integer = If(scrollRequired, Math.Max(SystemInformation.HorizontalScrollBarHeight, DarkTheme.Scale(Me, 20)), 0)
            Dim toolbarHeight As Integer = row.Height + scrollbarHeight
            Me.displayActions.MinimumSize = New Size(0, toolbarHeight)
            Me.displayActions.Height = toolbarHeight
        Finally
            Me.displayActions.ResumeLayout(True)
            Me._rootLayout.ResumeLayout(True)
        End Try
    End Sub

    ''' <summary>Applies the minimum calculated window width, DPI-scaled startup height and default balanced preview layout.</summary>
    Friend Sub ApplyInitialWindowSize()
        Me.UpdateToolbarMinimumWidth()
        Dim workingHeight As Integer = Screen.FromControl(Me).WorkingArea.Height
        Dim startupHeight As Integer = Math.Max(Me.MinimumSize.Height, Math.Min(DarkTheme.Scale(Me, 800), workingHeight))
        Me.Size = New Size(Me.MinimumSize.Width, startupHeight)
        Me.ApplyInitialPreviewLayout()
    End Sub

    ''' <summary>Restores both preview splitters to an equal initial division after the final startup window size is known.</summary>
    Private Sub ApplyInitialPreviewLayout()
        For Each layout As DarkTable In New DarkTable() {Me._queueLayout, Me._historyBody}
            layout.SuspendLayout()
            Try
                layout.ColumnStyles(0).Width = 50.0F
                layout.ColumnStyles(2).Width = 50.0F
            Finally
                layout.ResumeLayout(True)
            End Try
        Next

        ' Preserve the prompt editor's existing minimum width on narrow displays.
        Me.ConstrainProcessingSplitter()
    End Sub

    ''' <summary>Matches the progress bar's horizontal bounds to the active prompt text editor.</summary>
    Private Sub AlignProcessingProgress()
        If Me._closing OrElse Me._setupHidden OrElse Me.IsDisposed OrElse Me.Disposing Then Return
        Dim editor As Control = If(Me._promptTabs.SelectedTab Is Me._followUpTab, DirectCast(Me._manualFollowUpDraft, Control), Me._prompt)
        Dim left As Integer = 0
        Dim ancestor As Control = editor
        While ancestor IsNot Nothing AndAlso ancestor IsNot Me._promptFrame
            left += ancestor.Left
            ancestor = ancestor.Parent
        End While
        If ancestor Is Nothing OrElse editor.Width <= 0 Then Return
        Dim right As Integer = Me._promptFrame.ClientSize.Width - left - editor.Width
        If left < 0 OrElse right < 0 Then Return
        Dim current As Padding = Me._progress.Margin
        Dim aligned As New Padding(Me._promptFrame.Margin.Left + left, current.Top,
                                   Me._promptFrame.Margin.Right + right, current.Bottom)
        If current <> aligned Then Me._progress.Margin = aligned
    End Sub

    ''' <summary>Reserves enough room for both prompt options on one row.</summary>
    ''' <returns>The minimum editor column width in device pixels.</returns>
    Private Function ProcessingEditorMinimumWidth() As Integer
        Dim minimum As Integer = DarkTheme.Scale(Me, 400)
        If Me._promptStepAttach Is Nothing OrElse Me._downloadIntermediate Is Nothing OrElse Me._downPromptStep Is Nothing Then Return minimum
        Dim optionsWidth As Integer = Me._promptStepAttach.GetPreferredSize(Size.Empty).Width + Me._promptStepAttach.Margin.Horizontal +
            Me._downloadIntermediate.GetPreferredSize(Size.Empty).Width + Me._downloadIntermediate.Margin.Horizontal + Me._promptFrame.Margin.Horizontal
        Dim actionWidth As Integer = Me._promptStepPicker.Margin.Horizontal + DarkTheme.Scale(Me, 110) + Me._promptFrame.Margin.Horizontal
        For Each button As DarkButton In New DarkButton() {Me._addPromptStep, Me._removePromptStep, Me._upPromptStep, Me._downPromptStep}
            actionWidth += button.GetPreferredSize(Size.Empty).Width + button.Margin.Horizontal
        Next
        Return Math.Max(minimum, Math.Max(optionsWidth, actionWidth))
    End Function

    ''' <summary>Keeps the prompt pane usable when the form becomes narrower after a splitter drag.</summary>
    Private Sub ConstrainProcessingSplitter()
        If Me._closing OrElse Me._setupHidden OrElse Me.IsDisposed OrElse Me.Disposing Then Return
        Dim layout As DarkTable = Me._queueLayout
        Dim total As Integer = layout.ClientSize.Width - layout.Padding.Horizontal - CInt(layout.ColumnStyles(1).Width)
        If total <= 1 Then Return
        Dim previewMinimum As Integer = Math.Min(DarkTheme.Scale(Me, 140), total \ 2)
        Dim editorMinimum As Integer = Math.Min(Me.ProcessingEditorMinimumWidth(), total - previewMinimum)
        Dim percent As Single = layout.ColumnStyles(0).Width
        Dim constrained As Single = Math.Clamp(percent, CSng(100.0 * previewMinimum / total), CSng(100.0 * (total - editorMinimum) / total))
        If Math.Abs(constrained - percent) < 0.001F Then Return
        layout.SuspendLayout()
        Try
            layout.ColumnStyles(0).Width = constrained
            layout.ColumnStyles(2).Width = 100.0F - constrained
        Finally
            layout.ResumeLayout(True)
        End Try
    End Sub

    ''' <summary>Reads the current extent of the panel controlled by a splitter.</summary>
    ''' <param name="grip">The history or activity log splitter whose panel is being resized.</param>
    ''' <returns>The history preview width or activity log height in pixels.</returns>
    Private Function SplitterExtent(grip As DarkLiveSplitter) As Integer
        If grip Is Me._historySplitter Then Return Me._historyBody.GetColumnWidths()(0)
        If grip Is Me._processingSplitter Then Return Me._queueLayout.GetColumnWidths()(0)
        Return Me._queueLayout.GetRowHeights()(Me._queueLayout.GetRow(Me._logFrame))
    End Function

    ''' <summary>Reads the pointer coordinate along the selected splitter's movement axis.</summary>
    ''' <param name="grip">The history or activity log splitter whose panel is being resized.</param>
    ''' <returns>The current screen X or Y coordinate in pixels.</returns>
    Private Function SplitterPosition(grip As DarkLiveSplitter) As Integer
        Return If(grip.GripOrientation = Orientation.Vertical, System.Windows.Forms.Cursor.Position.X, System.Windows.Forms.Cursor.Position.Y)
    End Function

    ''' <summary>Captures a splitter for dragging and suspends background preview regeneration.</summary>
    ''' <param name="sender">The splitter receiving the pointer press.</param>
    ''' <param name="e">The mouse event data, including the button and client coordinates.</param>
    Private Sub SplitterMouseDown(sender As Object, e As MouseEventArgs)
        If e.Button <> MouseButtons.Left OrElse Me._closing OrElse Me._dragSplitter IsNot Nothing Then Return
        Dim grip As DarkLiveSplitter = DirectCast(sender, DarkLiveSplitter)
        grip.Focus()
        Me._dragSplitter = grip
        Me._dragStart = Me.SplitterPosition(grip)
        Me._dragInitial = Me.SplitterExtent(grip)
        Me._dragDirty = False
        Me.CancelPreview()
        Me.CancelHistoryPreview()
        grip.Capture = True
        Me._splitterTimer.Start()
    End Sub

    ''' <summary>Records the latest requested extent without immediately relaying out all child controls.</summary>
    ''' <param name="sender">The splitter receiving the pointer movement.</param>
    ''' <param name="e">The mouse event data, including the button and client coordinates.</param>
    Private Sub SplitterMouseMove(sender As Object, e As MouseEventArgs)
        If sender IsNot Me._dragSplitter OrElse Me._dragSplitter Is Nothing Then Return
        Dim delta As Integer = Me.SplitterPosition(Me._dragSplitter) - Me._dragStart
        Me._dragPending = Me._dragInitial + If(Me._dragSplitter.GripOrientation = Orientation.Vertical, delta, -delta)
        Me._dragDirty = True
    End Sub

    ''' <summary>Applies the final pointer position and completes the splitter drag.</summary>
    ''' <param name="sender">The splitter receiving the pointer release.</param>
    ''' <param name="e">The mouse event data, including the button and client coordinates.</param>
    Private Sub SplitterMouseUp(sender As Object, e As MouseEventArgs)
        If sender IsNot Me._dragSplitter OrElse e.Button <> MouseButtons.Left Then Return
        Me.SplitterMouseMove(sender, e)
        Me.FinishSplitterDrag()
    End Sub

    ''' <summary>Completes the drag if mouse capture is lost unexpectedly.</summary>
    ''' <param name="sender">The splitter whose mouse capture has changed.</param>
    ''' <param name="e">The event data.</param>
    Private Sub SplitterCaptureChanged(sender As Object, e As EventArgs)
        If Me._dragSplitter IsNot Nothing AndAlso sender Is Me._dragSplitter AndAlso Not Me._dragSplitter.Capture Then Me.FinishSplitterDrag()
    End Sub

    ''' <summary>Applies the latest pending extent or ends a drag that has lost capture.</summary>
    ''' <param name="sender">The timer that coalesces pending live layout updates.</param>
    ''' <param name="e">The event data.</param>
    Private Sub SplitterTick(sender As Object, e As EventArgs)
        If Me._dragSplitter Is Nothing Then
            Me._splitterTimer.Stop()
        ElseIf Not Me._dragSplitter.Capture Then
            Me.FinishSplitterDrag()
        ElseIf Me._dragDirty Then
            Me._dragDirty = False
            Me.ApplySplitterExtent(Me._dragSplitter, Me._dragPending)
        End If
    End Sub

    ''' <summary>Commits the final layout, releases capture and schedules fresh previews for the new bounds.</summary>
    Private Sub FinishSplitterDrag()
        Dim grip As DarkLiveSplitter = Me._dragSplitter
        If grip Is Nothing Then Return
        Me._splitterTimer.Stop()
        If Me._dragDirty Then Me.ApplySplitterExtent(grip, Me._dragPending)
        Me._dragDirty = False
        Me._dragSplitter = Nothing
        grip.Capture = False
        Me.SchedulePreviewRefresh()
        Me.ScheduleHistoryPreview()
    End Sub

    ''' <summary>Adjusts the appropriate panel extent with the arrow keys while respecting the layout limits.</summary>
    ''' <param name="sender">The splitter receiving the keyboard resize command.</param>
    ''' <param name="e">The keyboard event data, including the key code and modifier state.</param>
    Private Sub SplitterKeyDown(sender As Object, e As KeyEventArgs)
        If Me._closing OrElse Me._dragSplitter IsNot Nothing Then Return
        Dim grip As DarkLiveSplitter = DirectCast(sender, DarkLiveSplitter)
        Dim direction As Integer
        If grip.GripOrientation = Orientation.Vertical Then
            If e.KeyCode <> Keys.Left AndAlso e.KeyCode <> Keys.Right Then Return
            direction = If(e.KeyCode = Keys.Left, -1, 1)
        Else
            If e.KeyCode <> Keys.Up AndAlso e.KeyCode <> Keys.Down Then Return
            direction = If(e.KeyCode = Keys.Up, 1, -1)
        End If
        Me.ApplySplitterExtent(grip, Me.SplitterExtent(grip) + direction * DarkTheme.Scale(grip, 16))
        Me.SchedulePreviewRefresh()
        Me.ScheduleHistoryPreview()
        e.Handled = True
        e.SuppressKeyPress = True
    End Sub

    ''' <summary>Clamps the requested extent to usable panel sizes, updates the layout percentages and repaints the affected children.</summary>
    ''' <param name="grip">The history or activity log splitter whose panel is being resized.</param>
    ''' <param name="requested">The desired panel width or height, in device pixels before clamping.</param>
    Private Sub ApplySplitterExtent(grip As DarkLiveSplitter, requested As Integer)
        Dim isHistory As Boolean = grip Is Me._historySplitter
        Dim isProcessing As Boolean = grip Is Me._processingSplitter
        Dim vertical As Boolean = grip.GripOrientation = Orientation.Vertical
        If (isProcessing AndAlso Me._setupHidden) OrElse (Not vertical AndAlso Me._logHidden) Then Return
        Dim layout As DarkReviewLayout = If(isHistory, Me._historyBody, DirectCast(Me._queueLayout, DarkReviewLayout))
        Dim sizes As Integer() = If(vertical, layout.GetColumnWidths(), layout.GetRowHeights())
        Dim first As Integer = If(vertical, 0, layout.GetRow(Me._logFrame))
        Dim second As Integer = If(vertical, 2, 1)
        If sizes.Length <= Math.Max(first, second) Then Return
        Dim total As Integer = sizes(first) + sizes(second)
        If total <= 1 Then Return
        Dim minimum As Integer = Math.Min(DarkTheme.Scale(grip, If(vertical, 140, MinimumLogHeight)), total \ 2)
        Dim otherMinimum As Integer = Math.Min(If(isProcessing, Me.ProcessingEditorMinimumWidth(), DarkTheme.Scale(grip, If(isHistory, 260, 100))), total - minimum)
        Dim extent As Integer = Math.Clamp(requested, minimum, total - otherMinimum)
        If extent = sizes(first) Then Return
        Dim percent As Single = CSng(100.0 * extent / total)
        layout.SuspendLayout()
        Try
            If vertical Then
                layout.ColumnStyles(first).Width = percent
                layout.ColumnStyles(second).Width = 100.0F - percent
            Else
                Me._logAtMinimum = extent = minimum
                Me._logPercent = percent
                layout.RowStyles(first).SizeType = If(Me._logAtMinimum, SizeType.Absolute, SizeType.Percent)
                layout.RowStyles(first).Height = If(Me._logAtMinimum, CSng(minimum), percent)
                layout.RowStyles(second).Height = If(Me._logAtMinimum, 100.0F, 100.0F - percent)
            End If
        Finally
            layout.ResumeLayout(True)
        End Try
        layout.RepaintChildren()
    End Sub

    ''' <summary>Releases the active splitter capture and disposes the coalescing timer.</summary>
    Private Sub DisposeSplitterDrag()
        Dim grip As DarkLiveSplitter = Me._dragSplitter
        Me._dragSplitter = Nothing
        Me._splitterTimer.Dispose()
        If grip IsNot Nothing Then grip.Capture = False
    End Sub
End Class
