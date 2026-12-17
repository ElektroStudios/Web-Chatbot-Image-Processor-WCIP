Imports System
Imports System.IO
Imports System.Text

''' <summary>Maintains a bounded UTF-8 activity log and its most recent archive.</summary>
Friend Module ActivityLogWriter
    ''' <summary>Maximum length of each log file, in bytes.</summary>
    Public Const MaxFileBytes As Integer = 512 * 1024
    ''' <summary>UTF-8 encoding without a byte order mark, used to append and trim the activity log.</summary>
    Private ReadOnly Utf8 As New UTF8Encoding(False)
    ''' <summary>Serializes log file writes and truncation so concurrent reports cannot corrupt the file.</summary>
    Private ReadOnly WriteLock As New Object()

    ''' <summary>Appends a log entry, rotating the file before it exceeds the size limit.</summary>
    ''' <param name="logPath">The active log file path.</param>
    ''' <param name="entry">The complete log entry, including its line terminator.</param>
    ''' <exception cref="ArgumentNullException">The log path or entry is Nothing.</exception>
    ''' <exception cref="ArgumentException">The log path is empty or whitespace.</exception>
    Public Sub Append(logPath As String, entry As String)
        ArgumentException.ThrowIfNullOrWhiteSpace(logPath)
        ArgumentNullException.ThrowIfNull(entry)
        Dim archivePath As String = logPath & ".1"
        Dim payload As Byte() = EncodeEntry(entry)
        SyncLock WriteLock
            ' Also normalize an oversized archive left by a previous version or external edit.
            If File.Exists(archivePath) AndAlso New FileInfo(archivePath).Length > MaxFileBytes Then
                ReplaceWithTail(archivePath, archivePath)
            End If
            If File.Exists(logPath) Then
                Dim length As Long = New FileInfo(logPath).Length
                If length > MaxFileBytes Then
                    ' Preserve the latest complete lines of a legacy unbounded log.
                    ReplaceWithTail(logPath, archivePath)
                    File.Delete(logPath)
                ElseIf length + payload.Length > MaxFileBytes Then
                    File.Move(logPath, archivePath, overwrite:=True)
                End If
            End If
            Using stream As New FileStream(logPath, FileMode.Append, FileAccess.Write, FileShare.Read)
                stream.Write(payload, 0, payload.Length)
            End Using
        End SyncLock
    End Sub

    ''' <summary>Encodes the supplied complete entry as UTF-8, truncating an oversized entry without splitting a surrogate pair.</summary>
    ''' <param name="entry">The complete log entry, including its line terminator.</param>
    ''' <returns>The encoded log entry, including the truncation marker when necessary.</returns>
    Private Function EncodeEntry(entry As String) As Byte()
        If Utf8.GetByteCount(entry) <= MaxFileBytes Then Return Utf8.GetBytes(entry)
        ' A single pathological message must not defeat the disk limit.
        Dim marker As String = " [log entry truncated]" & Environment.NewLine
        Dim count As Integer = Math.Min(entry.Length, (MaxFileBytes - Utf8.GetByteCount(marker)) \ 3)
        If count > 0 AndAlso Char.IsHighSurrogate(entry(count - 1)) Then count -= 1
        Return Utf8.GetBytes(String.Concat(entry.AsSpan(0, count), marker))
    End Function

    ''' <summary>Copies the newest complete lines of the source log to a temporary file and replaces the destination with that bounded tail.</summary>
    ''' <param name="sourcePath">The log file from which the newest complete lines are retained.</param>
    ''' <param name="destinationPath">The path of the replacement log file.</param>
    Private Sub ReplaceWithTail(sourcePath As String, destinationPath As String)
        Dim temporaryPath As String = destinationPath & "." & Guid.NewGuid().ToString("N") & ".tmp"
        Try
            Using source As New FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read)
                Dim start As Long = Math.Max(0L, source.Length - MaxFileBytes)
                If start > 0 Then
                    source.Position = start - 1
                    If source.ReadByte() <> 10 Then
                        ' Do not retain the partial first line or a partial UTF-8 character.
                        Dim value As Integer = source.ReadByte()
                        While value <> -1 AndAlso value <> 10
                            value = source.ReadByte()
                        End While
                    End If
                End If
                Using destination As New FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None)
                    source.CopyTo(destination)
                End Using
            End Using
            File.Move(temporaryPath, destinationPath, overwrite:=True)
        Finally
            If File.Exists(temporaryPath) Then File.Delete(temporaryPath)
        End Try
    End Sub
End Module
