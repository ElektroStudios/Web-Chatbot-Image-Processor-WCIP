#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " Imports "

Imports System
Imports Microsoft.Playwright

#End Region

#Region " GenerationResult "

''' <summary>Carries the classified generation outcome, diagnostic detail and locator of the associated assistant response.</summary>
Friend Class GenerationResult
    ''' <summary>Initializes a new instance of the <see cref="GenerationResult"/> class.</summary>
    ''' <remarks>Initializes an empty generation result.</remarks>
    Public Sub New()
    End Sub

    ''' <summary>Gets or sets the classified outcome of the generation.</summary>
    Public Property State As JobStatus
    ''' <summary>Gets or sets the diagnostic details of the outcome.</summary>
    Public Property Detail As String = ""
    ''' <summary>Gets or sets the locator for the identified assistant response.</summary>
    Public Property Response As ILocator
    ''' <summary>Indicates that response monitoring reached its deadline without identifying a definitive result.</summary>
    Public Property ResponseTimedOut As Boolean

    ''' <summary>Determines why an automatic follow-up is not eligible for this outcome.</summary>
    ''' <param name="settings">The active provider's follow-up preferences.</param>
    ''' <returns>The reason to skip the follow-up, or an empty string when eligible.</returns>
    Friend Function FollowUpSkipReason(settings As AppSettings) As String
        Return Me.FollowUpSkipReason(settings.FollowUpDraftEnabled, settings.FollowUpReattachImage, settings.ManualFollowUpDraft)
    End Function

    ''' <summary>Applies the same follow-up eligibility rules to a specific prompt step.</summary>
    ''' <param name="enabled">Whether the follow-up is enabled.</param>
    ''' <param name="reattach">Whether the follow-up includes the original.</param>
    ''' <param name="text">The configured follow-up text.</param>
    ''' <returns>The reason to skip, or an empty string when eligible.</returns>
    Friend Function FollowUpSkipReason(enabled As Boolean, reattach As Boolean, text As String) As String
        If Me.State <> JobStatus.Rejected Then Return "the result is not a rejection."
        If Not enabled Then Return "disabled."
        If String.IsNullOrWhiteSpace(text) Then Return "the follow-up prompt is empty."

        ' Skip the text-only follow-up when the chatbot cannot access the image (without access to the image, extra text cannot fix anything.)
        If Not reattach AndAlso ResponseClassifier.IsContentUnavailable(Me.Detail) Then
            Return "the chatbot cannot access the image and image reattachment is disabled."
        End If
        Return ""
    End Function

    ''' <summary>Identifies response failures that can be handled without stopping the queue.</summary>
    ''' <returns>True for a classified temporary chatbot error or an explicit response timeout; otherwise, False.</returns>
    Friend Function IsRecoverableResponseFailure() As Boolean
        Return Me.State = JobStatus.TemporaryError OrElse (Me.State = JobStatus.Failed AndAlso Me.ResponseTimedOut)
    End Function

    ''' <summary>Determines whether a recoverable response failure can consume another retry from the shared per-image budget.</summary>
    ''' <param name="retriesUsed">The number of retries already consumed by temporary errors and response timeouts for this image.</param>
    ''' <param name="maximumRetries">The configured maximum number of temporary error and timeout retries.</param>
    ''' <param name="followUpUsed">Whether the optional follow-up has already been attempted; the original request is not resubmitted after a refusal.</param>
    ''' <returns>True when the failure is recoverable, the shared retry budget has capacity and no follow-up has been attempted.</returns>
    Friend Function CanRetryResponseFailure(retriesUsed As Integer, maximumRetries As Integer, followUpUsed As Boolean) As Boolean
        Return Me.IsRecoverableResponseFailure() AndAlso retriesUsed < maximumRetries AndAlso Not followUpUsed
    End Function
End Class

#End Region
