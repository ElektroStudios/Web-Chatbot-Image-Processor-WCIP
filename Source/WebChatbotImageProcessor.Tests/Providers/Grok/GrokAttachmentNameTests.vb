#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " Imports "

Imports WebChatbotImageProcessor

Imports Xunit

#End Region

#Region " GrokAttachmentNameTests "

''' <summary>Verifies Grok attachment preview name conversions independently of the image format.</summary>
Public NotInheritable Class GrokAttachmentNameTests
    ''' <summary>Allows extension changes only when the complete base name is unchanged.</summary>
    ''' <param name="fileName">The original source file name.</param>
    ''' <param name="previewName">The preview file name.</param>
    ''' <param name="expected">Whether the names represent the supported conversion.</param>
    <Theory>
    <InlineData("1335397.png", "1335397.jpg", True)>
    <InlineData("1335397.PNG", "1335397.JPEG", True)>
    <InlineData("wallpaper.v2.png", "wallpaper.v2.jpeg", True)>
    <InlineData("1335397.png", "1335398.jpg", False)>
    <InlineData("1335397.png", "1335397 (1).jpg", False)>
    <InlineData("Wallpaper.png", "wallpaper.jpg", False)>
    <InlineData("1335397.png", "1335397.webp", True)>
    <InlineData("1335397.webp", "1335397.jpg", True)>
    <InlineData("1335397.jpg", "1335397.png", True)>
    <InlineData("1335397.jpg", "1335397.webp", True)>
    <InlineData("1335397.webp", "1335397.png", True)>
    <InlineData("1335397.bmp", "1335397.avif", True)>
    <InlineData("1335397.heic", "1335397.jpeg", True)>
    <InlineData("1335397.png", "1335397.jxl", True)>
    <InlineData("1335397.png", "1335397.PNG", True)>
    <InlineData("1335397", "1335397.jpg", False)>
    <InlineData("1335397.png", "1335397", False)>
    <InlineData("1335397.png", "1335397.", False)>
    <InlineData("1335397.png", "1335397.j-pg", False)>
    <InlineData("folder\1335397.png", "1335397.jpg", False)>
    <InlineData("1335397.png", "folder\1335397.jpg", False)>
    <InlineData("1335397.png", "1335397.png", False)>
    <InlineData("1335397.png", "folder/1335397.jpg", False)>
    <InlineData("folder/1335397.png", "1335397.jpg", False)>
    <InlineData(".png", ".jpg", False)>
    <InlineData("", "1335397.jpg", False)>
    <InlineData("1335397.png", "", False)>
    Public Sub RecognizesConvertedAttachmentName(fileName As String, previewName As String, expected As Boolean)
        Assert.Equal(expected, ChatbotWebClient.IsGrokConvertedAttachmentName(fileName, previewName))
    End Sub
End Class

#End Region
