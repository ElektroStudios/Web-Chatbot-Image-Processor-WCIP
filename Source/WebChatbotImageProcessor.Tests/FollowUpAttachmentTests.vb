#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " Imports "

Imports System.Text.Json

Imports WebChatbotImageProcessor

Imports Xunit

#End Region

#Region " FollowUpAttachmentTests "

''' <summary>Checks optional image reattachment preferences and follow-up eligibility.</summary>
Public NotInheritable Class FollowUpAttachmentTests
    ''' <summary>Initializes the follow-up attachment regression fixture.</summary>
    Public Sub New()
    End Sub

    ''' <summary>Verifies opt-in and JSON compatibility for both providers.</summary>
    ''' <param name="provider">The active chatbot provider.</param>
    <Theory>
    <InlineData(ChatProvider.Gemini)>
    <InlineData(ChatProvider.ChatGPT)>
    Public Sub ReattachmentSettingsRoundTrip(provider As ChatProvider)
        Dim settings As AppSettings = AppSettings.Defaults(provider)
        Assert.False(settings.FollowUpReattachImage)
        Assert.False(JsonSerializer.Deserialize(Of AppSettings)("{}").FollowUpReattachImage)
        settings.FollowUpReattachImage = True
        Dim restored As AppSettings = JsonSerializer.Deserialize(Of AppSettings)(JsonSerializer.Serialize(settings))
        Assert.True(restored.FollowUpReattachImage)
    End Sub

    ''' <summary>Verifies that reattachment respects the follow-up option and response classification.</summary>
    ''' <param name="enabled">Whether automatic follow-ups are enabled.</param>
    ''' <param name="reattach">Whether the source image should be included.</param>
    ''' <param name="prompt">The follow-up text.</param>
    ''' <param name="state">The classified job status.</param>
    ''' <param name="detail">The response diagnostic.</param>
    ''' <param name="eligible">Whether the follow-up may be sent.</param>
    <Theory>
    <InlineData(True, False, "Please generate the landscape.", JobStatus.Rejected, "I cannot access that image.", False)>
    <InlineData(True, True, "Please generate the landscape.", JobStatus.Rejected, "No image generated (text-only reply, not a recognized refusal). Response: Here is a description of a landscape.", True)>
    <InlineData(True, False, "Please generate the landscape.", JobStatus.Rejected, "Here is a description.", True)>
    <InlineData(False, True, "Please generate the landscape.", JobStatus.Rejected, "Here is a description.", False)>
    <InlineData(True, True, " ", JobStatus.Rejected, "Here is a description.", False)>
    <InlineData(True, True, "Please generate the landscape.", JobStatus.Rejected, "I cannot access that image.", True)>
    <InlineData(True, True, "Please generate the landscape.", JobStatus.Rejected, "I cannot generate this image.", True)>
    <InlineData(True, True, "Please generate the landscape.", JobStatus.TemporaryError, "Something went wrong.", False)>
    <InlineData(True, True, "Please generate the landscape.", JobStatus.QuotaExceeded, "Quota exceeded.", False)>
    <InlineData(True, False, "Please generate the landscape.", JobStatus.Rejected, "I cannot access that image.", False)>
    <InlineData(True, False, "Please generate the landscape.", JobStatus.TemporaryError, "Normally I can help with things like this, but I don't seem to have access to that content. You can try again or ask me something else.", False)>
    <InlineData(True, True, "Please generate the landscape.", JobStatus.TemporaryError, "Normally I can help with things like this, but I don't seem to have access to that content. You can try again or ask me something else.", False)>
    Public Sub FollowUpEligibility(enabled As Boolean, reattach As Boolean, prompt As String, state As JobStatus, detail As String, eligible As Boolean)
        Dim settings As New AppSettings With {.FollowUpDraftEnabled = enabled, .FollowUpReattachImage = reattach, .ManualFollowUpDraft = prompt}
        Dim result As New GenerationResult With {.State = state, .Detail = detail}
        Assert.Equal(eligible, result.FollowUpSkipReason(settings).Length = 0)
    End Sub
End Class

#End Region
