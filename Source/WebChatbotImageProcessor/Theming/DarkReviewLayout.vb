Option Strict On
Option Explicit On
Option Infer Off

Imports System.Diagnostics
Imports System.Runtime.InteropServices
Imports System.Windows.Forms

Namespace Theming
    ' Adapted from ElektroStudios/Reverse-Image-Matcher for WCIP.
    ''' <summary>Composites the review layout and its child windows as a single buffered subtree.</summary>
    Friend NotInheritable Class DarkReviewLayout
        Inherits DarkTable

        ''' <summary>Extended window style that enables bottom-to-top composited painting of descendant windows.</summary>
        Private Const WsExComposited As Integer = &H2000000
        ''' <summary>RedrawWindow flag requesting invalidation of the update region.</summary>
        Private Const RdwInvalidate As UInteger = &H1UI
        ''' <summary>RedrawWindow flag requesting background erasure for the invalidated region.</summary>
        Private Const RdwErase As UInteger = &H4UI
        ''' <summary>RedrawWindow flag including child windows in the redraw operation.</summary>
        Private Const RdwAllChildren As UInteger = &H80UI
        ''' <summary>RedrawWindow flag requesting immediate processing of pending paint messages.</summary>
        Private Const RdwUpdateNow As UInteger = &H100UI

        ''' <summary>Initializes a new instance of the <see cref="DarkReviewLayout"/> class.</summary>
        ''' <remarks>Initializes the review layout using the existing buffered table implementation.</remarks>
        Public Sub New()
            MyBase.New()
        End Sub

        ' Control-level buffering alone does not compose moving sibling HWNDs.
        ' Scope this native style to the review container, not every custom control.
        ''' <summary>Gets the native layout creation parameters with composited child-window painting enabled.</summary>
        Protected Overrides ReadOnly Property CreateParams As CreateParams
            Get
                Dim parameters As CreateParams = MyBase.CreateParams
                parameters.ExStyle = parameters.ExStyle Or WsExComposited
                Return parameters
            End Get
        End Property

        ''' <summary>Invokes the native window redraw operation for the specified window and update region.</summary>
        ''' <param name="hwnd">The native window handle.</param>
        ''' <param name="updateRect">A pointer to the update rectangle, or IntPtr.Zero to use the entire window.</param>
        ''' <param name="updateRegion">A handle to the update region, or IntPtr.Zero when no explicit region is supplied.</param>
        ''' <param name="flags">The bitwise combination of native redraw flags.</param>
        ''' <returns>A nonzero value on success; otherwise, zero.</returns>
        <DllImport("user32.dll", ExactSpelling:=True)>
        Private Shared Function RedrawWindow(hwnd As IntPtr, updateRect As IntPtr, updateRegion As IntPtr, flags As UInteger) As Integer
        End Function

        ''' <summary>Repaints all child windows after a completed layout change.</summary>
        Public Sub RepaintChildren()
            If Not Me.IsHandleCreated OrElse Not Me.Visible OrElse Me.IsDisposed OrElse Me.Disposing Then Return
            Dim flags As UInteger = RdwInvalidate Or RdwErase Or RdwAllChildren Or RdwUpdateNow
            If RedrawWindow(Me.Handle, IntPtr.Zero, IntPtr.Zero, flags) = 0 Then
                Trace.TraceWarning("Could not repaint the review layout through RedrawWindow.")
                Me.Invalidate(True)
                Me.Update()
            End If
        End Sub
    End Class
End Namespace
