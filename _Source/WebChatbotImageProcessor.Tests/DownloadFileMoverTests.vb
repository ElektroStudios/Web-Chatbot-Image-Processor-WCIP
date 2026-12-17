Option Strict On
Option Explicit On
Option Infer Off

Imports System
Imports System.Collections.Generic
Imports System.IO

Imports WebChatbotImageProcessor

Imports Xunit

''' <summary>Regression coverage for safe download file moves.</summary>
Public NotInheritable Class DownloadFileMoverTests

#Region " Constructors "

    ''' <summary>
    ''' Initializes a new instance of the <see cref="DownloadFileMoverTests"/> class.
    ''' </summary>
    Public Sub New()
    End Sub

#End Region

    ''' <summary>Moves a staging file to a free target.</summary>
    <Fact>
    Public Sub MovesWithoutCollision()
        TestWorkspace.Run(AddressOf TestNoCollision)
    End Sub

    ''' <summary>Retries occupied names without overwriting existing files.</summary>
    <Fact>
    Public Sub RepeatedCollisionsPreserveExistingFiles()
        TestWorkspace.Run(AddressOf TestRepeatedCollisions)
    End Sub

    ''' <summary>Stops retrying at the configured collision limit.</summary>
    <Fact>
    Public Sub RetryLimitPreservesFiles()
        TestWorkspace.Run(AddressOf TestRetryLimit)
    End Sub

    ''' <summary>Propagates non-collision I/O failures.</summary>
    <Fact>
    Public Sub OtherIoErrorsArePropagated()
        TestWorkspace.Run(AddressOf TestOtherIoError)
    End Sub

    ''' <summary>Verifies that a download can be moved to an unused destination without retrying.</summary>
    ''' <param name="root">The temporary directory containing the download fixture.</param>
    Private Shared Sub TestNoCollision(root As String)
        Dim staging As String = Path.Combine(root, "normal.partial")
        Dim target As String = Path.Combine(root, "normal.png")
        File.WriteAllText(staging, "new image", New Text.UTF8Encoding(encoderShouldEmitUTF8Identifier:=False))
        Dim saved As String = DownloadFileMover.MoveToUniquePath(staging, target, AddressOf UnexpectedRetry, AddressOf UnexpectedReport)
        Xunit.Assert.True(saved = target AndAlso File.ReadAllText(saved, New Text.UTF8Encoding(encoderShouldEmitUTF8Identifier:=False)) = "new image" AndAlso Not File.Exists(staging), "Normal move failed.")
    End Sub

    ''' <summary>Verifies that destination name collisions cause bounded retries without overwriting existing files.</summary>
    ''' <param name="root">The temporary directory containing colliding file names.</param>
    Private Shared Sub TestRepeatedCollisions(root As String)
        Dim staging As String = Path.Combine(root, "collision.partial")
        Dim first As String = Path.Combine(root, "first.png")
        Dim second As String = Path.Combine(root, "second.png")
        Dim free As String = Path.Combine(root, "free.png")
        File.WriteAllText(staging, "new image", New Text.UTF8Encoding(encoderShouldEmitUTF8Identifier:=False))
        File.WriteAllText(first, "original one", New Text.UTF8Encoding(encoderShouldEmitUTF8Identifier:=False))
        File.WriteAllText(second, "original two", New Text.UTF8Encoding(encoderShouldEmitUTF8Identifier:=False))
        Dim candidates As New Queue(Of String)(New String() {second, free})
        Dim reports As New List(Of String)()
        Dim saved As String = DownloadFileMover.MoveToUniquePath(staging, first, AddressOf candidates.Dequeue, AddressOf reports.Add)
        Xunit.Assert.True(saved = free AndAlso File.ReadAllText(saved, New Text.UTF8Encoding(encoderShouldEmitUTF8Identifier:=False)) = "new image", "Incorrect final path or payload.")
        Xunit.Assert.True(File.ReadAllText(first, New Text.UTF8Encoding(encoderShouldEmitUTF8Identifier:=False)) = "original one" AndAlso File.ReadAllText(second, New Text.UTF8Encoding(encoderShouldEmitUTF8Identifier:=False)) = "original two", "Existing file overwritten.")
        Xunit.Assert.True(Not File.Exists(staging) AndAlso reports.Count = 2 AndAlso candidates.Count = 0, "Incorrect collision handling.")
    End Sub

    ''' <summary>Verifies that repeated name collisions stop at the retry limit.</summary>
    ''' <param name="root">The temporary directory containing the download fixture.</param>
    Private Shared Sub TestRetryLimit(root As String)
        Dim staging As String = Path.Combine(root, "limit.partial")
        Dim target As String = Path.Combine(root, "limit.png")
        File.WriteAllText(staging, "new image", New Text.UTF8Encoding(encoderShouldEmitUTF8Identifier:=False))
        File.WriteAllText(target, "original image", New Text.UTF8Encoding(encoderShouldEmitUTF8Identifier:=False))
        Dim reports As New List(Of String)()
        Dim failed As Boolean = False
        Try
            Dim unused As String = DownloadFileMover.MoveToUniquePath(staging, target, Function() target, AddressOf reports.Add)
        Catch ex As IOException
            failed = True
        End Try
        Xunit.Assert.True(failed AndAlso reports.Count = 31, "Retry limit not respected.")
        Xunit.Assert.True(File.ReadAllText(target, New Text.UTF8Encoding(encoderShouldEmitUTF8Identifier:=False)) = "original image" AndAlso File.ReadAllText(staging, New Text.UTF8Encoding(encoderShouldEmitUTF8Identifier:=False)) = "new image", "Retry limit damaged data.")
    End Sub

    ''' <summary>Verifies that unrelated I/O errors are propagated rather than retried as name collisions.</summary>
    ''' <param name="root">The temporary directory containing the invalid move fixture.</param>
    Private Shared Sub TestOtherIoError(root As String)
        Dim staging As String = Path.Combine(root, "error.partial")
        Dim target As String = Path.Combine(root, "missing-folder", "error.png")
        File.WriteAllText(staging, "new image", New Text.UTF8Encoding(encoderShouldEmitUTF8Identifier:=False))
        Dim failed As Boolean = False
        Try
            Dim unused As String = DownloadFileMover.MoveToUniquePath(staging, target, AddressOf UnexpectedRetry, AddressOf UnexpectedReport)
        Catch ex As IOException
            failed = True
        End Try
        Xunit.Assert.True(failed AndAlso File.ReadAllText(staging, New Text.UTF8Encoding(encoderShouldEmitUTF8Identifier:=False)) = "new image", "Non-collision I/O error not propagated.")
    End Sub

    ''' <summary>Fails the test if a retry is requested on a path that should succeed without retrying.</summary>
    ''' <returns>No value is returned because this callback always fails the test.</returns>
    '''
    ''' <exception cref="InvalidOperationException">A retry was requested in a scenario that must not retry.</exception>
    Private Shared Function UnexpectedRetry() As String
        Throw New InvalidOperationException("Unexpected retry.")
    End Function

    ''' <summary>Fails the test when an unexpected collision diagnostic is reported.</summary>
    ''' <param name="message">The diagnostic or activity message text.</param>
    '''
    ''' <exception cref="InvalidOperationException">The callback was invoked for an operation that must not report a collision.</exception>
    Private Shared Sub UnexpectedReport(message As String)
        Throw New InvalidOperationException("Unexpected collision report: " & message)
    End Sub
End Class
