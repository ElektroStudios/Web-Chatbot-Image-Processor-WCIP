Option Infer Off

Imports System.Drawing
Imports System.ComponentModel
Imports System.Globalization
Imports System.Windows.Forms

Namespace Theming
    ''' <summary>Provides a dark-themed table layout panel.</summary>
    Public Class DarkTable
        Inherits TableLayoutPanel
        ''' <summary>Initializes a new instance of the <see cref="DarkTable"/> class.</summary>
        ''' <remarks>Initializes a double-buffered table layout panel.</remarks>
        Public Sub New()
            Me.DoubleBuffered = True
            Me.SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw, True)
            Me.BackColor = DarkTheme.Window
            Me.TabStop = False
            Me.Margin = System.Windows.Forms.Padding.Empty
        End Sub
        ''' <summary>Controls whether the layout container paints its optional border.</summary>
        Private borderVisible As Boolean
        ''' <summary>Gets or sets whether the layout panel paints a border.</summary>
        <DefaultValue(False), DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)>
        Public Property ShowBorder As Boolean
            Get
                Return Me.borderVisible
            End Get
            Set(value As Boolean)
                Me.borderVisible = value
                Me.Invalidate()
            End Set
        End Property
        ''' <summary>Paints the optional layout border, using the blue focus color only for a focused sole text editor.</summary>
        ''' <param name="e">The painting event data, including the graphics surface and clip rectangle.</param>
        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            MyBase.OnPaint(e)
            If Me.ShowBorder Then
                Dim focusedEditor As Boolean = False
                For Each child As Control In Me.Controls
                    If Me.Controls.Count = 1 AndAlso TypeOf child Is TextBoxBase AndAlso child.Enabled AndAlso child.Focused Then
                        focusedEditor = True
                        Exit For
                    End If
                Next
                DarkTheme.Outline(e.Graphics, Me.ClientRectangle, If(focusedEditor, DarkTheme.Blue, DarkTheme.Border))
            End If
        End Sub
    End Class

    ''' <summary>Provides a dark-themed flow layout panel.</summary>
    Public Class DarkFlow
        Inherits FlowLayoutPanel
        ''' <summary>Initializes a new instance of the <see cref="DarkFlow"/> class.</summary>
        ''' <remarks>Initializes a double-buffered, wrapping flow layout panel.</remarks>
        Public Sub New()
            Me.DoubleBuffered = True
            Me.SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw, True)
            Me.BackColor = DarkTheme.Window
            Me.AutoSize = True
            Me.AutoSizeMode = AutoSizeMode.GrowAndShrink
            Me.WrapContents = True
            Me.TabStop = False
            Me.Margin = System.Windows.Forms.Padding.Empty
        End Sub
        ''' <summary>Controls whether the layout container paints its optional border.</summary>
        Private borderVisible As Boolean
        ''' <summary>Gets or sets whether the layout panel paints a border.</summary>
        <DefaultValue(False), DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)>
        Public Property ShowBorder As Boolean
            Get
                Return Me.borderVisible
            End Get
            Set(value As Boolean)
                Me.borderVisible = value
                Me.Invalidate()
            End Set
        End Property
        ''' <summary>Paints the optional neutral border around the flow layout.</summary>
        ''' <param name="e">The painting event data, including the graphics surface and clip rectangle.</param>
        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            MyBase.OnPaint(e)
            If Me.ShowBorder Then DarkTheme.Outline(e.Graphics, Me.ClientRectangle, DarkTheme.Border)
        End Sub
    End Class

    ''' <summary>Provides a dark-themed container with a focus-sensitive border.</summary>
    Public Class DarkFrame
        Inherits Panel
        ''' <summary>Initializes a new instance of the <see cref="DarkFrame"/> class.</summary>
        ''' <remarks>Initializes a bordered dark container for editing controls.</remarks>
        Public Sub New()
            Me.DoubleBuffered = True
            Me.SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw, True)
            Me.BackColor = DarkTheme.Window
            Me.ForeColor = DarkTheme.TextColor
            Me.TabStop = False
            Me.Padding = New Padding(8, 4, 8, 4)
            Me.Margin = New Padding(3)
        End Sub
        ''' <summary>Paints the editor container border with the focus color when a descendant has focus.</summary>
        ''' <param name="e">The painting event data, including the graphics surface and clip rectangle.</param>
        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            MyBase.OnPaint(e)
            DarkTheme.Outline(e.Graphics, Me.ClientRectangle, If(Me.ContainsFocus, DarkTheme.Blue, DarkTheme.Border))
        End Sub
        ''' <summary>Updates the control's focus-dependent state when focus enters it.</summary>
        ''' <param name="e">The event data.</param>
        Protected Overrides Sub OnEnter(e As EventArgs)
            MyBase.OnEnter(e)
            Me.Invalidate()
        End Sub
        ''' <summary>Updates the control's focus-dependent state when focus leaves it.</summary>
        ''' <param name="e">The event data.</param>
        Protected Overrides Sub OnLeave(e As EventArgs)
            MyBase.OnLeave(e)
            Me.Invalidate()
        End Sub
    End Class

    ''' <summary>Provides a dark-themed button with optional icon and accent color.</summary>
    Public Class DarkButton
        Inherits Button
        ''' <summary>Indicates that the pointer is over the button and hover feedback should be rendered.</summary>
        Private hovered As Boolean
        ''' <summary>Indicates that a mouse or keyboard press is active and pressed feedback should be rendered.</summary>
        Private pressed As Boolean
        ''' <summary>The optional semantic background accent of the button; Color.Empty selects the neutral palette.</summary>
        Private accent As Color = Color.Empty
        ''' <summary>The vector glyph displayed beside the button caption.</summary>
        Private iconGlyph As ButtonGlyph
        ''' <summary>Text rendering flags used to measure a complete single-line caption without ellipsis.</summary>
        Private Const CaptionMeasureFlags As TextFormatFlags = TextFormatFlags.SingleLine
        ''' <summary>Text rendering flags used to paint a vertically centered single-line caption.</summary>
        Private Const CaptionPaintFlags As TextFormatFlags = CaptionMeasureFlags Or TextFormatFlags.VerticalCenter

        ''' <summary>Measures the complete button caption without a width constraint.</summary>
        ''' <returns>The measured caption dimensions in pixels.</returns>
        Private Function MeasureCaption() As Size
            ' Measure the complete caption without a width constraint or ellipsis.
            Return TextRenderer.MeasureText(Me.Text, Me.Font,
                                            New Size(Integer.MaxValue, Integer.MaxValue), CaptionMeasureFlags)
        End Function

        ''' <summary>Calculates the icon and caption rectangles in client pixels, respecting the text-before-image relation for trailing glyphs.</summary>
        ''' <param name="glyphBounds">Receives the rectangle for the optional vector icon.</param>
        ''' <returns>The caption rectangle in client coordinates, or Rectangle.Empty if the available area cannot fit the glyph.</returns>
        Friend Function GetCaptionBounds(ByRef glyphBounds As Rectangle) As Rectangle
            glyphBounds = Rectangle.Empty
            If Me.iconGlyph = ButtonGlyph.None Then Return Me.ClientRectangle

            Dim iconSize As Integer = DarkTheme.Scale(Me, 16)
            Dim gap As Integer = If(String.IsNullOrEmpty(Me.Text), 0, DarkTheme.Scale(Me, 5))
            Dim inset As Integer = DarkTheme.Scale(Me, 5)
            Dim availableWidth As Integer = Math.Max(0, Me.ClientSize.Width - 2 * inset)
            If availableWidth < iconSize OrElse Me.ClientSize.Height < iconSize Then Return Rectangle.Empty

            Dim captionWidth As Integer = If(String.IsNullOrEmpty(Me.Text), 0, Me.MeasureCaption().Width + DarkTheme.Scale(Me, 2))
            Dim groupWidth As Integer = Math.Min(availableWidth, iconSize + gap + captionWidth)
            Dim x As Integer = inset + (availableWidth - groupWidth) \ 2
            Dim glyphTop As Integer = (Me.ClientSize.Height - iconSize) \ 2
            If Me.TextImageRelation = TextImageRelation.TextBeforeImage Then
                glyphBounds = New Rectangle(x + groupWidth - iconSize, glyphTop, iconSize, iconSize)
                Return New Rectangle(x, 0, Math.Max(0, glyphBounds.Left - gap - x), Me.ClientSize.Height)
            End If
            glyphBounds = New Rectangle(x, glyphTop, iconSize, iconSize)

            Dim captionLeft As Integer = glyphBounds.Right + gap
            ' Give the renderer the entire remaining client area, not the measured width.
            Return New Rectangle(captionLeft, 0, Math.Max(0, Me.ClientSize.Width - inset - captionLeft), Me.ClientSize.Height)
        End Function

        ''' <summary>Gets or sets the vector icon painted next to the button caption.</summary>
        <DefaultValue(ButtonGlyph.None), DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)>
        Public Property Glyph As ButtonGlyph
            Get
                Return Me.iconGlyph
            End Get
            Set(value As ButtonGlyph)
                If Me.iconGlyph <> value Then
                    Me.iconGlyph = value
                    If Me.Parent IsNot Nothing Then Me.Parent.PerformLayout()
                    Me.Invalidate()
                End If
            End Set
        End Property

        ''' <summary>Calculates the common compact button height and reserves room for the complete caption and optional icon.</summary>
        ''' <param name="proposedSize">The available layout size suggested by the parent control.</param>
        ''' <returns>The preferred control dimensions in pixels.</returns>
        Public Overrides Function GetPreferredSize(proposedSize As Size) As Size
            Dim preferred As Size = MyBase.GetPreferredSize(proposedSize)
            If Me.iconGlyph <> ButtonGlyph.None Then
                Dim measured As Size = Me.MeasureCaption()
                Dim iconSize As Integer = DarkTheme.Scale(Me, 16)
                Dim gap As Integer = If(String.IsNullOrEmpty(Me.Text), 0, DarkTheme.Scale(Me, 5))
                Dim horizontalSpace As Integer = Math.Max(Me.Padding.Horizontal, DarkTheme.Scale(Me, 10))
                Dim captionWidth As Integer = If(String.IsNullOrEmpty(Me.Text), 0, measured.Width + DarkTheme.Scale(Me, 2))
                preferred.Width = Math.Max(preferred.Width, iconSize + gap + captionWidth + horizontalSpace)
            End If
            preferred.Height = DarkTheme.CompactControlHeight(Me)
            Return preferred
        End Function

        ''' <summary>Gets or sets the semantic accent color; an empty color uses the neutral palette.</summary>
        <DefaultValue(GetType(Color), ""), DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)>
        Public Property AccentColor As Color
            Get
                Return Me.accent
            End Get
            Set(value As Color)
                Me.accent = value
                Me.Invalidate()
            End Set
        End Property
        ''' <summary>Initializes a new instance of the <see cref="DarkButton"/> class.</summary>
        ''' <remarks>Initializes a buffered button with custom dark rendering.</remarks>
        Public Sub New()
            Me.FlatStyle = FlatStyle.Flat
            Me.FlatAppearance.BorderSize = 0
            Me.UseVisualStyleBackColor = False
            Me.UseMnemonic = True
            Me.BackColor = DarkTheme.Surface
            Me.ForeColor = DarkTheme.TextColor
            Me.AutoSize = True
            Me.AutoSizeMode = AutoSizeMode.GrowAndShrink
            Me.Padding = New Padding(12, 0, 12, 0)
            Me.Margin = New Padding(3, 3, 4, 3)
            Me.DoubleBuffered = True
            Me.SetStyle(ControlStyles.UserPaint Or ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw, True)
        End Sub
        ''' <summary>Refreshes button painting when Windows changes keyboard or focus cues.</summary>
        ''' <param name="e">The updated keyboard and focus indicator visibility cues.</param>
        Protected Overrides Sub OnChangeUICues(e As UICuesEventArgs)
            MyBase.OnChangeUICues(e)
            Me.Invalidate()
        End Sub
        ''' <summary>Suppresses separate background painting because the buffered button paints its complete surface.</summary>
        ''' <param name="e">The painting event data, including the graphics surface and clip rectangle.</param>
        Protected Overrides Sub OnPaintBackground(e As PaintEventArgs)
            ' The entire surface is painted once into the buffered paint surface.
        End Sub
        ''' <summary>Paints the button background, outline, glyph, caption and focus indicator for its current interaction state.</summary>
        ''' <param name="e">The painting event data, including the graphics surface and clip rectangle.</param>
        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            Dim colored As Boolean = Not Me.accent.IsEmpty AndAlso Me.Enabled
            Dim fill As Color = If(colored, Me.accent, DarkTheme.Surface)
            Dim ink As Color = If(colored, DarkTheme.Ink, DarkTheme.TextColor)
            Dim stroke As Color = If(colored, DarkTheme.Blend(fill, DarkTheme.Ink, 0.25), DarkTheme.Border)
            If Not Me.Enabled Then
                fill = DarkTheme.Blend(DarkTheme.Surface, DarkTheme.Window, 0.55)
                ink = DarkTheme.DisabledText
            ElseIf Me.pressed Then
                fill = DarkTheme.Blend(fill, Color.Black, 0.13)
            ElseIf Me.hovered Then
                fill = DarkTheme.Blend(fill, Color.White, 0.09)
                stroke = If(colored, Me.accent, DarkTheme.HoverBorder)
            End If
            e.Graphics.Clear(fill)
            DarkTheme.Outline(e.Graphics, Me.ClientRectangle, stroke)
            Dim glyphBounds As Rectangle
            Dim captionBounds As Rectangle = Me.GetCaptionBounds(glyphBounds)
            If Not glyphBounds.IsEmpty Then
                ButtonGlyphs.Draw(e.Graphics, glyphBounds, Me.iconGlyph, ink)
            End If
            If captionBounds.Width > 0 AndAlso captionBounds.Height > 0 AndAlso Not String.IsNullOrEmpty(Me.Text) Then
                Dim flags As TextFormatFlags = CaptionPaintFlags Or If(Me.iconGlyph = ButtonGlyph.None, TextFormatFlags.HorizontalCenter, TextFormatFlags.Left)
                If Not Me.ShowKeyboardCues Then flags = flags Or TextFormatFlags.HidePrefix
                If Me.MeasureCaption().Width > captionBounds.Width Then flags = flags Or TextFormatFlags.EndEllipsis
                TextRenderer.DrawText(e.Graphics, Me.Text, Me.Font, captionBounds, ink, flags)
            End If
            If Me.Focused AndAlso Me.Enabled Then
                Dim focusBounds As Rectangle = Rectangle.Inflate(Me.ClientRectangle, -3, -3)
                ' Accent buttons also use a blue focus ring; a dark backing stroke keeps it visible on blue fills.
                If colored Then DarkTheme.Outline(e.Graphics, Rectangle.Inflate(focusBounds, 1, 1), DarkTheme.Ink)
                Dim focusColor As Color = If(colored AndAlso Me.accent.ToArgb() = DarkTheme.Blue.ToArgb(), DarkTheme.Blend(DarkTheme.Blue, Color.White, 0.55), DarkTheme.Blue)
                DarkTheme.Outline(e.Graphics, focusBounds, focusColor)
            End If
        End Sub
        ''' <summary>Refreshes hover feedback when the pointer enters the control.</summary>
        ''' <param name="e">The event data.</param>
        Protected Overrides Sub OnMouseEnter(e As EventArgs)
            MyBase.OnMouseEnter(e)
            Me.hovered = True
            Me.Invalidate()
        End Sub
        ''' <summary>Clears hover feedback when the pointer leaves the control.</summary>
        ''' <param name="e">The event data.</param>
        Protected Overrides Sub OnMouseLeave(e As EventArgs)
            MyBase.OnMouseLeave(e)
            Me.hovered = False
            Me.pressed = False
            Me.Invalidate()
        End Sub
        ''' <summary>Updates the control's mouse interaction state when a button is pressed.</summary>
        ''' <param name="e">The mouse event data, including the button and client coordinates.</param>
        Protected Overrides Sub OnMouseDown(e As MouseEventArgs)
            MyBase.OnMouseDown(e)
            If e.Button = MouseButtons.Left Then Me.pressed = True
            Me.Invalidate()
        End Sub
        ''' <summary>Updates the control's interaction state when the mouse button is released.</summary>
        ''' <param name="e">The mouse event data, including the button and client coordinates.</param>
        Protected Overrides Sub OnMouseUp(e As MouseEventArgs)
            Me.pressed = False
            MyBase.OnMouseUp(e)
            Me.Invalidate()
        End Sub
        ''' <summary>Clears or completes the control's current pointer interaction when capture is lost.</summary>
        ''' <param name="e">The event data.</param>
        Protected Overrides Sub OnMouseCaptureChanged(e As EventArgs)
            MyBase.OnMouseCaptureChanged(e)
            If Not Me.Capture Then Me.pressed = False
            Me.Invalidate()
        End Sub
        ''' <summary>Updates keyboard interaction feedback for the pressed key.</summary>
        ''' <param name="e">The keyboard event data, including the key code and modifier state.</param>
        Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
            MyBase.OnKeyDown(e)
            If e.KeyCode = Keys.Space Then Me.pressed = True
            Me.Invalidate()
        End Sub
        ''' <summary>Updates keyboard interaction feedback when the key is released.</summary>
        ''' <param name="e">The keyboard event data, including the key code and modifier state.</param>
        Protected Overrides Sub OnKeyUp(e As KeyEventArgs)
            Me.pressed = False
            MyBase.OnKeyUp(e)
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
            Me.pressed = False
            MyBase.OnLostFocus(e)
            Me.Invalidate()
        End Sub
        ''' <summary>Refreshes interaction state and painting when the control's enabled state changes.</summary>
        ''' <param name="e">The event data.</param>
        Protected Overrides Sub OnEnabledChanged(e As EventArgs)
            MyBase.OnEnabledChanged(e)
            Me.hovered = False
            Me.pressed = False
            Me.Invalidate()
        End Sub
    End Class

    ' Numeric step button: one immediate step, then repeat on the UI thread.
    ' Ordinary DarkButton instances retain standard click behavior.
    ''' <summary>Provides a button that repeats its action while held.</summary>
    Public NotInheritable Class DarkRepeatButton
        Inherits DarkButton
        ''' <summary>Delay in milliseconds before a held step button begins repeating its action.</summary>
        Private Const InitialDelay As Integer = 400
        ''' <summary>Interval in milliseconds between repeated actions while the step button is held.</summary>
        Private Const RepeatInterval As Integer = 65
        ''' <summary>Drives repeated step button clicks after the initial hold delay.</summary>
        Private ReadOnly repeatTimer As New System.Windows.Forms.Timer()
        ''' <summary>Prevents a duplicate final click when a repeated mouse press is released.</summary>
        Private suppressReleaseClick As Boolean
        ''' <summary>Indicates that the step button is currently held and eligible for auto-repeat.</summary>
        Private holding As Boolean
        ''' <summary>Prevents duplicate disposal of the repeat timer.</summary>
        Private timerDisposed As Boolean

        ''' <summary>Initializes a new instance of the <see cref="DarkRepeatButton"/> class.</summary>
        ''' <remarks>Initializes a mouse auto-repeat button for a numeric editor.</remarks>
        Public Sub New()
            Me.TabStop = False
            AddHandler Me.repeatTimer.Tick, AddressOf Me.RepeatTick
        End Sub

        ''' <summary>Starts the hold timer after the step button receives a left mouse press.</summary>
        ''' <param name="e">The mouse event data, including the button and client coordinates.</param>
        Protected Overrides Sub OnMouseDown(e As MouseEventArgs)
            MyBase.OnMouseDown(e)
            If e.Button <> MouseButtons.Left OrElse Not Me.Enabled Then Return
            Me.holding = True
            Me.Capture = True
            MyBase.OnClick(EventArgs.Empty)
            If Me.holding AndAlso Me.Enabled AndAlso Me.Capture Then
                Me.repeatTimer.Interval = InitialDelay
                Me.repeatTimer.Start()
            End If
        End Sub

        ''' <summary>Repeats the button action while the mouse is held and changes to the steady repeat interval.</summary>
        ''' <param name="sender">The timer that drives held-button repetition.</param>
        ''' <param name="e">The event data.</param>
        Private Sub RepeatTick(sender As Object, e As EventArgs)
            If Not Me.holding OrElse Not Me.Enabled OrElse Not Me.Capture OrElse (Control.MouseButtons And MouseButtons.Left) = MouseButtons.None Then
                Me.StopRepeat()
                Return
            End If
            If Not Me.ClientRectangle.Contains(Me.PointToClient(Control.MousePosition)) Then Return
            Me.repeatTimer.Interval = RepeatInterval
            MyBase.OnClick(EventArgs.Empty)
        End Sub

        ''' <summary>Handles the native mouse release message so auto-repeat does not cause a duplicate release click.</summary>
        ''' <param name="m">The native Windows message passed by reference to the window procedure.</param>
        Protected Overrides Sub WndProc(ByRef m As Message)
            If m.Msg <> NativeConstants.WM_LBUTTONUP Then
                MyBase.WndProc(m)
                Return
            End If
            ' ButtonBase may raise Click before MouseUp. The press already stepped once.
            Me.suppressReleaseClick = True
            Me.StopRepeat()
            Try
                MyBase.WndProc(m)
            Finally
                Me.suppressReleaseClick = False
            End Try
        End Sub

        ''' <summary>Processes activation while respecting the repeat button's release-click suppression.</summary>
        ''' <param name="e">The event data.</param>
        Protected Overrides Sub OnClick(e As EventArgs)
            If Not Me.suppressReleaseClick Then MyBase.OnClick(e)
        End Sub

        ''' <summary>Clears or completes the control's current pointer interaction when capture is lost.</summary>
        ''' <param name="e">The event data.</param>
        Protected Overrides Sub OnMouseCaptureChanged(e As EventArgs)
            If Not Me.Capture Then Me.StopRepeat()
            MyBase.OnMouseCaptureChanged(e)
        End Sub

        ''' <summary>Refreshes interaction state and painting when the control's enabled state changes.</summary>
        ''' <param name="e">The event data.</param>
        Protected Overrides Sub OnEnabledChanged(e As EventArgs)
            If Not Me.Enabled Then Me.StopRepeat()
            MyBase.OnEnabledChanged(e)
        End Sub

        ''' <summary>Stops outstanding repeat activity before the native control handle is destroyed.</summary>
        ''' <param name="e">The event data.</param>
        Protected Overrides Sub OnHandleDestroyed(e As EventArgs)
            Me.StopRepeat()
            MyBase.OnHandleDestroyed(e)
        End Sub

        ''' <summary>Stops the repeat timer and clears the active hold state.</summary>
        Private Sub StopRepeat()
            Me.holding = False
            If Not Me.timerDisposed Then Me.repeatTimer?.Stop()
        End Sub

        ''' <summary>Releases resources owned by the control and delegates the remaining cleanup to the base class.</summary>
        ''' <param name="disposing">True to release managed resources as well as native resources; otherwise, False.</param>
        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing AndAlso Not Me.timerDisposed Then
                Me.StopRepeat()
                Me.timerDisposed = True
                Me.repeatTimer.Dispose()
            End If
            MyBase.Dispose(disposing)
        End Sub
    End Class

    ''' <summary>Provides a dark-themed check box.</summary>
    Public Class DarkCheckBox
        Inherits CheckBox
        ''' <summary>Initializes a new instance of the <see cref="DarkCheckBox"/> class.</summary>
        ''' <remarks>Initializes a buffered checkbox with custom dark rendering.</remarks>
        Public Sub New()
            Me.AutoSize = True
            Me.FlatStyle = FlatStyle.Flat
            Me.UseVisualStyleBackColor = False
            Me.BackColor = DarkTheme.Window
            Me.ForeColor = DarkTheme.TextColor
            Me.DoubleBuffered = True
            Me.SetStyle(ControlStyles.UserPaint Or ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw, True)
        End Sub
        ''' <summary>Calculates the checkbox size for its current font and display DPI.</summary>
        ''' <param name="proposedSize">The available layout size suggested by the parent control.</param>
        ''' <returns>The preferred control dimensions in pixels.</returns>
        Public Overrides Function GetPreferredSize(proposedSize As Size) As Size
            Dim measured As Size = TextRenderer.MeasureText(Me.Text, Me.Font, New Size(4096, 4096), TextFormatFlags.SingleLine Or TextFormatFlags.NoPrefix)
            Return New Size(measured.Width + DarkTheme.Scale(Me, 28), DarkTheme.CompactControlHeight(Me))
        End Function
        ''' <summary>Suppresses separate background painting because the checkbox paints its complete surface.</summary>
        ''' <param name="e">The painting event data, including the graphics surface and clip rectangle.</param>
        Protected Overrides Sub OnPaintBackground(e As PaintEventArgs)
        End Sub
        ''' <summary>Paints the checkbox indicator, caption and focus feedback using the shared palette.</summary>
        ''' <param name="e">The painting event data, including the graphics surface and clip rectangle.</param>
        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            Using background As New SolidBrush(Me.BackColor)
                e.Graphics.FillRectangle(background, Me.ClientRectangle)
            End Using
            Dim markSize As Integer = DarkTheme.Scale(Me, 16)
            Dim mark As New Rectangle(1, (Me.Height - markSize) \ 2, markSize, markSize)
            Using brush As New SolidBrush(If(Me.Checked AndAlso Me.Enabled, DarkTheme.Blue, DarkTheme.Field))
                e.Graphics.FillRectangle(brush, mark)
            End Using
            DarkTheme.Outline(e.Graphics, mark, If(Me.Focused, DarkTheme.Blue, DarkTheme.HoverBorder))
            If Me.Checked Then
                Using pen As New Pen(If(Me.Enabled, DarkTheme.Ink, DarkTheme.DisabledText), Math.Max(1, DarkTheme.Scale(Me, 2)))
                    e.Graphics.DrawLines(pen, New Point() {New Point(mark.X + markSize \ 4, mark.Y + markSize \ 2), New Point(mark.X + markSize * 2 \ 5, mark.Y + markSize * 3 \ 4), New Point(mark.X + markSize * 4 \ 5, mark.Y + markSize \ 4)})
                End Using
            End If
            Dim textBounds As New Rectangle(markSize + DarkTheme.Scale(Me, 7), 0, Math.Max(0, Me.Width - markSize - DarkTheme.Scale(Me, 7)), Me.Height)
            TextRenderer.DrawText(e.Graphics, Me.Text, Me.Font, textBounds, If(Me.Enabled, Me.ForeColor, DarkTheme.DisabledText), TextFormatFlags.Left Or TextFormatFlags.VerticalCenter Or TextFormatFlags.NoPrefix Or TextFormatFlags.SingleLine Or TextFormatFlags.EndEllipsis)
        End Sub
        ''' <summary>Refreshes the checkbox glyph when its checked state changes.</summary>
        ''' <param name="e">The event data.</param>
        Protected Overrides Sub OnCheckedChanged(e As EventArgs)
            MyBase.OnCheckedChanged(e)
            Me.Invalidate()
        End Sub
        ''' <summary>Refreshes interaction state and painting when the control's enabled state changes.</summary>
        ''' <param name="e">The event data.</param>
        Protected Overrides Sub OnEnabledChanged(e As EventArgs)
            MyBase.OnEnabledChanged(e)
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
    End Class

    ''' <summary>Provides a dark-themed text box.</summary>
    Public Class DarkTextBox
        Inherits TextBox
        ''' <summary>Initializes a new instance of the <see cref="DarkTextBox"/> class.</summary>
        ''' <remarks>Initializes a native text editor with dark colors and context menu.</remarks>
        Public Sub New()
            Me.BorderStyle = BorderStyle.FixedSingle
            Me.DoubleBuffered = False
            Me.SetStyle(ControlStyles.UserPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.AllPaintingInWmPaint, False)
            Me.AutoSize = True
            Me.MaxLength = 0
            Me.BackColor = DarkTheme.Field
            Me.ForeColor = DarkTheme.TextColor
            Me.Margin = New Padding(3, 4, 3, 4)
            Dim menu As New DarkContextMenu()
            Dim undoItem As New DarkMenuItem With {.Text = "&Undo", .Glyph = ButtonGlyph.Undo}
            Dim cutItem As New DarkMenuItem With {.Text = "Cu&t", .Glyph = ButtonGlyph.Cut}
            Dim copyItem As New DarkMenuItem With {.Text = "&Copy", .Glyph = ButtonGlyph.Copy}
            Dim pasteItem As New DarkMenuItem With {.Text = "&Paste", .Glyph = ButtonGlyph.Paste}
            Dim allItem As New DarkMenuItem With {.Text = "Select &all", .Glyph = ButtonGlyph.SelectAll}
            AddHandler undoItem.Click, Sub() Me.Undo()
            AddHandler cutItem.Click, Sub() Me.Cut()
            AddHandler copyItem.Click, Sub() Me.Copy()
            AddHandler pasteItem.Click, Sub() Me.Paste()
            AddHandler allItem.Click, Sub() Me.SelectAll()
            menu.Items.AddRange(New ToolStripItem() {undoItem, cutItem, copyItem, pasteItem, allItem})
            AddHandler menu.Opening, Sub(sender As Object, e As System.ComponentModel.CancelEventArgs)
                                         undoItem.Enabled = Not Me.[ReadOnly] AndAlso Me.CanUndo
                                         cutItem.Enabled = Not Me.[ReadOnly] AndAlso Me.SelectionLength > 0
                                         copyItem.Enabled = Me.SelectionLength > 0
                                         pasteItem.Enabled = Not Me.[ReadOnly]
                                     End Sub
            Me.ContextMenuStrip = menu
            menu.Font = Me.Font
        End Sub
        ''' <summary>Processes native text editor messages and repaints its focus border after non-client painting.</summary>
        ''' <param name="m">The native Windows message passed by reference to the window procedure.</param>
        Protected Overrides Sub WndProc(ByRef m As Message)
            MyBase.WndProc(m)
            If m.Msg = NativeConstants.WM_NCPAINT AndAlso Me.BorderStyle = BorderStyle.FixedSingle Then DarkNative.PaintBorder(Me)
        End Sub
        ''' <summary>Applies the required native theme or window attributes when the control handle is created.</summary>
        ''' <param name="e">The event data.</param>
        Protected Overrides Sub OnHandleCreated(e As EventArgs)
            MyBase.OnHandleCreated(e)
            DarkNative.Apply(Me)
            Me.RefreshFocusBorder()
        End Sub
        ''' <summary>Refreshes the focus indicator after the control receives keyboard focus.</summary>
        ''' <param name="e">The event data.</param>
        Protected Overrides Sub OnGotFocus(e As EventArgs)
            MyBase.OnGotFocus(e)
            Me.RefreshFocusBorder()
        End Sub
        ''' <summary>Refreshes the focus indicator after the control loses keyboard focus.</summary>
        ''' <param name="e">The event data.</param>
        Protected Overrides Sub OnLostFocus(e As EventArgs)
            MyBase.OnLostFocus(e)
            Me.RefreshFocusBorder()
        End Sub
        ''' <summary>Refreshes interaction state and painting when the control's enabled state changes.</summary>
        ''' <param name="e">The event data.</param>
        Protected Overrides Sub OnEnabledChanged(e As EventArgs)
            MyBase.OnEnabledChanged(e)
            Me.BackColor = If(Me.Enabled, DarkTheme.Field, DarkTheme.Surface)
            Me.ForeColor = If(Me.Enabled, DarkTheme.TextColor, DarkTheme.DisabledText)
            Me.RefreshFocusBorder()
        End Sub
        ''' <summary>Synchronizes a newly assigned dedicated editor frame, including initially disabled text boxes.</summary>
        ''' <param name="e">The event data.</param>
        Protected Overrides Sub OnParentChanged(e As EventArgs)
            MyBase.OnParentChanged(e)
            If Me.BorderStyle = BorderStyle.None Then Me.RefreshFocusBorder()
        End Sub
        ''' <summary>Refreshes the editor's focus-sensitive border and dedicated table background without replacing native text painting.</summary>
        Private Sub RefreshFocusBorder()
            If Me.BorderStyle = BorderStyle.FixedSingle Then
                DarkNative.PaintBorder(Me)
            Else
                ' Only the editor's own dedicated frame may highlight. Never the setup container.
                Dim parentControl As Control = Me.Parent
                Dim table As DarkTable = TryCast(parentControl, DarkTable)
                Dim frame As Control = Nothing
                If TypeOf parentControl Is DarkFrame Then
                    frame = parentControl
                ElseIf table IsNot Nothing AndAlso table.Controls.Count = 1 Then
                    If table.ShowBorder Then
                        frame = table
                    ElseIf TypeOf table.Parent Is DarkFrame Then
                        frame = table.Parent
                    End If
                End If
                If frame IsNot Nothing AndAlso Not frame.IsDisposed AndAlso Not frame.Disposing Then
                    If TypeOf frame Is DarkTable Then frame.BackColor = Me.BackColor
                    frame.Invalidate()
                End If
            End If
        End Sub
        ''' <summary>Refreshes font-dependent layout or styling when the control font changes.</summary>
        ''' <param name="e">The event data.</param>
        Protected Overrides Sub OnFontChanged(e As EventArgs)
            MyBase.OnFontChanged(e)
            If Me.ContextMenuStrip IsNot Nothing Then Me.ContextMenuStrip.Font = Me.Font
        End Sub
        ''' <summary>Releases resources owned by the control and delegates the remaining cleanup to the base class.</summary>
        ''' <param name="disposing">True to release managed resources as well as native resources; otherwise, False.</param>
        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing AndAlso Me.ContextMenuStrip IsNot Nothing Then Me.ContextMenuStrip.Dispose()
            MyBase.Dispose(disposing)
        End Sub
    End Class

    ''' <summary>Renders menus with the shared dark color palette.</summary>
    Public Class DarkMenuRenderer
        Inherits ToolStripProfessionalRenderer
        ''' <summary>Initializes a new instance of the <see cref="DarkMenuRenderer"/> class.</summary>
        ''' <remarks>Initializes the renderer with the dark menu color table.</remarks>
        Public Sub New()
            MyBase.New(New DarkMenuColors())
            Me.RoundedEdges = False
        End Sub
        ''' <summary>Paints the tool strip background using the shared dark palette.</summary>
        ''' <param name="e">The tool strip drawing surface and affected strip bounds.</param>
        Protected Overrides Sub OnRenderToolStripBackground(e As ToolStripRenderEventArgs)
            Using brush As New SolidBrush(DarkTheme.Surface)
                e.Graphics.FillRectangle(brush, e.AffectedBounds)
            End Using
        End Sub
        ''' <summary>Paints the tool strip border with the shared theme color.</summary>
        ''' <param name="e">The tool strip drawing surface and affected strip bounds.</param>
        Protected Overrides Sub OnRenderToolStripBorder(e As ToolStripRenderEventArgs)
            DarkTheme.Outline(e.Graphics, New Rectangle(Point.Empty, e.ToolStrip.Size), DarkTheme.Border)
        End Sub
        ''' <summary>Paints the menu or tool strip separator using the shared theme.</summary>
        ''' <param name="e">The separator painting data, including its orientation and drawing surface.</param>
        Protected Overrides Sub OnRenderSeparator(e As ToolStripSeparatorRenderEventArgs)
            Using pen As New Pen(DarkTheme.Border)
                If e.Vertical Then
                    Dim x As Integer = e.Item.Width \ 2
                    e.Graphics.DrawLine(pen, x, 3, x, Math.Max(3, e.Item.Height - 3))
                Else
                    Dim y As Integer = e.Item.Height \ 2
                    e.Graphics.DrawLine(pen, 4, y, Math.Max(4, e.Item.Width - 4), y)
                End If
            End Using
        End Sub
        ''' <summary>Paints the menu item background to reflect its selection and enabled state.</summary>
        ''' <param name="e">The item painting data, including the tool strip item and graphics surface.</param>
        Protected Overrides Sub OnRenderMenuItemBackground(e As ToolStripItemRenderEventArgs)
            Dim bounds As New Rectangle(Point.Empty, e.Item.Size)
            Using brush As New SolidBrush(If(e.Item.Selected AndAlso e.Item.Enabled, DarkTheme.Selection, DarkTheme.Surface))
                e.Graphics.FillRectangle(brush, bounds)
            End Using
            If e.Item.Selected AndAlso e.Item.Enabled Then DarkTheme.Outline(e.Graphics, bounds, DarkTheme.HoverBorder)
        End Sub
        ''' <summary>Paints the tool strip button background for its current interaction state.</summary>
        ''' <param name="e">The item painting data, including the tool strip item and graphics surface.</param>
        Protected Overrides Sub OnRenderButtonBackground(e As ToolStripItemRenderEventArgs)
            Dim button As ToolStripButton = TryCast(e.Item, ToolStripButton)
            Dim active As Boolean = e.Item.Selected OrElse e.Item.Pressed OrElse (button IsNot Nothing AndAlso button.Checked)
            Using brush As New SolidBrush(If(active, DarkTheme.Blend(DarkTheme.Surface, DarkTheme.Blue, 0.3), DarkTheme.Surface))
                e.Graphics.FillRectangle(brush, New Rectangle(Point.Empty, e.Item.Size))
            End Using
        End Sub
        ''' <summary>Paints the item caption using the appropriate themed foreground color.</summary>
        ''' <param name="e">The text drawing data, including caption, font, color and bounds.</param>
        Protected Overrides Sub OnRenderItemText(e As ToolStripItemTextRenderEventArgs)
            e.TextColor = If(e.Item.Enabled, DarkTheme.TextColor, DarkTheme.DisabledText)
            MyBase.OnRenderItemText(e)
        End Sub
    End Class

    ''' <summary>Supplies colors to the dark menu renderer.</summary>
    Public Class DarkMenuColors
        Inherits ProfessionalColorTable
        ''' <summary>Initializes a new instance of the <see cref="DarkMenuColors"/> class.</summary>
        ''' <remarks>Initializes the color table without system color overrides.</remarks>
        Public Sub New()
            MyBase.New()
            Me.UseSystemColors = False
        End Sub

        ''' <summary>Gets the background color of a menu drop-down.</summary>
        Public Overrides ReadOnly Property ToolStripDropDownBackground As Color
            Get
                Return DarkTheme.Surface
            End Get
        End Property
        ''' <summary>Gets the outer menu border color.</summary>
        Public Overrides ReadOnly Property MenuBorder As Color
            Get
                Return DarkTheme.Border
            End Get
        End Property
        ''' <summary>Gets the border color of a highlighted menu item.</summary>
        Public Overrides ReadOnly Property MenuItemBorder As Color
            Get
                Return DarkTheme.HoverBorder
            End Get
        End Property
        ''' <summary>Gets the background color of a highlighted menu item.</summary>
        Public Overrides ReadOnly Property MenuItemSelected As Color
            Get
                Return DarkTheme.Selection
            End Get
        End Property
        ''' <summary>Gets the starting color of the menu image margin.</summary>
        Public Overrides ReadOnly Property ImageMarginGradientBegin As Color
            Get
                Return DarkTheme.Surface
            End Get
        End Property
        ''' <summary>Gets the middle color of the menu image margin.</summary>
        Public Overrides ReadOnly Property ImageMarginGradientMiddle As Color
            Get
                Return DarkTheme.Surface
            End Get
        End Property
        ''' <summary>Gets the ending color of the menu image margin.</summary>
        Public Overrides ReadOnly Property ImageMarginGradientEnd As Color
            Get
                Return DarkTheme.Surface
            End Get
        End Property
    End Class

    ' An editable spinner with no native white up/down window or non-client border.
    ''' <summary>Provides the text-entry control used by the numeric spinner.</summary>
    Public NotInheritable Class DarkNumericTextBox
        Inherits DarkTextBox

        ''' <summary>Initializes a new instance of the <see cref="DarkNumericTextBox"/> class.</summary>
        ''' <remarks>Initializes an editor whose up/down keys change the numeric value.</remarks>
        Public Sub New()
        End Sub

        ''' <summary>Determines whether the key should be processed by the control rather than by dialog navigation.</summary>
        ''' <param name="keyData">The key code and modifier flags being classified.</param>
        ''' <returns>True if the control treats the key as an input key; otherwise, False.</returns>
        Protected Overrides Function IsInputKey(keyData As Keys) As Boolean
            Dim keyCode As Keys = keyData And Keys.KeyCode
            If (keyData And Keys.Modifiers) = Keys.None AndAlso (keyCode = Keys.Up OrElse keyCode = Keys.Down) Then Return True
            Return MyBase.IsInputKey(keyData)
        End Function
    End Class

    ''' <summary>Provides a themed numeric input with increment and decrement buttons.</summary>
    Public Class DarkNumberBox
        Inherits UserControl
        ''' <summary>The native text editor used to display and enter the numeric value.</summary>
        Private ReadOnly editor As DarkTextBox
        ''' <summary>The repeat-capable button that decreases the numeric value.</summary>
        Private ReadOnly decrease As DarkRepeatButton
        ''' <summary>The repeat-capable button that increases the numeric value.</summary>
        Private ReadOnly increase As DarkRepeatButton
        ''' <summary>Owns the tooltips for the numeric step buttons.</summary>
        Private ReadOnly stepHelp As New ToolTip()
        ''' <summary>The inclusive lower bound of the numeric editor's permitted range.</summary>
        Private lower As Integer
        ''' <summary>The inclusive upper bound of the numeric editor's permitted range.</summary>
        Private upper As Integer = 100
        ''' <summary>The committed numeric value displayed by the editor.</summary>
        Private current As Integer
        ''' <summary>Indicates that the numeric editor is read-only and its step buttons cannot modify the value.</summary>
        Private locked As Boolean
        ''' <summary>Initializes a new instance of the <see cref="DarkNumberBox"/> class.</summary>
        ''' <remarks>Initializes the editable numeric control and its step buttons.</remarks>
        Public Sub New()
            Me.DoubleBuffered = True
            Me.BackColor = DarkTheme.Surface
            Me.Margin = New Padding(3)
            Me.Size = New Size(112, 32)
            Me.TabStop = False
            Dim row As New DarkTable With {.Dock = DockStyle.Fill, .ColumnCount = 3, .RowCount = 1, .BackColor = DarkTheme.Surface, .TabIndex = 0, .TabStop = False}
            row.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100))
            row.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 28))
            row.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 28))
            row.RowStyles.Add(New RowStyle(SizeType.Percent, 100))
            Me.editor = New DarkNumericTextBox With {.BorderStyle = BorderStyle.None, .MaxLength = 0, .Anchor = AnchorStyles.Left Or AnchorStyles.Right, .AutoSize = True, .TextAlign = HorizontalAlignment.Center, .Text = "0", .AccessibleName = "Numeric value", .TabIndex = 0, .TabStop = True}
            Dim frame As New DarkFrame With {.Dock = DockStyle.Fill, .Margin = New Padding(0, 0, 2, 0), .Padding = New Padding(3, 5, 3, 2), .TabIndex = 0, .TabStop = False}
            Dim editorLayout As New DarkTable With {.Dock = DockStyle.Fill, .ColumnCount = 1, .RowCount = 1, .BackColor = DarkTheme.Field}
            editorLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100))
            editorLayout.RowStyles.Add(New RowStyle(SizeType.Percent, 100))
            Me.editor.Margin = System.Windows.Forms.Padding.Empty
            editorLayout.Controls.Add(Me.editor, 0, 0)
            frame.Controls.Add(editorLayout)
            Me.decrease = New DarkRepeatButton With {.TabIndex = 1, .TabStop = False, .Text = "−", .AutoSize = False, .Dock = DockStyle.Fill, .Padding = System.Windows.Forms.Padding.Empty, .Margin = New Padding(0, 0, 2, 0), .AccessibleName = "Decrease value"}
            Me.increase = New DarkRepeatButton With {.TabIndex = 2, .TabStop = False, .Text = "+", .AutoSize = False, .Dock = DockStyle.Fill, .Padding = System.Windows.Forms.Padding.Empty, .Margin = System.Windows.Forms.Padding.Empty, .AccessibleName = "Increase value"}
            Me.stepHelp.SetToolTip(Me.decrease, "Decrease value.")
            Me.stepHelp.SetToolTip(Me.increase, "Increase value.")
            row.Controls.Add(frame, 0, 0)
            row.Controls.Add(Me.decrease, 1, 0)
            row.Controls.Add(Me.increase, 2, 0)
            Me.Controls.Add(row)
            AddHandler Me.decrease.Click, Sub(sender As Object, e As EventArgs) Me.AdjustValue(-1)
            AddHandler Me.increase.Click, Sub(sender As Object, e As EventArgs) Me.AdjustValue(1)
            AddHandler Me.editor.Leave, Sub(sender As Object, e As EventArgs) Me.Commit()
            AddHandler Me.editor.KeyDown, AddressOf Me.EditorKeyDown
            AddHandler Me.editor.KeyPress, Sub(sender As Object, e As KeyPressEventArgs)
                                            If Not Char.IsControl(e.KeyChar) AndAlso Not Char.IsDigit(e.KeyChar) Then e.Handled = True
                                        End Sub
        End Sub
        ''' <summary>Gets or sets the lowest permitted numeric value.</summary>
        <DefaultValue(0), DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)>
        Public Property Minimum As Integer
            Get
                Return Me.lower
            End Get
            Set(value As Integer)
                Me.lower = value
                If Me.upper < Me.lower Then Me.upper = Me.lower
                Me.Value = Math.Clamp(Me.current, Me.lower, Me.upper)
            End Set
        End Property
        ''' <summary>Gets or sets the highest permitted value.</summary>
        <DefaultValue(100), DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)>
        Public Property Maximum As Integer
            Get
                Return Me.upper
            End Get
            Set(value As Integer)
                Me.upper = value
                If Me.lower > Me.upper Then Me.lower = Me.upper
                Me.Value = Math.Clamp(Me.current, Me.lower, Me.upper)
            End Set
        End Property
        ''' <summary>Gets or sets the current value, constrained to the permitted range.</summary>
        <DefaultValue(0), DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)>
        Public Property Value As Integer
            Get
                Me.Commit()
                Return Me.current
            End Get
            Set(value As Integer)
                Me.current = Math.Clamp(value, Me.lower, Me.upper)
                Me.editor.Text = Me.current.ToString(CultureInfo.InvariantCulture)
            End Set
        End Property
        ''' <summary>Gets or sets whether the number can be edited by the user.</summary>
        <DefaultValue(False), DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)>
        Public Property IsReadOnly As Boolean
            Get
                Return Me.locked
            End Get
            Set(value As Boolean)
                If value Then Me.Commit()
                Me.locked = value
                Me.editor.[ReadOnly] = value
                Me.editor.TabStop = Not value
                Me.decrease.Enabled = Not value
                Me.increase.Enabled = Not value
            End Set
        End Property
        ''' <summary>Applies explanatory text and tooltips to the spinner and its child controls.</summary>
        ''' <param name="tips">The tooltip provider used by the form.</param>
        ''' <param name="description">The explanation of this numeric setting.</param>
        '''
        ''' <exception cref="ArgumentNullException">The tooltip component or its description is Nothing.</exception>
        Public Sub SetHelp(tips As ToolTip, description As String)
            ArgumentNullException.ThrowIfNull(tips)
            ArgumentNullException.ThrowIfNull(description)
            Me.stepHelp.RemoveAll()
            Me.AccessibleName = description
            Me.editor.AccessibleName = description
            tips.SetToolTip(Me, description)
            tips.SetToolTip(Me.editor, description)
            tips.SetToolTip(Me.decrease, "Decrease. " & description)
            tips.SetToolTip(Me.increase, "Increase. " & description)
        End Sub
        ''' <summary>Updates the control's focus-dependent state when focus enters it.</summary>
        ''' <param name="e">The event data.</param>
        Protected Overrides Sub OnEnter(e As EventArgs)
            MyBase.OnEnter(e)
            If Me.editor IsNot Nothing AndAlso Not String.IsNullOrWhiteSpace(Me.AccessibleName) Then Me.editor.AccessibleName = Me.AccessibleName
        End Sub
        ''' <summary>Adjusts the current numeric value by the supplied step while respecting its permitted range.</summary>
        ''' <param name="delta">The signed increment to apply to the numeric value.</param>
        Private Sub AdjustValue(delta As Integer)
            If Me.locked Then Return
            Dim oldValue As Integer = Me.Value
            Dim proposed As Long = CLng(oldValue) + delta
            Dim nextValue As Integer = CInt(Math.Clamp(proposed, CLng(Me.lower), CLng(Me.upper)))
            If oldValue <> nextValue Then Me.Value = nextValue
        End Sub

        ''' <summary>Parses the current editor text and commits the clamped numeric value, restoring the displayed value when necessary.</summary>
        Private Sub Commit()
            Dim parsed As Integer
            If Integer.TryParse(Me.editor.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, parsed) Then Me.current = Math.Clamp(parsed, Me.lower, Me.upper)
            Dim normalized As String = Me.current.ToString(CultureInfo.InvariantCulture)
            If Me.editor.Text <> normalized Then Me.editor.Text = normalized
        End Sub
        ''' <summary>Releases resources owned by the control and delegates the remaining cleanup to the base class.</summary>
        ''' <param name="disposing">True to release managed resources as well as native resources; otherwise, False.</param>
        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then Me.stepHelp.Dispose()
            MyBase.Dispose(disposing)
        End Sub
        ''' <summary>Handles keyboard-based numeric value submission and adjustment.</summary>
        ''' <param name="sender">The numeric text editor receiving the keyboard event.</param>
        ''' <param name="e">The keyboard event data, including the key code and modifier state.</param>
        Private Sub EditorKeyDown(sender As Object, e As KeyEventArgs)
            If Me.locked Then Return
            Select Case e.KeyCode
                Case Keys.Up
                    Me.AdjustValue(1)
                Case Keys.Down
                    Me.AdjustValue(-1)
                Case Keys.Enter
                    Me.Commit()
                Case Else
                    Return
            End Select
            e.SuppressKeyPress = True
        End Sub
    End Class

    ''' <summary>Provides a dark-themed image preview control.</summary>
    Public Class DarkPictureBox
        Inherits PictureBox
        ''' <summary>Initializes a new instance of the <see cref="DarkPictureBox"/> class.</summary>
        ''' <remarks>Initializes a buffered image preview with zoom and a dark border.</remarks>
        Public Sub New()
            Me.DoubleBuffered = True
            Me.SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw, True)
            Me.BorderStyle = BorderStyle.None
            Me.BackColor = DarkTheme.Preview
            Me.BackgroundImageLayout = ImageLayout.Zoom
            Me.SizeMode = PictureBoxSizeMode.Zoom
        End Sub
        ''' <summary>Paints the native picture content and adds the shared outline around its client rectangle.</summary>
        ''' <param name="e">The painting event data, including the graphics surface and clip rectangle.</param>
        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            MyBase.OnPaint(e)
            DarkTheme.Outline(e.Graphics, Me.ClientRectangle, DarkTheme.Border)
        End Sub
    End Class

    ''' <summary>Provides a dark-themed progress indicator.</summary>
    Public Class DarkProgressBar
        Inherits Control
        ''' <summary>The positive upper bound used to calculate the progress bar's filled proportion.</summary>
        Private maxValue As Integer = 1
        ''' <summary>The current progress value, clamped to the supported range.</summary>
        Private progress As Integer
        ''' <summary>Initializes a new instance of the <see cref="DarkProgressBar"/> class.</summary>
        ''' <remarks>Initializes the custom buffered progress indicator.</remarks>
        Public Sub New()
            Me.DoubleBuffered = True
            Me.SetStyle(ControlStyles.UserPaint Or ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw, True)
            Me.BackColor = DarkTheme.Field
            Me.TabStop = False
            Me.AccessibleRole = AccessibleRole.ProgressBar
        End Sub
        ''' <summary>Gets or sets the highest permitted value.</summary>
        <DefaultValue(1), DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)>
        Public Property Maximum As Integer
            Get
                Return Me.maxValue
            End Get
            Set(value As Integer)
                Me.maxValue = Math.Max(1, value)
                Me.progress = Math.Min(Me.progress, Me.maxValue)
                Me.Invalidate()
            End Set
        End Property
        ''' <summary>Gets or sets the current value, constrained to the permitted range.</summary>
        <DefaultValue(0), DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)>
        Public Property Value As Integer
            Get
                Return Me.progress
            End Get
            Set(value As Integer)
                Me.progress = Math.Clamp(value, 0, Me.maxValue)
                Me.Invalidate()
            End Set
        End Property
        ''' <summary>Suppresses separate background painting because the progress bar paints its complete surface.</summary>
        ''' <param name="e">The painting event data, including the graphics surface and clip rectangle.</param>
        Protected Overrides Sub OnPaintBackground(e As PaintEventArgs)
        End Sub
        ''' <summary>Paints the progress track and the filled portion corresponding to the current value.</summary>
        ''' <param name="e">The painting event data, including the graphics surface and clip rectangle.</param>
        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            e.Graphics.Clear(Me.BackColor)
            Dim fillWidth As Integer = CInt(Math.Round(Math.Max(0, Me.ClientSize.Width - 2) * (Me.progress / CDbl(Me.maxValue))))
            If fillWidth > 0 AndAlso Me.Height > 2 Then
                Using brush As New SolidBrush(DarkTheme.Blue)
                    e.Graphics.FillRectangle(brush, 1, 1, fillWidth, Me.Height - 2)
                End Using
            End If
            DarkTheme.Outline(e.Graphics, Me.ClientRectangle, DarkTheme.Border)
        End Sub
    End Class
End Namespace
