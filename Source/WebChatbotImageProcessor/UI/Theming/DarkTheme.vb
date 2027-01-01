Option Infer Off

Imports System.Drawing
Imports System.Runtime.InteropServices
Imports System.Windows.Forms

Namespace Theming
    ''' <summary>Defines the shared color palette and drawing helpers for dark controls.</summary>
    Public Module DarkTheme
        ''' <summary>Main window background.</summary>
        Public ReadOnly Window As Color = Color.FromArgb(43, 45, 49)
        ''' <summary>Secondary surface and neutral button background.</summary>
        Public ReadOnly Surface As Color = Color.FromArgb(52, 54, 59)
        ''' <summary>Background for editable fields and the log.</summary>
        Public ReadOnly Field As Color = Color.FromArgb(33, 35, 39)
        ''' <summary>Image preview background.</summary>
        Public ReadOnly Preview As Color = Color.FromArgb(32, 32, 35)
        ''' <summary>Normal control border.</summary>
        Public ReadOnly Border As Color = Color.FromArgb(91, 94, 103)
        ''' <summary>Highlighted control border.</summary>
        Public ReadOnly Selection As Color = Color.FromArgb(49, 73, 99)
        ''' <summary>The border color used for hovered controls.</summary>
        Public ReadOnly HoverBorder As Color = Color.FromArgb(104, 104, 112)
        ''' <summary>Primary foreground color.</summary>
        Public ReadOnly TextColor As Color = Color.FromArgb(231, 231, 234)
        ''' <summary>Secondary foreground color.</summary>
        Public ReadOnly Muted As Color = Color.FromArgb(175, 175, 183)
        ''' <summary>Foreground color of disabled controls.</summary>
        Public ReadOnly DisabledText As Color = Color.FromArgb(137, 137, 145)
        ''' <summary>Blue accent for scanning, focus and progress.</summary>
        Public ReadOnly Blue As Color = Color.FromArgb(94, 156, 211)
        ''' <summary>Green accent for accepting a match.</summary>
        Public ReadOnly Green As Color = Color.FromArgb(173, 207, 120)
        ''' <summary>Red accent for rejecting a match.</summary>
        Public ReadOnly Red As Color = Color.FromArgb(218, 135, 135)
        ''' <summary>Amber accent for skipping or confirming a reset.</summary>
        Public ReadOnly Amber As Color = Color.FromArgb(224, 180, 92)
        ''' <summary>Dark text color for light accent backgrounds.</summary>
        Public ReadOnly Ink As Color = Color.FromArgb(16, 16, 18)

        ''' <summary>Converts logical pixels at 96 DPI to the control display DPI.</summary>
        ''' <param name="control">The control whose display DPI is used.</param>
        ''' <param name="logicalPixels">The size at 96 DPI.</param>
        ''' <returns>The scaled pixel count rounded to the nearest integer.</returns>
        '''
        ''' <exception cref="ArgumentNullException">The control is Nothing.</exception>
        Public Function Scale(control As Control, logicalPixels As Integer) As Integer
            ArgumentNullException.ThrowIfNull(control)
            Return CInt(Math.Round(CDbl(logicalPixels) * control.DeviceDpi / 96.0))
        End Function

        ''' <summary>Calculates the common compact height of action buttons and path-row checkboxes.</summary>
        ''' <param name="control">The control whose font and display DPI are used.</param>
        ''' <returns>The height in pixels, including space for a single-line caption and glyph.</returns>
        '''
        ''' <exception cref="ArgumentNullException">The control is Nothing.</exception>
        Friend Function CompactControlHeight(control As Control) As Integer
            ArgumentNullException.ThrowIfNull(control)
            Dim measured As Size = TextRenderer.MeasureText("Mg", control.Font, New Size(4096, 4096), TextFormatFlags.SingleLine Or TextFormatFlags.NoPrefix)
            Return Math.Max(Scale(control, 26), measured.Height + Scale(control, 6))
        End Function

        ''' <summary>Interpolates RGB colors using a finite factor clamped to the interval zero to one.</summary>
        ''' <param name="a">The starting color.</param>
        ''' <param name="b">The ending color.</param>
        ''' <param name="amount">The interpolation factor.</param>
        ''' <returns>The interpolated RGB color.</returns>
        '''
        ''' <exception cref="ArgumentOutOfRangeException">The factor is not finite.</exception>
        Public Function Blend(a As Color, b As Color, amount As Double) As Color
            If Not Double.IsFinite(amount) Then Throw New ArgumentOutOfRangeException(NameOf(amount))
            Dim factor As Double = Math.Clamp(amount, 0.0, 1.0)
            Return Color.FromArgb(InterpolateChannel(a.R, b.R, factor),
                                  InterpolateChannel(a.G, b.G, factor),
                                  InterpolateChannel(a.B, b.B, factor))
        End Function

        ''' <summary>Interpolates one RGB color channel between two endpoints.</summary>
        ''' <param name="start">The starting RGB channel value.</param>
        ''' <param name="finish">The ending RGB channel value.</param>
        ''' <param name="factor">The interpolation factor between the channel endpoints.</param>
        ''' <returns>The interpolated channel value as an integer.</returns>
        Private Function InterpolateChannel(start As Byte, finish As Byte, factor As Double) As Integer
            ' Widen before subtracting: a descending Byte difference must not underflow.
            Dim value As Double = CDbl(start) + (CDbl(finish) - CDbl(start)) * factor
            Return Math.Clamp(CInt(Math.Round(value)), 0, 255)
        End Function

        ''' <summary>Draws a one-pixel border inside the supplied bounds.</summary>
        ''' <param name="g">The drawing surface.</param>
        ''' <param name="bounds">The rectangle to outline.</param>
        ''' <param name="color">The border color.</param>
        '''
        ''' <exception cref="ArgumentNullException">The graphics surface is Nothing.</exception>
        Public Sub Outline(g As Graphics, bounds As Rectangle, color As Color)
            ArgumentNullException.ThrowIfNull(g)
            If bounds.Width <= 1 OrElse bounds.Height <= 1 Then Return
            Using p As New Pen(color)
                g.DrawRectangle(p, bounds.X, bounds.Y, bounds.Width - 1, bounds.Height - 1)
            End Using
        End Sub

        ''' <summary>Requests a dark non-client title bar and traces failures from DWM.</summary>
        ''' <param name="handle">The native window handle.</param>
        Public Sub ApplyTitleBar(handle As IntPtr)
            If Not OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763) Then Return
            Dim enabled As Integer = 1 ' Win32 BOOL is four bytes, not a VB Boolean.
            Try
                Dim result As Integer = NativeMethods.DwmSetWindowAttribute(handle, NativeConstants.DWMWA_USE_IMMERSIVE_DARK_MODE, enabled, Marshal.SizeOf(Of Integer)())
                If result <> 0 Then
                    Dim legacyResult As Integer = NativeMethods.DwmSetWindowAttribute(handle, NativeConstants.DWMWA_USE_IMMERSIVE_DARK_MODE_LEGACY, enabled, Marshal.SizeOf(Of Integer)())
                    If legacyResult <> 0 Then
                        System.Diagnostics.Trace.TraceWarning($"Dark title bar unavailable. DWM attribute 20: 0x{result:X8}; attribute 19: 0x{legacyResult:X8}.")
                    End If
                End If
            Catch ex As DllNotFoundException
                System.Diagnostics.Trace.TraceWarning(ex.Message)
            Catch ex As EntryPointNotFoundException
                System.Diagnostics.Trace.TraceWarning(ex.Message)
            End Try
        End Sub
    End Module
End Namespace
