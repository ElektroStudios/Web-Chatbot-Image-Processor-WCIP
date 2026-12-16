Option Strict On
Option Explicit On
Option Infer Off

Imports System.Drawing
Imports System.Windows.Forms

Namespace Theming
    ' Adapted from ElektroStudios/Reverse-Image-Matcher for WCIP.
    ''' <summary>A buffered resize grip for either orientation.</summary>
    Friend NotInheritable Class DarkLiveSplitter
        Inherits Control

        ''' <summary>Initializes a new instance of the <see cref="DarkLiveSplitter"/> class.</summary>
        ''' <remarks>Initializes the dark grip and enables keyboard resizing.</remarks>
        Public Sub New()
            Me.DoubleBuffered = True
            Me.SetStyle(ControlStyles.UserPaint Or ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or ControlStyles.Selectable, True)
            Me.BackColor = DarkTheme.Window
            Me.Cursor = Cursors.SizeNS
            Me.Margin = System.Windows.Forms.Padding.Empty
            Me.TabStop = True
            Me.AccessibleName = "Resize panes"
            Me.AccessibleRole = AccessibleRole.Grip
        End Sub

        ''' <summary>The splitter's orientation, which determines its cursor, grip and accepted movement keys.</summary>
        Private splitOrientation As Orientation = Orientation.Horizontal

        ''' <summary>Gets or sets the orientation of the grip.</summary>
        ''' <exception cref="ArgumentOutOfRangeException">The orientation is undefined.</exception>
        <System.ComponentModel.DefaultValue(GetType(Orientation), "Horizontal"), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Visible)>
        Public Property GripOrientation As Orientation
            Get
                Return Me.splitOrientation
            End Get
            Set(value As Orientation)
                If value <> Orientation.Horizontal AndAlso value <> Orientation.Vertical Then Throw New ArgumentOutOfRangeException(NameOf(value))
                Me.splitOrientation = value
                Me.Cursor = If(value = Orientation.Horizontal, Cursors.SizeNS, Cursors.SizeWE)
                Me.Invalidate()
            End Set
        End Property

        ''' <summary>Determines whether the key should be processed by the control rather than by dialog navigation.</summary>
        ''' <param name="keyData">The key code and modifier flags being classified.</param>
        ''' <returns>True if the control treats the key as an input key; otherwise, False.</returns>
        Protected Overrides Function IsInputKey(keyData As Keys) As Boolean
            Dim key As Keys = keyData And Keys.KeyCode
            Return If(Me.splitOrientation = Orientation.Horizontal, key = Keys.Up OrElse key = Keys.Down, key = Keys.Left OrElse key = Keys.Right) OrElse MyBase.IsInputKey(keyData)
        End Function

        ''' <summary>Paints the orientation-specific splitter grip and its hover, capture and focus feedback.</summary>
        ''' <param name="e">The painting event data, including the graphics surface and clip rectangle.</param>
        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            MyBase.OnPaint(e)
            Dim gripColor As Color = If(Me.Focused OrElse Me.Capture OrElse Me.ClientRectangle.Contains(Me.PointToClient(System.Windows.Forms.Cursor.Position)), DarkTheme.Blue, DarkTheme.HoverBorder)
            Using line As New Pen(DarkTheme.Border), grip As New Pen(gripColor, Math.Max(1, DarkTheme.Scale(Me, 2)))
                If Me.splitOrientation = Orientation.Horizontal Then
                    Dim middle As Integer = Me.ClientSize.Height \ 2
                    Dim length As Integer = Math.Min(Me.ClientSize.Width, DarkTheme.Scale(Me, 48))
                    e.Graphics.DrawLine(line, 0, middle, Math.Max(0, Me.ClientSize.Width - 1), middle)
                    e.Graphics.DrawLine(grip, (Me.ClientSize.Width - length) \ 2, middle, (Me.ClientSize.Width + length) \ 2, middle)
                Else
                    Dim middle As Integer = Me.ClientSize.Width \ 2
                    Dim length As Integer = Math.Min(Me.ClientSize.Height, DarkTheme.Scale(Me, 48))
                    e.Graphics.DrawLine(line, middle, 0, middle, Math.Max(0, Me.ClientSize.Height - 1))
                    e.Graphics.DrawLine(grip, middle, (Me.ClientSize.Height - length) \ 2, middle, (Me.ClientSize.Height + length) \ 2)
                End If
            End Using
        End Sub

        ''' <summary>Refreshes hover feedback when the pointer enters the control.</summary>
        ''' <param name="e">The event data.</param>
        Protected Overrides Sub OnMouseEnter(e As EventArgs)
            MyBase.OnMouseEnter(e)
            Me.Invalidate()
        End Sub

        ''' <summary>Clears hover feedback when the pointer leaves the control.</summary>
        ''' <param name="e">The event data.</param>
        Protected Overrides Sub OnMouseLeave(e As EventArgs)
            MyBase.OnMouseLeave(e)
            Me.Invalidate()
        End Sub

        ''' <summary>Clears or completes the control's current pointer interaction when capture is lost.</summary>
        ''' <param name="e">The event data.</param>
        Protected Overrides Sub OnMouseCaptureChanged(e As EventArgs)
            MyBase.OnMouseCaptureChanged(e)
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
End Namespace
