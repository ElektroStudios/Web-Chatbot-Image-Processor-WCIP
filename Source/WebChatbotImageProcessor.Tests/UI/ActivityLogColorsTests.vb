Option Strict On
Option Explicit On
Option Infer Off

Imports System.Drawing
Imports WebChatbotImageProcessor.Theming
Imports Xunit

''' <summary>Verifies status coloring without constructing WinForms controls.</summary>
Public NotInheritable Class ActivityLogColorsTests
    ''' <summary>Preserves the palette for plain, sequential and follow-up messages.</summary>
    ''' <param name="message">The activity log message.</param>
    ''' <param name="category">The expected palette category.</param>
    <Theory>
    <InlineData("ERROR: Something failed.", "red")>
    <InlineData("Prompt 2/3 ERROR: Something failed.", "red")>
    <InlineData("Prompt 2/3 FOLLOW-UP ERROR: Something failed.", "red")>
    <InlineData("FOLLOW-UP ERROR: Something failed.", "red")>
    <InlineData("Prompt 1/3 DOWNLOADED: image.png", "green")>
    <InlineData("Prompt 2/3 GENERATED: image.png", "green")>
    <InlineData("Prompt 2/3 FOLLOW-UP GENERATED: image.png", "green")>
    <InlineData("Prompt 2/3 RETRY 1/2: technical error", "amber")>
    <InlineData("Prompt 2/3 QUOTAEXCEEDED: limit", "amber")>
    <InlineData("Prompt 2/3 REJECTED: response", "amber")>
    <InlineData("Prompt 2/3 FOLLOW-UP REJECTED: response", "amber")>
    <InlineData("Prompt 2/3 FOLLOW-UP skipped: reason", "amber")>
    <InlineData("Prompt 2/3: preparing image.jpg.", "normal")>
    <InlineData("Prompt 2/3: filename contains ERROR", "normal")>
    <InlineData("Preparing ERROR.jpg", "normal")>
    Public Sub ClassifiesMessage(message As String, category As String)
        Dim expected As Color
        Select Case category
            Case "red"
                expected = DarkTheme.Red
            Case "green"
                expected = DarkTheme.Green
            Case "amber"
                expected = DarkTheme.Amber
            Case Else
                expected = DarkTheme.TextColor
        End Select
        Xunit.Assert.Equal(expected, ActivityLogColors.ForMessage(message))
    End Sub
End Class
