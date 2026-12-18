Option Strict On
Option Explicit On
Option Infer Off

Imports System.Diagnostics
Imports System.Windows.Forms

Namespace Theming
    ' Adapted from ElektroStudios/Reverse-Image-Matcher for WCIP.
    ''' <summary>Composites the review layout and its child windows as a single buffered subtree.</summary>
    Friend NotInheritable Class DarkReviewLayout
        Inherits DarkTable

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
                parameters.ExStyle = parameters.ExStyle Or NativeConstants.WS_EX_COMPOSITED
                Return parameters
            End Get
        End Property

        ''' <summary>Repaints all child windows after a completed layout change.</summary>
        Public Sub RepaintChildren()
            If Not Me.IsHandleCreated OrElse Not Me.Visible OrElse Me.IsDisposed OrElse Me.Disposing Then Return
            Dim flags As UInteger = NativeConstants.RDW_INVALIDATE Or NativeConstants.RDW_ERASE Or NativeConstants.RDW_ALLCHILDREN Or NativeConstants.RDW_UPDATENOW
            If NativeMethods.RedrawWindow(Me.Handle, IntPtr.Zero, IntPtr.Zero, flags) = 0 Then
                Trace.TraceWarning("Could not repaint the review layout through RedrawWindow.")
                Me.Invalidate(True)
                Me.Update()
            End If
        End Sub
    End Class
End Namespace
