Option Strict On
Option Explicit On
Option Infer Off

Imports System
Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Drawing.Imaging
Imports System.Windows.Forms

Namespace Theming
    ''' <summary>Displays a transparent provider logo using high-quality, DPI-aware downsampling.</summary>
    Friend NotInheritable Class ProviderLogoPictureBox
        Inherits PictureBox

        ''' <summary>Initializes a new instance of the <see cref="ProviderLogoPictureBox"/> class.</summary>
        ''' <remarks>Initializes a borderless, non-selectable, buffered logo display.</remarks>
        Public Sub New()
            Me.SetStyle(ControlStyles.Selectable, False)
            Me.SetStyle(ControlStyles.ResizeRedraw Or ControlStyles.OptimizedDoubleBuffer, True)
            Me.TabStop = False
            Me.BorderStyle = BorderStyle.None
        End Sub

        ''' <summary>Draws the provider logo with the alpha-aware renderer, using the base PictureBox painting only when no logo is assigned.</summary>
        ''' <param name="pe">The painting event data, including the graphics surface and clip rectangle.</param>
        Protected Overrides Sub OnPaint(pe As PaintEventArgs)
            If Me.Image Is Nothing Then
                MyBase.OnPaint(pe)
            Else
                ' Do not call PictureBox.OnPaint here: it would draw the same image
                ' again using its own interpolation and destination rectangle.
                DrawLogo(pe.Graphics, Me.Image, Me.ClientRectangle)
            End If
        End Sub

        ''' <summary>Draws a square provider logo, preserving alpha and centering it in the available bounds.</summary>
        ''' <param name="canvas">The destination graphics surface.</param>
        ''' <param name="logo">The premultiplied-alpha provider logo.</param>
        ''' <param name="bounds">The available destination rectangle in device pixels.</param>
        ''' <exception cref="ArgumentNullException">The graphics surface or logo is Nothing.</exception>
        Friend Shared Sub DrawLogo(canvas As Graphics, logo As Image, bounds As Rectangle)
            ArgumentNullException.ThrowIfNull(canvas)
            ArgumentNullException.ThrowIfNull(logo)
            Dim side As Integer = Math.Min(bounds.Width, bounds.Height)
            If side > 0 Then
                Dim destination As New Rectangle(bounds.X + (bounds.Width - side) \ 2,
                                                 bounds.Y + (bounds.Height - side) \ 2, side, side)
                Dim state As GraphicsState = canvas.Save()
                Try
                    canvas.CompositingMode = CompositingMode.SourceOver
                    ' High-quality bilinear filtering avoids the ringing and halos
                    ' that can accompany sharper filters on tiny circular icons.
                    canvas.InterpolationMode = InterpolationMode.HighQualityBilinear
                    canvas.PixelOffsetMode = PixelOffsetMode.Half
                    Using attributes As New ImageAttributes()
                        attributes.SetWrapMode(WrapMode.TileFlipXY)
                        canvas.DrawImage(logo, destination, 0, 0, logo.Width, logo.Height,
                                         GraphicsUnit.Pixel, attributes)
                    End Using
                Finally
                    canvas.Restore(state)
                End Try
            End If
        End Sub
    End Class
End Namespace
