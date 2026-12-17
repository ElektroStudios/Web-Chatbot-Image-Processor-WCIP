Option Strict On
Option Explicit On
Option Infer Off

Imports System.Globalization
Imports WebChatbotImageProcessor
Imports Xunit

''' <summary>Verifies that displayed counts do not depend on the user's regional settings.</summary>
Public NotInheritable Class DisplayFormattingTests
    ''' <summary>Verifies English-style grouping under different thread cultures.</summary>
    ''' <param name="cultureName">The regional culture to simulate.</param>
    <Theory>
    <InlineData("es-ES")>
    <InlineData("en-US")>
    <InlineData("de-DE")>
    <InlineData("fr-FR")>
    Public Sub NumberUsesInvariantGrouping(cultureName As String)
        Dim previousCulture As CultureInfo = CultureInfo.CurrentCulture
        Try
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(cultureName)
            Assert.Equal("0", DisplayFormatting.Number(0))
            Assert.Equal("999", DisplayFormatting.Number(999))
            Assert.Equal("1,000", DisplayFormatting.Number(1000))
            Assert.Equal("1,792", DisplayFormatting.Number(1792))
            Assert.Equal("1,234,567", DisplayFormatting.Number(1234567))
            Assert.Equal("-1,234", DisplayFormatting.Number(-1234))
            Assert.Equal(cultureName, CultureInfo.CurrentCulture.Name)
        Finally
            CultureInfo.CurrentCulture = previousCulture
        End Try
    End Sub
End Class
