#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " Imports "

Imports System
Imports System.Text.RegularExpressions

#End Region

#Region " ChatGPTChoiceGate "

''' <summary>Possible outcomes of observing the image preference panel.</summary>
Friend Enum ChatGPTChoiceAction
    ''' <summary>Continue normal response monitoring.</summary>
    Proceed
    ''' <summary>Wait for the current response or preference acknowledgement.</summary>
    Wait
    ''' <summary>Submit the first image preference.</summary>
    SelectFirst
    ''' <summary>Stop because the preference could not be confirmed.</summary>
    Failed
End Enum

''' <summary>Tracks the preference panel independently of the response completion marker.</summary>
''' <remarks>Each instance is confined to a single identified assistant response. Elapsed times come from a monotonic clock.</remarks>
Friend NotInheritable Class ChatGPTChoiceGate
    ''' <summary>Minimum time for a complete and actionable choice to remain stable.</summary>
    Private Const MinimumReadyMilliseconds As Long = 1000
    ''' <summary>Minimum interval before retrying an explicitly rejected choice.</summary>
    Private Const MinimumRetryMilliseconds As Long = 2000
    ''' <summary>Whether the preference panel has been observed in this response.</summary>
    Private _observed As Boolean
    ''' <summary>Number of submitted or attempted preference clicks.</summary>
    Private _attempts As Integer
    ''' <summary>Elapsed time at the most recent preference attempt.</summary>
    Private _lastAttempt As Long
    ''' <summary>Beginning of the current uninterrupted ready interval.</summary>
    Private _readySince As Long = -1
    ''' <summary>Number of consecutive actionable observations.</summary>
    Private _readySamples As Integer
    ''' <summary>Notification text present immediately before the most recent click.</summary>
    Private _previousNotice As String = ""
    ''' <summary>Whether a new, explicit preference failure has been reported.</summary>
    Private _failureReported As Boolean

    ''' <summary>Initializes a new instance of the <see cref="ChatGPTChoiceGate"/> class.</summary>
    Friend Sub New()
        ' All monitoring state is initialized by the field declarations.
    End Sub

    ''' <summary>Gets whether the response has presented an image preference.</summary>
    Friend ReadOnly Property Observed As Boolean
        Get
            Return Me._observed
        End Get
    End Property

    ''' <summary>Gets the number of preference attempts.</summary>
    Friend ReadOnly Property Attempts As Integer
        Get
            Return Me._attempts
        End Get
    End Property

    ''' <summary>Determines whether a new notification explicitly reports a preference failure.</summary>
    ''' <param name="notice">Visible notification text.</param>
    ''' <returns>True for a recognized preference or request processing error; callers must correlate it with the pending preference.</returns>
    Friend Shared Function IsChoiceFailure(notice As String) As Boolean
        Return Not String.IsNullOrWhiteSpace(notice) AndAlso Regex.IsMatch(notice,
            "(?:no\s+(?:hemos\s+podido|se\s+ha\s+podido|pudimos|se\s+pudo)\s+procesar\s+(?:tu|la|su)\s+(?:elecci[oó]n|selecci[oó]n|preferencia|solicitud|petici[oó]n)|(?:could\s+not|couldn['’]t|can\s+not|cannot|can['’]t|unable\s+to|failed\s+to)\s+process\s+(?:your|the)\s+(?:choice|selection|preference|request))\b",
            RegexOptions.IgnoreCase Or RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(250))
    End Function

    ''' <summary>Resets consecutive ready observations after a change in the mounted response.</summary>
    Friend Sub ResetReadiness()
        Me._readySince = -1
        Me._readySamples = 0
    End Sub

    ''' <summary>Observes the panel and determines whether another action is safe.</summary>
    ''' <param name="elapsedMilliseconds">Monotonic elapsed time of the response monitor.</param>
    ''' <param name="panelVisible">Whether a preference control remains visible.</param>
    ''' <param name="canSelect">Whether the completed response has two visible images and one actionable first-choice control.</param>
    ''' <param name="shareReady">Whether the completed response has an identifiable share control.</param>
    ''' <param name="notice">Current visible notification text.</param>
    ''' <param name="requiredSamples">Required consecutive ready observations.</param>
    ''' <param name="acknowledgementMilliseconds">Maximum time to confirm a submitted preference.</param>
    ''' <returns>The action to take for this observation.</returns>
    Friend Function Observe(elapsedMilliseconds As Long, panelVisible As Boolean, canSelect As Boolean, shareReady As Boolean,
                            notice As String, requiredSamples As Integer, acknowledgementMilliseconds As Long) As ChatGPTChoiceAction
        Me._observed = Me._observed OrElse panelVisible
        If Not Me._observed Then Return ChatGPTChoiceAction.Proceed
        If Not panelVisible AndAlso shareReady Then Return ChatGPTChoiceAction.Proceed

        If panelVisible AndAlso Me._attempts > 0 AndAlso Not String.Equals(notice, Me._previousNotice, StringComparison.Ordinal) AndAlso IsChoiceFailure(notice) AndAlso Not IsChoiceFailure(Me._previousNotice) Then
            Me._failureReported = True
        End If
        ' A completed-turn marker by itself does not acknowledge the choice.
        If panelVisible AndAlso canSelect Then
            If Me._readySince < 0 Then Me._readySince = elapsedMilliseconds
            Me._readySamples += 1
        Else
            Me.ResetReadiness()
        End If
        Dim retryAllowed As Boolean = Me._attempts = 1 AndAlso Me._failureReported AndAlso elapsedMilliseconds - Me._lastAttempt >= MinimumRetryMilliseconds
        Dim stable As Boolean = Me._readySamples >= requiredSamples AndAlso Me._readySince >= 0 AndAlso elapsedMilliseconds - Me._readySince >= MinimumReadyMilliseconds
        If stable AndAlso (Me._attempts = 0 OrElse retryAllowed) Then
            Me._attempts += 1
            Me._lastAttempt = elapsedMilliseconds
            Me._previousNotice = notice
            Me._failureReported = False
            Me.ResetReadiness()
            Return ChatGPTChoiceAction.SelectFirst
        End If
        ' Do not repeat an ambiguous click just because the server is slow.
        If Me._attempts > 0 AndAlso elapsedMilliseconds - Me._lastAttempt >= acknowledgementMilliseconds Then Return ChatGPTChoiceAction.Failed
        Return ChatGPTChoiceAction.Wait
    End Function
End Class

#End Region
