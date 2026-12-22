#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " Imports "

Imports System
Imports System.Collections.Generic
Imports System.IO
Imports System.Linq

#End Region

#Region " PromptSequenceSettings "

''' <summary>Maintains the ordered prompt configuration and its single-prompt compatibility fields.</summary>
Friend Module PromptSequenceSettings
    ''' <summary>Builds an independent editable sequence from current or legacy settings.</summary>
    ''' <param name="settings">The provider-local settings.</param>
    ''' <returns>The ordered steps, with the original mandatory on the first step.</returns>
    '''
    ''' <exception cref="InvalidDataException"></exception>
    Friend Function ReadSteps(settings As AppSettings) As List(Of PromptStep)
        Dim steps As New List(Of PromptStep)()
        If settings.PromptSequence IsNot Nothing Then
            For Each stepItem As PromptStep In settings.PromptSequence
                If stepItem Is Nothing Then Throw New InvalidDataException("Prompt sequence contains a null step.")
                steps.Add(stepItem.Copy())
            Next
        End If
        If steps.Count = 0 Then
            steps.Add(New PromptStep With {.Prompt = settings.Prompt, .ReattachOriginalImage = True,
                      .FollowUpDraftEnabled = settings.FollowUpDraftEnabled, .ManualFollowUpDraft = settings.ManualFollowUpDraft,
                      .FollowUpReattachImage = settings.FollowUpReattachImage})
        End If
        steps(0).ReattachOriginalImage = True
        Return steps
    End Function

    ''' <summary>Determines whether the stored sequence is enabled, preserving the previous behavior for legacy settings.</summary>
    ''' <param name="settings">The provider-local settings.</param>
    ''' <returns>True when sequential prompting is enabled.</returns>
    Friend Function IsSequentialEnabled(settings As AppSettings) As Boolean
        Return If(settings.SequentialPromptingEnabled, settings.PromptSequence IsNot Nothing AndAlso settings.PromptSequence.Count > 1)
    End Function

    ''' <summary>Reads only the prompts that will execute in the selected mode without changing the saved sequence.</summary>
    ''' <param name="settings">The provider-local settings.</param>
    ''' <returns>The active ordered steps, or just the first step in single-prompt mode.</returns>
    Friend Function ReadActiveSteps(settings As AppSettings) As List(Of PromptStep)
        Dim steps As List(Of PromptStep) = ReadSteps(settings)
        If Not IsSequentialEnabled(settings) AndAlso steps.Count > 1 Then steps.RemoveRange(1, steps.Count - 1)
        Return steps
    End Function

    ''' <summary>Stores an independent snapshot and mirrors the first step for legacy single-prompt processing.</summary>
    ''' <param name="settings">The provider-local settings to update.</param>
    ''' <param name="steps">The nonempty ordered sequence.</param>
    '''
    ''' <exception cref="ArgumentException"></exception>
    Friend Sub WriteSteps(settings As AppSettings, steps As IReadOnlyList(Of PromptStep))
        If steps.Count = 0 Then Throw New ArgumentException("At least one prompt is required.", NameOf(steps))
        settings.PromptSequence = steps.Select(Function(item As PromptStep) item.Copy()).ToList()
        Dim first As PromptStep = settings.PromptSequence(0)
        first.ReattachOriginalImage = True
        settings.Prompt = first.Prompt
        settings.FollowUpDraftEnabled = first.FollowUpDraftEnabled
        settings.ManualFollowUpDraft = first.ManualFollowUpDraft
        settings.FollowUpReattachImage = first.FollowUpReattachImage
    End Sub

    ''' <summary>Validates an entire sequence before any browser submission.</summary>
    ''' <param name="steps">The ordered request steps.</param>
    ''' <param name="maximumRequests">The normal request limit for one conversation.</param>
    '''
    ''' <exception cref="InvalidOperationException"></exception>
    Friend Sub Validate(steps As IReadOnlyList(Of PromptStep), maximumRequests As Integer)
        If steps.Count = 0 OrElse steps.Count > maximumRequests Then Throw New InvalidOperationException("The prompt sequence must fit within Image requests per conversation.")
        For index As Integer = 0 To steps.Count - 1
            Dim item As PromptStep = steps(index)
            If item Is Nothing OrElse String.IsNullOrWhiteSpace(item.Prompt) Then Throw New InvalidOperationException($"Prompt {index + 1} is empty.")
        Next
    End Sub
End Module

#End Region
