Option Strict On
Option Explicit On
Option Infer Off

Imports System.Text.Json
Imports Xunit
Imports WebChatbotImageProcessor

''' <summary>Checks the provider-independent response timeout defaults and bounded retry decisions.</summary>
Public NotInheritable Class ResponseTimeoutTests
    ''' <summary>Initializes the response timeout regression fixture.</summary>
    Public Sub New()
    End Sub

    ''' <summary>Checks the five-minute default without overriding a previously saved custom timeout.</summary>
    ''' <param name="provider">The provider whose default settings are inspected.</param>
    <Theory>
    <InlineData(ChatProvider.Gemini)>
    <InlineData(ChatProvider.ChatGPT)>
    Public Sub DefaultsUseFiveMinutes(provider As ChatProvider)
        Dim settings As AppSettings = AppSettings.Defaults(provider)
        Assert.Equal(300, settings.ResponseTimeoutSeconds)
        settings.ValidateTiming()
        Dim legacy As AppSettings = JsonSerializer.Deserialize(Of AppSettings)("{}")
        Assert.Equal(300, legacy.ResponseTimeoutSeconds)
        settings.ResponseTimeoutSeconds = 600
        Dim restored As AppSettings = JsonSerializer.Deserialize(Of AppSettings)(JsonSerializer.Serialize(settings))
        Assert.Equal(600, restored.ResponseTimeoutSeconds)
    End Sub

    ''' <summary>Checks recovery classification and the common retry budget for response failures.</summary>
    ''' <param name="state">The classified generation state.</param>
    ''' <param name="timedOut">Whether the response monitor reached its deadline.</param>
    ''' <param name="retriesUsed">The number of retries already consumed by this image.</param>
    ''' <param name="maximumRetries">The configured shared retry limit.</param>
    ''' <param name="followUpUsed">Whether the optional rejection follow-up has already been attempted.</param>
    ''' <param name="recoverable">Whether the failure permits advancing the queue without a critical stop.</param>
    ''' <param name="expected">The expected retry decision.</param>
    <Theory>
    <InlineData(JobStatus.Failed, True, 0, 0, False, True, False)>
    <InlineData(JobStatus.Failed, True, 0, 2, False, True, True)>
    <InlineData(JobStatus.Failed, True, 1, 2, False, True, True)>
    <InlineData(JobStatus.Failed, True, 2, 2, False, True, False)>
    <InlineData(JobStatus.Failed, True, 99, 100, False, True, True)>
    <InlineData(JobStatus.Failed, True, 100, 100, False, True, False)>
    <InlineData(JobStatus.Failed, True, 0, 2, True, True, False)>
    <InlineData(JobStatus.Failed, False, 0, 2, False, False, False)>
    <InlineData(JobStatus.TemporaryError, False, 0, 0, False, True, False)>
    <InlineData(JobStatus.TemporaryError, False, 0, 2, False, True, True)>
    <InlineData(JobStatus.TemporaryError, False, 1, 2, False, True, True)>
    <InlineData(JobStatus.TemporaryError, False, 2, 2, False, True, False)>
    <InlineData(JobStatus.TemporaryError, False, 0, 2, True, True, False)>
    <InlineData(JobStatus.Rejected, False, 0, 2, False, False, False)>
    <InlineData(JobStatus.QuotaExceeded, False, 0, 2, False, False, False)>
    <InlineData(JobStatus.Completed, False, 0, 2, False, False, False)>
    Public Sub ResponseFailureRetryIsBounded(state As JobStatus, timedOut As Boolean, retriesUsed As Integer, maximumRetries As Integer, followUpUsed As Boolean, recoverable As Boolean, expected As Boolean)
        Dim result As New GenerationResult With {.State = state, .ResponseTimedOut = timedOut}
        Assert.Equal(recoverable, result.IsRecoverableResponseFailure())
        Assert.Equal(expected, result.CanRetryResponseFailure(retriesUsed, maximumRetries, followUpUsed))
        Assert.Equal(state, result.State)
    End Sub

    ''' <summary>Verifies that alternating temporary errors and timeouts consume the same budget rather than receiving separate allowances.</summary>
    ''' <param name="timeoutFirst">True to begin with a timeout; False to begin with a temporary error.</param>
    <Theory>
    <InlineData(True)>
    <InlineData(False)>
    Public Sub MixedFailuresShareRetryBudget(timeoutFirst As Boolean)
        Dim settings As New AppSettings()
        Dim timeoutResult As New GenerationResult With {.State = JobStatus.Failed, .ResponseTimedOut = True}
        Dim temporaryResult As New GenerationResult With {.State = JobStatus.TemporaryError}
        Dim firstFailure As GenerationResult = If(timeoutFirst, timeoutResult, temporaryResult)
        Dim secondFailure As GenerationResult = If(timeoutFirst, temporaryResult, timeoutResult)
        Dim retries As Integer = 0
        Assert.Equal(2, settings.MaxTemporaryRetries)
        Assert.True(firstFailure.CanRetryResponseFailure(retries, settings.MaxTemporaryRetries, False))
        retries += 1
        Assert.True(secondFailure.CanRetryResponseFailure(retries, settings.MaxTemporaryRetries, False))
        retries += 1
        Assert.False(firstFailure.CanRetryResponseFailure(retries, settings.MaxTemporaryRetries, False))
        Assert.False(secondFailure.CanRetryResponseFailure(retries, settings.MaxTemporaryRetries, False))
    End Sub
End Class
