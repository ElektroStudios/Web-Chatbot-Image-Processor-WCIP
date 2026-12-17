Imports System.ComponentModel
Imports System.Drawing
Imports System.Windows.Forms
Imports WebChatbotImageProcessor.Theming

''' <summary>Contains the designer-managed controls and initialization for the Codegen instructions dialog.</summary>
<Global.Microsoft.VisualBasic.CompilerServices.DesignerGenerated>
Partial Public Class CodegenInstructionsForm
    ''' <summary>Owns the nonvisual components created for the form and disposes them with the form.</summary>
    Private components As IContainer
    ''' <summary>Arranges the title, instructions editor and close action within the dialog.</summary>
    Friend WithEvents mainLayout As DarkTable
    ''' <summary>Displays the heading of the Codegen instructions dialog.</summary>
    Friend WithEvents titleLabel As Label
    ''' <summary>Provides the bordered container for the instructions editor.</summary>
    Friend WithEvents instructionsFrame As DarkTable
    ''' <summary>Displays the instructions for recording browser selectors.</summary>
    Friend WithEvents instructions As DarkTextBox
    ''' <summary>Closes the Codegen instructions dialog.</summary>
    Friend WithEvents btnClose As DarkButton

    ''' <summary>Disposes the dialog's designer-managed components before base cleanup.</summary>
    ''' <param name="disposing">True to release managed resources as well as native resources; otherwise, False.</param>
    <System.Diagnostics.DebuggerNonUserCode>
    Protected Overrides Sub Dispose(disposing As Boolean)
        Try
            If disposing AndAlso components IsNot Nothing Then components.Dispose()
        Finally
            MyBase.Dispose(disposing)
        End Try
    End Sub

    ''' <summary>Creates, configures and arranges the designer-managed controls and components.</summary>
    <System.Diagnostics.DebuggerStepThrough>
    Private Sub InitializeComponent()
        Me.components = New Container()
        Me.mainLayout = New DarkTable()
        Me.titleLabel = New Label()
        Me.instructionsFrame = New DarkTable()
        Me.instructions = New DarkTextBox()
        Me.btnClose = New DarkButton()
        Me.SuspendLayout()
        Me.mainLayout.SuspendLayout()
        Me.mainLayout.Name = "mainLayout"
        Me.mainLayout.Dock = DockStyle.Fill
        Me.mainLayout.Padding = New Padding(14)
        Me.mainLayout.ColumnCount = 1
        Me.mainLayout.RowCount = 3
        Me.mainLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100))
        Me.mainLayout.RowStyles.Add(New RowStyle(SizeType.AutoSize))
        Me.mainLayout.RowStyles.Add(New RowStyle(SizeType.Percent, 100))
        Me.mainLayout.RowStyles.Add(New RowStyle(SizeType.AutoSize))
        Me.mainLayout.TabIndex = 0
        Me.titleLabel.Name = "titleLabel"
        Me.titleLabel.Text = "How to use Codegen"
        Me.titleLabel.Font = New Font("Segoe UI", 13.0F, FontStyle.Bold)
        Me.titleLabel.AutoSize = True
        Me.titleLabel.Dock = DockStyle.Top
        Me.titleLabel.Margin = New Padding(0, 0, 0, 12)
        Me.titleLabel.TabStop = False
        Me.instructionsFrame.Name = "instructionsFrame"
        Me.instructionsFrame.Dock = DockStyle.Fill
        Me.instructionsFrame.ShowBorder = True
        Me.instructionsFrame.Padding = New Padding(1)
        Me.instructionsFrame.Margin = New Padding(3)
        Me.instructionsFrame.ColumnCount = 1
        Me.instructionsFrame.RowCount = 1
        Me.instructionsFrame.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100))
        Me.instructionsFrame.RowStyles.Add(New RowStyle(SizeType.Percent, 100))
        Me.instructionsFrame.TabIndex = 0
        Me.instructions.Name = "instructions"
        Me.instructions.BorderStyle = BorderStyle.None
        Me.instructions.Margin = Padding.Empty
        Me.instructions.Multiline = True
        Me.instructions.ReadOnly = True
        Me.instructions.MaxLength = 0
        Me.instructions.ScrollBars = ScrollBars.Vertical
        Me.instructions.Dock = DockStyle.Fill
        Me.instructions.TabIndex = 0
        Me.instructions.Text = "Codegen records your browser actions so the application can identify controls in the selected chatbot. It does not change Settings or start the processing queue." & vbCrLf & vbCrLf &
            "1. In Playwright Inspector, enable Record." & vbCrLf & vbCrLf &
            "2. In Chrome, open a new conversation and use the attachment menu to select an image from disk. Record the upload, prompt editor and Send button." & vbCrLf & vbCrLf &
            "3. To record the upload controls only, do not send the prompt. Remove the test attachment when finished." & vbCrLf & vbCrLf &
            "4. To record a successful generation, send a permitted image request, wait for the result, then click the full-size download button. Use Pick Locator to identify response containers and progress controls." & vbCrLf & vbCrLf &
            "5. Copy the generated C# code before clicking Resume in Inspector. Share it with the developer to calibrate the selectors for the selected chatbot." & vbCrLf & vbCrLf &
            "6. Click Resume when finished. This dialog will close automatically." & vbCrLf & vbCrLf &
            "Clear test text and attachments before starting the queue. You can close these instructions without ending the recording."
        Me.btnClose.Name = "btnClose"
        Me.btnClose.Text = "&Close instructions"
        Me.btnClose.Glyph = ButtonGlyph.Close
        Me.btnClose.Anchor = AnchorStyles.Right
        Me.btnClose.TabIndex = 1
        Me.mainLayout.Controls.Add(Me.titleLabel, 0, 0)
        Me.instructionsFrame.Controls.Add(Me.instructions, 0, 0)
        Me.mainLayout.Controls.Add(Me.instructionsFrame, 0, 1)
        Me.mainLayout.Controls.Add(Me.btnClose, 0, 2)
        Me.AutoScaleDimensions = New SizeF(96.0F, 96.0F)
        Me.AutoScaleMode = AutoScaleMode.Dpi
        Me.Font = New Font("Segoe UI", 10.0F)
        Me.BackColor = DarkTheme.Window
        Me.ForeColor = DarkTheme.TextColor
        Me.DoubleBuffered = True
        Me.ClientSize = New Size(465, 590)
        Me.FormBorderStyle = FormBorderStyle.FixedDialog
        Me.MaximizeBox = False
        Me.MinimizeBox = False
        Me.ShowInTaskbar = False
        Me.StartPosition = FormStartPosition.CenterParent
        Me.TopMost = True
        Me.Text = "Codegen instructions"
        Me.Name = "CodegenInstructionsForm"
        Me.Controls.Add(Me.mainLayout)
        Me.mainLayout.ResumeLayout(True)
        Me.ResumeLayout(True)
    End Sub
End Class
