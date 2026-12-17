Option Strict On
Option Explicit On
Option Infer Off

Imports System
Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Windows.Forms

Namespace Theming
    ''' <summary>Identifies which source is visible in the history image viewport.</summary>
    Friend Enum HistoryPreviewMode
        ''' <summary>Displays the original image by itself.</summary>
        Original
        ''' <summary>Displays the downloaded AI-generated image by itself.</summary>
        Generated
        ''' <summary>Reveals the original on the left and generated image on the right.</summary>
        Comparison
    End Enum

    ''' <summary>Displays two independently owned, fitted bitmaps with a movable reveal boundary without decoding images during painting or dragging.</summary>
    Friend NotInheritable Class HistoryComparisonPreview
        Inherits Control

        ''' <summary>The fitted original bitmap owned by this control.</summary>
        Private originalBitmap As Bitmap
        ''' <summary>The fitted AI-generated bitmap owned by this control.</summary>
        Private generatedBitmap As Bitmap
        ''' <summary>The currently displayed image mode.</summary>
        Private currentMode As HistoryPreviewMode = HistoryPreviewMode.Original
        ''' <summary>The horizontal reveal position as a fraction of the comparison bounds.</summary>
        Private dividerFraction As Double = 0.5
        ''' <summary>Indicates that the reveal handle has captured the mouse for dragging.</summary>
        Private dragging As Boolean

        ''' <summary>Initializes a buffered image viewport with keyboard-accessible comparison controls.</summary>
        Public Sub New()
            Me.SetStyle(ControlStyles.UserPaint Or ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or ControlStyles.Selectable Or ControlStyles.StandardClick Or ControlStyles.StandardDoubleClick, True)
            Me.BackColor = DarkTheme.Preview
            Me.AccessibleRole = AccessibleRole.Graphic
            Me.TabStop = False
        End Sub

        ''' <summary>Gets the fitted original bitmap, or Nothing when it is unavailable. Ownership remains with this control.</summary>
        Friend ReadOnly Property OriginalImage As Bitmap
            Get
                Return Me.originalBitmap
            End Get
        End Property

        ''' <summary>Gets the fitted generated bitmap, or Nothing when it is unavailable. Ownership remains with this control.</summary>
        Friend ReadOnly Property GeneratedImage As Bitmap
            Get
                Return Me.generatedBitmap
            End Get
        End Property

        ''' <summary>Gets the active display mode.</summary>
        Friend ReadOnly Property ViewMode As HistoryPreviewMode
            Get
                Return Me.currentMode
            End Get
        End Property

        ''' <summary>Gets the normalized horizontal reveal position.</summary>
        Friend ReadOnly Property RevealPosition As Double
            Get
                Return Me.dividerFraction
            End Get
        End Property

        ''' <summary>Transfers ownership of the supplied fitted images and releases previously displayed images.</summary>
        ''' <param name="original">The independently owned original bitmap, or Nothing.</param>
        ''' <param name="generated">The independently owned generated bitmap, or Nothing.</param>
        Friend Sub ReplaceImages(original As Bitmap, generated As Bitmap)
            Dim oldOriginal As Bitmap = Me.originalBitmap
            Dim oldGenerated As Bitmap = Me.generatedBitmap
            Me.originalBitmap = original
            Me.generatedBitmap = generated
            If oldOriginal IsNot Nothing AndAlso oldOriginal IsNot original AndAlso oldOriginal IsNot generated Then oldOriginal.Dispose()
            If oldGenerated IsNot Nothing AndAlso oldGenerated IsNot oldOriginal AndAlso oldGenerated IsNot original AndAlso oldGenerated IsNot generated Then oldGenerated.Dispose()
            Me.Invalidate()
        End Sub

        ''' <summary>Applies the requested display mode, falling back to an available image if necessary.</summary>
        ''' <param name="mode">The preferred image display mode.</param>
        Friend Sub SetViewMode(mode As HistoryPreviewMode)
            If Me.originalBitmap Is Nothing AndAlso Me.generatedBitmap IsNot Nothing Then
                mode = HistoryPreviewMode.Generated
            ElseIf Me.generatedBitmap Is Nothing Then
                mode = HistoryPreviewMode.Original
            End If
            Me.currentMode = mode
            Me.TabStop = mode = HistoryPreviewMode.Comparison AndAlso Me.HasComparison()
            If Not Me.TabStop Then
                Me.dragging = False
                Me.Capture = False
                Me.Cursor = Cursors.Default
            End If
            Me.Invalidate()
        End Sub

        ''' <summary>Resets the reveal boundary to the middle of the image area.</summary>
        Friend Sub ResetDivider()
            Me.SetRevealPosition(0.5)
        End Sub

        ''' <summary>Moves the reveal boundary without loading files or allocating new bitmaps.</summary>
        ''' <param name="position">The requested fraction of the comparison width, clamped to zero through one.</param>
        ''' <exception cref="ArgumentOutOfRangeException">The position is not a finite number.</exception>
        Friend Sub SetRevealPosition(position As Double)
            If Not Double.IsFinite(position) Then Throw New ArgumentOutOfRangeException(NameOf(position))
            Dim nextPosition As Double = Math.Clamp(position, 0.0, 1.0)
            If nextPosition = Me.dividerFraction Then Return
            Me.dividerFraction = nextPosition
            Me.Invalidate()
        End Sub

        ''' <summary>Indicates whether both fitted images are available.</summary>
        ''' <returns>True when the reveal mode can display both images.</returns>
        Private Function HasComparison() As Boolean
            Return Me.originalBitmap IsNot Nothing AndAlso Me.generatedBitmap IsNot Nothing
        End Function

        ''' <summary>Calculates the centered, aspect-preserving destination rectangle for a fitted bitmap.</summary>
        ''' <param name="image">The fitted bitmap, or Nothing when unavailable.</param>
        ''' <returns>The image destination rectangle, or an empty rectangle when nothing can be drawn.</returns>
        Private Function ImageBounds(image As Bitmap) As Rectangle
            Dim viewport As Rectangle = Rectangle.Inflate(Me.ClientRectangle, -1, -1)
            If image Is Nothing OrElse viewport.Width <= 0 OrElse viewport.Height <= 0 Then Return Rectangle.Empty
            Dim scale As Double = Math.Min(viewport.Width / CDbl(image.Width), viewport.Height / CDbl(image.Height))
            Dim width As Integer = Math.Max(1, CInt(Math.Floor(image.Width * scale)))
            Dim height As Integer = Math.Max(1, CInt(Math.Floor(image.Height * scale)))
            Return New Rectangle(viewport.Left + (viewport.Width - width) \ 2, viewport.Top + (viewport.Height - height) \ 2, width, height)
        End Function

        ''' <summary>Calculates the union of the two centered image rectangles.</summary>
        ''' <returns>The area across which the comparison divider can travel.</returns>
        Private Function ComparisonBounds() As Rectangle
            If Not Me.HasComparison() Then Return Rectangle.Empty
            Return Rectangle.Union(Me.ImageBounds(Me.originalBitmap), Me.ImageBounds(Me.generatedBitmap))
        End Function

        ''' <summary>Converts the normalized reveal position into a client coordinate.</summary>
        ''' <param name="bounds">The current comparison area.</param>
        ''' <returns>The horizontal client coordinate of the divider.</returns>
        Private Function DividerX(bounds As Rectangle) As Integer
            Return bounds.Left + CInt(Math.Round(bounds.Width * Me.dividerFraction))
        End Function

        ''' <summary>Determines whether the pointer is over the interactive reveal divider.</summary>
        ''' <param name="location">The pointer position in client coordinates.</param>
        ''' <returns>True when the pointer is within the divider's hit area.</returns>
        Private Function IsOverDivider(location As Point) As Boolean
            If Me.currentMode <> HistoryPreviewMode.Comparison Then Return False
            Dim bounds As Rectangle = Me.ComparisonBounds()
            Return Not bounds.IsEmpty AndAlso location.Y >= bounds.Top AndAlso location.Y < bounds.Bottom AndAlso Math.Abs(location.X - Me.DividerX(bounds)) <= DarkTheme.Scale(Me, 9)
        End Function

        ''' <summary>Identifies the actual visible image under the supplied client point, excluding the divider and letterboxing.</summary>
        ''' <param name="location">The pointer position in client coordinates.</param>
        ''' <returns>The visible image side, or Nothing when the point does not identify an image.</returns>
        Friend Function ImageSideAt(location As Point) As HistoryPreviewMode?
            If Me.IsOverDivider(location) Then Return Nothing
            Dim side As HistoryPreviewMode = Me.currentMode
            If side = HistoryPreviewMode.Comparison Then side = If(location.X < Me.DividerX(Me.ComparisonBounds()), HistoryPreviewMode.Original, HistoryPreviewMode.Generated)
            Dim bitmap As Bitmap = If(side = HistoryPreviewMode.Original, Me.originalBitmap, Me.generatedBitmap)
            If Not Me.ImageBounds(bitmap).Contains(location) Then Return Nothing
            Return side
        End Function

        ''' <summary>Renders the current image mode and the reveal divider using only the cached fitted bitmaps.</summary>
        ''' <param name="e">The paint event and current graphics surface.</param>
        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            If Me.currentMode = HistoryPreviewMode.Comparison AndAlso Me.HasComparison() Then
                Dim bounds As Rectangle = Me.ComparisonBounds()
                If Not bounds.IsEmpty Then
                    Dim x As Integer = Me.DividerX(bounds)
                    Me.DrawImagePart(e.Graphics, Me.originalBitmap, Rectangle.FromLTRB(bounds.Left, bounds.Top, x, bounds.Bottom))
                    Me.DrawImagePart(e.Graphics, Me.generatedBitmap, Rectangle.FromLTRB(x, bounds.Top, bounds.Right, bounds.Bottom))
                    Me.DrawDivider(e.Graphics, bounds, x)
                End If
            Else
                Dim bitmap As Bitmap = If(Me.currentMode = HistoryPreviewMode.Generated, Me.generatedBitmap, Me.originalBitmap)
                Me.DrawImagePart(e.Graphics, bitmap, Me.ClientRectangle)
            End If
            DarkTheme.Outline(e.Graphics, Me.ClientRectangle, If(Me.Focused, DarkTheme.Blue, DarkTheme.Border))
            MyBase.OnPaint(e)
        End Sub

        ''' <summary>Paints one fitted image within its permitted reveal region, preserving the graphics clip and interpolation settings.</summary>
        ''' <param name="canvas">The destination graphics surface.</param>
        ''' <param name="image">The cached bitmap to draw, or Nothing.</param>
        ''' <param name="clipBounds">The region in which that bitmap is allowed to be visible.</param>
        Private Sub DrawImagePart(canvas As Graphics, image As Bitmap, clipBounds As Rectangle)
            If image Is Nothing OrElse clipBounds.Width <= 0 OrElse clipBounds.Height <= 0 Then Return
            Dim destination As Rectangle = Me.ImageBounds(image)
            If destination.IsEmpty Then Return
            Dim saved As GraphicsState = canvas.Save()
            Try
                canvas.SetClip(clipBounds, CombineMode.Intersect)
                If destination.Size = image.Size Then
                    canvas.DrawImageUnscaled(image, destination.Location)
                Else
                    canvas.InterpolationMode = InterpolationMode.HighQualityBilinear
                    canvas.PixelOffsetMode = PixelOffsetMode.Half
                    canvas.DrawImage(image, destination, 0, 0, image.Width, image.Height, GraphicsUnit.Pixel)
                End If
            Finally
                canvas.Restore(saved)
            End Try
        End Sub

        ''' <summary>Paints a high-contrast divider and a small circular handle over the comparison.</summary>
        ''' <param name="canvas">The destination graphics surface.</param>
        ''' <param name="bounds">The current comparison area.</param>
        ''' <param name="x">The divider's horizontal coordinate.</param>
        Private Sub DrawDivider(canvas As Graphics, bounds As Rectangle, x As Integer)
            Dim saved As GraphicsState = canvas.Save()
            Try
                canvas.SmoothingMode = SmoothingMode.AntiAlias
                Dim radius As Integer = Math.Max(2, Math.Min(DarkTheme.Scale(Me, 10), bounds.Height \ 4))
                Dim y As Integer = bounds.Top + bounds.Height \ 2
                Using shadow As New Pen(Color.FromArgb(210, Color.Black), CSng(DarkTheme.Scale(Me, 3))), ink As New Pen(Color.White, CSng(Math.Max(1, DarkTheme.Scale(Me, 1)))), fill As New SolidBrush(DarkTheme.Window)
                    canvas.DrawLine(shadow, x, bounds.Top, x, bounds.Bottom - 1)
                    canvas.DrawLine(ink, x, bounds.Top, x, bounds.Bottom - 1)
                    canvas.FillEllipse(fill, x - radius, y - radius, radius * 2, radius * 2)
                    canvas.DrawEllipse(ink, x - radius, y - radius, radius * 2, radius * 2)
                    Dim arrow As Integer = Math.Max(1, radius \ 2)
                    canvas.DrawLines(ink, {New Point(x - 1, y - arrow), New Point(x - arrow - 1, y), New Point(x - 1, y + arrow)})
                    canvas.DrawLines(ink, {New Point(x + 1, y - arrow), New Point(x + arrow + 1, y), New Point(x + 1, y + arrow)})
                End Using
            Finally
                canvas.Restore(saved)
            End Try
        End Sub

        ''' <summary>Captures the reveal handle when the user presses the left mouse button over it.</summary>
        ''' <param name="e">The mouse event data.</param>
        Protected Overrides Sub OnMouseDown(e As MouseEventArgs)
            MyBase.OnMouseDown(e)
            If e.Button <> MouseButtons.Left OrElse Not Me.IsOverDivider(e.Location) Then Return
            Me.Focus()
            Me.dragging = True
            Me.Capture = True
        End Sub

        ''' <summary>Moves the divider during capture and otherwise updates the pointer feedback.</summary>
        ''' <param name="e">The mouse event data.</param>
        Protected Overrides Sub OnMouseMove(e As MouseEventArgs)
            MyBase.OnMouseMove(e)
            If Me.dragging Then
                Dim bounds As Rectangle = Me.ComparisonBounds()
                If bounds.Width > 0 Then Me.SetRevealPosition((e.X - bounds.Left) / CDbl(bounds.Width))
                Me.Cursor = Cursors.VSplit
            Else
                Me.Cursor = If(Me.IsOverDivider(e.Location), Cursors.VSplit, If(Me.ImageSideAt(e.Location).HasValue, Cursors.Hand, Cursors.Default))
            End If
        End Sub

        ''' <summary>Releases the reveal handle at the end of a mouse drag.</summary>
        ''' <param name="e">The mouse event data.</param>
        Protected Overrides Sub OnMouseUp(e As MouseEventArgs)
            MyBase.OnMouseUp(e)
            If e.Button <> MouseButtons.Left OrElse Not Me.dragging Then Return
            Me.dragging = False
            Me.Capture = False
        End Sub

        ''' <summary>Clears the drag state when mouse capture is lost.</summary>
        ''' <param name="e">The event data.</param>
        Protected Overrides Sub OnMouseCaptureChanged(e As EventArgs)
            MyBase.OnMouseCaptureChanged(e)
            If Not Me.Capture Then Me.dragging = False
        End Sub

        ''' <summary>Recognizes horizontal arrow keys and Home/End as comparison input rather than tab navigation.</summary>
        ''' <param name="keyData">The key and modifier flags.</param>
        ''' <returns>True for supported reveal keys in comparison mode or keys accepted by the base control.</returns>
        Protected Overrides Function IsInputKey(keyData As Keys) As Boolean
            Dim key As Keys = keyData And Keys.KeyCode
            Return (Me.currentMode = HistoryPreviewMode.Comparison AndAlso (key = Keys.Left OrElse key = Keys.Right OrElse key = Keys.Home OrElse key = Keys.End)) OrElse MyBase.IsInputKey(keyData)
        End Function

        ''' <summary>Moves or resets the reveal divider using the keyboard.</summary>
        ''' <param name="e">The key event data.</param>
        Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
            MyBase.OnKeyDown(e)
            If Me.currentMode <> HistoryPreviewMode.Comparison Then Return
            Select Case e.KeyCode
                Case Keys.Left
                    Me.SetRevealPosition(Me.dividerFraction - 0.05)
                Case Keys.Right
                    Me.SetRevealPosition(Me.dividerFraction + 0.05)
                Case Keys.Home
                    Me.SetRevealPosition(0.0)
                Case Keys.End
                    Me.SetRevealPosition(1.0)
                Case Else
                    Return
            End Select
            e.Handled = True
            e.SuppressKeyPress = True
        End Sub

        ''' <summary>Repaints the focus indicator when keyboard focus enters the viewport.</summary>
        ''' <param name="e">The event data.</param>
        Protected Overrides Sub OnGotFocus(e As EventArgs)
            MyBase.OnGotFocus(e)
            Me.Invalidate()
        End Sub

        ''' <summary>Repaints the focus indicator when keyboard focus leaves the viewport.</summary>
        ''' <param name="e">The event data.</param>
        Protected Overrides Sub OnLostFocus(e As EventArgs)
            MyBase.OnLostFocus(e)
            Me.Invalidate()
        End Sub

        ''' <summary>Releases the two owned bitmaps when the viewport is disposed.</summary>
        ''' <param name="disposing">True when managed resources should be released.</param>
        Protected Overrides Sub Dispose(disposing As Boolean)
            Try
                If disposing Then Me.ReplaceImages(Nothing, Nothing)
            Finally
                MyBase.Dispose(disposing)
            End Try
        End Sub
    End Class
End Namespace
