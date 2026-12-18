Option Strict On
Option Explicit On
Option Infer Off

Imports System
Imports System.Collections.Generic
Imports System.ComponentModel
Imports System.Drawing
Imports System.IO
Imports System.Linq
Imports System.Runtime.InteropServices
Imports System.Threading
Imports System.Threading.Tasks
Imports System.Windows.Forms
Imports WebChatbotImageProcessor.Theming

''' <summary>Implements history keyboard navigation, image context actions and queue-safe manual state changes.</summary>
Partial Public Class MainForm
    ''' <summary>Indicates that discovery and initial quota reconciliation have completed for the active queue.</summary>
    Private _queueHistoryReady As Boolean
    ''' <summary>Identifies the job reserved by the queue, including preparation, retries and finalization.</summary>
    Private _activeHistoryJobKey As String = ""
    ''' <summary>Serializes manual and automatic history commits without blocking the UI thread.</summary>
    Private ReadOnly _historyWriteGate As New SemaphoreSlim(1, 1)
    ''' <summary>Indicates that a confirmed manual change is being persisted.</summary>
    Private _manualHistoryBusy As Boolean
    ''' <summary>The current manual history transaction, awaited before reserving another queue job or closing.</summary>
    Private _manualHistoryTask As Task = Task.CompletedTask
    ''' <summary>The admitted queue slots, updated in place without shifting the running loop's indices.</summary>
    Private _admittedHistoryJobs As List(Of ImageJob)
    ''' <summary>The actual displayed image path captured when the History preview menu opens.</summary>
    Private _historyMenuImagePath As String = ""
    ''' <summary>The selected history records captured at the opening of the row context menu.</summary>
    Private _historyMenuJobs As List(Of ImageJob)
    ''' <summary>The provider history store owning the captured row selection.</summary>
    Private _historyMenuStore As HistoryStore

    ''' <summary>Finds the next filename beginning with the typed character, in current display order.</summary>
    ''' <param name="names">Filenames in displayed row order.</param>
    ''' <param name="currentIndex">The current row, or -1 when no row is selected.</param>
    ''' <param name="key">The typed character.</param>
    ''' <returns>The matching row index, or -1 when no filename matches.</returns>
    Friend Shared Function FindNextHistoryFile(names As IReadOnlyList(Of String), currentIndex As Integer, key As Char) As Integer
        If names.Count = 0 OrElse Not Char.IsLetterOrDigit(key) Then Return -1
        Dim start As Integer = If(currentIndex >= 0 AndAlso currentIndex < names.Count, currentIndex, -1)
        Dim prefix As String = key.ToString()
        For offset As Integer = 1 To names.Count
            Dim index As Integer = CInt((CLng(start) + offset) Mod names.Count)
            If names(index) IsNot Nothing AndAlso names(index).StartsWith(prefix, StringComparison.OrdinalIgnoreCase) Then Return index
        Next
        Return -1
    End Function

    ''' <summary>Selects the next matching File row without changing the existing sort order or intercepting shortcuts.</summary>
    ''' <param name="sender">The history grid.</param>
    ''' <param name="e">The typed character event.</param>
    Private Sub HistoryFileKeyPress(sender As Object, e As KeyPressEventArgs)
        If Me._refreshingHistory OrElse Me._closing OrElse Me._grid.IsCurrentCellInEditMode OrElse
           (Control.ModifierKeys And (Keys.Control Or Keys.Alt)) <> Keys.None OrElse Not Char.IsLetterOrDigit(e.KeyChar) Then Return
        Dim names As String() = Me._grid.Rows.Cast(Of DataGridViewRow)().Select(Function(row As DataGridViewRow) If(TryCast(row.DataBoundItem, ImageJob)?.FileName, "")).ToArray()
        Dim current As Integer = If(Me._grid.CurrentRow IsNot Nothing AndAlso Me._grid.CurrentRow.Selected, Me._grid.CurrentRow.Index, -1)
        Dim nextIndex As Integer = FindNextHistoryFile(names, current, e.KeyChar)
        e.Handled = True
        If nextIndex >= 0 Then Me.SelectHistoryRow(nextIndex)
    End Sub

    ''' <summary>Selects a single displayed history row and refreshes the preview once.</summary>
    ''' <param name="nextIndex">The displayed row index to select.</param>
    Private Sub SelectHistoryRow(nextIndex As Integer)
        Dim column As DataGridViewColumn = If(Me.colFileName.Visible, DirectCast(Me.colFileName, DataGridViewColumn), Me._grid.Columns.GetFirstColumn(DataGridViewElementStates.Visible))
        If column Is Nothing Then Return
        Me._refreshingHistory = True
        Try
            Me._grid.CurrentCell = Me._grid.Rows(nextIndex).Cells(column.Index)
            Me._grid.ClearSelection()
            Me._grid.Rows(nextIndex).Selected = True
        Finally
            Me._refreshingHistory = False
        End Try
        Me.UpdateHistoryActions()
        Me.UpdateHistoryPreview()
    End Sub

    ''' <summary>Handles unmodified Home, End and Delete before the grid's native cell navigation.</summary>
    ''' <param name="sender">The history grid.</param>
    ''' <param name="e">The keyboard command.</param>
    Private Sub HistoryNavigationKey(sender As Object, e As KeyEventArgs)
        If Me._closing OrElse Me._refreshingHistory OrElse Me._grid.IsCurrentCellInEditMode Then Return
        Select Case e.KeyCode
            Case Keys.Home, Keys.End
                e.Handled = True
                If Me._grid.Rows.Count > 0 Then Me.SelectHistoryRow(If(e.KeyCode = Keys.Home, 0, Me._grid.Rows.Count - 1))
            Case Keys.Delete
                e.Handled = True
                Me.ChangeSelected(Nothing)
        End Select
    End Sub

    ''' <summary>Determines whether an entire selected batch excludes the reserved queue job.</summary>
    ''' <param name="jobs">The selected history records.</param>
    ''' <param name="activeKey">The active path and fingerprint identity, or an empty string.</param>
    ''' <returns>True when the nonempty batch contains no active record.</returns>
    Friend Shared Function ExcludesActiveHistoryJob(jobs As IReadOnlyCollection(Of ImageJob), activeKey As String) As Boolean
        Return jobs.Count > 0 AndAlso Not jobs.Any(Function(job As ImageJob) job Is Nothing OrElse
            (activeKey.Length > 0 AndAlso String.Equals(JobKey(job), activeKey, StringComparison.OrdinalIgnoreCase)))
    End Function

    ''' <summary>Determines whether the selected records can accept an entire manual history change.</summary>
    ''' <param name="jobs">The selected history records.</param>
    ''' <returns>True when idle, or when an initialized queue can accept a batch excluding its reserved job.</returns>
    Private Function CanChangeHistorySelection(jobs As IReadOnlyCollection(Of ImageJob)) As Boolean
        If Me._closing OrElse Me._switchingProvider OrElse Me._refreshingHistory OrElse Me._manualHistoryBusy Then Return False
        If Me._active AndAlso (Not Me._queueActive OrElse Not Me._queueHistoryReady OrElse Me._scanning OrElse
           Me._cts Is Nothing OrElse Me._cts.IsCancellationRequested) Then Return False
        Return ExcludesActiveHistoryJob(jobs, Me._activeHistoryJobKey)
    End Function

    ''' <summary>Applies a row-menu command only if the captured selection is still the actual selection in the same provider.</summary>
    ''' <param name="state">The requested manual status, or Nothing to remove the records.</param>
    Private Sub ChangeCapturedHistorySelection(state As JobStatus?)
        Dim jobs As List(Of ImageJob) = Me._historyMenuJobs
        If jobs Is Nothing OrElse Me._historyMenuStore IsNot Me._history OrElse Not Me.CanChangeHistorySelection(jobs) Then Return
        Dim selected As New HashSet(Of ImageJob)(Me.SelectedJobs())
        If Not selected.SetEquals(jobs) Then
            Me.Log("WARNING: History selection changed while the menu was open. No history changes applied.")
            Return
        End If
        Me.ChangeSelected(state)
    End Sub

    ''' <summary>Persists an automatic queue transition through the same writer used by manual edits.</summary>
    ''' <param name="job">The reserved queue job.</param>
    ''' <param name="state">The new job status.</param>
    ''' <param name="detail">The diagnostic detail.</param>
    ''' <returns>A task that completes after the history commit.</returns>
    Private Async Function PersistHistoryJobAsync(job As ImageJob, state As JobStatus, detail As String) As Task
        Await Me._historyWriteGate.WaitAsync().ConfigureAwait(True)
        Try
            Await Me._history.UpdateAsync(job, state, detail).ConfigureAwait(True)
        Finally
            Me._historyWriteGate.Release()
        End Try
    End Function

    ''' <summary>Applies a confirmed manual batch immediately and synchronizes all queue and grid references.</summary>
    ''' <param name="store">The provider history owning the selected records.</param>
    ''' <param name="jobs">The confirmed selected records.</param>
    ''' <param name="state">The requested status, or Nothing to remove only the history records.</param>
    ''' <returns>A task that completes after saving and refreshing the history.</returns>
    Private Async Function ApplyManualHistoryChangeAsync(store As HistoryStore, jobs As List(Of ImageJob), state As JobStatus?) As Task
        Me._manualHistoryBusy = True
        Try
            Me.UpdateHistoryActions()
            If Not Me._queueActive Then Me._status.Text = $"Saving changes to {DisplayFormatting.Number(jobs.Count)} history entries…"
            Await Me._historyWriteGate.WaitAsync().ConfigureAwait(True)
            Try
                ' The next queue reservation waits for this transaction; the currently reserved
                ' job can continue browser work, but cannot race a history write.
                If state.HasValue Then
                    Dim replacements As Dictionary(Of ImageJob, ImageJob) = Await store.UpdateManyAsync(jobs, state.Value, $"Manually marked {state.Value}").ConfigureAwait(True)
                    Me.ApplyHistoryReplacements(replacements)
                    Me.Log($"Updated {DisplayFormatting.Number(replacements.Count)} history entries.")
                    If Not Me._queueActive Then Me._status.Text = $"Updated {DisplayFormatting.Number(replacements.Count)} history entries."
                Else
                    Dim removed As List(Of ImageJob) = Await store.RemoveManyAsync(jobs).ConfigureAwait(True)
                    Me.ApplyHistoryRemovals(removed)
                    Me.Log($"Removed {DisplayFormatting.Number(removed.Count)} history entries. Image files were kept; a history backup was created.")
                    If Not Me._queueActive Then Me._status.Text = $"Removed {DisplayFormatting.Number(removed.Count)} history entries."
                End If
            Finally
                Me._historyWriteGate.Release()
            End Try
        Catch ex As Exception
            Me.Log($"ERROR: Manual history change failed: {ex}")
            If Not Me._queueActive Then Me._status.Text = $"History update failed: {ex.Message}"
        Finally
            Me._manualHistoryBusy = False
            Me.RefreshHistory()
        End Try
    End Function

    ''' <summary>Waits only for an already-running history commit before admitting the next image.</summary>
    ''' <returns>A task that completes when manual history persistence is idle.</returns>
    Private Async Function WaitForManualHistoryAsync() As Task
        Me._activeHistoryJobKey = ""
        While Me._manualHistoryBusy
            Await Me._manualHistoryTask.ConfigureAwait(True)
        End While
        Me.UpdateHistoryActions()
    End Function

    ''' <summary>Synchronizes admitted queue slots without changing their order or indices.</summary>
    ''' <param name="slots">The admitted queue slots, or Nothing when no queue exists.</param>
    ''' <param name="replacements">The committed replacements, or Nothing for deletion.</param>
    ''' <param name="removed">The removed records, or Nothing for status changes.</param>
    Friend Shared Sub SynchronizeQueueSlots(slots As List(Of ImageJob), replacements As Dictionary(Of ImageJob, ImageJob), removed As HashSet(Of ImageJob))
        If slots Is Nothing Then Return
        For index As Integer = 0 To slots.Count - 1
            Dim job As ImageJob = slots(index)
            If job Is Nothing Then Continue For
            If removed IsNot Nothing AndAlso removed.Contains(job) Then
                slots(index) = Nothing
            ElseIf replacements IsNot Nothing Then
                Dim replacement As ImageJob = Nothing
                If replacements.TryGetValue(job, replacement) Then slots(index) = replacement
            End If
        Next
    End Sub

    ''' <summary>Removes deleted history references from the current collection, queue and session statistics.</summary>
    ''' <param name="records">The committed removed history records.</param>
    Private Sub ApplyHistoryRemovals(records As List(Of ImageJob))
        Dim removed As New HashSet(Of ImageJob)(records)
        Me._currentJobs.RemoveAll(Function(job As ImageJob) removed.Contains(job))
        SynchronizeQueueSlots(Me._admittedHistoryJobs, Nothing, removed)
        Dim session As HashSet(Of String) = Nothing
        Me._sessionJobKeys.TryGetValue(Me._provider, session)
        For Each job As ImageJob In records
            Dim key As String = JobKey(job)
            Me._queueJobKeys.Remove(key)
            If session IsNot Nothing Then session.Remove(key)
        Next
    End Sub

    ''' <summary>Captures the actual displayed original or generated image under the History preview pointer.</summary>
    ''' <param name="sender">The themed preview context menu.</param>
    ''' <param name="e">The menu opening event.</param>
    Private Sub HistoryPreviewMenuOpening(sender As Object, e As CancelEventArgs)
        Me._historyMenuImagePath = ""
        If Not Me._closing AndAlso Not Me._switchingProvider AndAlso Not Me._refreshingHistory Then
            Dim location As Point = Me._historyPreview.PointToClient(Control.MousePosition)
            Dim side As HistoryPreviewMode? = Me._historyPreview.ImageSideAt(location)
            If side.HasValue Then
                Me._historyMenuImagePath = If(side.Value = HistoryPreviewMode.Original, Me._historyDisplayedOriginal, Me._historyDisplayedGenerated)
            End If
        End If
        Dim available As Boolean = File.Exists(Me._historyMenuImagePath)
        Me.historyPreviewEdit.Enabled = available
        Me.historyPreviewExplorer.Enabled = available
        e.Cancel = Not available
    End Sub

    ''' <summary>Asks the Windows Shell to select the specified existing image in its parent folder.</summary>
    ''' <param name="filePath">The captured image file path.</param>
    '''
    ''' <exception cref="FileNotFoundException">The image file no longer exists.</exception>
    ''' <exception cref="InvalidOperationException">The Shell could not resolve or select the image.</exception>
    Private Shared Sub OpenImageInExplorer(filePath As String)
        If Not File.Exists(filePath) Then Throw New FileNotFoundException("The image no longer exists.", filePath)
        Dim fullPath As String = Path.GetFullPath(filePath)
        Dim result As Integer = SelectFileInExplorer(fullPath)
        If result < 0 Then
            Throw New InvalidOperationException($"Could not select the image in File Explorer (0x{result:X8}): {fullPath}", Marshal.GetExceptionForHR(result))
        End If
    End Sub

    ''' <summary>Selects a file through the Shell, allowing an existing Explorer view of its parent folder to be reused.</summary>
    ''' <param name="fullPath">The absolute path of the file to select.</param>
    ''' <returns>The HRESULT from resolving or selecting the Shell item.</returns>
    ''' <remarks>Called by the preview context menu actions on the WinForms UI thread.</remarks>
    Private Shared Function SelectFileInExplorer(fullPath As String) As Integer
        ' WinForms manages OLE initialization for the UI thread.
        Application.OleRequired()

        Dim itemIdList As IntPtr = IntPtr.Zero
        Dim attributes As UInteger
        Try
            Dim result As Integer = SHParseDisplayName(fullPath, IntPtr.Zero, itemIdList, 0UI, attributes)
            If result < 0 Then Return result

            ' With zero child items, the absolute PIDL identifies the file itself.
            Return SHOpenFolderAndSelectItems(itemIdList, 0UI, IntPtr.Zero, 0UI)
        Finally
            Marshal.FreeCoTaskMem(itemIdList)
        End Try
    End Function

    ''' <summary>Resolves a Unicode file path to an absolute Shell item ID list.</summary>
    ''' <param name="displayName">The Unicode parsing name.</param>
    ''' <param name="bindingContext">The optional COM binding context.</param>
    ''' <param name="itemIdList">Receives the absolute item ID list allocated by the COM task allocator.</param>
    ''' <param name="attributesIn">The mask of Shell attributes to query.</param>
    ''' <param name="attributesOut">Receives the requested Shell attributes.</param>
    ''' <returns>The HRESULT returned by the Shell.</returns>
    <DllImport("shell32.dll", ExactSpelling:=True, CharSet:=CharSet.Unicode)>
    Private Shared Function SHParseDisplayName(displayName As String, bindingContext As IntPtr, ByRef itemIdList As IntPtr,
                                               attributesIn As UInteger, ByRef attributesOut As UInteger) As Integer
    End Function

    ''' <summary>Asks Explorer to select a Shell item.</summary>
    ''' <param name="itemIdList">The absolute item ID list of the file when itemCount is zero.</param>
    ''' <param name="itemCount">The number of relative selection items supplied.</param>
    ''' <param name="items">A pointer to the relative item array, or zero for an absolute file item.</param>
    ''' <param name="flags">The selection flags.</param>
    ''' <returns>The HRESULT returned by the Shell.</returns>
    <DllImport("shell32.dll", ExactSpelling:=True)>
    Private Shared Function SHOpenFolderAndSelectItems(itemIdList As IntPtr, itemCount As UInteger,
                                                      items As IntPtr, flags As UInteger) As Integer
    End Function
End Class
