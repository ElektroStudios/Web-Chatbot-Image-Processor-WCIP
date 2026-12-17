Option Strict On
Option Explicit On
Option Infer Off

Imports System
Imports System.Drawing
Imports System.Drawing.Imaging
Imports System.IO
Imports System.Threading
Imports WebChatbotImageProcessor
Imports Xunit

''' <summary>Verifies WebP history previews without creating any windows or requiring a Windows WebP codec.</summary>
Public NotInheritable Class WebPPreviewTests
    ' Real 120 x 80 lossless WebP with alpha, produced independently of the preview decoder.
    Private Const WebPFixture As String = "UklGRiQAAABXRUJQVlA4TBcAAAAvd8ATEAdQo9LWo4BhABLC//1SRP9TVwA="

    <Theory>
    <InlineData(".webp")>
    <InlineData(".jpg")>
    Public Sub WebPDownloadLoadsAlongsideOriginal(extension As String)
        TestWorkspace.Run(Sub(root As String)
                              Dim original As String = Path.Combine(root, "original.jpg")
                              Dim downloaded As String = Path.Combine(root, "generated" & extension)
                              Using bitmap As New Bitmap(100, 100)
                                  bitmap.Save(original, ImageFormat.Jpeg)
                              End Using
                              Dim originalBytes As Byte() = Convert.FromBase64String(WebPFixture)
                              File.WriteAllBytes(downloaded, originalBytes)
                              Using pair As HistoryPreviewPair = MainForm.LoadHistoryPreviewPair(original, "", downloaded, New Size(60, 60), CancellationToken.None)
                                  Assert.NotNull(pair.Original)
                                  Assert.NotNull(pair.Generated)
                                  Assert.Equal(downloaded, pair.GeneratedPath)
                                  Assert.Equal(New Size(120, 80), pair.Generated.OriginalSize)
                                  Assert.Equal(New Size(60, 40), pair.Generated.Bitmap.Size)
                                  Assert.InRange(CInt(pair.Generated.Bitmap.GetPixel(20, 20).A), 127, 129)
                                  Assert.True(System.Linq.Enumerable.SequenceEqual(originalBytes, File.ReadAllBytes(downloaded)))
                                  File.Delete(downloaded)
                                  Assert.False(File.Exists(downloaded))
                              End Using
                          End Sub)
    End Sub

    <Fact>
    Public Sub InvalidWebPDoesNotHideOriginalPreview()
        TestWorkspace.Run(Sub(root As String)
                              Dim original As String = Path.Combine(root, "original.jpg")
                              Dim downloaded As String = Path.Combine(root, "invalid.webp")
                              Using bitmap As New Bitmap(100, 100)
                                  bitmap.Save(original, ImageFormat.Jpeg)
                              End Using
                              File.WriteAllBytes(downloaded, System.Text.Encoding.ASCII.GetBytes("RIFF0000WEBP"))
                              Using pair As HistoryPreviewPair = MainForm.LoadHistoryPreviewPair(original, "", downloaded, New Size(60, 60), CancellationToken.None)
                                  Assert.NotNull(pair.Original)
                                  Assert.Null(pair.Generated)
                              End Using
                          End Sub)
    End Sub
End Class
