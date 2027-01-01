Option Strict On
Option Explicit On
Option Infer Off

Imports System
Imports System.Collections.Generic
Imports System.Drawing
Imports System.Linq
Imports System.Windows.Forms

Namespace Theming
    ''' <summary>A bounded-width dark selector using the same button and popup menu as the provider selector.</summary>
    Friend NotInheritable Class DarkSelectionButton
        Inherits DarkButton

        ''' <summary>Owns the reusable themed selection menu.</summary>
        Private ReadOnly _menu As New DarkContextMenu()
        ''' <summary>Stores the ordered captions independently of the popup's lifetime.</summary>
        Private _labels As String() = Array.Empty(Of String)()
        ''' <summary>Stores the currently selected zero-based index.</summary>
        Private _selectedIndex As Integer = -1
        ''' <summary>Accumulates fractional mouse-wheel detents from high-resolution devices.</summary>
        Private _wheelRemainder As Integer
        ''' <summary>The Windows wheel delta for one detent.</summary>
        Private Const WheelDetent As Integer = 120

        ''' <summary>Raised only when the user chooses a different entry.</summary>
        Public Event SelectedIndexChanged As EventHandler

        ''' <summary>Creates a selector whose caption cannot expand the surrounding layout.</summary>
        Public Sub New()
            Me.AutoSize = False
            Me.UseMnemonic = False
            Me.Glyph = ButtonGlyph.Expand
            Me.AccessibleRole = AccessibleRole.ButtonDropDown
            Me.TabStop = True
            Me.Padding = New Padding(4, 0, 4, 0)
            Me.Margin = New Padding(2)
            Me.Height = DarkTheme.CompactControlHeight(Me)
        End Sub

        ''' <summary>Updates the fixed-width selector height when its font changes.</summary>
        ''' <param name="e">The event data.</param>
        Protected Overrides Sub OnFontChanged(e As EventArgs)
            MyBase.OnFontChanged(e)
            Me.Height = DarkTheme.CompactControlHeight(Me)
        End Sub

        ''' <summary>Updates the fixed-width selector height after a display DPI change.</summary>
        ''' <param name="e">The event data.</param>
        Protected Overrides Sub OnDpiChangedAfterParent(e As EventArgs)
            MyBase.OnDpiChangedAfterParent(e)
            Me.Height = DarkTheme.CompactControlHeight(Me)
        End Sub

        ''' <summary>Gets the selected zero-based index, or -1 for no selection.</summary>
        Public ReadOnly Property SelectedIndex As Integer
            Get
                Return Me._selectedIndex
            End Get
        End Property

        ''' <summary>Replaces the available choices and selects an entry without raising a user selection event.</summary>
        ''' <param name="labels">The ordered captions.</param>
        ''' <param name="index">The selected index, or -1.</param>
        Public Sub SetChoices(labels As IEnumerable(Of String), index As Integer)
            Dim choices As String() = labels.ToArray()
            If Not Me._labels.SequenceEqual(choices, StringComparer.Ordinal) Then
                If Me._menu.Visible Then Me._menu.Close()
                Me._wheelRemainder = 0
            End If
            Me._labels = choices
            Me._selectedIndex = If(index >= 0 AndAlso index < Me._labels.Length, index, -1)
            Me.UpdateCaption()
        End Sub

        ''' <summary>Displays the selected caption with literal ampersands.</summary>
        Private Sub UpdateCaption()
            Me.Text = If(Me._selectedIndex < 0, "Select…", Me._labels(Me._selectedIndex).Replace("&", "&&"))
            Me.AccessibleDescription = If(Me._selectedIndex < 0, "No selection", Me._labels(Me._selectedIndex))
        End Sub

        ''' <summary>Opens the dark selection menu for mouse or keyboard activation.</summary>
        ''' <param name="e">The click event data.</param>
        Protected Overrides Sub OnClick(e As EventArgs)
            MyBase.OnClick(e)
            If Me._menu.Visible Then
                Me._menu.Close(ToolStripDropDownCloseReason.CloseCalled)
                Return
            End If
            If Not Me.Enabled OrElse Me._labels.Length = 0 Then Return
            ' Dispose the previous entries only when the menu is no longer being used.
            While Me._menu.Items.Count > 0
                Dim previous As ToolStripItem = Me._menu.Items(0)
                Me._menu.Items.RemoveAt(0)
                previous.Dispose()
            End While
            Me._menu.Font = Me.Font
            For index As Integer = 0 To Me._labels.Length - 1
                Dim item As New DarkMenuItem With {.Text = Me._labels(index).Replace("&", "&&"), .Tag = index,
                    .Glyph = If(index = Me._selectedIndex, ButtonGlyph.Accept, ButtonGlyph.None)}
                AddHandler item.Click, AddressOf Me.ChoiceClick
                Me._menu.Items.Add(item)
            Next
            Me._menu.ShowFrom(Me)
            If Me._selectedIndex >= 0 AndAlso Me._selectedIndex < Me._menu.Items.Count Then
                Me._menu.Items(Me._selectedIndex).Select()
            End If
        End Sub

        ''' <summary>Applies an explicit choice and notifies the owning editor.</summary>
        ''' <param name="sender">The selected menu item.</param>
        ''' <param name="e">The click event data.</param>
        Private Sub ChoiceClick(sender As Object, e As EventArgs)
            If Not Me.Enabled Then Return
            Me._wheelRemainder = 0
            Me.SelectIndex(CInt(DirectCast(sender, ToolStripItem).Tag))
        End Sub

        ''' <summary>Applies a bounded user selection through the common notification path.</summary>
        ''' <param name="index">The zero-based index of the choice.</param>
        Private Sub SelectIndex(index As Integer)
            If Not Me.Enabled OrElse index < 0 OrElse index >= Me._labels.Length OrElse index = Me._selectedIndex Then Return
            Me._selectedIndex = index
            Me.UpdateCaption()
            If Me.IsHandleCreated Then Me.AccessibilityNotifyClients(AccessibleEvents.ValueChange, -1)
            RaiseEvent SelectedIndexChanged(Me, EventArgs.Empty)
        End Sub

        ''' <summary>Changes the selection using complete wheel detents, without wrapping at either end.</summary>
        ''' <param name="delta">The signed Windows mouse-wheel delta.</param>
        Friend Sub ApplyWheelDelta(delta As Integer)
            If Not Me.Enabled OrElse Me._menu.Visible OrElse Me._labels.Length = 0 OrElse delta = 0 Then Return
            If (Me._selectedIndex = 0 AndAlso delta > 0) OrElse
               (Me._selectedIndex = Me._labels.Length - 1 AndAlso delta < 0) Then
                Me._wheelRemainder = 0
                Return
            End If
            Dim total As Long = CLng(Me._wheelRemainder) + delta
            Dim steps As Integer = CInt(total \ WheelDetent)
            Me._wheelRemainder = CInt(total Mod WheelDetent)
            If steps = 0 Then Return
            Dim start As Integer = If(Me._selectedIndex < 0, If(steps > 0, Me._labels.Length, -1), Me._selectedIndex)
            Dim target As Integer = Math.Clamp(start - steps, 0, Me._labels.Length - 1)
            If target = 0 OrElse target = Me._labels.Length - 1 Then Me._wheelRemainder = 0
            Me.SelectIndex(target)
        End Sub

        ''' <summary>Consumes wheel input received by this selector instead of scrolling its parent.</summary>
        ''' <param name="e">The wheel event data.</param>
        Protected Overrides Sub OnMouseWheel(e As MouseEventArgs)
            If Me.Enabled AndAlso Not Me._menu.Visible AndAlso Me._labels.Length > 0 Then
                Dim handled As HandledMouseEventArgs = TryCast(e, HandledMouseEventArgs)
                If handled IsNot Nothing Then handled.Handled = True
                Me.ApplyWheelDelta(e.Delta)
            End If
            MyBase.OnMouseWheel(e)
        End Sub

        ''' <summary>Recognizes selection navigation keys without stealing Tab or Shift+Tab.</summary>
        ''' <param name="keyData">The key and modifier flags.</param>
        ''' <returns>True for unmodified navigation keys owned by the selector.</returns>
        Private Shared Function IsNavigationKey(keyData As Keys) As Boolean
            Select Case keyData
                Case Keys.Up, Keys.Down, Keys.Left, Keys.Right, Keys.Home, Keys.End
                    Return True
                Case Else
                    Return False
            End Select
        End Function

        ''' <summary>Allows the navigation keys to reach the focused button instead of moving focus.</summary>
        ''' <param name="keyData">The key and modifier flags.</param>
        ''' <returns>Whether the control handles the key as input.</returns>
        Protected Overrides Function IsInputKey(keyData As Keys) As Boolean
            Return IsNavigationKey(keyData) OrElse MyBase.IsInputKey(keyData)
        End Function

        ''' <summary>Moves to the adjacent or boundary item without wrapping.</summary>
        ''' <param name="keyData">The unmodified navigation key.</param>
        Friend Sub ApplyNavigationKey(keyData As Keys)
            If Not Me.Enabled OrElse Me._menu.Visible OrElse Me._labels.Length = 0 Then Return
            Dim target As Integer
            Select Case keyData
                Case Keys.Home
                    target = 0
                Case Keys.End
                    target = Me._labels.Length - 1
                Case Keys.Up, Keys.Left
                    target = If(Me._selectedIndex < 0, Me._labels.Length - 1, Math.Max(0, Me._selectedIndex - 1))
                Case Keys.Down, Keys.Right
                    target = Math.Min(Me._labels.Length - 1, Me._selectedIndex + 1)
                Case Else
                    Return
            End Select
            Me._wheelRemainder = 0
            Me.SelectIndex(target)
        End Sub

        ''' <summary>Handles keyboard navigation while leaving ordinary button activation available.</summary>
        ''' <param name="e">The keyboard event data.</param>
        Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
            If IsNavigationKey(e.KeyData) Then
                e.Handled = True
                e.SuppressKeyPress = True
                Me.ApplyNavigationKey(e.KeyData)
            End If
            MyBase.OnKeyDown(e)
        End Sub

        ''' <summary>Supports the conventional F4 and Alt+Down popup shortcuts.</summary>
        ''' <param name="msg">The keyboard message.</param>
        ''' <param name="keyData">The key and modifier flags.</param>
        ''' <returns>True when the shortcut opens the selection menu.</returns>
        Protected Overrides Function ProcessCmdKey(ByRef msg As Message, keyData As Keys) As Boolean
            If Me.Enabled AndAlso (keyData = Keys.F4 OrElse keyData = (Keys.Alt Or Keys.Down)) Then
                Me.OnClick(EventArgs.Empty)
                Return True
            End If
            Return MyBase.ProcessCmdKey(msg, keyData)
        End Function

        ''' <summary>Releases the owned popup menu.</summary>
        ''' <param name="disposing">Whether managed resources are being disposed.</param>
        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then Me._menu.Dispose()
            MyBase.Dispose(disposing)
        End Sub
    End Class
End Namespace
