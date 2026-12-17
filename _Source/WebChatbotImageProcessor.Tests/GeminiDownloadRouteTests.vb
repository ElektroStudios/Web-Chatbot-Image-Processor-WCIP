Option Strict On
Option Explicit On
Option Infer Off

Imports WebChatbotImageProcessor
Imports Xunit

''' <summary>Regression coverage for the Gemini download route selection.</summary>
Public NotInheritable Class GeminiDownloadRouteTests
    ''' <summary>Checks direct buttons, image menus, transitional DOM states and ambiguous matches.</summary>
    ''' <param name="directCount">Number of configured direct download controls.</param>
    ''' <param name="visibleDirectCount">Number of visible direct controls.</param>
    ''' <param name="menuCount">Number of visible response options controls.</param>
    ''' <param name="imageCount">Number of detected generated images.</param>
    ''' <param name="expected">Expected route name.</param>
    <Theory>
    <InlineData(1, 1, 0, 1, "Direct")>
    <InlineData(1, 1, 1, 1, "Direct")>
    <InlineData(2, 1, 1, 1, "Direct")>
    <InlineData(0, 0, 1, 1, "Menu")>
    <InlineData(1, 0, 1, 1, "Menu")>
    <InlineData(1, 0, 0, 1, "Direct")>
    <InlineData(0, 0, 1, 0, "None")>
    <InlineData(0, 0, 0, 1, "None")>
    <InlineData(2, 2, 1, 1, "Ambiguous")>
    <InlineData(0, 0, 2, 1, "Ambiguous")>
    <InlineData(0, 0, 1, 2, "Ambiguous")>
    <InlineData(2, 0, 0, 1, "Ambiguous")>
    Public Sub SelectsOnlyUnambiguousDownloadRoutes(directCount As Integer, visibleDirectCount As Integer, menuCount As Integer, imageCount As Integer, expected As String)
        Dim actual As GeminiDownloadRoute = ChatbotWebClient.SelectGeminiDownloadRoute(directCount, visibleDirectCount, menuCount, imageCount)
        Assert.Equal(expected, actual.ToString())
    End Sub
End Class
