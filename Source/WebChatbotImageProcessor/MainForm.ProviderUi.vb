#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " Imports "

Imports System
Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Drawing.Imaging
Imports System.IO
Imports System.Windows.Forms

#End Region

#Region " MainForm "

''' <summary>Manages the provider logo resource and the provider mode switch UI.</summary>
Partial Public Class MainForm
    ''' <summary>Identifies the provider whose logo is currently loaded, avoiding unnecessary bitmap replacements.</summary>
    Private _logoProvider As ChatProvider?
    ''' <summary>Indicates that a provider switch is underway, preventing reentrant switches and tab focus restoration.</summary>
    Private _switchingProvider As Boolean

    ' The PNG files are already small, transparent, high-DPI-ready resources.
    ' Own only the currently displayed bitmap; the resource stream can close immediately.
    ''' <summary>Loads the selected provider's embedded logo into an owned premultiplied-alpha bitmap, replacing and disposing the previous image.</summary>
    ''' <param name="provider">The provider whose embedded PNG resource is to be displayed.</param>
    '''
    ''' <exception cref="ArgumentOutOfRangeException">The supplied provider is not supported.</exception>
    ''' <exception cref="InvalidOperationException">The selected provider logo resource is missing from the assembly.</exception>
    Friend Sub SetProviderLogo(provider As ChatProvider)
        Dim resourceName As String
        Select Case provider
            Case ChatProvider.Gemini
                resourceName = "WCIP.Providers.Gemini.png"
            Case ChatProvider.ChatGPT
                resourceName = "WCIP.Providers.ChatGPT.png"
            Case Else
                Throw New ArgumentOutOfRangeException(NameOf(provider))
        End Select

        If Me._logoProvider.HasValue AndAlso Me._logoProvider.Value = provider AndAlso Me._providerIcon.Image IsNot Nothing Then Return
        Dim replacement As Bitmap
        Using resource As Stream = GetType(MainForm).Assembly.GetManifestResourceStream(resourceName)
            If resource Is Nothing Then Throw New InvalidOperationException($"Missing provider logo resource: {resourceName}.")
            Using decoded As Image = Image.FromStream(resource)
                ' Premultiply alpha before downsampling so transparent RGB values
                ' cannot bleed into the visible circular edge.
                replacement = New Bitmap(decoded.Width, decoded.Height, PixelFormat.Format32bppPArgb)
                Try
                    Using canvas As Graphics = Graphics.FromImage(replacement)
                        canvas.CompositingMode = CompositingMode.SourceCopy
                        canvas.InterpolationMode = InterpolationMode.NearestNeighbor
                        canvas.PixelOffsetMode = PixelOffsetMode.Half
                        canvas.DrawImage(decoded, New Rectangle(Point.Empty, decoded.Size),
                                         0, 0, decoded.Width, decoded.Height, GraphicsUnit.Pixel)
                    End Using
                Catch
                    replacement.Dispose()
                    Throw
                End Try
            End Using
        End Using

        Dim previous As Image = Me._providerIcon.Image
        Me._providerIcon.Image = replacement
        Me._logoProvider = provider
        Me._providerIcon.AccessibleName = $"{provider} logo"
        If previous IsNot Nothing Then previous.Dispose()
    End Sub

    ''' <summary>Detaches and disposes the provider logo bitmap owned by the form.</summary>
    Private Sub DisposeProviderLogo()
        If Me._providerIcon IsNot Nothing AndAlso Me._providerIcon.Image IsNot Nothing Then
            Dim previous As Image = Me._providerIcon.Image
            Me._providerIcon.Image = Nothing
            previous.Dispose()
        End If
        Me._logoProvider = Nothing
    End Sub

    ''' <summary>Starts a provider switch while preventing overlapping switch requests.</summary>
    ''' <param name="sender">The object that raised the event.</param>
    ''' <param name="e">The event data.</param>
    Private Sub BeginProviderSwitch(sender As Object, e As EventArgs)
        If Me._active OrElse Me._closing Then Return
        ' Changing providers can disable the focused button and move focus as a side effect.
        ' Do not confuse those transient focus changes with intentional tab navigation.
        Me._switchingProvider = True
        Try
            Me.BeginOperation(AddressOf Me.SwitchProviderAsync)
        Catch
            Me._switchingProvider = False
            Throw
        End Try
    End Sub
End Class

#End Region
