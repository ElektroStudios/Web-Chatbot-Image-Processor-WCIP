Imports System.Windows.Forms
Imports WebChatbotImageProcessor.Theming

''' <summary>Displays instructions for recording chatbot controls with Playwright Codegen.</summary>
Partial Public Class CodegenInstructionsForm
    Inherits Form

    ''' <summary>Initializes a new instance of the <see cref="CodegenInstructionsForm"/> class.</summary>
    ''' <remarks>Initializes the Codegen instructions dialog.</remarks>
    Public Sub New()
        Me.InitializeComponent()
        Dim help As New ToolTip(Me.components) With {.ShowAlways = True}
        help.SetToolTip(Me.btnClose, "Close these instructions without ending the recording.")
    End Sub

    ''' <summary>Focuses the Close button and scrolls the instructions editor to the beginning when the dialog is first shown.</summary>
    ''' <param name="e">The event data.</param>
    Protected Overrides Sub OnShown(e As EventArgs)
        MyBase.OnShown(e)
        Me.ActiveControl = Me.btnClose
        Me.instructions.Select(0, 0)
        Me.instructions.ScrollToCaret()
    End Sub

    ''' <summary>Applies the dark native title bar to the instructions dialog when its handle is created.</summary>
    ''' <param name="e">The event data.</param>
    Protected Overrides Sub OnHandleCreated(e As EventArgs)
        MyBase.OnHandleCreated(e)
        If System.ComponentModel.LicenseManager.UsageMode <> System.ComponentModel.LicenseUsageMode.Designtime Then DarkTheme.ApplyTitleBar(Me.Handle)
    End Sub

    ''' <summary>Closes the instructions dialog when its Close button is activated.</summary>
    ''' <param name="sender">The object that raised the event.</param>
    ''' <param name="e">The event data.</param>
    Private Sub CloseInstructions(sender As Object, e As EventArgs) Handles btnClose.Click
        Me.Close()
    End Sub
End Class
