#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " Imports "

Imports WebChatbotImageProcessor
Imports Xunit

#End Region

#Region " MetaAIImageAvailabilityTests "

''' <summary>Verifies the Meta AI gallery identity contract without opening a browser.</summary>
Public NotInheritable Class MetaAIImageAvailabilityTests
    ''' <summary>Initializes a new instance of the <see cref="MetaAIImageAvailabilityTests"/> class.</summary>
    Public Sub New()
    End Sub

    ''' <summary>Accepts an observed gallery asset identifier only with a unique, associated download control.</summary>
    ''' <param name="alt">The observed alternative text.</param>
    ''' <param name="images">The number of response image tiles.</param>
    ''' <param name="downloads">The number of response download controls.</param>
    ''' <param name="sameTile">The number of controls in the matching image tile.</param>
    ''' <param name="expected">The expected asset identifier.</param>
    <Theory>
    <InlineData("gallery/image_efd927a0d19e.webp", 1, 1, 1, "gallery/image_efd927a0d19e.webp")>
    <InlineData("gallery/image_test.png", 1, 1, 1, "gallery/image_test.png")>
    <InlineData("gallery/image_efd927a0d19e.webp", 2, 1, 1, "")>
    <InlineData("gallery/image_efd927a0d19e.webp", 1, 2, 1, "")>
    <InlineData("gallery/image_efd927a0d19e.webp", 1, 1, 0, "")>
    <InlineData("gallery/image_efd927a0d19e.webp", 1, 0, 0, "")>
    <InlineData("gallery/image_efd927a0d19e.webp", 0, 1, 0, "")>
    <InlineData("", 1, 1, 1, "")>
    <InlineData(Nothing, 1, 1, 1, "")>
    <InlineData("Generated image", 1, 1, 1, "")>
    <InlineData("https://example.invalid/gallery/image_test.webp", 1, 1, 1, "")>
    <InlineData("gallery/image_x''].webp", 1, 1, 1, "")>
    Public Sub GalleryIdentityRequiresUniqueImageAndAssociatedControl(alt As String, images As Integer, downloads As Integer, sameTile As Integer, expected As String)
        Assert.Equal(expected, ChatbotWebClient.MetaAIGalleryIdentity(alt, images, downloads, sameTile))
    End Sub
End Class

#End Region
