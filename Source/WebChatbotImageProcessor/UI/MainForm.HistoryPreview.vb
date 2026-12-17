Option Strict On
Option Explicit On
Option Infer Off

Imports System
Imports System.Drawing
Imports System.Collections.Generic
Imports System.IO
Imports System.Threading
Imports System.Threading.Tasks
Imports System.Windows.Forms
Imports WebChatbotImageProcessor.Theming

''' <summary>Implements history-specific image selection, preview loading and bitmap ownership.</summary>
Partial Public Class MainForm
    ''' <summary>Debounces history preview reloads after selection or viewport changes.</summary>
    Private ReadOnly _historyPreviewTimer As New System.Windows.Forms.Timer With {.Interval = 150}
    ''' <summary>Cancels the outstanding history preview load when the selection or viewport changes.</summary>
    Private _historyPreviewCancellation As CancellationTokenSource
    ''' <summary>Identifies the current history preview request so stale results can be discarded.</summary>
    Private _historyPreviewRevision As Integer
    ''' <summary>The viewport dimensions associated with the current history preview bitmap.</summary>
    Private _historyPreviewBounds As Size
    ''' <summary>The most recent requested history preview viewport dimensions.</summary>
    Private _historyPendingBounds As Size
    ''' <summary>Tracks outstanding history preview tasks until their completion and cleanup.</summary>
    Private ReadOnly _historyPreviewTasks As New List(Of Task)()
    ''' <summary>The original path of the selected history record.</summary>
    Private _historyPreviewSource As String = ""
    ''' <summary>The alternate archive path of the selected history record, if the original was moved.</summary>
    Private _historyPreviewMoved As String = ""
    ''' <summary>The downloaded generated image path recorded by the selected history job.</summary>
    Private _historyPreviewDownload As String = ""
    ''' <summary>The actual original file path associated with the currently displayed original bitmap.</summary>
    Private _historyDisplayedOriginal As String = ""
    ''' <summary>The actual downloaded file path associated with the currently displayed generated bitmap.</summary>
    Private _historyDisplayedGenerated As String = ""
    ''' <summary>The user's preferred display mode for the current selection, preserved during preview resizing.</summary>
    Private _historyPreferredMode As HistoryPreviewMode = HistoryPreviewMode.Comparison
    ''' <summary>The identity of the selected history record used to detect selection changes.</summary>
    Private _historyPreviewKey As String = ""
    ''' <summary>The selected job revision associated with the preview request.</summary>
    Private _historyPreviewUpdated As DateTimeOffset
    ''' <summary>The text displayed when a history preview bitmap is unavailable or not appropriate.</summary>
    Private _historyPreviewMessage As String = "No image selected."
    ''' <summary>Indicates that the history preview must display its error indicator.</summary>
    Private _historyPreviewError As Boolean
    ''' <summary>Indicates that a single history record is eligible for preview loading.</summary>
    Private _historyPreviewSelected As Boolean

    ''' <summary>Connects the history preview timer, painting and visibility events.</summary>
    Private Sub ConfigureHistoryPreview()
        Me._historyPreview.AccessibleDescription = Me._historyPreviewMessage
        AddHandler Me._historyPreviewTimer.Tick, AddressOf Me.HistoryPreviewTick
        AddHandler Me._historyPreview.SizeChanged, Sub() Me.ScheduleHistoryPreview()
        AddHandler Me._historyPreview.VisibleChanged, AddressOf Me.HistoryPreviewVisibilityChanged
        AddHandler Me._historyPreview.Paint, AddressOf Me.PaintHistoryPreview
        AddHandler Me._historyPreview.MouseDoubleClick, AddressOf Me.HistoryPreviewDoubleClick
        AddHandler Me._historyShowOriginal.Click, Sub() Me.SelectHistoryPreviewMode(HistoryPreviewMode.Original)
        AddHandler Me._historyShowGenerated.Click, Sub() Me.SelectHistoryPreviewMode(HistoryPreviewMode.Generated)
        AddHandler Me._historyShowComparison.Click, Sub() Me.SelectHistoryPreviewMode(HistoryPreviewMode.Comparison)
        Me.UpdateHistoryPreviewMode()
    End Sub

    ' Keep history selection entirely independent of the current processing image.
    ''' <summary>Updates the history preview state from the actual row selection and schedules a load for a single image.</summary>
    Private Sub UpdateHistoryPreview()
        If Me._closing OrElse Me.IsDisposed OrElse Me.Disposing Then Return
        Dim count As Integer = Me._grid.Rows.GetRowCount(DataGridViewElementStates.Selected)
        Dim job As ImageJob = If(count = 1, Me.CurrentHistoryJob(), Nothing)
        Dim key As String = If(job Is Nothing, "", JobKey(job))
        Dim source As String = If(job Is Nothing, "", If(job.FilePath, ""))
        Dim moved As String = If(job Is Nothing, "", If(job.MovedPath, ""))
        Me.SyncHistoryResultSelector(job)
        Dim downloaded As String = Me.SelectedHistoryDownload(job)
        Dim updated As DateTimeOffset = If(job Is Nothing, DateTimeOffset.MinValue, job.Updated)
        If job IsNot Nothing AndAlso Me._historyPreviewSelected AndAlso key = Me._historyPreviewKey AndAlso source = Me._historyPreviewSource AndAlso moved = Me._historyPreviewMoved AndAlso downloaded = Me._historyPreviewDownload Then
            ' Retry a previously unavailable generated image after the selected job changes,
            ' even when its recorded path has not changed.
            If updated <> Me._historyPreviewUpdated AndAlso Me._historyPreview.GeneratedImage Is Nothing AndAlso File.Exists(downloaded) Then
                Me.CancelHistoryPreview()
                Me._historyPreviewBounds = System.Drawing.Size.Empty
            End If
            Me._historyPreviewUpdated = updated
            Me.ScheduleHistoryPreview()
            Return
        End If
        Me.CancelHistoryPreview()
        Me.ClearHistoryPreviewImages()
        Me._historyPreferredMode = HistoryPreviewMode.Comparison
        Me._historyPreview.ResetDivider()
        Me._historyPreviewSelected = job IsNot Nothing
        Me._historyPreviewKey = key
        Me._historyPreviewUpdated = updated
        Me._historyPreviewSource = source
        Me._historyPreviewMoved = moved
        Me._historyPreviewDownload = downloaded
        Me._historyPreviewBounds = System.Drawing.Size.Empty
        Me._historyPreviewError = False
        Me._historyPreviewMessage = If(count > 1, $"{DisplayFormatting.Number(count)} images selected.", If(job Is Nothing, "No image selected.", "Loading image…"))
        Me._historyPreview.AccessibleDescription = Me._historyPreviewMessage
        Me._historyPreview.Invalidate()
        Me.ScheduleHistoryPreview()
    End Sub

    ''' <summary>Clears both displayed bitmaps and paths so obsolete images cannot be opened after a selection change.</summary>
    Private Sub ClearHistoryPreviewImages()
        Me._historyDisplayedOriginal = ""
        Me._historyDisplayedGenerated = ""
        Me._historyPreview.ReplaceImages(Nothing, Nothing)
        Me.UpdateHistoryPreviewMode()
    End Sub

    ''' <summary>Records the requested image view and updates the viewport and mode buttons without reloading files.</summary>
    ''' <param name="mode">The selected original, generated or comparison view.</param>
    Private Sub SelectHistoryPreviewMode(mode As HistoryPreviewMode)
        Me._historyPreferredMode = mode
        Me.UpdateHistoryPreviewMode()
    End Sub

    ''' <summary>Enables only available image views and highlights the current view using the shared theme accent.</summary>
    Private Sub UpdateHistoryPreviewMode()
        Dim hasOriginal As Boolean = Me._historyPreview.OriginalImage IsNot Nothing
        Dim hasGenerated As Boolean = Me._historyPreview.GeneratedImage IsNot Nothing
        Me._historyPreview.SetViewMode(Me._historyPreferredMode)
        Dim mode As HistoryPreviewMode = Me._historyPreview.ViewMode
        Me._historyShowOriginal.Enabled = hasOriginal
        Me._historyShowGenerated.Enabled = hasGenerated
        Me._historyShowComparison.Enabled = hasOriginal AndAlso hasGenerated
        Me._historyShowOriginal.AccentColor = If(hasOriginal AndAlso mode = HistoryPreviewMode.Original, DarkTheme.Blue, Color.Empty)
        Me._historyShowGenerated.AccentColor = If(hasGenerated AndAlso mode = HistoryPreviewMode.Generated, DarkTheme.Blue, Color.Empty)
        Me._historyShowComparison.AccentColor = If(hasOriginal AndAlso hasGenerated AndAlso mode = HistoryPreviewMode.Comparison, DarkTheme.Blue, Color.Empty)
    End Sub

    ''' <summary>Opens the actual image visible beneath a left-button double-click, ignoring the divider and letterboxing.</summary>
    ''' <param name="sender">The history comparison viewport.</param>
    ''' <param name="e">The mouse event containing the pointer location.</param>
    Private Sub HistoryPreviewDoubleClick(sender As Object, e As MouseEventArgs)
        If e.Button <> MouseButtons.Left Then Return
        Dim side As HistoryPreviewMode? = Me._historyPreview.ImageSideAt(e.Location)
        If Not side.HasValue Then Return
        Dim filePath As String = If(side.Value = HistoryPreviewMode.Original, Me._historyDisplayedOriginal, Me._historyDisplayedGenerated)
        If filePath.Length = 0 Then Return
        Me.GuardSync(Sub() OpenImageEditor(filePath))
    End Sub

    ''' <summary>Invalidates the pending history preview request and cancels its background load.</summary>
    Private Sub CancelHistoryPreview()
        Me._historyPreviewRevision += 1
        Me._historyPreviewTimer.Stop()
        Me._historyPreviewCancellation?.Cancel()
        Me._historyPendingBounds = System.Drawing.Size.Empty
    End Sub

    ''' <summary>Starts or suspends history preview refreshes according to the preview's visibility.</summary>
    ''' <param name="sender">The history preview control whose visibility changed.</param>
    ''' <param name="e">The event data.</param>
    Private Sub HistoryPreviewVisibilityChanged(sender As Object, e As EventArgs)
        If Me._closing OrElse Me.IsDisposed OrElse Me.Disposing Then Return
        If Me._historyPreview.Visible Then
            Me._historyPreviewBounds = System.Drawing.Size.Empty
            Me.ScheduleHistoryPreview()
        Else
            Me.CancelHistoryPreview()
        End If
    End Sub

    ''' <summary>Debounces image loading until the history preview viewport has settled.</summary>
    Private Sub ScheduleHistoryPreview()
        If Me._closing OrElse Me.IsDisposed OrElse Me.Disposing OrElse Me._historyPreview Is Nothing OrElse Not Me._historyPreviewSelected OrElse Me._previewResizing OrElse Me._dragSplitter IsNot Nothing OrElse Not Me._historyPreview.Visible OrElse Not Me._historyPreview.IsHandleCreated OrElse Me.WindowState = FormWindowState.Minimized Then Return
        Dim bounds As Size = Me._historyPreview.ClientSize
        If bounds.Width <= 2 OrElse bounds.Height <= 2 OrElse bounds = Me._historyPreviewBounds OrElse bounds = Me._historyPendingBounds Then Return
        Me._historyPreviewTimer.Stop()
        Me._historyPreviewTimer.Start()
    End Sub

    ''' <summary>Starts the pending history preview refresh when the debounce interval expires.</summary>
    ''' <param name="sender">The timer that debounces history preview loading.</param>
    ''' <param name="e">The event data.</param>
    Private Sub HistoryPreviewTick(sender As Object, e As EventArgs)
        Me._historyPreviewTimer.Stop()
        Me._historyPreviewTasks.RemoveAll(Function(item As Task) item.IsCompleted)
        Me._historyPreviewTasks.Add(Me.RefreshHistoryPreviewAsync())
    End Sub

    ''' <summary>Loads both fitted history images on a worker and applies them only if the selection and viewport are still current.</summary>
    ''' <returns>A task that represents completion of the asynchronous operation.</returns>
    Private Async Function RefreshHistoryPreviewAsync() As Task
        If Me._closing OrElse Me.IsDisposed OrElse Me.Disposing OrElse Me._previewResizing OrElse Me._dragSplitter IsNot Nothing OrElse Not Me._historyPreview.Visible OrElse Not Me._historyPreviewSelected Then Return
        Dim bounds As Size = Me._historyPreview.ClientSize
        If bounds.Width <= 2 OrElse bounds.Height <= 2 OrElse bounds = Me._historyPreviewBounds OrElse bounds = Me._historyPendingBounds Then Return
        Me.CancelHistoryPreview()
        Dim revision As Integer = Me._historyPreviewRevision
        Dim cancellation As New CancellationTokenSource()
        Me._historyPreviewCancellation = cancellation
        Me._historyPendingBounds = bounds
        Dim source As String = Me._historyPreviewSource
        Dim moved As String = Me._historyPreviewMoved
        Dim downloaded As String = Me._historyPreviewDownload
        Dim viewport As New Size(bounds.Width - 2, bounds.Height - 2)
        Dim rendered As HistoryPreviewPair = Nothing
        Try
            rendered = Await Task.Run(Function() LoadHistoryPreviewPair(source, moved, downloaded, viewport, cancellation.Token), cancellation.Token).ConfigureAwait(True)
            If Me._closing OrElse Me.IsDisposed OrElse Me.Disposing OrElse revision <> Me._historyPreviewRevision OrElse cancellation.IsCancellationRequested Then Return
            Me._historyPreviewBounds = bounds
            If rendered.Original Is Nothing AndAlso rendered.Generated Is Nothing Then
                Me.ShowHistoryPreviewError()
            Else
                Me._historyDisplayedOriginal = If(rendered.Original Is Nothing, "", rendered.OriginalPath)
                Me._historyDisplayedGenerated = If(rendered.Generated Is Nothing, "", rendered.GeneratedPath)
                Me._historyPreview.ReplaceImages(rendered.Original?.Bitmap, rendered.Generated?.Bitmap)
                If rendered.Original IsNot Nothing Then rendered.Original.Bitmap = Nothing
                If rendered.Generated IsNot Nothing Then rendered.Generated.Bitmap = Nothing
                Me._historyPreviewError = False
                Me._historyPreviewMessage = ""
                Me._historyPreview.AccessibleDescription = $"{Path.GetFileName(source)} — {If(rendered.Original IsNot Nothing, "original available", "original unavailable")}; {If(rendered.Generated IsNot Nothing, "AI-generated image available", "AI-generated image unavailable")}"
                Me.UpdateHistoryPreviewMode()
            End If
            If bounds <> Me._historyPreview.ClientSize Then Me.ScheduleHistoryPreview()
        Catch ex As OperationCanceledException
            ' Replaced selection, resize or shutdown.
        Catch ex As Exception
            If revision = Me._historyPreviewRevision AndAlso Not Me._closing AndAlso Not Me.IsDisposed AndAlso Not Me.Disposing Then
                Me._historyPreviewBounds = bounds
                Me.ShowHistoryPreviewError()
                System.Diagnostics.Trace.TraceWarning("History preview unavailable: " & ex.Message)
            End If
        Finally
            If rendered IsNot Nothing Then rendered.Dispose()
            If Object.ReferenceEquals(Me._historyPreviewCancellation, cancellation) Then
                Me._historyPreviewCancellation = Nothing
                Me._historyPendingBounds = System.Drawing.Size.Empty
            End If
            cancellation.Dispose()
        End Try
    End Function

    ''' <summary>Loads the original and generated preview independently, retaining the actual file paths and releasing partial results on cancellation.</summary>
    ''' <param name="source">The original source file path.</param>
    ''' <param name="moved">The alternate archived original path.</param>
    ''' <param name="downloaded">The downloaded AI-generated image path recorded in history.</param>
    ''' <param name="bounds">The maximum viewport dimensions.</param>
    ''' <param name="token">The cancellation token for this preview request.</param>
    ''' <returns>An independently owned pair of fitted previews; either image may be unavailable.</returns>
    ''' <exception cref="OperationCanceledException">The request was cancelled.</exception>
    Friend Shared Function LoadHistoryPreviewPair(source As String, moved As String, downloaded As String, bounds As Size, token As CancellationToken) As HistoryPreviewPair
        Dim pair As New HistoryPreviewPair()
        Try
            token.ThrowIfCancellationRequested()
            pair.OriginalPath = If(File.Exists(source), source, If(moved, ""))
            pair.Original = LoadHistoryImage(pair.OriginalPath, "", bounds, token)
            If pair.Original Is Nothing AndAlso Not String.Equals(pair.OriginalPath, moved, StringComparison.OrdinalIgnoreCase) AndAlso File.Exists(moved) Then
                pair.OriginalPath = moved
                pair.Original = LoadHistoryImage(moved, "", bounds, token)
            End If
            pair.GeneratedPath = If(downloaded, "")
            pair.Generated = LoadAvailableHistoryPreview(pair.GeneratedPath, bounds, token)
            token.ThrowIfCancellationRequested()
            Return pair
        Catch
            pair.Dispose()
            Throw
        End Try
    End Function

    ''' <summary>Loads one optional history image without letting a missing or invalid file prevent the other image from being displayed.</summary>
    ''' <param name="filePath">The recorded image path, which may be empty.</param>
    ''' <param name="bounds">The maximum viewport dimensions.</param>
    ''' <param name="token">The cancellation token for this preview request.</param>
    ''' <returns>The fitted preview, or Nothing when the file is absent or unreadable.</returns>
    ''' <exception cref="OperationCanceledException">The request was cancelled.</exception>
    Private Shared Function LoadAvailableHistoryPreview(filePath As String, bounds As Size, token As CancellationToken) As PreviewFrame
        Try
            Return PreviewRenderer.Load(filePath, bounds, token)
        Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException OrElse TypeOf ex Is ArgumentException OrElse TypeOf ex Is System.Runtime.InteropServices.ExternalException OrElse TypeOf ex Is OutOfMemoryException
            ' GDI+ can report unsupported or corrupt image formats as OutOfMemoryException.
            System.Diagnostics.Trace.TraceWarning("History image unavailable: " & filePath & " — " & ex.Message)
            Return Nothing
        End Try
    End Function

    ''' <summary>Loads an independently owned, viewport-sized preview from the source or its moved path.</summary>
    ''' <param name="source">Original source path.</param>
    ''' <param name="moved">Recorded destination path when the source was moved.</param>
    ''' <param name="bounds">Current preview viewport.</param>
    ''' <param name="token">Cancellation token.</param>
    ''' <returns>A preview frame, or Nothing when neither path exists.</returns>
    ''' <exception cref="OperationCanceledException">The request was cancelled.</exception>
    Friend Shared Function LoadHistoryImage(source As String, moved As String, bounds As Size, token As CancellationToken) As PreviewFrame
        token.ThrowIfCancellationRequested()
        Dim pathName As String = If(File.Exists(source), source, moved)
        If Not File.Exists(pathName) Then Return Nothing
        Return LoadAvailableHistoryPreview(pathName, bounds, token)
    End Function

    ''' <summary>Clears the history preview bitmaps and displays the unavailable-image state.</summary>
    Private Sub ShowHistoryPreviewError()
        Me.ClearHistoryPreviewImages()
        Me._historyPreviewError = True
        Me._historyPreviewMessage = "Image unavailable."
        Me._historyPreview.AccessibleDescription = Me._historyPreviewMessage
        Me._historyPreview.Invalidate()
    End Sub

    ''' <summary>Draws the history selection or error message without allocating a placeholder bitmap.</summary>
    ''' <param name="sender">The history preview control requesting painting.</param>
    ''' <param name="e">The painting event data, including the graphics surface and clip rectangle.</param>
    Private Sub PaintHistoryPreview(sender As Object, e As PaintEventArgs)
        If Me._historyPreview.OriginalImage IsNot Nothing OrElse Me._historyPreview.GeneratedImage IsNot Nothing OrElse String.IsNullOrEmpty(Me._historyPreviewMessage) Then Return
        Dim bounds As Rectangle = Rectangle.Inflate(Me._historyPreview.ClientRectangle, -DarkTheme.Scale(Me, 8), -DarkTheme.Scale(Me, 8))
        If bounds.Width <= 0 OrElse bounds.Height <= 0 Then Return
        If Me._historyPreviewError Then
            Dim iconSize As Integer = Math.Min(DarkTheme.Scale(Me, 40), Math.Min(bounds.Width, bounds.Height \ 2))
            If iconSize > 0 Then
                Dim iconBounds As New Rectangle(bounds.X + (bounds.Width - iconSize) \ 2, bounds.Y + Math.Max(0, (bounds.Height - iconSize - Me.Font.Height * 2) \ 2), iconSize, iconSize)
                e.Graphics.DrawIcon(SystemIcons.Error, iconBounds)
                Dim top As Integer = iconBounds.Bottom + DarkTheme.Scale(Me, 6)
                bounds = New Rectangle(bounds.X, top, bounds.Width, Math.Max(0, bounds.Bottom - top))
            End If
        End If
        If bounds.Height <= 0 Then Return
        TextRenderer.DrawText(e.Graphics, Me._historyPreviewMessage, Me.Font, bounds, If(Me._historyPreviewError, DarkTheme.Red, DarkTheme.Muted), TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter Or TextFormatFlags.WordBreak Or TextFormatFlags.NoPrefix)
    End Sub

    ''' <summary>Cancels pending history preview work and releases its timer and owned bitmap.</summary>
    Private Sub DisposeHistoryPreview()
        Me.CancelHistoryPreview()
        Me._historyPreviewTimer.Dispose()
        If Me._historyPreview IsNot Nothing Then Me._historyPreview.ReplaceImages(Nothing, Nothing)
    End Sub
End Class
