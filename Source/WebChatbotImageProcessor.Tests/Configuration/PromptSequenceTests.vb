#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " Imports "

Imports System
Imports System.Collections.Generic
Imports System.IO

Imports WebChatbotImageProcessor

Imports Xunit

#End Region

#Region " PromptSequenceTests "

''' <summary>Tests the ordered prompt configuration and independent per-step follow-up preferences.</summary>
Public NotInheritable Class PromptSequenceTests
    ''' <summary>Initializes a new instance of the <see cref="PromptSequenceTests"/> class.</summary>
    Public Sub New()
    End Sub

    <Fact>
    Public Sub LegacyPromptAndFollowUpBecomeFirstStep()
        Dim settings As AppSettings = AppSettings.Defaults(ChatProvider.ChatGPT)
        settings.Prompt = "Generate a landscape."
        settings.FollowUpDraftEnabled = True
        settings.FollowUpReattachImage = True
        settings.ManualFollowUpDraft = "Please clarify the lighting."
        Dim steps As List(Of PromptStep) = PromptSequenceSettings.ReadSteps(settings)
        Assert.Single(steps)
        Assert.Equal(settings.Prompt, steps(0).Prompt)
        Assert.True(steps(0).ReattachOriginalImage)
        Assert.True(steps(0).FollowUpDraftEnabled)
        Assert.True(steps(0).FollowUpReattachImage)
        Assert.Equal(settings.ManualFollowUpDraft, steps(0).ManualFollowUpDraft)
    End Sub

    <Theory>
    <InlineData(ChatProvider.ChatGPT)>
    <InlineData(ChatProvider.Gemini)>
    <InlineData(ChatProvider.Grok)>
    <InlineData(ChatProvider.MetaAI)>
    Public Sub SequenceRoundTripPreservesIndependentSteps(provider As ChatProvider)
        TestWorkspace.Run(Sub(root As String)
                              Dim filePath As String = Path.Combine(root, "settings.json")
                              Dim settings As AppSettings = AppSettings.Defaults(provider)
                              Dim original As New List(Of PromptStep) From {
                                  New PromptStep With {.Name = "Initial", .Prompt = "Generate a landscape.", .FollowUpDraftEnabled = True, .ManualFollowUpDraft = "Clarify the scenery.", .FollowUpReattachImage = True},
                                  New PromptStep With {.Name = "Edit", .Prompt = "Change the sky in the last generated image.", .ReattachOriginalImage = False},
                                  New PromptStep With {.Name = "Variation", .Prompt = "Change the original to watercolor.", .ReattachOriginalImage = True, .FollowUpDraftEnabled = True, .ManualFollowUpDraft = "Use a softer palette."}}
                              PromptSequenceSettings.WriteSteps(settings, original)
                              settings.DownloadIntermediateImages = False
                              original(0).Prompt = "Changed editor copy"
                              Assert.Equal("Generate a landscape.", settings.Prompt)
                              Assert.Equal("Generate a landscape.", settings.PromptSequence(0).Prompt)
                              Assert.True(settings.PromptSequence(0).ReattachOriginalImage)
                              JsonStore.Write(filePath, settings)
                              Dim loaded As AppSettings = JsonStore.ReadSettings(filePath, provider)
                              Dim steps As List(Of PromptStep) = PromptSequenceSettings.ReadSteps(loaded)
                              Assert.Equal(provider, loaded.Provider)
                              Assert.Equal(3, steps.Count)
                              Assert.Equal("Initial", steps(0).Name)
                              Assert.Equal("Edit", steps(1).Name)
                              Assert.Equal("Variation", steps(2).Name)
                              Assert.True(steps(0).FollowUpDraftEnabled)
                              Assert.True(steps(0).FollowUpReattachImage)
                              Assert.False(steps(1).ReattachOriginalImage)
                              Assert.False(steps(1).FollowUpDraftEnabled)
                              Assert.True(steps(2).ReattachOriginalImage)
                              Assert.True(steps(2).FollowUpDraftEnabled)
                              Assert.False(steps(2).FollowUpReattachImage)
                              Assert.Equal("Use a softer palette.", steps(2).ManualFollowUpDraft)
                              Assert.False(loaded.DownloadIntermediateImages)
                              steps(0).Prompt = "Unsaved change"
                              Assert.Equal("Generate a landscape.", loaded.PromptSequence(0).Prompt)
                          End Sub)
    End Sub

    <Fact>
    Public Sub SingleModePreservesInactiveStepsAndFirstFollowUp()
        Dim settings As AppSettings = AppSettings.Defaults(ChatProvider.ChatGPT)
        Dim steps As New List(Of PromptStep) From {
            New PromptStep With {.Prompt = "One", .FollowUpDraftEnabled = True, .ManualFollowUpDraft = "First follow-up"},
            New PromptStep With {.Name = "Second", .Prompt = "", .ManualFollowUpDraft = "Second follow-up"}}
        PromptSequenceSettings.WriteSteps(settings, steps)
        Assert.True(PromptSequenceSettings.IsSequentialEnabled(settings))
        settings.SequentialPromptingEnabled = False
        Dim active As List(Of PromptStep) = PromptSequenceSettings.ReadActiveSteps(settings)
        Assert.Single(active)
        Assert.Equal("First follow-up", active(0).ManualFollowUpDraft)
        PromptSequenceSettings.Validate(active, 1)
        Assert.Equal(2, settings.PromptSequence.Count)
        settings.SequentialPromptingEnabled = True
        active = PromptSequenceSettings.ReadActiveSteps(settings)
        Assert.Equal(2, active.Count)
        Assert.Equal("Second follow-up", active(1).ManualFollowUpDraft)
        Assert.Throws(Of InvalidOperationException)(Sub() PromptSequenceSettings.Validate(active, 2))
    End Sub

    <Fact>
    Public Sub FirstAttachmentIsEnforcedAfterReordering()
        Dim settings As AppSettings = AppSettings.Defaults(ChatProvider.Gemini)
        Dim steps As New List(Of PromptStep) From {
            New PromptStep With {.Prompt = "Second moved first", .ReattachOriginalImage = False},
            New PromptStep With {.Prompt = "First moved second", .ReattachOriginalImage = True}}
        PromptSequenceSettings.WriteSteps(settings, steps)
        Assert.True(settings.PromptSequence(0).ReattachOriginalImage)
        Assert.Equal("Second moved first", settings.Prompt)
        Assert.False(steps(0).ReattachOriginalImage)
    End Sub

    <Fact>
    Public Sub InvalidSequenceIsRejectedBeforeSubmission()
        Dim steps As New List(Of PromptStep) From {New PromptStep With {.Prompt = "One"}, New PromptStep With {.Prompt = "Two"}}
        PromptSequenceSettings.Validate(steps, 2)
        Assert.Throws(Of InvalidOperationException)(Sub() PromptSequenceSettings.Validate(steps, 1))
        steps(1).Prompt = " "
        Assert.Throws(Of InvalidOperationException)(Sub() PromptSequenceSettings.Validate(steps, 2))
        steps(1).Prompt = "Two"
        steps(1).FollowUpDraftEnabled = True
        PromptSequenceSettings.Validate(steps, 2)
    End Sub

    <Fact>
    Public Sub FollowUpEligibilityRemainsIndependentOfTheOtherSteps()
        Dim result As New GenerationResult With {.State = JobStatus.Rejected, .Detail = "Here is a description."}
        Assert.Equal("", result.FollowUpSkipReason(True, False, "Please provide an image of the landscape."))
        Assert.Equal("disabled.", result.FollowUpSkipReason(False, True, "Please provide an image of the landscape."))
        Assert.Equal("the follow-up prompt is empty.", result.FollowUpSkipReason(True, True, " "))
        result.Detail = "I cannot access that image."
        Assert.NotEmpty(result.FollowUpSkipReason(True, False, "Please provide an image of the landscape."))
        Assert.Equal("", result.FollowUpSkipReason(True, True, "Please provide an image of the landscape."))
        result.State = JobStatus.TemporaryError
        Assert.NotEmpty(result.FollowUpSkipReason(True, True, "Please provide an image of the landscape."))
    End Sub
End Class

#End Region
