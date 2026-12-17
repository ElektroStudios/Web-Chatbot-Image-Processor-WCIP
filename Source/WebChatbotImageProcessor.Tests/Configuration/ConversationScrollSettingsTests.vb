Option Strict On
Option Explicit On
Option Infer Off

Imports System
Imports System.Text.Json
Imports Xunit
Imports WebChatbotImageProcessor

''' <summary>Checks the default, validation and serialization contracts for post-submission scrolling.</summary>
Public NotInheritable Class ConversationScrollSettingsTests
    ''' <summary>Initializes the settings regression test fixture.</summary>
    Public Sub New()
    End Sub

    ''' <summary>Enables delayed scrolling by default for both providers, including configurations created before the setting existed.</summary>
    ''' <param name="provider">The provider whose defaults are inspected.</param>
    <Theory>
    <InlineData(ChatProvider.Gemini)>
    <InlineData(ChatProvider.ChatGPT)>
    Public Sub DefaultsEnableDelayedScrolling(provider As ChatProvider)
        Dim settings As AppSettings = AppSettings.Defaults(provider)
        Assert.True(settings.AutoScrollAfterSubmit)
        Assert.Equal(3000, settings.PostSubmitScrollDelayMilliseconds)
        settings.ValidateTiming()
        Dim legacy As AppSettings = JsonSerializer.Deserialize(Of AppSettings)("{}")
        Assert.True(legacy.AutoScrollAfterSubmit)
        Assert.Equal(3000, legacy.PostSubmitScrollDelayMilliseconds)
    End Sub

    ''' <summary>Accepts an immediate scroll and rejects delays outside the existing millisecond setting limits.</summary>
    ''' <param name="delay">The configured delay, in milliseconds.</param>
    ''' <param name="valid">Whether the delay is within the allowed range.</param>
    <Theory>
    <InlineData(0, True)>
    <InlineData(3000, True)>
    <InlineData(600000, True)>
    <InlineData(-1, False)>
    <InlineData(600001, False)>
    Public Sub ValidatesScrollDelay(delay As Integer, valid As Boolean)
        Dim settings As AppSettings = AppSettings.Defaults(ChatProvider.Gemini)
        settings.PostSubmitScrollDelayMilliseconds = delay
        If valid Then
            settings.ValidateTiming()
        Else
            Assert.Throws(Of InvalidOperationException)(Sub() settings.ValidateTiming())
        End If
    End Sub

    ''' <summary>Preserves explicitly disabled scrolling and a custom delay through JSON serialization.</summary>
    <Fact>
    Public Sub ScrollPreferencesRoundTrip()
        Dim settings As AppSettings = AppSettings.Defaults(ChatProvider.ChatGPT)
        settings.AutoScrollAfterSubmit = False
        settings.PostSubmitScrollDelayMilliseconds = 1250
        Dim restored As AppSettings = JsonSerializer.Deserialize(Of AppSettings)(JsonSerializer.Serialize(settings))
        Assert.False(restored.AutoScrollAfterSubmit)
        Assert.Equal(1250, restored.PostSubmitScrollDelayMilliseconds)
    End Sub
End Class
