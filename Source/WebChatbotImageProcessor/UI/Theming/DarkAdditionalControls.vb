Imports System.Collections.Generic
Imports System.ComponentModel
Imports System.Linq
Imports System.Drawing
Imports System.Runtime.InteropServices
Imports System.Windows.Forms
Imports System.Text.RegularExpressions

Namespace Theming
    ''' <summary>Applies native dark control styling and paints non-client borders without replacing Windows text rendering.</summary>
    Friend Module DarkNative
        ''' <summary>Calls the Windows theme API to associate a theme class with a native control.</summary>
        ''' <param name="hwnd">The native window handle.</param>
        ''' <param name="subAppName">The application theme class name to assign to the native window.</param>
        ''' <param name="subIdList">The optional semicolon-delimited list of theme identifiers.</param>
        ''' <returns>The HRESULT returned by the native theme API.</returns>
        <DllImport("uxtheme.dll", CharSet:=CharSet.Unicode, ExactSpelling:=True)>
        Private Function SetWindowTheme(hwnd As IntPtr, subAppName As String, subIdList As String) As Integer
        End Function

        ''' <summary>Obtains a device context that includes the window's non-client area.</summary>
        ''' <param name="hwnd">The native window handle.</param>
        ''' <returns>A device context handle, or IntPtr.Zero if acquisition fails.</returns>
        <DllImport("user32.dll", ExactSpelling:=True)>
        Private Function GetWindowDC(hwnd As IntPtr) As IntPtr
        End Function
        ''' <summary>Releases a device context acquired from a window.</summary>
        ''' <param name="hwnd">The native window handle.</param>
        ''' <param name="dc">The window device context handle to release.</param>
        ''' <returns>The native success indicator, which is 1 on success and 0 on failure.</returns>
        <DllImport("user32.dll", ExactSpelling:=True)>
        Private Function ReleaseDC(hwnd As IntPtr, dc As IntPtr) As Integer
        End Function

        ' Native edit/grid controls retain their native client painting and scrollbars.
        ' Replace only the one-pixel non-client border, not the text rendering.
        ''' <summary>Paints the native control non-client border without replacing its client rendering.</summary>
        ''' <param name="control">The control to theme or paint.</param>
        '''
        ''' <exception cref="ArgumentNullException">The native control is Nothing.</exception>
        Public Sub PaintBorder(control As Control)
            ArgumentNullException.ThrowIfNull(control)
            If Not control.IsHandleCreated OrElse control.Width < 2 OrElse control.Height < 2 Then Return
            Dim dc As IntPtr = GetWindowDC(control.Handle)
            If dc = IntPtr.Zero Then Return
            Try
                Using canvas As Graphics = Graphics.FromHdc(dc)
                    DarkTheme.Outline(canvas, New Rectangle(0, 0, control.Width, control.Height), If(control.Enabled AndAlso control.Focused, DarkTheme.Blue, DarkTheme.Border))
                End Using
            Finally
                Dim ignored As Integer = ReleaseDC(control.Handle, dc)
            End Try
        End Sub

        ' Best effort: some native Windows scrollbar themes vary by OS build.
        ''' <summary>Requests a dark native theme when the current Windows version supports it.</summary>
        ''' <param name="control">The control to theme or paint.</param>
        '''
        ''' <exception cref="ArgumentNullException">The native control is Nothing.</exception>
        Public Sub Apply(control As Control)
            ArgumentNullException.ThrowIfNull(control)
            If LicenseManager.UsageMode = LicenseUsageMode.Designtime Then Return
            If Not control.IsHandleCreated OrElse Not OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763) Then Return
            Try
                Dim result As Integer = SetWindowTheme(control.Handle, "DarkMode_Explorer", Nothing)
                If result < 0 Then System.Diagnostics.Trace.TraceWarning($"Dark control theme unavailable: 0x{result:X8}.")
            Catch ex As DllNotFoundException
            Catch ex As EntryPointNotFoundException
            End Try
        End Sub
    End Module

    ''' <summary>Provides a context menu with the shared dark renderer.</summary>
    Public Class DarkContextMenu
        Inherits ContextMenuStrip

        ''' <summary>The button owning a toggled drop-down, or Nothing for an ordinary context menu.</summary>
        Private _toggleOwner As Control

        ''' <summary>Shows this menu as a button-owned drop-down.</summary>
        ''' <param name="owner">The button that opens and closes the menu.</param>
        Friend Sub ShowFrom(owner As Control)
            Me._toggleOwner = owner
            Me.Show(owner, New Point(0, owner.Height))
        End Sub

        ''' <summary>Determines whether an owner click should be handled by the button rather than WinForms' automatic dismissal.</summary>
        ''' <param name="reason">The proposed close reason.</param>
        ''' <param name="buttons">The currently pressed mouse buttons.</param>
        ''' <param name="overOwner">Whether the pointer is over the enabled owner button.</param>
        ''' <returns>True only for a left-button press on the owner.</returns>
        Friend Shared Function DeferOwnerDismissal(reason As ToolStripDropDownCloseReason, buttons As MouseButtons, overOwner As Boolean) As Boolean
            Return reason = ToolStripDropDownCloseReason.AppClicked AndAlso (buttons And MouseButtons.Left) = MouseButtons.Left AndAlso overOwner
        End Function

        ''' <summary>Lets the owner button close an open drop-down exactly once on its next click.</summary>
        ''' <param name="e">The proposed dismissal event.</param>
        Protected Overrides Sub OnClosing(e As ToolStripDropDownClosingEventArgs)
            MyBase.OnClosing(e)
            Dim owner As Control = Me._toggleOwner
            If owner IsNot Nothing AndAlso Not owner.IsDisposed AndAlso owner.Enabled AndAlso owner.Visible AndAlso
               DeferOwnerDismissal(e.CloseReason, Control.MouseButtons, owner.ClientRectangle.Contains(owner.PointToClient(Control.MousePosition))) Then
                e.Cancel = True
            End If
        End Sub

        ''' <summary>Clears the owner after dismissal, leaving ordinary context menus unaffected.</summary>
        ''' <param name="e">The completed dismissal event.</param>
        Protected Overrides Sub OnClosed(e As ToolStripDropDownClosedEventArgs)
            Me._toggleOwner = Nothing
            MyBase.OnClosed(e)
        End Sub

        ''' <summary>Initializes a new instance of the <see cref="DarkContextMenu"/> class.</summary>
        ''' <remarks>Initializes the themed context menu.</remarks>
        Public Sub New()
            Me.Configure()
        End Sub

        ''' <summary>Initializes a new instance of the <see cref="DarkContextMenu"/> class.</summary>
        ''' <param name="container">The component container that owns this menu.</param>
        ''' <remarks>Initializes the themed context menu.</remarks>
        Public Sub New(container As IContainer)
            Me.New()
            If container IsNot Nothing Then container.Add(Me)
        End Sub

        ''' <summary>Applies the shared renderer, palette and image sizing to the context menu.</summary>
        Private Sub Configure()
            Me.DoubleBuffered = True
            Me.Renderer = New DarkMenuRenderer()
            Me.BackColor = DarkTheme.Surface
            Me.ForeColor = DarkTheme.TextColor
            Me.ShowImageMargin = True
            Me.ImageScalingSize = New Size(20, 20)
        End Sub
    End Class

    ''' <summary>Provides a themed menu item with an optional vector glyph.</summary>
    Public Class DarkMenuItem
        Inherits ToolStripMenuItem
        ''' <summary>The vector glyph currently assigned to the menu item.</summary>
        Private currentGlyph As ButtonGlyph
        ''' <summary>The generated glyph bitmap owned by the menu item and released when replaced or disposed.</summary>
        Private ownedImage As Bitmap

        ''' <summary>Gets or sets the glyph shown by this control.</summary>
        <DefaultValue(ButtonGlyph.None)>
        Public Property Glyph As ButtonGlyph
            Get
                Return Me.currentGlyph
            End Get
            Set(value As ButtonGlyph)
                If value <> Me.currentGlyph Then
                    Me.currentGlyph = value
                    Dim previous As Bitmap = Me.ownedImage
                    Me.ownedImage = If(value = ButtonGlyph.None, Nothing, ButtonGlyphs.CreateImage(value))
                    Me.Image = Me.ownedImage
                    If previous IsNot Nothing Then previous.Dispose()
                End If
            End Set
        End Property

        ''' <summary>Initializes a new instance of the <see cref="DarkMenuItem"/> class.</summary>
        ''' <remarks>Initializes the themed menu item.</remarks>
        Public Sub New()
            Me.ForeColor = DarkTheme.TextColor
            Me.BackColor = DarkTheme.Surface
        End Sub

        ''' <summary>Releases resources owned by the control and delegates the remaining cleanup to the base class.</summary>
        ''' <param name="disposing">True to release managed resources as well as native resources; otherwise, False.</param>
        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing AndAlso Me.ownedImage IsNot Nothing Then
                Me.Image = Nothing
                Me.ownedImage.Dispose()
                Me.ownedImage = Nothing
            End If
            MyBase.Dispose(disposing)
        End Sub
    End Class

    ''' <summary>Provides a dark-themed tab page.</summary>
    Public Class DarkTabPage
        Inherits TabPage
        ''' <summary>Initializes a new instance of the <see cref="DarkTabPage"/> class.</summary>
        ''' <remarks>Initializes the themed tab page.</remarks>
        Public Sub New()
            Me.DoubleBuffered = True
            Me.SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw, True)
            Me.UseVisualStyleBackColor = False
            Me.BackColor = DarkTheme.Window
            Me.ForeColor = DarkTheme.TextColor
        End Sub
    End Class

    ''' <summary>Provides a dark-themed tab control with custom header painting.</summary>
    Public Class DarkTabControl
        Inherits TabControl
        ''' <summary>Initializes a new instance of the <see cref="DarkTabControl"/> class.</summary>
        ''' <remarks>Initializes the themed tab control.</remarks>
        Public Sub New()
            Me.DoubleBuffered = True
            Me.SetStyle(ControlStyles.UserPaint Or ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw, True)
            Me.DrawMode = TabDrawMode.Normal
            Me.SizeMode = TabSizeMode.Normal
            Me.Padding = New Point(16, 5)
            Me.BackColor = DarkTheme.Window
            Me.ForeColor = DarkTheme.TextColor
        End Sub

        ''' <summary>Controls whether the tab control draws a border around its selected page.</summary>
        Private pageBorderVisible As Boolean = True
        ''' <summary>Gets or sets whether the tab page border is painted.</summary>
        <DefaultValue(True), DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)>
        Public Property ShowPageBorder As Boolean
            Get
                Return Me.pageBorderVisible
            End Get
            Set(value As Boolean)
                Me.pageBorderVisible = value
                Me.Invalidate()
            End Set
        End Property

        ''' <summary>Applies the required native theme or window attributes when the control handle is created.</summary>
        ''' <param name="e">The event data.</param>
        Protected Overrides Sub OnHandleCreated(e As EventArgs)
            MyBase.OnHandleCreated(e)
            DarkNative.Apply(Me)
        End Sub

        ''' <summary>Refreshes the tab control and its page border after the selected tab changes.</summary>
        ''' <param name="e">The event data.</param>
        Protected Overrides Sub OnSelectedIndexChanged(e As EventArgs)
            MyBase.OnSelectedIndexChanged(e)
            If Me.SelectedTab IsNot Nothing Then Me.SelectedTab.Invalidate(True)
            Me.Invalidate()
        End Sub

        ''' <summary>Refreshes the focus indicator after the control receives keyboard focus.</summary>
        ''' <param name="e">The event data.</param>
        Protected Overrides Sub OnGotFocus(e As EventArgs)
            MyBase.OnGotFocus(e)
            Me.Invalidate()
        End Sub

        ''' <summary>Refreshes the focus indicator after the control loses keyboard focus.</summary>
        ''' <param name="e">The event data.</param>
        Protected Overrides Sub OnLostFocus(e As EventArgs)
            MyBase.OnLostFocus(e)
            Me.Invalidate()
        End Sub

        ''' <summary>Gets the native tab control creation parameters with the additional window styles required by its custom rendering.</summary>
        Protected Overrides ReadOnly Property CreateParams As CreateParams
            Get
                Dim parameters As CreateParams = MyBase.CreateParams
                parameters.Style = parameters.Style Or &H2000000 ' WS_CLIPCHILDREN
                Return parameters
            End Get
        End Property

        ''' <summary>Handles background painting according to the control's custom buffered rendering strategy.</summary>
        ''' <param name="e">The painting event data, including the graphics surface and clip rectangle.</param>
        Protected Overrides Sub OnPaintBackground(e As PaintEventArgs)
            Dim saved As System.Drawing.Drawing2D.GraphicsState = e.Graphics.Save()
            Try
                If Me.SelectedTab IsNot Nothing Then e.Graphics.ExcludeClip(Me.SelectedTab.Bounds)
                Using brush As New SolidBrush(DarkTheme.Window)
                    e.Graphics.FillRectangle(brush, e.ClipRectangle)
                End Using
            Finally
                e.Graphics.Restore(saved)
            End Try
        End Sub

        ''' <summary>Paints the dark tab headers and selected page border.</summary>
        ''' <param name="e">The painting event data, including the graphics surface and clip rectangle.</param>
        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            Dim saved As System.Drawing.Drawing2D.GraphicsState = e.Graphics.Save()
            Try
                If Me.SelectedTab IsNot Nothing Then e.Graphics.ExcludeClip(Me.SelectedTab.Bounds)
                Dim pageBounds As Rectangle = Rectangle.Inflate(Me.DisplayRectangle, 1, 1)
                If Me.ShowPageBorder Then DarkTheme.Outline(e.Graphics, pageBounds, DarkTheme.Border)
                For i As Integer = 0 To Me.TabCount - 1
                    Me.PaintTab(e.Graphics, i)
                Next
            Finally
                e.Graphics.Restore(saved)
            End Try
            MyBase.OnPaint(e)
        End Sub

        ''' <summary>Draws the specified tab header using the current selection, focus and dark palette.</summary>
        ''' <param name="canvas">The graphics surface on which the item is drawn.</param>
        ''' <param name="index">The zero-based index of the tab header to paint.</param>
        '''
        ''' <exception cref="ArgumentOutOfRangeException">The tab index lies outside the available tab pages.</exception>
        Private Sub PaintTab(canvas As Graphics, index As Integer)
            If index < 0 OrElse index >= Me.TabPages.Count Then Throw New ArgumentOutOfRangeException(NameOf(index))
            Dim selected As Boolean = index = Me.SelectedIndex
            Dim bounds As Rectangle = Me.GetTabRect(index)
            If bounds.Width <= 4 OrElse bounds.Height <= 4 Then Return
            Using brush As New SolidBrush(If(selected, DarkTheme.Surface, DarkTheme.Window))
                canvas.FillRectangle(brush, bounds)
            End Using
            If selected Then
                Using pen As New Pen(DarkTheme.Blue, Math.Max(2, DarkTheme.Scale(Me, 2)))
                    canvas.DrawLine(pen, bounds.Left + 2, bounds.Bottom - 2, bounds.Right - 2, bounds.Bottom - 2)
                End Using
            End If
            TextRenderer.DrawText(canvas, Me.TabPages(index).Text, Me.Font, bounds, If(selected, DarkTheme.TextColor, DarkTheme.Muted), TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter Or TextFormatFlags.SingleLine Or TextFormatFlags.NoPrefix)
            If selected AndAlso Me.Focused AndAlso Me.ShowFocusCues Then ControlPaint.DrawFocusRectangle(canvas, Rectangle.Inflate(bounds, -5, -5), DarkTheme.TextColor, DarkTheme.Surface)
        End Sub
    End Class

    ''' <summary>Provides a dark-themed data grid with custom column sizing.</summary>
    Public Class DarkDataGridView
        Inherits DataGridView
        ''' <summary>Raised for unmodified Home, End and Delete keys before native cell navigation.</summary>
        Friend Event NavigationCommand As KeyEventHandler

        ''' <summary>Offers history navigation commands to the owning form before the grid handles them.</summary>
        ''' <param name="msg">The Windows keyboard message.</param>
        ''' <param name="keyData">The key and modifier flags.</param>
        ''' <returns>True when the owner consumed the key.</returns>
        Protected Overrides Function ProcessCmdKey(ByRef msg As Message, keyData As Keys) As Boolean
            If Not Me.IsCurrentCellInEditMode AndAlso (keyData = Keys.Home OrElse keyData = Keys.End OrElse keyData = Keys.Delete) Then
                Dim args As New KeyEventArgs(keyData)
                RaiseEvent NavigationCommand(Me, args)
                If args.Handled Then Return True
            End If
            Return MyBase.ProcessCmdKey(msg, keyData)
        End Function
        ''' <summary>The grid column currently being resized with the mouse, or Nothing when no resize is active.</summary>
        Private resizingColumn As DataGridViewColumn
        ''' <summary>The pointer's horizontal coordinate at the beginning of a grid column resize.</summary>
        Private resizeStartX As Integer
        ''' <summary>The initial column width in pixels at the beginning of a grid column resize.</summary>
        Private resizeStartWidth As Integer

        ''' <summary>Initializes a new instance of the <see cref="DarkDataGridView"/> class.</summary>
        ''' <remarks>Initializes the themed data grid view.</remarks>
        Public Sub New()
            Me.DoubleBuffered = True
            Me.SetStyle(ControlStyles.OptimizedDoubleBuffer Or ControlStyles.AllPaintingInWmPaint Or ControlStyles.ResizeRedraw, True)
            Me.BackgroundColor = DarkTheme.Field
            Me.ForeColor = DarkTheme.TextColor
            Me.BorderStyle = BorderStyle.None
            Me.GridColor = DarkTheme.Border
            Me.EnableHeadersVisualStyles = False
            Me.CellBorderStyle = DataGridViewCellBorderStyle.Single
            Me.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single
            Me.RowHeadersBorderStyle = DataGridViewHeaderBorderStyle.None
            Me.DefaultCellStyle = MakeStyle(DarkTheme.Field, DarkTheme.TextColor)
            Me.RowsDefaultCellStyle = MakeStyle(DarkTheme.Field, DarkTheme.TextColor)
            Me.AlternatingRowsDefaultCellStyle = MakeStyle(DarkTheme.Window, DarkTheme.TextColor)
            Me.ColumnHeadersDefaultCellStyle = MakeStyle(DarkTheme.Surface, DarkTheme.TextColor)
            Me.RowHeadersDefaultCellStyle = MakeStyle(DarkTheme.Surface, DarkTheme.TextColor)
            Me.ColumnHeadersHeight = 32
            Me.RowTemplate.Height = 27
            Me.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None
            Me.AllowUserToResizeColumns = True
        End Sub

        ''' <summary>Creates a grid cell style with the specified background and foreground colors and shared selection colors.</summary>
        ''' <param name="background">The background color for the cell style.</param>
        ''' <param name="foreground">The foreground color for the cell style.</param>
        ''' <returns>The initialized grid cell style.</returns>
        Private Shared Function MakeStyle(background As Color, foreground As Color) As DataGridViewCellStyle
            Return New DataGridViewCellStyle With {
                .BackColor = background, .ForeColor = foreground,
                .SelectionBackColor = DarkTheme.Selection,
                .SelectionForeColor = DarkTheme.TextColor,
                .Padding = New Padding(4, 1, 4, 1), .WrapMode = DataGridViewTriState.False}
        End Function

        ''' <summary>Paints themed grid cells, including headers and selection feedback.</summary>
        ''' <param name="e">The cell painting event data, including the cell bounds, style and graphics surface.</param>
        Protected Overrides Sub OnCellPainting(e As DataGridViewCellPaintingEventArgs)
            MyBase.OnCellPainting(e)
            If e.Handled OrElse e.RowIndex <> -1 OrElse e.ColumnIndex < 0 Then Return
            Dim saved As System.Drawing.Drawing2D.GraphicsState = e.Graphics.Save()
            Try
                e.Graphics.SetClip(Rectangle.Intersect(e.CellBounds, e.ClipBounds), System.Drawing.Drawing2D.CombineMode.Intersect)
                Dim column As DataGridViewColumn = Me.Columns(e.ColumnIndex)
                Dim direction As SortOrder = column.HeaderCell.SortGlyphDirection
                Dim sorted As Boolean = direction <> SortOrder.None
                Using brush As New SolidBrush(If(sorted, DarkTheme.Selection, DarkTheme.Surface))
                    e.Graphics.FillRectangle(brush, Rectangle.Intersect(e.CellBounds, e.ClipBounds))
                End Using
                Dim bounds As Rectangle = e.CellBounds
                Using pen As New Pen(DarkTheme.Border)
                    e.Graphics.DrawLine(pen, bounds.Right - 1, bounds.Top, bounds.Right - 1, bounds.Bottom - 1)
                    e.Graphics.DrawLine(pen, bounds.Left, bounds.Bottom - 1, bounds.Right - 1, bounds.Bottom - 1)
                End Using
                Dim arrowWidth As Integer = DarkTheme.Scale(Me, 16)
                Dim textBounds As New Rectangle(bounds.X + 5, bounds.Y, Math.Max(0, bounds.Width - arrowWidth - 10), bounds.Height)
                TextRenderer.DrawText(e.Graphics, column.HeaderText, If(Me.ColumnHeadersDefaultCellStyle.Font, Me.Font), textBounds, DarkTheme.TextColor, TextFormatFlags.Left Or TextFormatFlags.VerticalCenter Or TextFormatFlags.SingleLine Or TextFormatFlags.EndEllipsis Or TextFormatFlags.NoPrefix Or TextFormatFlags.PreserveGraphicsClipping)
                If sorted Then
                    Dim x As Integer = bounds.Right - arrowWidth \ 2 - 4
                    Dim y As Integer = bounds.Top + bounds.Height \ 2
                    Dim offset As Integer = If(direction = SortOrder.Ascending, -3, 3)
                    Using brush As New SolidBrush(DarkTheme.TextColor)
                        e.Graphics.FillPolygon(brush, New Point() {New Point(x - 4, y - offset), New Point(x + 4, y - offset), New Point(x, y + offset)})
                    End Using
                End If
            Finally
                e.Graphics.Restore(saved)
            End Try
            e.Handled = True
        End Sub

        ''' <summary>Recalculates the minimum widths required by the grid column headers.</summary>
        Public Sub UpdateColumnMinimumWidths()
            Dim headerFont As Font = If(Me.ColumnHeadersDefaultCellStyle.Font, Me.Font)
            For Each column As DataGridViewColumn In Me.Columns
                Dim width As Integer = TextRenderer.MeasureText(column.HeaderText, headerFont, New Size(4096, 4096), TextFormatFlags.SingleLine Or TextFormatFlags.NoPrefix).Width + DarkTheme.Scale(Me, 28)
                column.MinimumWidth = Math.Clamp(width, 2, 65536)
                If column.Width < column.MinimumWidth Then column.Width = column.MinimumWidth
            Next
        End Sub

        ''' <summary>Updates minimum column widths when a new grid column is added.</summary>
        ''' <param name="e">The event data identifying the affected grid column.</param>
        Protected Overrides Sub OnColumnAdded(e As DataGridViewColumnEventArgs)
            MyBase.OnColumnAdded(e)
            If Me.IsHandleCreated Then Me.UpdateColumnMinimumWidths()
        End Sub

        ''' <summary>Refreshes font-dependent layout or styling when the control font changes.</summary>
        ''' <param name="e">The event data.</param>
        Protected Overrides Sub OnFontChanged(e As EventArgs)
            MyBase.OnFontChanged(e)
            If Me.IsHandleCreated Then Me.UpdateColumnMinimumWidths()
        End Sub

        ''' <summary>Recalculates DPI-dependent grid column minimum widths after the parent DPI changes.</summary>
        ''' <param name="e">The event data.</param>
        Protected Overrides Sub OnDpiChangedAfterParent(e As EventArgs)
            MyBase.OnDpiChangedAfterParent(e)
            If Me.IsHandleCreated Then Me.UpdateColumnMinimumWidths()
        End Sub

        ' DataGridView's native drag can show only a guide line. Resize the actual column
        ' during the drag, keeping the cell contents visible and never sorting on release.
        ''' <summary>Identifies the grid column whose right-hand divider is near the supplied pointer position.</summary>
        ''' <param name="location">The pointer position in grid client coordinates.</param>
        ''' <returns>The resizable column at the divider, or Nothing when no divider matches.</returns>
        Private Function DividerColumn(location As Point) As DataGridViewColumn
            If Not Me.AllowUserToResizeColumns OrElse Not Me.ColumnHeadersVisible OrElse location.Y < 0 OrElse location.Y >= Me.ColumnHeadersHeight Then Return Nothing
            Dim tolerance As Integer = Math.Max(3, DarkTheme.Scale(Me, 5))
            Dim headerHit As DataGridView.HitTestInfo = Me.HitTest(location.X, location.Y)
            If headerHit.Type <> DataGridViewHitTestType.ColumnHeader Then Return Nothing
            For Each column As DataGridViewColumn In Me.Columns
                If Not column.Visible OrElse Not column.Displayed OrElse column.Resizable = DataGridViewTriState.False Then Continue For
                Dim bounds As Rectangle = Me.GetCellDisplayRectangle(column.Index, -1, False)
                If bounds.Width > 0 AndAlso bounds.Right > 0 AndAlso bounds.Right <= Me.ClientSize.Width AndAlso Math.Abs(location.X - bounds.Right) <= tolerance Then Return column
            Next
            Return Nothing
        End Function

        ''' <summary>Begins a manual grid column resize when the pointer is over a valid column divider.</summary>
        ''' <param name="e">The mouse event data, including the button and client coordinates.</param>
        Protected Overrides Sub OnMouseDown(e As MouseEventArgs)
            If e.Button = MouseButtons.Left Then
                Dim column As DataGridViewColumn = Me.DividerColumn(e.Location)
                If column IsNot Nothing Then
                    If e.Clicks > 1 Then
                        Me.AutoResizeColumn(column.Index, DataGridViewAutoSizeColumnMode.DisplayedCells)
                        Return
                    End If
                    Me.resizingColumn = column
                    Me.resizeStartX = e.X
                    Me.resizeStartWidth = column.Width
                    Me.Capture = True
                    Me.Cursor = Cursors.VSplit
                    Return
                End If
            End If
            Me.Cursor = Cursors.Default
            MyBase.OnMouseDown(e)
        End Sub

        ''' <summary>Updates the captured column width or displays the resize cursor over a divider.</summary>
        ''' <param name="e">The mouse event data, including the button and client coordinates.</param>
        Protected Overrides Sub OnMouseMove(e As MouseEventArgs)
            If Me.resizingColumn IsNot Nothing Then
                Dim newWidth As Integer = Math.Clamp(Me.resizeStartWidth + e.X - Me.resizeStartX, Me.resizingColumn.MinimumWidth, 65536)
                If Me.resizingColumn.Width <> newWidth Then
                    Me.resizingColumn.Width = newWidth
                    Me.Invalidate()
                    Me.Update()
                End If
                Return
            End If
            MyBase.OnMouseMove(e)
            Me.Cursor = If(Me.DividerColumn(e.Location) IsNot Nothing, Cursors.VSplit, Cursors.Default)
        End Sub

        ''' <summary>Clears hover feedback when the pointer leaves the control.</summary>
        ''' <param name="e">The event data.</param>
        Protected Overrides Sub OnMouseLeave(e As EventArgs)
            MyBase.OnMouseLeave(e)
            If Me.resizingColumn Is Nothing Then Me.Cursor = Cursors.Default
        End Sub

        ''' <summary>Restores the default pointer when it enters a child scrollbar.</summary>
        ''' <param name="sender">The native grid scrollbar receiving the pointer.</param>
        ''' <param name="e">The event data.</param>
        Private Sub ScrollBarMouseEnter(sender As Object, e As EventArgs)
            If Me.resizingColumn Is Nothing Then Me.Cursor = Cursors.Default
        End Sub

        ''' <summary>Ends a manual column resize and releases mouse capture.</summary>
        ''' <param name="e">The mouse event data, including the button and client coordinates.</param>
        Protected Overrides Sub OnMouseUp(e As MouseEventArgs)
            If Me.resizingColumn IsNot Nothing Then
                Me.resizingColumn = Nothing
                Me.Capture = False
                Me.Cursor = Cursors.Default
                Return
            End If
            MyBase.OnMouseUp(e)
            Me.Cursor = If(Me.DividerColumn(e.Location) IsNot Nothing, Cursors.VSplit, Cursors.Default)
        End Sub

        ''' <summary>Clears the tracked column resize when mouse capture is lost.</summary>
        ''' <param name="e">The event data.</param>
        Protected Overrides Sub OnMouseCaptureChanged(e As EventArgs)
            MyBase.OnMouseCaptureChanged(e)
            If Not Me.Capture Then
                Me.resizingColumn = Nothing
                Me.Cursor = Cursors.Default
            End If
        End Sub

        ''' <summary>Maintains the grid layout when a column width changes.</summary>
        ''' <param name="e">The event data identifying the affected grid column.</param>
        Protected Overrides Sub OnColumnWidthChanged(e As DataGridViewColumnEventArgs)
            MyBase.OnColumnWidthChanged(e)
            Me.Invalidate()
        End Sub

        ''' <summary>Paints the native grid and fills the unused corner between the horizontal and vertical scrollbars with the themed background.</summary>
        ''' <param name="e">The painting event data, including the graphics surface and clip rectangle.</param>
        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            MyBase.OnPaint(e)
            Dim horizontal As HScrollBar = Me.Controls.OfType(Of HScrollBar)().FirstOrDefault(Function(bar As HScrollBar) bar.Visible)
            Dim vertical As VScrollBar = Me.Controls.OfType(Of VScrollBar)().FirstOrDefault(Function(bar As VScrollBar) bar.Visible)
            If horizontal IsNot Nothing AndAlso vertical IsNot Nothing Then
                Dim corner As New Rectangle(vertical.Left, horizontal.Top, vertical.Width, horizontal.Height)
                Using brush As New SolidBrush(DarkTheme.Surface)
                    e.Graphics.FillRectangle(brush, Rectangle.Intersect(corner, e.ClipRectangle))
                End Using
            End If
        End Sub

        ''' <summary>Applies native dark styling to the grid and its child controls.</summary>
        ''' <param name="e">The event data.</param>
        Protected Overrides Sub OnHandleCreated(e As EventArgs)
            MyBase.OnHandleCreated(e)
            DarkNative.Apply(Me)
            Me.UpdateColumnMinimumWidths()
            For Each child As Control In Me.Controls
                DarkNative.Apply(child)
            Next
        End Sub

        ''' <summary>Connects native child-control behavior when a child is added to the grid.</summary>
        ''' <param name="e">The event data identifying the child control that was added or removed.</param>
        Protected Overrides Sub OnControlAdded(e As ControlEventArgs)
            MyBase.OnControlAdded(e)
            AddHandler e.Control.HandleCreated, Sub(sender As Object, args As EventArgs) DarkNative.Apply(DirectCast(sender, Control))
            If TypeOf e.Control Is ScrollBar Then
                e.Control.Cursor = Cursors.Default
                AddHandler e.Control.MouseEnter, AddressOf Me.ScrollBarMouseEnter
            End If
            DarkNative.Apply(e.Control)
        End Sub

        ''' <summary>Detaches child-control event handlers when a child is removed from the grid.</summary>
        ''' <param name="e">The event data identifying the child control that was added or removed.</param>
        Protected Overrides Sub OnControlRemoved(e As ControlEventArgs)
            If TypeOf e.Control Is ScrollBar Then RemoveHandler e.Control.MouseEnter, AddressOf Me.ScrollBarMouseEnter
            MyBase.OnControlRemoved(e)
        End Sub
    End Class

    ''' <summary>Provides a dark-themed property grid and themes its child controls.</summary>
    Public Class DarkPropertyGrid
        Inherits PropertyGrid
        ''' <summary>Initializes a new instance of the <see cref="DarkPropertyGrid"/> class.</summary>
        ''' <remarks>Initializes the themed property grid.</remarks>
        Public Sub New()
            Me.DoubleBuffered = True
            Me.SetStyle(ControlStyles.OptimizedDoubleBuffer Or ControlStyles.AllPaintingInWmPaint, True)
            Me.BackColor = DarkTheme.Window
            Me.ForeColor = DarkTheme.TextColor
            Me.ViewBackColor = DarkTheme.Field
            Me.ViewForeColor = DarkTheme.TextColor
            Me.ViewBorderColor = DarkTheme.Border
            Me.HelpBackColor = DarkTheme.Surface
            Me.HelpForeColor = DarkTheme.TextColor
            Me.HelpBorderColor = DarkTheme.Border
            Me.CategoryForeColor = DarkTheme.Muted
            Me.CategorySplitterColor = DarkTheme.Border
            Me.LineColor = DarkTheme.Border
            Me.CommandsBackColor = DarkTheme.Surface
            Me.CommandsForeColor = DarkTheme.TextColor
            Me.CommandsBorderColor = DarkTheme.Border
            Me.CommandsLinkColor = DarkTheme.Blue
            Me.CommandsActiveLinkColor = DarkTheme.TextColor
            Me.CommandsDisabledLinkColor = DarkTheme.DisabledText
            Me.SelectedItemWithFocusBackColor = DarkTheme.Selection
            Me.SelectedItemWithFocusForeColor = DarkTheme.TextColor
            Me.DisabledItemForeColor = DarkTheme.DisabledText
        End Sub

        ''' <summary>Applies the native theme to the property grid and its child controls.</summary>
        ''' <param name="e">The event data.</param>
        Protected Overrides Sub OnHandleCreated(e As EventArgs)
            MyBase.OnHandleCreated(e)
            ThemeChildren(Me)
        End Sub

        ''' <summary>Applies native dark styling to the child controls of the property grid.</summary>
        ''' <param name="parent">The parent control whose native child controls are to be themed.</param>
        Private Shared Sub ThemeChildren(parent As Control)
            DarkNative.Apply(parent)
            Dim pending As New Stack(Of Control)()
            For index As Integer = parent.Controls.Count - 1 To 0 Step -1
                pending.Push(parent.Controls(index))
            Next
            While pending.Count > 0
                Dim child As Control = pending.Pop()
                If TypeOf child Is TextBoxBase Then
                    child.BackColor = DarkTheme.Field
                    child.ForeColor = DarkTheme.TextColor
                End If
                Dim strip As ToolStrip = TryCast(child, ToolStrip)
                If strip IsNot Nothing Then
                    strip.Renderer = New DarkMenuRenderer()
                    strip.BackColor = DarkTheme.Surface
                    strip.ForeColor = DarkTheme.TextColor
                End If
                DarkNative.Apply(child)
                For index As Integer = child.Controls.Count - 1 To 0 Step -1
                    pending.Push(child.Controls(index))
                Next
            End While
        End Sub
    End Class

    ''' <summary>Provides a dark-themed rich text editor with a context menu.</summary>
    Public Class DarkRichTextBox
        Inherits RichTextBox

        ''' <summary>Rich Edit message that retrieves the current scroll position in pixels.</summary>
        Private Const EmGetScrollPos As Integer = &H4DD
        ''' <summary>Rich Edit message that restores the current scroll position in pixels.</summary>
        Private Const EmSetScrollPos As Integer = &H4DE
        ''' <summary>Window message that temporarily suspends native painting during an atomic visual update.</summary>
        Private Const WmSetRedraw As Integer = &HB
        ''' <summary>Maximum retained visible log length before older characters are removed.</summary>
        Private Const MaximumLogCharacters As Integer = 300000
        ''' <summary>Number of oldest characters removed when the visible log exceeds its retention limit.</summary>
        Private Const LogTrimCharacters As Integer = 100000
        ''' <summary>Indicates that automatic scrolling has been requested but the log has not yet been visible.</summary>
        Private _activityScrollPending As Boolean

        ''' <summary>Sends a native Rich Edit message with a point structure passed by reference.</summary>
        ''' <param name="hwnd">The Rich Edit window handle.</param>
        ''' <param name="message">The native message identifier.</param>
        ''' <param name="wParam">The message-specific first parameter.</param>
        ''' <param name="position">The pixel position supplied to or returned by the message.</param>
        ''' <returns>The native message result.</returns>
        <DllImport("user32.dll", EntryPoint:="SendMessageW", ExactSpelling:=True)>
        Private Shared Function SendScrollMessage(hwnd As IntPtr, message As Integer, wParam As IntPtr, ByRef position As Point) As IntPtr
        End Function

        ''' <summary>Sends a window message whose parameters are native integer values.</summary>
        ''' <param name="hwnd">The destination window handle.</param>
        ''' <param name="message">The native message identifier.</param>
        ''' <param name="wParam">The message-specific first parameter.</param>
        ''' <param name="lParam">The message-specific second parameter.</param>
        ''' <returns>The native message result.</returns>
        <DllImport("user32.dll", EntryPoint:="SendMessageW", ExactSpelling:=True)>
        Private Shared Function SendWindowMessage(hwnd As IntPtr, message As Integer, wParam As IntPtr, lParam As IntPtr) As IntPtr
        End Function

        ''' <summary>Reads the native horizontal and vertical scroll offsets of the text editor.</summary>
        ''' <returns>The current scroll position in pixels.</returns>
        Friend Function ReadScrollPosition() As Point
            Dim position As Point = Point.Empty
            SendScrollMessage(Me.Handle, EmGetScrollPos, IntPtr.Zero, position)
            Return position
        End Function

        ''' <summary>Restores the native scroll offsets without moving the caret or activating the control.</summary>
        ''' <param name="position">The requested scroll position in pixels.</param>
        Private Sub RestoreScrollPosition(position As Point)
            SendScrollMessage(Me.Handle, EmSetScrollPos, IntPtr.Zero, position)
        End Sub

        ''' <summary>Requests a scroll to the latest activity message, deferring it while the control is hidden.</summary>
        Friend Sub RequestActivityScroll()
            Me._activityScrollPending = True
            Me.RestorePendingActivityScroll()
        End Sub

        ''' <summary>Fulfills a pending activity scroll without changing the selection or viewport when no scroll is pending.</summary>
        Friend Sub RestorePendingActivityScroll()
            If Not Me._activityScrollPending OrElse Not Me.Visible OrElse Not Me.IsHandleCreated OrElse Me.IsDisposed OrElse Me.Disposing Then Return
            Me.Select(Me.TextLength, 0)
            Me.ScrollToCaret()
            Me._activityScrollPending = False
        End Sub

        ''' <summary>Discards a deferred activity scroll when automatic scrolling is disabled or the log is cleared.</summary>
        Friend Sub CancelPendingActivityScroll()
            Me._activityScrollPending = False
        End Sub

        ''' <summary>Appends a colored activity message, retaining the current selection and viewport when automatic scrolling is disabled.</summary>
        ''' <param name="line">The complete activity message, including its timestamp and line ending.</param>
        ''' <param name="messageColor">The foreground color for the appended message.</param>
        ''' <param name="defaultColor">The default foreground color restored at the end of the log.</param>
        ''' <param name="autoScroll">True to follow the newest message; otherwise, preserve the current reading position.</param>
        '''
        ''' <exception cref="ArgumentNullException">The activity message is Nothing.</exception>
        Friend Sub AppendActivityLine(line As String, messageColor As Color, defaultColor As Color, autoScroll As Boolean)
            ArgumentNullException.ThrowIfNull(line)
            Dim savedPosition As Point = Point.Empty
            Dim savedStart As Integer = 0
            Dim savedEnd As Integer = 0
            Dim anchorIndex As Integer = 0
            Dim anchorY As Integer = 0
            If Not autoScroll Then
                savedPosition = Me.ReadScrollPosition()
                savedStart = Me.SelectionStart
                savedEnd = savedStart + Me.SelectionLength
                anchorIndex = Me.GetCharIndexFromPosition(New Point(1, 1))
                anchorY = Me.GetPositionFromCharIndex(anchorIndex).Y
            End If
            ' Suppress intermediate native painting only for a visible control; enabling redraw
            ' on a hidden window can otherwise change its native visibility state.
            Dim suspendPainting As Boolean = Not autoScroll AndAlso Me.Visible AndAlso Me.IsHandleCreated
            If suspendPainting Then SendWindowMessage(Me.Handle, WmSetRedraw, IntPtr.Zero, IntPtr.Zero)
            Try
                Dim appendStart As Integer = Me.TextLength
                Me.Select(appendStart, 0)
                Me.SelectionBackColor = Me.BackColor
                Me.SelectionColor = messageColor
                Me.AppendText(line)
                Me.Select(appendStart, Me.TextLength - appendStart)
                Me.SelectionBackColor = Me.BackColor
                Me.SelectionColor = messageColor
                Dim removed As Integer = 0
                If Me.TextLength > MaximumLogCharacters Then
                    Me.Select(0, LogTrimCharacters)
                    Dim previousLength As Integer = Me.TextLength
                    Me.SelectedText = ""
                    removed = previousLength - Me.TextLength
                End If
                Me.Select(Me.TextLength, 0)
                Me.SelectionBackColor = Me.BackColor
                Me.SelectionColor = defaultColor
                If autoScroll Then
                    Me.RequestActivityScroll()
                Else
                    Me.CancelPendingActivityScroll()
                    Dim restoredStart As Integer = Math.Clamp(savedStart - removed, 0, Me.TextLength)
                    Dim restoredEnd As Integer = Math.Clamp(savedEnd - removed, restoredStart, Me.TextLength)
                    Me.Select(restoredStart, restoredEnd - restoredStart)
                    If removed > 0 Then
                        If anchorIndex < removed Then
                            savedPosition.Y = 0
                        Else
                            Dim currentPosition As Point = Me.ReadScrollPosition()
                            Dim remainingAnchorY As Integer = Me.GetPositionFromCharIndex(anchorIndex - removed).Y
                            savedPosition.Y = Math.Max(0, currentPosition.Y + remainingAnchorY - anchorY)
                        End If
                    End If
                    Me.RestoreScrollPosition(savedPosition)
                End If
            Finally
                If suspendPainting Then
                    SendWindowMessage(Me.Handle, WmSetRedraw, New IntPtr(1), IntPtr.Zero)
                    Me.Invalidate()
                End If
            End Try
        End Sub
        ''' <summary>The context menu owned by the text editor, containing its native editing actions.</summary>
        Private ReadOnly menu As DarkContextMenu
        ''' <summary>Initializes a new instance of the <see cref="DarkRichTextBox"/> class.</summary>
        ''' <remarks>Initializes the themed rich text box.</remarks>
        Public Sub New()
            Me.DoubleBuffered = False
            Me.SetStyle(ControlStyles.UserPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.AllPaintingInWmPaint, False)
            Me.BorderStyle = BorderStyle.None
            Me.BackColor = DarkTheme.Field
            Me.ForeColor = DarkTheme.TextColor
            Me.MaxLength = 0
            Me.menu = New DarkContextMenu()
            Dim copyItem As New DarkMenuItem With {.Text = "&Copy", .Glyph = ButtonGlyph.Copy}
            Dim allItem As New DarkMenuItem With {.Text = "Select &all", .Glyph = ButtonGlyph.SelectAll}
            Dim latest As New DarkMenuItem With {.Text = "Scroll to &latest message", .Glyph = ButtonGlyph.ShowLog}
            AddHandler copyItem.Click, Sub() Me.Copy()
            AddHandler allItem.Click, Sub() Me.SelectAll()
            AddHandler latest.Click, Sub()
                                         Me.Select(Me.TextLength, 0)
                                         Me.ScrollToCaret()
                                     End Sub
            AddHandler Me.menu.Opening, Sub() copyItem.Enabled = Me.SelectionLength > 0
            Me.menu.Items.AddRange(New ToolStripItem() {copyItem, allItem, latest})
            Me.ContextMenuStrip = Me.menu
        End Sub
        ''' <summary>Applies the required native theme or window attributes when the control handle is created.</summary>
        ''' <param name="e">The event data.</param>
        Protected Overrides Sub OnHandleCreated(e As EventArgs)
            MyBase.OnHandleCreated(e)
            DarkNative.Apply(Me)
        End Sub
        ''' <summary>Refreshes the focus indicator after the control receives keyboard focus.</summary>
        ''' <param name="e">The event data.</param>
        Protected Overrides Sub OnGotFocus(e As EventArgs)
            MyBase.OnGotFocus(e)
            Me.RefreshEditorFrame()
        End Sub
        ''' <summary>Refreshes the focus indicator after the control loses keyboard focus.</summary>
        ''' <param name="e">The event data.</param>
        Protected Overrides Sub OnLostFocus(e As EventArgs)
            MyBase.OnLostFocus(e)
            Me.RefreshEditorFrame()
        End Sub
        ''' <summary>Refreshes interaction state and painting when the control's enabled state changes.</summary>
        ''' <param name="e">The event data.</param>
        Protected Overrides Sub OnEnabledChanged(e As EventArgs)
            MyBase.OnEnabledChanged(e)
            Me.RefreshEditorFrame()
        End Sub
        ''' <summary>Invalidates or repaints the border around the rich text editor to reflect its current state.</summary>
        Private Sub RefreshEditorFrame()
            Dim frame As DarkTable = TryCast(Me.Parent, DarkTable)
            If frame IsNot Nothing AndAlso frame.ShowBorder AndAlso frame.Controls.Count = 1 AndAlso Not frame.IsDisposed AndAlso Not frame.Disposing Then
                frame.Invalidate()
            End If
        End Sub
        ''' <summary>Refreshes the editor's border when its visibility changes.</summary>
        ''' <param name="e">The event data.</param>
        Protected Overrides Sub OnVisibleChanged(e As EventArgs)
            MyBase.OnVisibleChanged(e)
            If Me.Visible AndAlso Me.IsHandleCreated Then Me.Invalidate(True)
        End Sub
        ''' <summary>Releases resources owned by the control and delegates the remaining cleanup to the base class.</summary>
        ''' <param name="disposing">True to release managed resources as well as native resources; otherwise, False.</param>
        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing AndAlso Me.menu IsNot Nothing Then Me.menu.Dispose()
            MyBase.Dispose(disposing)
        End Sub
    End Class

    ''' <summary>Maps activity message categories to the shared semantic foreground colors.</summary>
    Friend Module ActivityLogColors
        ''' <summary>Selects the activity-log foreground color for the supplied message.</summary>
        ''' <param name="message">The activity log message.</param>
        ''' <returns>The shared palette color corresponding to the message category.</returns>
        Public Function ForMessage(message As String) As Color
            Dim value As String = If(message, "").TrimStart()
            ' Sequence labels and follow-up labels precede the existing severity token.
            ' Strip only these structured leading labels; never scan response text for status words.
            value = Regex.Replace(value, "^(?:Prompt [0-9,]+/[0-9,]+\s+)?(?:FOLLOW-UP\s+)?", "", RegexOptions.IgnoreCase, Regex.InfiniteMatchTimeout)
            If Regex.IsMatch(value, "^(?:ERROR|FAILED|NEEDSREVIEW|TIMEDOUT|DOWNLOADFAILED)\b|^Manual download failed\b|^Chrome startup technical details\b|^Chrome close:", RegexOptions.IgnoreCase, Regex.InfiniteMatchTimeout) Then Return DarkTheme.Red
            If Regex.IsMatch(value, "^(?:WARNING|QUOTA(?:EXCEEDED)?|REJECTED|SKIPPED|TEMPORARYERROR|RETRY(?:ING)?|MOVEPENDING)\b|^Stop requested\b|^Operation cancelled\b", RegexOptions.IgnoreCase, Regex.InfiniteMatchTimeout) Then Return DarkTheme.Amber
            If Regex.IsMatch(value, "^(?:COMPLETED|GENERATED|DOWNLOADED)\b|^Manual download saved\b|^Moved original\b", RegexOptions.IgnoreCase, Regex.InfiniteMatchTimeout) Then Return DarkTheme.Green
            Return DarkTheme.TextColor
        End Function
    End Module
End Namespace
