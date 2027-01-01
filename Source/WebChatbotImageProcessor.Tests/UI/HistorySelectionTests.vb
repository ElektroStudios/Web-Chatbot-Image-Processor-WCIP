Option Strict On
Option Explicit On
Option Infer Off

Imports System
Imports System.ComponentModel
Imports System.Collections.Generic
Imports System.Drawing
Imports System.Drawing.Imaging
Imports System.IO
Imports System.Runtime.ExceptionServices
Imports System.Threading
Imports System.Windows.Forms

Imports WebChatbotImageProcessor
Imports WebChatbotImageProcessor.Theming

Imports Xunit

''' <summary>Checks history action availability on the actual form controls without opening a browser.</summary>
Public NotInheritable Class HistorySelectionTests

#Region " Constructors "

    ''' <summary>
    ''' Initializes a new instance of the <see cref="HistorySelectionTests"/> class.
    ''' </summary>
    Public Sub New()
    End Sub

#End Region

    ''' <summary>Requires a selected bound history row and an idle application.</summary>
    <Fact>
    Public Sub HistoryActionsTrackSelectionAndBusyState()
        RunSta(Sub()
                   Using form As New MainForm()
                       AssertActionState(form, False)
                       Xunit.Assert.Equal(DarkTheme.Amber, form._resetHistory.AccentColor)
                       Xunit.Assert.NotEqual(form._markRejected.AccentColor, form._resetHistory.AccentColor)
                       form._grid.BindingContext = New BindingContext()
                       Dim entries As New BindingList(Of ImageJob) From {
                           New ImageJob With {.FilePath = "first.png"},
                           New ImageJob With {.FilePath = "second.png"}}
                       form._grid.DataSource = entries
                       Xunit.Assert.Equal(2, form._grid.Rows.Count)
                       form._grid.ClearSelection()
                       AssertActionState(form, False)
                       form._grid.Rows(0).Selected = True
                       AssertActionState(form, True)
                       form._grid.SelectAll()
                       AssertActionState(form, True)
                       form.SetBusy(True)
                       AssertActionState(form, False)
                       form._grid.ClearSelection()
                       form._grid.Rows(1).Selected = True
                       AssertActionState(form, False)
                       form.SetBusy(False)
                       AssertActionState(form, True)
                       form._grid.ClearSelection()
                       AssertActionState(form, False)
                   End Using
               End Sub)
    End Sub

    ''' <summary>Checks Home and End select boundary rows through the grid's real keyboard preprocessing.</summary>
    <Fact>
    Public Sub HomeAndEndNavigateHistoryRows()
        RunSta(Sub()
                   Using form As New MainForm()
                       form._grid.BindingContext = New BindingContext()
                       form._grid.DataSource = New BindingList(Of ImageJob) From {
                           New ImageJob With {.FilePath = "first.png"},
                           New ImageJob With {.FilePath = "second.png"},
                           New ImageJob With {.FilePath = "third.png"}}
                       form._grid.CurrentCell = form._grid.Rows(1).Cells(0)
                       form._grid.Rows(1).Selected = True
                       Dim keyMessage As Message = Message.Create(form._grid.Handle, NativeConstants.WM_KEYDOWN, New IntPtr(CInt(Keys.End)), IntPtr.Zero)
                       Xunit.Assert.True(form._grid.PreProcessMessage(keyMessage))
                       Xunit.Assert.Equal(2, form._grid.CurrentRow.Index)
                       Xunit.Assert.Equal(1, form._grid.SelectedRows.Count)
                       keyMessage = Message.Create(form._grid.Handle, NativeConstants.WM_KEYDOWN, New IntPtr(CInt(Keys.Home)), IntPtr.Zero)
                       Xunit.Assert.True(form._grid.PreProcessMessage(keyMessage))
                       Xunit.Assert.Equal(0, form._grid.CurrentRow.Index)
                       Xunit.Assert.True(form._grid.Rows(0).Selected)
                       Xunit.Assert.Equal(1, form._grid.SelectedRows.Count)
                   End Using
               End Sub)
    End Sub

    ''' <summary>Checks removal of selected records clears stale previews, selects a surviving row and clears the final selection.</summary>
    <Fact>
    Public Sub RemovedHistoryRowsRefreshThePreview()
        RunSta(Sub()
                   Using form As New MainForm()
                       Dim first As New ImageJob With {.FilePath = "first.png"}
                       Dim second As New ImageJob With {.FilePath = "second.png"}
                       form._grid.BindingContext = New BindingContext()
                       form.SynchronizeHistoryRows({first, second})
                       form._grid.CurrentCell = form._grid.Rows(0).Cells(0)
                       form._grid.ClearSelection()
                       form._grid.Rows(0).Selected = True
                       form._historyPreview.ReplaceImages(New Bitmap(8, 8), New Bitmap(8, 8))
                       form.SynchronizeHistoryRows({second})
                       Xunit.Assert.Equal(1, form._grid.Rows.Count)
                       Xunit.Assert.Same(second, form._grid.CurrentRow.DataBoundItem)
                       Xunit.Assert.True(form._grid.Rows(0).Selected)
                       Xunit.Assert.Null(form._historyPreview.OriginalImage)
                       Xunit.Assert.Null(form._historyPreview.GeneratedImage)
                       form.SynchronizeHistoryRows(Array.Empty(Of ImageJob)())
                       Xunit.Assert.Equal(0, form._grid.SelectedRows.Count)
                       Xunit.Assert.Equal("No image selected.", form._historyPreview.AccessibleDescription)
                       AssertActionState(form, False)
                   End Using
               End Sub)
    End Sub

    ''' <summary>Checks startup sizing and balanced preview splitters, preserving prompt editor width constraints on narrow displays.</summary>
    <Fact>
    Public Sub InitialWindowSizeUsesCalculatedMinimumWidth()
        RunSta(Sub()
                   Using form As New MainForm()
                       ' Create the native handle without showing the form or loading provider data.
                       Xunit.Assert.NotEqual(IntPtr.Zero, form.Handle)
                       For Each definition As ProviderDefinition In ProviderCatalog.All
                           form._providerButton.Text = $"&Mode: {definition.DisplayName}"
                           form.Size = New Size(form.MinimumSize.Width + DarkTheme.Scale(form, 100), form.Height)
                           ' Simulate percentages changed by layout before the final startup size is applied.
                           form._queueLayout.ColumnStyles(0).Width = 35.0F
                           form._queueLayout.ColumnStyles(2).Width = 65.0F
                           form._historyBody.ColumnStyles(0).Width = 32.0F
                           form._historyBody.ColumnStyles(2).Width = 68.0F
                           form.ApplyInitialWindowSize()
                           Xunit.Assert.Equal(form.MinimumSize.Width, form.Width)
                           Xunit.Assert.Equal(50.0F, form._historyBody.ColumnStyles(0).Width)
                           Xunit.Assert.Equal(50.0F, form._historyBody.ColumnStyles(2).Width)
                           Xunit.Assert.InRange(form._queueLayout.ColumnStyles(0).Width, 0.0F, 50.0F)
                           Xunit.Assert.True(Math.Abs(form._queueLayout.ColumnStyles(0).Width + form._queueLayout.ColumnStyles(2).Width - 100.0F) < 0.001F)

                           Dim desiredHeight As Integer = DarkTheme.Scale(form, 800)
                           Dim workHeight As Integer = Screen.FromControl(form).WorkingArea.Height
                           If workHeight >= desiredHeight AndAlso form.MinimumSize.Height <= desiredHeight Then
                               Xunit.Assert.Equal(desiredHeight, form.Height)
                           Else
                               Xunit.Assert.True(form.Height >= form.MinimumSize.Height)
                               Xunit.Assert.True(form.Height <= Math.Max(form.MinimumSize.Height, Math.Min(desiredHeight, workHeight)))
                           End If
                       Next
                   End Using
               End Sub)
    End Sub

    ''' <summary>Checks that the toolbar remains on one row at the minimum width and supports horizontal access when the screen constrains that width.</summary>
    <Fact>
    Public Sub DisplayToolbarFitsAtMinimumWindowWidth()
        RunSta(Sub()
                   Using form As New MainForm()
                       ' Create native handles without showing the form or running its startup workflow.
                       Xunit.Assert.NotEqual(IntPtr.Zero, form.Handle)
                       Xunit.Assert.NotEqual(IntPtr.Zero, form.displayActions.Handle)
                       Xunit.Assert.False(form.displayActions.WrapContents)
                       For Each definition As ProviderDefinition In ProviderCatalog.All
                           form._providerButton.Text = $"&Mode: {definition.DisplayName}"
                           For Each hidden As Boolean In New Boolean() {False, True}
                               form._toggleSetup.Text = If(hidden, "Show setu&p", "Hide setu&p")
                               form._toggleLog.Text = If(hidden, "Show &log", "Hide &log")
                               form.Size = New Size(1, form.Height)
                               form.PerformLayout()
                               form._rootLayout.PerformLayout()
                               form.displayActions.PerformLayout()
                               form.displayActions.AutoScrollPosition = Point.Empty
                               Xunit.Assert.True(form.Width >= form.MinimumSize.Width)
                               Dim first As Control = form.displayActions.Controls(0)
                               Dim clientRight As Integer = form.displayActions.ClientSize.Width - form.displayActions.Padding.Right
                               Dim displayRight As Integer = form.displayActions.DisplayRectangle.Right
                               Dim workWidth As Integer = Screen.FromControl(form).WorkingArea.Width
                               For Each child As Control In form.displayActions.Controls
                                   Dim requiredRight As Integer = child.Right + child.Margin.Right
                                   Dim details As String = $"{child.Name}: right={requiredRight}; client={clientRight}; display={displayRight}; form={form.Width}; minimum={form.MinimumSize.Width}; screen={workWidth}."
                                   If requiredRight > clientRight Then
                                       ' Compare the required outer window width, not the clamped MinimumSize,
                                       ' with the working area. WinForms can reserve two pixels when clamping.
                                       Dim requiredWindowWidth As Integer = form.Width + requiredRight - clientRight
                                       Xunit.Assert.True(requiredWindowWidth > workWidth - 2, $"Toolbar exceeds the client width despite available screen space (required window width={requiredWindowWidth}). " & details)
                                       Xunit.Assert.True(form.displayActions.AutoScroll AndAlso form.displayActions.HorizontalScroll.Visible, "Toolbar overflow is not horizontally scrollable. " & details)
                                   End If
                                   Xunit.Assert.True(requiredRight <= displayRight, "Toolbar control exceeds the scrollable layout width. " & details)
                                   Xunit.Assert.True(child.Top < first.Bottom AndAlso child.Bottom > first.Top, child.Name & " is not on the first toolbar row.")
                                   Xunit.Assert.True(child.Bottom + child.Margin.Bottom <= form.displayActions.ClientSize.Height - form.displayActions.Padding.Bottom, child.Name & " exceeds the toolbar height.")
                               Next
                           Next
                       Next
                   End Using
               End Sub)
    End Sub

    ''' <summary>Verifies that switching providers detaches a populated history before binding a shorter or empty history, without stale row indices or cross-provider selections.</summary>
    ''' <param name="nextCount">The number of records in the incoming provider's history.</param>
    <Theory>
    <InlineData(0)>
    <InlineData(3)>
    Public Sub ProviderHistorySwitchDetachesSelectedRows(nextCount As Integer)
        RunSta(Sub()
                   Using form As New MainForm()
                       form._grid.BindingContext = New BindingContext()
                       ' Fail on a real binding error instead of opening the default modal dialog.
                       AddHandler form._grid.DataError, Sub(sender As Object, e As DataGridViewDataErrorEventArgs) e.ThrowException = True
                       Dim outgoing As New List(Of ImageJob)()
                       For index As Integer = 0 To 129
                           outgoing.Add(New ImageJob With {.FilePath = $"chatgpt-{index:D3}.png", .ConversationUrl = $"https://chatgpt.com/c/{index}"})
                       Next
                       form.SynchronizeHistoryRows(outgoing)
                       Xunit.Assert.Equal(130, form._grid.Rows.Count)
                       Dim oldBinding As BindingList(Of ImageJob) = Xunit.Assert.IsType(Of BindingList(Of ImageJob))(form._grid.DataSource)
                       form._grid.CurrentCell = form._grid.Rows(120).Cells(0)
                       form._grid.ClearSelection()
                       form._grid.Rows(120).Selected = True
                       Xunit.Assert.True(form._openChat.Enabled)
                       form.SynchronizeHistoryRows(outgoing)
                       Xunit.Assert.Same(oldBinding, form._grid.DataSource)
                       Xunit.Assert.True(form._grid.Rows(120).Selected)

                       form.ResetHistoryBinding()
                       Xunit.Assert.Null(form._grid.DataSource)
                       Xunit.Assert.Equal(0, form._grid.Rows.Count)
                       Xunit.Assert.Equal(0, form._grid.SelectedRows.Count)
                       Xunit.Assert.Equal(130, oldBinding.Count)
                       Xunit.Assert.Equal(130, outgoing.Count)
                       Xunit.Assert.False(form._openChat.Enabled)
                       AssertActionState(form, False)
                       Xunit.Assert.Equal("No image selected.", form._historyPreview.AccessibleDescription)

                       Dim incoming As New List(Of ImageJob)()
                       For index As Integer = 0 To nextCount - 1
                           incoming.Add(New ImageJob With {.FilePath = $"gemini-{index:D3}.png"})
                       Next
                       form.SynchronizeHistoryRows(incoming)
                       Xunit.Assert.Equal(nextCount, form._grid.Rows.Count)
                       Xunit.Assert.Equal(0, form._grid.SelectedRows.Count)
                       For index As Integer = 0 To nextCount - 1
                           Xunit.Assert.Same(incoming(index), form._grid.Rows(index).DataBoundItem)
                       Next
                       Xunit.Assert.False(form._openChat.Enabled)
                       form.ResetHistoryBinding()
                       form.SynchronizeHistoryRows(outgoing)
                       Xunit.Assert.Equal(130, form._grid.Rows.Count)
                       Xunit.Assert.Equal(0, form._grid.SelectedRows.Count)
                       Xunit.Assert.Equal(130, oldBinding.Count)
                   End Using
               End Sub)
    End Sub

    ''' <summary>Enables conversation opening only for selected rows with actual registered provider URLs.</summary>
    <Fact>
    Public Sub ConversationActionsUseDistinctSelectedUrls()
        RunSta(Sub()
                   Using form As New MainForm()
                       form._grid.BindingContext = New BindingContext()
                       Dim first As String = "https://gemini.google.com/app/first"
                       Dim second As String = "https://chatgpt.com/c/second"
                       Dim entries As New BindingList(Of ImageJob) From {
                           New ImageJob With {.FilePath = "empty.png"},
                           New ImageJob With {.FilePath = "one.png", .ConversationUrl = first},
                           New ImageJob With {.FilePath = "duplicate.png", .ConversationUrl = first},
                           New ImageJob With {.FilePath = "two.png", .ConversationUrl = second},
                           New ImageJob With {.FilePath = "home.png", .ConversationUrl = "https://gemini.google.com/app"},
                           New ImageJob With {.FilePath = "untrusted.png", .ConversationUrl = "https://example.com/c/third"}}
                       form._grid.DataSource = entries
                       form._grid.ClearSelection()
                       Xunit.Assert.False(form._openChat.Enabled)
                       form._grid.Rows(0).Selected = True
                       form._grid.Rows(4).Selected = True
                       form._grid.Rows(5).Selected = True
                       Xunit.Assert.False(form._openChat.Enabled)
                       form._grid.Rows(1).Selected = True
                       Xunit.Assert.True(form._openChat.Enabled)
                       Xunit.Assert.Single(form.SelectedConversationUrls())
                       form._grid.SelectAll()
                       Dim urls As List(Of String) = form.SelectedConversationUrls()
                       Xunit.Assert.Equal(2, urls.Count)
                       Xunit.Assert.Contains(first, urls, StringComparer.OrdinalIgnoreCase)
                       Xunit.Assert.Contains(second, urls, StringComparer.OrdinalIgnoreCase)
                       form._grid.ClearSelection()
                       Xunit.Assert.False(form._openChat.Enabled)
                       Xunit.Assert.Empty(form.SelectedConversationUrls())
                   End Using
               End Sub)
    End Sub

    ''' <summary>Keeps history selection and its empty or multiple-selection states separate from the queue preview.</summary>
    <Fact>
    Public Sub HistorySelectionDoesNotReplaceProcessingImage()
        RunSta(Sub()
                   Using form As New MainForm()
                       Dim processing As New Bitmap(8, 8)
                       form._preview.Image = processing
                       form._fileLabel.Text = "Last queue image: queue.png"
                       form._grid.BindingContext = New BindingContext()
                       form._grid.DataSource = New BindingList(Of ImageJob) From {
                           New ImageJob With {.FilePath = "first.png"},
                           New ImageJob With {.FilePath = "second.png"}}
                       form._grid.ClearSelection()
                       Xunit.Assert.Equal("No image selected.", form._historyPreview.AccessibleDescription)
                       form._grid.Rows(0).Selected = True
                       Xunit.Assert.Equal("Loading image…", form._historyPreview.AccessibleDescription)
                       form._grid.SelectAll()
                       Xunit.Assert.Equal("2 images selected.", form._historyPreview.AccessibleDescription)
                       Xunit.Assert.Null(form._historyPreview.OriginalImage)
                       Xunit.Assert.Null(form._historyPreview.GeneratedImage)
                       Xunit.Assert.False(form._historyShowOriginal.Enabled)
                       Xunit.Assert.False(form._historyShowGenerated.Enabled)
                       Xunit.Assert.False(form._historyShowComparison.Enabled)
                       form._grid.ClearSelection()
                       Xunit.Assert.Equal("No image selected.", form._historyPreview.AccessibleDescription)
                       Xunit.Assert.Same(processing, form._preview.Image)
                       Xunit.Assert.Equal("Last queue image: queue.png", form._fileLabel.Text)
                   End Using
               End Sub)
    End Sub

    ''' <summary>Loads moved originals with the common renderer and releases the source file after decoding.</summary>
    <Fact>
    Public Sub HistoryPreviewLoadsMovedSourceWithoutLockingFile()
        TestWorkspace.Run(Sub(root As String)
                              Dim original As String = Path.Combine(root, "original.png")
                              Dim moved As String = Path.Combine(root, "moved.png")
                              Using bitmap As New Bitmap(320, 160)
                                  bitmap.Save(moved, ImageFormat.Png)
                              End Using
                              Dim frame As PreviewFrame = MainForm.LoadHistoryImage(original, moved, New Size(100, 100), CancellationToken.None)
                              Xunit.Assert.NotNull(frame)
                              Using preview As Bitmap = frame.Bitmap
                                  Xunit.Assert.Equal(New Size(320, 160), frame.OriginalSize)
                                  Xunit.Assert.Equal(New Size(100, 50), preview.Size)
                                  File.Delete(moved)
                                  Xunit.Assert.False(File.Exists(moved))
                              End Using
                              Xunit.Assert.Null(MainForm.LoadHistoryImage(original, moved, New Size(100, 100), CancellationToken.None))
                          End Sub)
    End Sub

    ''' <summary>Checks that history can independently load the archived original and downloaded image, releasing their file handles.</summary>
    <Fact>
    Public Sub HistoryPreviewPairLoadsBothPathsIndependently()
        TestWorkspace.Run(Sub(root As String)
                              Dim original As String = Path.Combine(root, "original.png")
                              Dim moved As String = Path.Combine(root, "archive.png")
                              Dim downloaded As String = Path.Combine(root, "generated.png")
                              Using bitmap As New Bitmap(320, 160)
                                  bitmap.Save(moved, ImageFormat.Png)
                                  bitmap.Save(downloaded, ImageFormat.Png)
                              End Using
                              Using pair As HistoryPreviewPair = MainForm.LoadHistoryPreviewPair(original, moved, downloaded, New Size(100, 100), CancellationToken.None)
                                  Xunit.Assert.NotNull(pair.Original)
                                  Xunit.Assert.NotNull(pair.Generated)
                                  Xunit.Assert.Equal(moved, pair.OriginalPath)
                                  Xunit.Assert.Equal(downloaded, pair.GeneratedPath)
                                  Xunit.Assert.Equal(New Size(100, 50), pair.Original.Bitmap.Size)
                                  Xunit.Assert.Equal(New Size(100, 50), pair.Generated.Bitmap.Size)
                                  File.Delete(moved)
                                  File.Delete(downloaded)
                              End Using
                              Using pair As HistoryPreviewPair = MainForm.LoadHistoryPreviewPair(original, moved, downloaded, New Size(100, 100), CancellationToken.None)
                                  Xunit.Assert.Null(pair.Original)
                                  Xunit.Assert.Null(pair.Generated)
                              End Using
                          End Sub)
    End Sub

    ''' <summary>Checks the default split, image hit testing and bitmap reuse across comparison movements and view changes.</summary>
    <Fact>
    Public Sub ComparisonDividerPreservesCachedImagesAndSelectsTheVisibleSide()
        RunSta(Sub()
                   Using preview As New HistoryComparisonPreview With {.Size = New Size(202, 102)}
                       Dim original As New Bitmap(200, 100)
                       Dim generated As New Bitmap(200, 100)
                       preview.ReplaceImages(original, generated)
                       preview.SetViewMode(HistoryPreviewMode.Comparison)
                       Xunit.Assert.Equal(0.5, preview.RevealPosition)
                       Xunit.Assert.Equal(HistoryPreviewMode.Original, preview.ImageSideAt(New Point(20, 50)).Value)
                       Xunit.Assert.Equal(HistoryPreviewMode.Generated, preview.ImageSideAt(New Point(180, 50)).Value)
                       Xunit.Assert.False(preview.ImageSideAt(New Point(101, 50)).HasValue)
                       preview.SetRevealPosition(0.75)
                       Xunit.Assert.Equal(HistoryPreviewMode.Original, preview.ImageSideAt(New Point(110, 50)).Value)
                       Xunit.Assert.Equal(HistoryPreviewMode.Generated, preview.ImageSideAt(New Point(195, 50)).Value)
                       Xunit.Assert.Same(original, preview.OriginalImage)
                       Xunit.Assert.Same(generated, preview.GeneratedImage)
                       preview.SetViewMode(HistoryPreviewMode.Generated)
                       Xunit.Assert.Equal(HistoryPreviewMode.Generated, preview.ImageSideAt(New Point(20, 50)).Value)
                       preview.SetViewMode(HistoryPreviewMode.Original)
                       Xunit.Assert.Equal(HistoryPreviewMode.Original, preview.ImageSideAt(New Point(180, 50)).Value)
                       preview.SetRevealPosition(-1.0)
                       Xunit.Assert.Equal(0.0, preview.RevealPosition)
                       preview.SetRevealPosition(2.0)
                       Xunit.Assert.Equal(1.0, preview.RevealPosition)
                       preview.ResetDivider()
                       Xunit.Assert.Equal(0.5, preview.RevealPosition)
                       preview.ReplaceImages(Nothing, generated)
                       preview.SetViewMode(HistoryPreviewMode.Comparison)
                       Xunit.Assert.Equal(HistoryPreviewMode.Generated, preview.ViewMode)
                       preview.ReplaceImages(Nothing, Nothing)
                       preview.SetViewMode(HistoryPreviewMode.Comparison)
                       Xunit.Assert.False(preview.ImageSideAt(New Point(20, 50)).HasValue)
                   End Using
               End Sub)
    End Sub

    ''' <summary>Checks the dedicated path editor borders and both splitter orientations without depending on desktop size.</summary>
    <Fact>
    Public Sub EditorFramesAndSplittersUseDedicatedContainers()
        RunSta(Sub()
                   Using form As New MainForm()
                       For Each editor As DarkTextBox In New DarkTextBox() {form._source, form._output, form._chromePath, form._processed}
                           Dim frame As DarkTable = Xunit.Assert.IsType(Of DarkTable)(editor.Parent)
                           Xunit.Assert.NotSame(form._pathsPanel, frame)
                           Xunit.Assert.Same(form._pathsPanel, frame.Parent)
                           Xunit.Assert.True(frame.ShowBorder)
                           Xunit.Assert.Equal(BorderStyle.None, editor.BorderStyle)
                           Xunit.Assert.Equal(1, frame.Controls.Count)
                       Next
                       Xunit.Assert.Equal(Orientation.Vertical, form._historySplitter.GripOrientation)
                       Xunit.Assert.Equal(Orientation.Horizontal, form._logSplitter.GripOrientation)
                       Xunit.Assert.Equal(Orientation.Vertical, form._processingSplitter.GripOrientation)
                       Xunit.Assert.Same(form._queueLayout, form._processingSplitter.Parent)
                       Xunit.Assert.Equal(3, form._queueLayout.ColumnCount)
                       Xunit.Assert.Equal(1, form._queueLayout.GetColumn(form._processingSplitter))
                       Xunit.Assert.Equal(2, form._queueLayout.GetRowSpan(form._processingSplitter))
                       Xunit.Assert.Equal(2, form._queueLayout.GetColumn(form._promptFrame))
                       Xunit.Assert.Equal(3, form._queueLayout.GetColumnSpan(form._logFrame))
                       Dim nameEditor As DarkTextBox = Xunit.Assert.IsType(Of DarkTextBox)(form.Controls.Find("_promptStepName", True)(0))
                       Dim nameFrame As DarkTable = Xunit.Assert.IsType(Of DarkTable)(nameEditor.Parent)
                       Xunit.Assert.True(nameFrame.ShowBorder)
                       Xunit.Assert.Equal(BorderStyle.None, nameEditor.BorderStyle)
                       Xunit.Assert.Equal(1, nameFrame.Controls.Count)
                       Xunit.Assert.IsType(Of DarkSelectionButton)(form.Controls.Find("_promptStepPicker", True)(0))
                       Xunit.Assert.IsType(Of DarkSelectionButton)(form.Controls.Find("_historyResultPicker", True)(0))
                       Xunit.Assert.Same(form._historyBody, form._historyPreview.Parent)
                       Xunit.Assert.Same(form._historyBody, form._gridFrame.Parent)
                       Xunit.Assert.Equal(6, form._queueLayout.RowCount)
                       Xunit.Assert.Equal(3, form._queueLayout.GetRow(form._logSplitter))
                       Xunit.Assert.Equal(5, form._queueLayout.GetRow(form._logFrame))
                       Xunit.Assert.Equal(SizeType.Absolute, form._queueLayout.RowStyles(5).SizeType)
                       Xunit.Assert.Equal(2, form._queueLayout.GetColumnSpan(form._stats))
                       Xunit.Assert.Equal(form._queueLayout.GetRow(form._progress), form._queueLayout.GetRow(form._stats))
                       Xunit.Assert.Empty(form.Controls.Find("_queueProgressCaption", True))
                       Xunit.Assert.Same(form.historyLayout, form._historyStats.Parent)
                       Xunit.Assert.Equal(ButtonGlyph.Add, DirectCast(form.Controls.Find("_addPromptStep", True)(0), DarkButton).Glyph)
                       Xunit.Assert.Equal(ButtonGlyph.Remove, DirectCast(form.Controls.Find("_removePromptStep", True)(0), DarkButton).Glyph)
                       Xunit.Assert.Equal(ButtonGlyph.MoveUp, DirectCast(form.Controls.Find("_upPromptStep", True)(0), DarkButton).Glyph)
                       Xunit.Assert.Equal(ButtonGlyph.MoveDown, DirectCast(form.Controls.Find("_downPromptStep", True)(0), DarkButton).Glyph)
                   End Using
               End Sub)
    End Sub

    ''' <summary>Checks that action buttons, bounded selectors and path-row checkboxes share a height at different font sizes.</summary>
    <Fact>
    Public Sub CompactActionControlsShareHeight()
        RunSta(Sub()
                   Using normalFont As New Font("Segoe UI", 10.0F),
                         largerFont As New Font("Segoe UI", 16.0F),
                         browse As New DarkButton With {.Text = "Browse...", .Glyph = ButtonGlyph.Folder, .Padding = New Padding(8, 0, 8, 0)},
                         action As New DarkButton With {.Text = "Start queue", .Padding = New Padding(12, 6, 12, 6)},
                         selector As New DarkSelectionButton With {.Width = 180},
                         checkBox As New DarkCheckBox With {.Text = "Move originals"}
                       For Each font As Font In New Font() {normalFont, largerFont}
                           browse.Font = font
                           action.Font = font
                           selector.Font = font
                           checkBox.Font = font
                           Dim height As Integer = browse.GetPreferredSize(Size.Empty).Height
                           Xunit.Assert.Equal(DarkTheme.CompactControlHeight(browse), height)
                           Xunit.Assert.Equal(height, action.GetPreferredSize(Size.Empty).Height)
                           Xunit.Assert.Equal(height, checkBox.GetPreferredSize(Size.Empty).Height)
                           Xunit.Assert.Equal(height, selector.Height)
                           Xunit.Assert.Equal(180, selector.Width)
                       Next
                       Xunit.Assert.True(browse.GetPreferredSize(Size.Empty).Height >= DarkTheme.Scale(browse, 26))
                   End Using
               End Sub)
    End Sub

    ''' <summary>Checks that the entire dedicated path frame follows the editor background before handle creation and after enabled-state changes.</summary>
    <Fact>
    Public Sub DisabledPathEditorFrameMatchesEditorBackground()
        RunSta(Sub()
                   Using outer As New DarkTable With {.ShowBorder = True},
                         frame As New DarkTable With {.ShowBorder = True, .BackColor = DarkTheme.Field, .Padding = New Padding(3, 2, 3, 2)},
                         editor As New DarkTextBox With {.BorderStyle = BorderStyle.None, .Enabled = False}
                       outer.Controls.Add(frame)
                       frame.Controls.Add(editor)
                       Xunit.Assert.Equal(DarkTheme.Surface, editor.BackColor)
                       Xunit.Assert.Equal(editor.BackColor, frame.BackColor)
                       Xunit.Assert.Equal(DarkTheme.Window, outer.BackColor)

                       editor.Enabled = True
                       Xunit.Assert.Equal(DarkTheme.Field, editor.BackColor)
                       Xunit.Assert.Equal(editor.BackColor, frame.BackColor)

                       editor.Enabled = False
                       Xunit.Assert.Equal(DarkTheme.Surface, editor.BackColor)
                       Xunit.Assert.Equal(editor.BackColor, frame.BackColor)
                       Xunit.Assert.Equal(DarkTheme.Window, outer.BackColor)
                   End Using
               End Sub)
    End Sub

    ''' <summary>Checks bounded wheel and keyboard navigation on the shared dark selector.</summary>
    <Fact>
    Public Sub DarkSelectorNavigationStopsAtBothEnds()
        RunSta(Sub()
                   Using selector As New DarkSelectionButton()
                       Dim notifications As Integer = 0
                       AddHandler selector.SelectedIndexChanged, Sub() notifications += 1
                       Dim labels As String() = {"First", "Second", "Third"}
                       selector.SetChoices(labels, 0)
                       Xunit.Assert.True(selector.TabStop)
                       selector.ApplyWheelDelta(360)
                       Xunit.Assert.Equal(0, selector.SelectedIndex)
                       Xunit.Assert.Equal(0, notifications)
                       selector.ApplyWheelDelta(-60)
                       Xunit.Assert.Equal(0, selector.SelectedIndex)
                       selector.ApplyWheelDelta(-60)
                       Xunit.Assert.Equal(1, selector.SelectedIndex)
                       selector.ApplyWheelDelta(-480)
                       Xunit.Assert.Equal(2, selector.SelectedIndex)
                       selector.ApplyWheelDelta(-360)
                       Xunit.Assert.Equal(2, selector.SelectedIndex)
                       Xunit.Assert.Equal(2, notifications)
                       selector.ApplyWheelDelta(120)
                       Xunit.Assert.Equal(1, selector.SelectedIndex)
                       selector.ApplyNavigationKey(Keys.Home)
                       selector.ApplyNavigationKey(Keys.Up)
                       Xunit.Assert.Equal(0, selector.SelectedIndex)
                       selector.ApplyNavigationKey(Keys.End)
                       selector.ApplyNavigationKey(Keys.Down)
                       Xunit.Assert.Equal(2, selector.SelectedIndex)
                       Xunit.Assert.Equal(5, notifications)
                       selector.Enabled = False
                       selector.ApplyWheelDelta(120)
                       selector.ApplyNavigationKey(Keys.Home)
                       Xunit.Assert.Equal(2, selector.SelectedIndex)
                       Xunit.Assert.Equal(5, notifications)
                   End Using
               End Sub)
    End Sub

    ''' <summary>Verifies that pausing the activity log preserves its selection and viewport while new colored text is appended.</summary>
    <Fact>
    Public Sub ActivityLogPreservesReadingPositionWhenAutoScrollIsDisabled()
        RunSta(Sub()
                   Using host As New Form With {.ClientSize = New Size(320, 220)}, log As New DarkRichTextBox With {.Dock = DockStyle.Fill, .ReadOnly = True, .WordWrap = False}
                       host.Controls.Add(log)
                       host.Show()
                       For index As Integer = 1 To 100
                           log.AppendActivityLine($"Activity message {index}{Environment.NewLine}", Color.White, Color.White, True)
                       Next
                       log.Select(0, 8)
                       log.ScrollToCaret()
                       Dim readingPosition As Point = log.ReadScrollPosition()
                       Dim selectedText As String = log.SelectedText
                       log.AppendActivityLine("New activity" & Environment.NewLine, Color.Orange, Color.White, False)
                       Xunit.Assert.Equal(readingPosition, log.ReadScrollPosition())
                       Xunit.Assert.Equal(0, log.SelectionStart)
                       Xunit.Assert.Equal(selectedText, log.SelectedText)
                       Xunit.Assert.Contains("New activity", log.Text, StringComparison.OrdinalIgnoreCase)
                       log.AppendActivityLine("Latest activity" & Environment.NewLine, Color.White, Color.White, True)
                       Xunit.Assert.Equal(log.TextLength, log.SelectionStart)
                       Xunit.Assert.Equal(0, log.SelectionLength)
                   End Using
               End Sub)
    End Sub

    ''' <summary>Checks that the log auto-scroll checkbox is enabled by default and precedes the clear button in the same toolbar.</summary>
    <Fact>
    Public Sub ActivityLogAutoScrollControlUsesTheLogToolbar()
        RunSta(Sub()
                   Using form As New MainForm()
                       Xunit.Assert.True(form._logAutoScroll.Checked)
                       Xunit.Assert.Same(form._logActions, form._logAutoScroll.Parent)
                       Xunit.Assert.Same(form._logActions, form._clearLog.Parent)
                       Xunit.Assert.Equal(0, form._logActions.Controls.IndexOf(form._logAutoScroll))
                       Xunit.Assert.Equal(1, form._logActions.Controls.IndexOf(form._clearLog))
                       form.SetBusy(True)
                       Xunit.Assert.True(form._logAutoScroll.Enabled)
                   End Using
               End Sub)
    End Sub

    ''' <summary>Checks the compact main form captions, accessible dropdown role and un-stretched download button.</summary>
    <Fact>
    Public Sub MainFormUsesCompactSetupAndModeCaptions()
        RunSta(Sub()
                   Using form As New MainForm()
                       Xunit.Assert.Equal("Move on success", form._moveOriginals.Text)
                       Xunit.Assert.Equal("&Sign in", form._signIn.Text)
                       Xunit.Assert.Equal("&Mode: ChatGPT", form._providerButton.Text)
                       Xunit.Assert.Equal("ChatGPT settings", form.settingsTab.Text)
                       Xunit.Assert.Equal(ButtonGlyph.Expand, form._providerButton.Glyph)
                       Xunit.Assert.Equal(TextImageRelation.TextBeforeImage, form._providerButton.TextImageRelation)
                       Xunit.Assert.Equal(AccessibleRole.ButtonDropDown, form._providerButton.AccessibleRole)
                       Xunit.Assert.Equal(DockStyle.None, form._openOutput.Dock)
                       Xunit.Assert.Equal(AnchorStyles.Left, form._openOutput.Anchor)
                       Xunit.Assert.True(form._moveOriginals.GetPreferredSize(Size.Empty).Width < form._includeSubdirectories.GetPreferredSize(Size.Empty).Width)
                   End Using
               End Sub)
    End Sub

    ''' <summary>Checks that the mode button and settings tab always use the selected provider's display name.</summary>
    <Fact>
    Public Sub SettingsTabCaptionFollowsProvider()
        RunSta(Sub()
                   Using form As New MainForm()
                       For Each definition As ProviderDefinition In ProviderCatalog.All
                           form.SetProviderPresentation(definition)
                           Xunit.Assert.Equal($"&Mode: {definition.DisplayName}", form._providerButton.Text)
                           Xunit.Assert.Equal($"{definition.DisplayName} settings", form.settingsTab.Text)
                       Next
                   End Using
               End Sub)
    End Sub

    ''' <summary>Checks that a trailing mode chevron stays inside the button and does not overlap its caption, including at a constrained width.</summary>
    <Fact>
    Public Sub ModeButtonKeepsChevronToTheRightOfItsCaption()
        RunSta(Sub()
                   Using font As New Font("Segoe UI", 10.0F),
                         button As New DarkButton With {.AutoSize = False, .Font = font, .Glyph = ButtonGlyph.Expand,
                             .Padding = New Padding(8, 0, 8, 0), .TextImageRelation = TextImageRelation.TextBeforeImage}
                       For Each definition As ProviderDefinition In ProviderCatalog.All
                           button.Text = $"&Mode: {definition.DisplayName}"
                           button.Size = button.GetPreferredSize(Size.Empty)
                           Dim glyphBounds As Rectangle
                           Dim captionBounds As Rectangle = button.GetCaptionBounds(glyphBounds)
                           Dim captionSize As Size = TextRenderer.MeasureText(button.Text, button.Font,
                               New Size(Integer.MaxValue, Integer.MaxValue), TextFormatFlags.SingleLine)
                           Xunit.Assert.True(captionBounds.Width >= captionSize.Width)
                           Xunit.Assert.True(captionBounds.Right < glyphBounds.Left)
                           Xunit.Assert.True(button.ClientRectangle.Contains(glyphBounds))

                           button.Width = DarkTheme.Scale(button, 45)
                           captionBounds = button.GetCaptionBounds(glyphBounds)
                           Xunit.Assert.True(captionBounds.Right <= glyphBounds.Left)
                           Xunit.Assert.True(button.ClientRectangle.Contains(glyphBounds))
                       Next
                   End Using
               End Sub)
    End Sub

    ''' <summary>Checks optimized embedded logos and their independent, non-selectable display.</summary>
    <Fact>
    Public Sub ProviderLogosAreSmallTransparentAndOutsideTheModeButton()
        RunSta(Sub()
                   Using form As New MainForm()
                       Xunit.Assert.Same(form._providerGroup, form._providerIcon.Parent)
                       Xunit.Assert.Same(form._providerGroup, form._providerButton.Parent)
                       Xunit.Assert.Equal(0, form._providerGroup.Controls.IndexOf(form._providerIcon))
                       Xunit.Assert.Equal(1, form._providerGroup.Controls.IndexOf(form._providerButton))
                       Xunit.Assert.False(form._providerIcon.TabStop)
                       Xunit.Assert.False(form._providerIcon.CanSelect)
                       Xunit.Assert.Equal(BorderStyle.None, form._providerIcon.BorderStyle)
                       Xunit.Assert.IsType(Of ProviderLogoPictureBox)(form._providerIcon)
                       Xunit.Assert.True(form._providerIcon.Margin.Right > form._providerButton.Margin.Left)
                       For Each provider As ChatProvider In New ChatProvider() {ChatProvider.Gemini, ChatProvider.ChatGPT}
                           form.SetProviderLogo(provider)
                           Dim logo As Bitmap = Xunit.Assert.IsType(Of Bitmap)(form._providerIcon.Image)
                           Xunit.Assert.Equal(New Size(128, 128), logo.Size)
                           Xunit.Assert.Equal(PixelFormat.Format32bppPArgb, logo.PixelFormat)
                           AssertDownsampledLogo(logo)
                           Xunit.Assert.Equal(0, CInt(logo.GetPixel(0, 0).A))
                           Xunit.Assert.Equal(0, CInt(logo.GetPixel(127, 127).A))
                           Xunit.Assert.Equal(255, CInt(logo.GetPixel(64, 64).A))
                           Xunit.Assert.Equal($"{provider} logo", form._providerIcon.AccessibleName)
                           form.SetProviderLogo(provider)
                           Xunit.Assert.Same(logo, form._providerIcon.Image)
                       Next
                   End Using
               End Sub)
    End Sub

    ''' <summary>Verifies that the downsampled provider logo preserves transparent corners and opaque image content.</summary>
    ''' <param name="logo">The source provider logo bitmap used for the rendering assertion.</param>
    Private Shared Sub AssertDownsampledLogo(logo As Bitmap)
        Using rendered As New Bitmap(24, 24, PixelFormat.Format32bppPArgb)
            Using canvas As Graphics = Graphics.FromImage(rendered)
                canvas.Clear(Color.Transparent)
                ProviderLogoPictureBox.DrawLogo(canvas, logo, New Rectangle(Point.Empty, rendered.Size))
            End Using
            Xunit.Assert.Equal(0, CInt(rendered.GetPixel(0, 0).A))
            Xunit.Assert.Equal(0, CInt(rendered.GetPixel(23, 23).A))
            Xunit.Assert.Equal(255, CInt(rendered.GetPixel(12, 12).A))
            Dim hasAntialiasedEdge As Boolean = False
            For y As Integer = 0 To rendered.Height - 1
                For x As Integer = 0 To rendered.Width - 1
                    Dim alpha As Integer = CInt(rendered.GetPixel(x, y).A)
                    If alpha > 0 AndAlso alpha < 255 Then hasAntialiasedEdge = True
                Next
            Next
            Xunit.Assert.True(hasAntialiasedEdge, "Downsampling must preserve a smooth alpha edge.")
        End Using
    End Sub

    ''' <summary>Preserves the processing context menu target while the original is moved and the queue displays another image.</summary>
    <Fact>
    Public Sub ProcessingMenuPreservesCapturedJobAcrossQueueAdvance()
        TestWorkspace.Run(Sub(root As String)
                              RunSta(Sub()
                                         Dim source As String = Path.Combine(root, "original.png")
                                         Dim moved As String = Path.Combine(root, "archived.png")
                                         Dim nextPath As String = Path.Combine(root, "next.png")
                                         Using bitmap As New Bitmap(8, 8)
                                             bitmap.Save(source, ImageFormat.Png)
                                             bitmap.Save(nextPath, ImageFormat.Png)
                                         End Using
                                         Using form As New MainForm()
                                             Dim first As New ImageJob With {.FilePath = source, .ContentHash = "first-fingerprint"}
                                             Dim second As New ImageJob With {.FilePath = nextPath, .ContentHash = "second-fingerprint"}
                                             form._grid.BindingContext = New BindingContext()
                                             form.SynchronizeHistoryRows({first, second})
                                             form.ShowProcessingPreview(first)
                                             form._preview.Image = New Bitmap(8, 8)
                                             form.CaptureProcessingPreviewMenu()
                                             Xunit.Assert.True(form.previewViewHistory.Enabled)
                                             Xunit.Assert.True(form.previewEdit.Enabled)
                       Xunit.Assert.True(form.previewExplorer.Enabled)
                                             Xunit.Assert.Equal(source, form.CapturedProcessingImagePath())
                                             File.Move(source, moved)
                                             Dim committed As ImageJob = first.Copy()
                                             committed.MovedPath = moved
                                             committed.Status = JobStatus.Completed
                                             form.SynchronizeHistoryRows({committed, second})
                                             ' A new file at the original path must not replace the archived original.
                                             File.Copy(nextPath, source)
                                             form.ShowProcessingPreview(second)
                                             form._preview.Image = New Bitmap(8, 8)
                                             Xunit.Assert.Equal(moved, form.CapturedProcessingImagePath())
                                             Xunit.Assert.True(form.SelectCapturedProcessingHistory())
                                             Xunit.Assert.Same(form.historyTab, form.tabs.SelectedTab)
                                             Xunit.Assert.Equal(1, form._grid.SelectedRows.Count)
                                             Xunit.Assert.Same(committed, form._grid.SelectedRows(0).DataBoundItem)
                                             form.ResetHistoryBinding()
                                             form.SynchronizeHistoryRows({committed})
                                             Xunit.Assert.False(form.SelectCapturedProcessingHistory())
                                             Xunit.Assert.Equal("", form.CapturedProcessingImagePath())
                                         End Using
                                     End Sub)
                          End Sub)
    End Sub

    ''' <summary>Checks CSV selection order, column order, headings, embedded quotes and line breaks without changing the clipboard.</summary>
    <Fact>
    Public Sub SelectedHistoryCsvPreservesDisplayedTextAndSelection()
        RunSta(Sub()
                   Using form As New MainForm()
                       form._grid.BindingContext = New BindingContext()
                       Dim first As New ImageJob With {.FilePath = "a.png", .Detail = "Quoted, ""message""" & vbCrLf & "next line"}
                       Dim second As New ImageJob With {.FilePath = "b.png", .Detail = "Unselected"}
                       Dim third As New ImageJob With {.FilePath = "c.png", .Detail = ""}
                       form.SynchronizeHistoryRows({third, second, first})
                       Xunit.Assert.Equal(3, DirectCast(form._grid.Rows(0).DataBoundItem, ImageJob).HistoryIndex)
                       Xunit.Assert.Equal(2, DirectCast(form._grid.Rows(1).DataBoundItem, ImageJob).HistoryIndex)
                       Xunit.Assert.Equal(1, DirectCast(form._grid.Rows(2).DataBoundItem, ImageJob).HistoryIndex)
                       Xunit.Assert.Equal(DataGridViewColumnSortMode.Programmatic, form.colIndex.SortMode)
                       For Each column As DataGridViewColumn In form._grid.Columns
                           column.Visible = column.DataPropertyName = "FileName" OrElse column.DataPropertyName = "Detail"
                       Next
                       form._grid.Columns("Detail").DisplayIndex = 0
                       form._grid.Columns("FileName").DisplayIndex = 1
                       form._grid.ClearSelection()
                       Xunit.Assert.Equal("", form.BuildSelectedHistoryCsv())
                       form._grid.Rows(2).Selected = True
                       form._grid.Rows(0).Selected = True
                       Dim quote As String = ChrW(34).ToString()
                       Dim expected As String = quote & "Details" & quote & "," & quote & "File" & quote & vbCrLf &
                           quote & "Quoted, " & quote & quote & "message" & quote & quote & vbCrLf & "next line" & quote & "," & quote & "a.png" & quote & vbCrLf &
                           quote & quote & "," & quote & "c.png" & quote
                       Xunit.Assert.Equal(expected, form.BuildSelectedHistoryCsv())
                       Xunit.Assert.Equal(2, form._grid.SelectedRows.Count)
                   End Using
               End Sub)
    End Sub

    ''' <summary>Checks the availability of the history actions against the expected selection state.</summary>
    ''' <param name="form">The main form under test.</param>
    ''' <param name="expected">The expected enabled state of the history mutation buttons.</param>
    Private Shared Sub AssertActionState(form As MainForm, expected As Boolean)
        Xunit.Assert.Equal(expected, form._requeue.Enabled)
        Xunit.Assert.Equal(expected, form._markDone.Enabled)
        Xunit.Assert.Equal(expected, form._markRejected.Enabled)
        Xunit.Assert.Equal(expected, form.historyRequeue.Enabled)
        Xunit.Assert.Equal(expected, form.historyMarkDone.Enabled)
        Xunit.Assert.Equal(expected, form.historyMarkRejected.Enabled)
        Xunit.Assert.Equal(expected, form.historyDelete.Enabled)
    End Sub

    ''' <summary>Runs the supplied UI test on an STA thread and propagates its failure to the test runner.</summary>
    ''' <param name="action">The UI test action to execute on the STA thread.</param>
    Private Shared Sub RunSta(action As Action)
        Dim failure As ExceptionDispatchInfo = Nothing
        Dim worker As New Thread(Sub()
                                     Try
                                         Using context As New ApplicationContext()
                                             Dim started As Boolean = False
                                             Dim idle As EventHandler = Sub(sender As Object, e As EventArgs)
                                                                            If started Then Return
                                                                            started = True
                                                                            Try
                                                                                action()
                                                                            Catch ex As Exception
                                                                                failure = ExceptionDispatchInfo.Capture(ex)
                                                                            Finally
                                                                                context.ExitThread()
                                                                            End Try
                                                                        End Sub
                                             AddHandler Application.Idle, idle
                                             Try
                                                 Application.Run(context)
                                             Finally
                                                 RemoveHandler Application.Idle, idle
                                             End Try
                                         End Using
                                     Catch ex As Exception
                                         failure = ExceptionDispatchInfo.Capture(ex)
                                     End Try
                                 End Sub) With {.IsBackground = True}
        worker.SetApartmentState(ApartmentState.STA)
        worker.Start()
        Xunit.Assert.True(worker.Join(TimeSpan.FromSeconds(30)), "History selection STA test timed out.")
        If failure IsNot Nothing Then failure.Throw()
    End Sub
End Class
