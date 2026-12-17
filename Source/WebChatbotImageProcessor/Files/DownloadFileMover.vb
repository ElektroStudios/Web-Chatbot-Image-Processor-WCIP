Imports System
Imports System.IO

''' <summary>Publishes a staged download without replacing an existing file.</summary>
Friend NotInheritable Class DownloadFileMover
    ''' <summary>Maximum number of collision-safe file move attempts before reporting failure.</summary>
    Private Const MaxAttempts As Integer = 32
    ''' <summary>Windows HRESULT indicating that the destination file already exists.</summary>
    Private Const ErrorFileExists As Integer = &H80070050
    ''' <summary>Windows HRESULT indicating that the requested destination name is already in use.</summary>
    Private Const ErrorAlreadyExists As Integer = &H800700B7

    ''' <summary>Prevents a default instance of the <see cref="DownloadFileMover"/> class from being created.</summary>
    ''' <remarks>Prevents construction of this static file move helper.</remarks>
    Private Sub New()
    End Sub

    ''' <summary>Moves the staged file, choosing a new destination only on a name collision.</summary>
    ''' <param name="stagingPath">The completed temporary download.</param>
    ''' <param name="initialTarget">The initially selected destination.</param>
    ''' <param name="createTarget">A function that supplies another destination in the same folder.</param>
    ''' <param name="report">The collision diagnostic callback.</param>
    ''' <returns>The actual final path.</returns>
    ''' <exception cref="IOException">The move fails or the collision retry limit is reached.</exception>
    Public Shared Function MoveToUniquePath(stagingPath As String, initialTarget As String, createTarget As Func(Of String), report As Action(Of String)) As String
        Dim target As String = initialTarget
        Dim attempt As Integer = 1
        Do
            Try
                ' Attempt the non-overwriting move directly, avoiding a check-then-move race.
                File.Move(stagingPath, target, False)
                Return target
            Catch ex As IOException When IsNameCollision(ex)
                If attempt >= MaxAttempts Then Throw
                report("Download filename collision: " & Path.GetFileName(target) & ". Choosing a new name.")
                target = createTarget()
                attempt += 1
            End Try
        Loop
    End Function

    ''' <summary>Identifies the Windows file-exists errors that permit retrying a move with a different name.</summary>
    ''' <param name="ex">The I/O exception to classify as a possible name collision.</param>
    ''' <returns>True if the exception represents a destination name collision; otherwise, False.</returns>
    Private Shared Function IsNameCollision(ex As IOException) As Boolean
        ' Windows maps ERROR_FILE_EXISTS and ERROR_ALREADY_EXISTS to these HRESULTs.
        Return ex.HResult = ErrorFileExists OrElse ex.HResult = ErrorAlreadyExists
    End Function
End Class
