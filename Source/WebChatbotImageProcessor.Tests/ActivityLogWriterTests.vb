Option Strict On
Option Explicit On
Option Infer Off

Imports System
Imports System.IO
Imports System.Text
Imports WebChatbotImageProcessor
Imports Xunit

''' <summary>Regression coverage for bounded UTF-8 activity log persistence.</summary>
Public NotInheritable Class ActivityLogWriterTests

#Region " Constructors "

    ''' <summary>
    ''' Initializes a new instance of the <see cref="ActivityLogWriterTests"/> class.
    ''' </summary>
    Public Sub New()
    End Sub

#End Region

    ''' <summary>Checks exact limits, rotation, legacy UTF-8 tails and oversized messages.</summary>
    <Fact>
    Public Sub LogRotationPreservesRecentCompleteEntries()
        Dim root As String = Path.Combine(Path.GetTempPath(), "WCIP-LogTests-" & Guid.NewGuid().ToString("N"))
        Directory.CreateDirectory(root)
        Try
            Dim logPath As String = Path.Combine(root, "activity.log")
            Dim archivePath As String = logPath & ".1"
            Dim line As String = New String("a"c, ActivityLogWriter.MaxFileBytes - 1) & vbLf
            ActivityLogWriter.Append(logPath, line)
            Xunit.Assert.True(New FileInfo(logPath).Length = ActivityLogWriter.MaxFileBytes, "Exact limit failed.")
            ActivityLogWriter.Append(logPath, "new" & vbLf)
            Xunit.Assert.True(File.ReadAllText(archivePath, New UTF8Encoding(encoderShouldEmitUTF8Identifier:=False)) = line AndAlso File.ReadAllText(logPath, New UTF8Encoding(encoderShouldEmitUTF8Identifier:=False)) = "new" & vbLf, "Rotation failed.")
            For index As Integer = 1 To 5
                ActivityLogWriter.Append(logPath, line)
                Xunit.Assert.True(New FileInfo(logPath).Length <= ActivityLogWriter.MaxFileBytes AndAlso New FileInfo(archivePath).Length <= ActivityLogWriter.MaxFileBytes, "Repeated rotation exceeded limit.")
            Next
            Dim legacyLine As String = New String("é"c, 300) & "😀" & vbLf
            Using writer As New StreamWriter(logPath, False, New UTF8Encoding(False))
                For index As Integer = 1 To 3000
                    writer.Write(legacyLine)
                Next
                writer.Write("latest legacy entry" & vbLf)
            End Using
            ActivityLogWriter.Append(logPath, "first new entry" & vbLf)
            Dim archive As String = New UTF8Encoding(False, True).GetString(File.ReadAllBytes(archivePath))
            Xunit.Assert.True(archive.StartsWith(legacyLine, StringComparison.Ordinal) AndAlso archive.EndsWith("latest legacy entry" & vbLf, StringComparison.Ordinal), "Legacy UTF-8 tail failed.")
            Xunit.Assert.True(New FileInfo(archivePath).Length <= ActivityLogWriter.MaxFileBytes, "Legacy archive exceeded limit.")
            ActivityLogWriter.Append(logPath, New String("漢"c, ActivityLogWriter.MaxFileBytes))
            Xunit.Assert.True(New FileInfo(logPath).Length <= ActivityLogWriter.MaxFileBytes AndAlso File.ReadAllText(logPath, New UTF8Encoding(encoderShouldEmitUTF8Identifier:=False)).Contains("[log entry truncated]", StringComparison.Ordinal), "Oversized entry failed.")
            Xunit.Assert.True(Directory.GetFiles(root).Length = 2, "Unexpected extra files.")
        Finally
            Directory.Delete(root, True)
        End Try
    End Sub

    ''' <summary>Rejects missing log paths and entries without touching the filesystem.</summary>
    <Fact>
    Public Sub InvalidArgumentsAreRejected()
        Xunit.Assert.Throws(Of ArgumentNullException)(Sub() ActivityLogWriter.Append(Nothing, "entry"))
        Xunit.Assert.Throws(Of ArgumentException)(Sub() ActivityLogWriter.Append(" ", "entry"))
        Xunit.Assert.Throws(Of ArgumentNullException)(Sub() ActivityLogWriter.Append("unused.log", Nothing))
    End Sub
End Class
