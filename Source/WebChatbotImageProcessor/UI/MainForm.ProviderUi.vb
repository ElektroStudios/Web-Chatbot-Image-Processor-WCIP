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
Imports System.Threading

Imports WebChatbotImageProcessor.Theming

#End Region

#Region " MainForm "

''' <summary>Manages the provider logo resource and the provider mode switch UI.</summary>
Partial Public Class MainForm
    ''' <summary>Identifies the provider whose logo is currently loaded, avoiding unnecessary bitmap replacements.</summary>
    Private _logoProvider As ChatProvider?
    ''' <summary>Indicates that a provider switch is underway, preventing reentrant switches and tab focus restoration.</summary>
    Private _switchingProvider As Boolean
    ''' <summary>The provider menu owned by the form's component container.</summary>
    Private _providerMenu As DarkContextMenu

    ''' <summary>Synchronizes the mode button, settings tab caption and logo with the selected provider.</summary>
    ''' <param name="definition">The selected provider's definition.</param>
    '''
    ''' <exception cref="ArgumentNullException">The provider definition is Nothing.</exception>
    Friend Sub SetProviderPresentation(definition As ProviderDefinition)
        ArgumentNullException.ThrowIfNull(definition)
        Me._providerButton.Text = $"&Mode: {definition.DisplayName}"
        Me.settingsTab.Text = $"{definition.DisplayName} settings"
        Me.tabs.Invalidate()
        Me.SetProviderLogo(definition.Id)
    End Sub

    ' The PNG files are already small, transparent, high-DPI-ready resources.
    ' Own only the currently displayed bitmap; the resource stream can close immediately.
    ''' <summary>Loads the selected provider's embedded logo into an owned premultiplied-alpha bitmap, replacing and disposing the previous image.</summary>
    ''' <param name="provider">The provider whose embedded PNG resource is to be displayed.</param>
    '''
    ''' <exception cref="ArgumentOutOfRangeException">The supplied provider is not supported.</exception>
    ''' <exception cref="InvalidOperationException">The selected provider logo resource is missing from the assembly.</exception>
    Friend Sub SetProviderLogo(provider As ChatProvider)
        Dim definition As ProviderDefinition = ProviderCatalog.ForProvider(provider)
        Dim resourceName As String = definition.LogoResourceName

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
        Me._providerIcon.AccessibleName = $"{definition.DisplayName} logo"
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

    ''' <summary>Displays the available providers using the central catalog.</summary>
    ''' <param name="sender">The object that raised the event.</param>
    ''' <param name="e">The event data.</param>
    Private Sub BeginProviderSwitch(sender As Object, e As EventArgs)
        If Me._active OrElse Me._closing OrElse Me._web Is Nothing OrElse Me._web.HasManualChrome Then Return
        If Me._providerMenu IsNot Nothing AndAlso Me._providerMenu.Visible Then
            Me._providerMenu.Close(ToolStripDropDownCloseReason.CloseCalled)
            Return
        End If
        If Me._providerMenu Is Nothing Then
            Me._providerMenu = New DarkContextMenu(Me.components) With {.Font = Me._providerButton.Font}
            For Each definition As ProviderDefinition In ProviderCatalog.All
                Dim item As New DarkMenuItem With {.Text = definition.DisplayName, .Tag = definition.Id,
                    .ToolTipText = If(definition.SupportsQueue, $"Select {definition.DisplayName}", definition.CalibrationMessage)}
                AddHandler item.Click, AddressOf Me.ProviderMenuItemClick
                Me._providerMenu.Items.Add(item)
            Next
            Me._providerMenu.ShowItemToolTips = True
        End If
        For Each entry As ToolStripItem In Me._providerMenu.Items
            Dim item As ToolStripMenuItem = DirectCast(entry, ToolStripMenuItem)
            item.Checked = DirectCast(item.Tag, ChatProvider) = Me._provider
        Next
        Me._providerMenu.ShowFrom(Me._providerButton)
    End Sub

    ''' <summary>Starts a switch to the chosen provider without overlapping existing operations.</summary>
    ''' <param name="sender">The selected provider menu item.</param>
    ''' <param name="e">The event data.</param>
    Private Sub ProviderMenuItemClick(sender As Object, e As EventArgs)
        If Me._active OrElse Me._closing OrElse Me._web Is Nothing OrElse Me._web.HasManualChrome Then Return
        Dim provider As ChatProvider = DirectCast(DirectCast(sender, ToolStripMenuItem).Tag, ChatProvider)
        If provider = Me._provider Then Return
        Me._switchingProvider = True
        Try
            Me.BeginOperation(Function(token As CancellationToken) Me.SwitchProviderAsync(provider, token))
        Catch
            Me._switchingProvider = False
            Throw
        End Try
    End Sub
End Class

#End Region
