#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " Imports "

Imports System
Imports System.Collections.Generic
Imports System.Windows.Forms

#End Region

#Region " MainForm "

''' <summary>Remembers the last focused control per tab and restores the corresponding property selection on re-entry.</summary>
Partial Public Class MainForm
    ''' <summary>Maps each tab page to the last control focused within that page.</summary>
    Private ReadOnly _lastTabControls As New Dictionary(Of TabPage, Control)()
    ''' <summary>Stores the selected property grid item's hierarchical key path for restoration.</summary>
    Private _settingsSelection As New List(Of String)()
    ''' <summary>Contains the controls eligible for per-tab focus tracking.</summary>
    Private _tabFocusControls As Control() = Array.Empty(Of Control)()
    ''' <summary>Suppresses focus memory updates while a tab selection is being restored.</summary>
    Private _tabFocusChanging As Boolean
    ''' <summary>Identifies the latest tab selection transition, invalidating stale deferred focus callbacks.</summary>
    Private _tabFocusRevision As Integer

    ''' <summary>Registers focus tracking and tab selection events for eligible controls.</summary>
    Private Sub ConfigureTabFocusMemory()
        ' Track the actual interactive controls, not their layout containers or the
        ' global provider button. Enter also covers focus within PropertyGrid's editor.
        Me._tabFocusControls = New Control() {Me._grid, Me._historySplitter, Me._requeue, Me._markDone, Me._markRejected, Me._openChat, Me._resetHistory,
                                              Me._properties, Me._saveSettings, Me._resetSettings, Me._openData}
        For Each control As Control In Me._tabFocusControls
            AddHandler control.Enter, AddressOf Me.RememberTabControl
        Next
        AddHandler Me.tabs.Deselecting, AddressOf Me.TabFocusDeselecting
        AddHandler Me.tabs.SelectedIndexChanged, AddressOf Me.TabFocusSelectionChanged
    End Sub

    ''' <summary>Records a focused control within its tab unless focus restoration or a provider switch is underway.</summary>
    ''' <param name="sender">The tracked control that has just received focus.</param>
    ''' <param name="e">The event data.</param>
    Private Sub RememberTabControl(sender As Object, e As EventArgs)
        If Me._tabFocusChanging OrElse Me._switchingProvider OrElse Me._closing Then Return
        Dim control As Control = DirectCast(sender, Control)
        Dim page As TabPage = Me.tabs.SelectedTab
        If page Is Nothing OrElse Not page.Contains(control) Then Return
        Me._lastTabControls(page) = control
    End Sub

    ''' <summary>Captures the outgoing tab's focused control and property selection before leaving it.</summary>
    ''' <param name="sender">The tab control whose current page is being deselected.</param>
    ''' <param name="e">The outgoing tab page and cancellation flag for the selection change.</param>
    Private Sub TabFocusDeselecting(sender As Object, e As TabControlCancelEventArgs)
        Me._tabFocusChanging = True
        If Me._switchingProvider OrElse Me._closing Then Return
        If e.TabPage IsNot Nothing AndAlso Not Me._lastTabControls.ContainsKey(e.TabPage) Then Me.RememberInitiallyFocusedControl(e.TabPage)
        If e.TabPage Is Me.settingsTab Then
            Me._settingsSelection = GetGridItemPath(Me._properties.SelectedGridItem)
        End If
        ' The DataGridView owns its current cell, multiselection and scroll position.
        ' RefreshHistoryRows already preserves them by job identity. A tab change
        ' must not clear, rebind or select a different row merely to restore focus.
    End Sub

    ''' <summary>Schedules focus restoration and activity log scrolling after the tab selection message has completed.</summary>
    ''' <param name="sender">The tab control whose selected page has changed.</param>
    ''' <param name="e">The event data.</param>
    Private Sub TabFocusSelectionChanged(sender As Object, e As EventArgs)
        Me._tabFocusRevision += 1
        Dim revision As Integer = Me._tabFocusRevision
        Dim page As TabPage = Me.tabs.SelectedTab
        If Me._closing OrElse Not Me.IsHandleCreated OrElse page Is Nothing Then
            Me._tabFocusChanging = False
            Return
        End If
        ' Native TabControl navigation can assign focus to its first child after the
        ' selection event. Restore only once the selection message has completed.
        Me._tabFocusChanging = True
        Me.BeginInvoke(New MethodInvoker(Sub() Me.RestoreTabFocus(page, revision)))
    End Sub

    ''' <summary>Updates the activity log for the current tab transition and restores the recorded control only while focus remains inside the tab control.</summary>
    ''' <param name="page">The tab page whose focus state is being captured or restored.</param>
    ''' <param name="revision">The tab transition revision captured when the restoration was scheduled.</param>
    Private Sub RestoreTabFocus(page As TabPage, revision As Integer)
        If revision <> Me._tabFocusRevision Then Return
        Try
            If Me._closing OrElse Me.IsDisposed OrElse Me._switchingProvider OrElse Me.tabs.SelectedTab IsNot page Then Return
            ' Hidden log updates cannot scroll the native Rich Edit viewport. Catch up
            ' after Processing is visible, independently of keyboard focus.
            If page Is Me.queueTab AndAlso Me._logAutoScroll.Checked AndAlso Me._log.Visible AndAlso Me._log.IsHandleCreated Then
                Me._log.Select(Me._log.TextLength, 0)
                Me._log.ScrollToCaret()
            End If
            ' A global button (including Change mode) may have acquired focus in
            ' the meantime. Never steal focus from outside the tab control.
            If Not Me.tabs.ContainsFocus Then Return
            If page Is Me.settingsTab Then Me.RestoreSettingsSelection()
            Dim target As Control = Nothing
            If Me._lastTabControls.TryGetValue(page, target) AndAlso Not target.IsDisposed AndAlso target.CanFocus AndAlso page.Contains(target) Then
                target.Focus()
            ElseIf target Is Nothing Then
                Me.RememberInitiallyFocusedControl(page)
            End If
        Finally
            Me._tabFocusChanging = False
        End Try
    End Sub

    ''' <summary>Records the control initially focused in a tab when no previous focus target is available.</summary>
    ''' <param name="page">The tab page whose focus state is being captured or restored.</param>
    Private Sub RememberInitiallyFocusedControl(page As TabPage)
        For Each control As Control In Me._tabFocusControls
            If page.Contains(control) AndAlso control.ContainsFocus Then
                Me._lastTabControls(page) = control
                Return
            End If
        Next
    End Sub

    ''' <summary>Discards the property selection path when the provider settings object is replaced, retaining the control focus history.</summary>
    Private Sub ClearSettingsSelectionMemory()
        ' A provider change replaces SelectedObject, so an old provider's property
        ' selection is not applied to the new object. The last focused control remains.
        Me._settingsSelection.Clear()
    End Sub

    ''' <summary>Creates a stable key for a property grid item using its type and property name or label.</summary>
    ''' <param name="item">The property grid item whose identity or path is needed.</param>
    ''' <returns>The item's type-qualified key.</returns>
    Private Shared Function GridItemKey(item As GridItem) As String
        Dim name As String = If(item.PropertyDescriptor Is Nothing, item.Label, item.PropertyDescriptor.Name)
        Return $"{item.GridItemType}:{name}"
    End Function

    ''' <summary>Builds the selected item's key path from the root of the property grid.</summary>
    ''' <param name="item">The property grid item whose identity or path is needed.</param>
    ''' <returns>The ordered list of keys needed to locate the item again.</returns>
    Private Shared Function GetGridItemPath(item As GridItem) As List(Of String)
        Dim path As New List(Of String)()
        Dim current As GridItem = item
        While current IsNot Nothing AndAlso current.Parent IsNot Nothing
            path.Add(GridItemKey(current))
            current = current.Parent
        End While
        path.Reverse()
        Return path
    End Function

    ''' <summary>Walks the saved property path in the current settings grid and restores the selection if it still exists.</summary>
    Private Sub RestoreSettingsSelection()
        If Me._settingsSelection.Count = 0 Then Return
        Dim current As GridItem = Me._properties.SelectedGridItem
        If current Is Nothing Then Return
        While current.Parent IsNot Nothing
            current = current.Parent
        End While

        For Each key As String In Me._settingsSelection
            Dim found As GridItem = Nothing
            For Each item As GridItem In current.GridItems
                If String.Equals(GridItemKey(item), key, StringComparison.Ordinal) Then
                    found = item
                    Exit For
                End If
            Next
            If found Is Nothing Then Return
            current = found
        Next
        If Me._properties.SelectedGridItem IsNot current Then Me._properties.SelectedGridItem = current
    End Sub
End Class

#End Region
