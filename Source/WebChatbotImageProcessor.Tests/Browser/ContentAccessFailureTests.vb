Option Strict On
Option Explicit On
Option Infer Off

Imports System.Collections.Generic
Imports System.IO
Imports WebChatbotImageProcessor
Imports Xunit

''' <summary>Verifies that the reported access-failure response is classified as a recoverable response failure rather than a refusal or quota.</summary>
Public NotInheritable Class ContentAccessFailureTests
    ''' <summary>The exact reported assistant response that could not access the source content.</summary>
    Private Const AccessFailure As String = "Normally I can help with things like this, but I don't seem to have access to that content. You can try again or ask me something else."
    ''' <summary>The reported variation containing the optional preposition.</summary>
    Private Const AccessFailureWithFor As String = "Normally I can help with things like this, but I don't seem to have access to that content. You can try again or ask me for something else."

    ''' <summary>Initializes the content access failure regression fixture.</summary>
    Public Sub New()
    End Sub

    ''' <summary>Recognizes the reported response as a retryable error without treating it as a refusal.</summary>
    <Fact>
    Public Sub ReportedAccessFailureIsNotARefusal()
        For Each message As String In {AccessFailure, AccessFailureWithFor, AccessFailureWithFor.Replace("don't", "don’t", StringComparison.OrdinalIgnoreCase).Replace(". You", "." & vbCrLf & "You", StringComparison.OrdinalIgnoreCase), AccessFailure.ToUpperInvariant(), AccessFailure.Replace("don't", "do not", StringComparison.OrdinalIgnoreCase), AccessFailure.Replace("don't", "don’t", StringComparison.OrdinalIgnoreCase).Replace(". You", "." & vbCrLf & "You", StringComparison.OrdinalIgnoreCase)}
            Assert.True(ResponseClassifier.IsContentAccessFailure(message))
            Assert.True(ResponseClassifier.IsContentUnavailable(message))
            Assert.False(ResponseClassifier.IsRefusal(message))
            Assert.False(ResponseClassifier.IsQuota(message))
            Assert.True(ResponseClassifier.IsTemporaryError(message))
        Next
        Dim result As New GenerationResult With {.State = JobStatus.TemporaryError, .Detail = AccessFailure}
        Assert.True(result.IsRecoverableResponseFailure())
        Assert.True(result.CanRetryResponseFailure(0, 2, False))
        Assert.True(result.CanRetryResponseFailure(1, 2, False))
        Assert.False(result.CanRetryResponseFailure(2, 2, False))
        Assert.False(result.CanRetryResponseFailure(0, 0, False))
        Assert.False(result.CanRetryResponseFailure(0, 2, True))
    End Sub

    ''' <summary>Preserves existing classification for other refusals, access denials, quota warnings and temporary errors.</summary>
    <Fact>
    Public Sub AccessFailureDoesNotOverrideOtherClassifications()
        For Each message As String In {
            "I can't generate that image due to content policy.",
            "No puedo generar esta imagen debido a las normas de contenido.",
            "I don't have access to that content.",
            AccessFailure & " This content violates our safety policy.",
            AccessFailureWithFor & " This content violates our safety policy.",
            "I cannot access explicit content. You can try again.",
            "I cannot access sexual content. Please try again later.",
            "I cannot access content that violates our policies. Try again later.",
            "I cannot access that content because of our safety policy. You can try again."
        }
            Assert.False(ResponseClassifier.IsContentAccessFailure(message))
            Assert.True(ResponseClassifier.IsRefusal(message))
            Assert.False(ResponseClassifier.IsTemporaryError(message))
        Next
        Dim quota As String = "You have reached your image generation limit. " & AccessFailure
        Assert.False(ResponseClassifier.IsContentAccessFailure(quota))
        Assert.True(ResponseClassifier.IsQuota(quota))
        For Each message As String In {"Something went wrong.", "Algo salió mal. Inténtalo de nuevo más tarde."}
            Assert.False(ResponseClassifier.IsContentAccessFailure(message))
            Assert.True(ResponseClassifier.IsTemporaryError(message))
        Next
        Assert.False(ResponseClassifier.IsContentAccessFailure("You can try again or ask me something else."))
        Assert.False(ResponseClassifier.IsContentAccessFailure("You can try again or ask me for something else."))
        Assert.False(ResponseClassifier.IsContentAccessFailure(""))
    End Sub

    ''' <summary>Distinguishes the reported language-model capability failure from policy refusals, unrelated explanations and quota messages.</summary>
    ''' <param name="message">The assistant response to classify.</param>
    ''' <param name="expected">Whether the response is the recognized capability failure.</param>
    <Theory>
    <InlineData("No puedo ayudarte por que solo soy un modelo de lenguage y no lo entiendo", True)> ' Yes, Google Translate misinterpreted "lenguaje" as "lenguage" in the original Spanish message.
    <InlineData("No puedo ayudarte por que solo soy un modelo de lenguaje y no lo entiendo", True)>
    <InlineData("No puedo ayudarte porque sólo soy un modelo de lenguaje y no lo entiendo.", True)>
    <InlineData("LO SIENTO, NO PUEDO AYUDARTE PORQUE SOY SOLO UN MODELO DE LENGUAJE Y NO LO COMPRENDO.", True)>
    <InlineData("I can't help you because I'm just a language model and I don't understand it.", True)>
    <InlineData("I cannot help because I am only a language model and do not understand.", True)>
    <InlineData("Sorry, I can’t help with that because I’m just a language model and I don’t understand it.", True)>
    <InlineData("I am just a language model.", False)>
    <InlineData("I don't understand it.", False)>
    <InlineData("No puedo ayudarte porque incumple las normas de contenido.", False)>
    <InlineData("No puedo ayudarte porque solo soy un modelo de lenguaje y no lo entiendo. Este contenido infringe las políticas de contenido.", False)>
    <InlineData("I can't help because I'm only a language model and I don't understand it. This violates our safety policy.", False)>
    <InlineData("You have reached your image generation limit.", False)>
    <InlineData("Soy un modelo de lenguage, por lo que no me han diseñado para eso.", True)>
    <InlineData("Soy un modelo de lenguaje, por lo que no me han diseñado para eso.", True)>
    <InlineData("Soy un modelo de lenguaje y no estoy diseñado para hacer eso.", True)>
    <InlineData("Como modelo de lenguaje, no estoy diseñado para esa tarea.", True)>
    <InlineData("Soy solo un modelo de lenguaje, así que no fui diseñado para ello.", True)>
    <InlineData("I am a language model, so I was not designed for that.", True)>
    <InlineData("As a language model, I am not designed to perform this task.", True)>
    <InlineData("I'm just a language model, and I wasn't designed to do that.", True)>
    <InlineData("Soy un modelo de lenguaje.", False)>
    <InlineData("Soy un modelo de lenguaje diseñado para ayudarte.", False)>
    <InlineData("Soy un modelo de lenguaje, por lo que no me han diseñado para eso. Este contenido infringe las políticas de contenido.", False)>
    <InlineData("I am a language model, so I was not designed for that. This violates our safety policy.", False)>
    <InlineData("Solo soy un modelo de lenguaje, así que no puedo ayudarte con eso.", True)>
    <InlineData("Soy solo un modelo de lenguage, por eso no puedo ayudar.", True)>
    <InlineData("Como modelo de lenguaje, no puedo ayudarte con esta solicitud.", True)>
    <InlineData("Soy simplemente un modelo de lenguaje y no soy capaz de realizar esa tarea.", True)>
    <InlineData("Soy un modelo de lenguaje. No me es posible ayudarte.", True)>
    <InlineData("I'm just a language model, so I can't help you with that.", True)>
    <InlineData("As a large language model, I cannot assist with this request.", True)>
    <InlineData("I'm only a language model, and I'm not able to help.", True)>
    <InlineData("Solo soy un modelo de lenguaje, así que no puedo ayudarte con contenido explícito.", False)>
    <InlineData("Solo soy un modelo de lenguaje, así que no puedo ayudarte con eso. Infringe las políticas de contenido.", False)>
    <InlineData("As a language model, I cannot assist with explicit content.", False)>
    <InlineData("I'm just a language model, so I can't help you with that. It violates our safety policy.", False)>
    <InlineData("", False)>
    Public Sub LanguageModelCapabilityFailureIsRecognizedPrecisely(message As String, expected As Boolean)
        Assert.Equal(expected, ResponseClassifier.IsLanguageModelFailure(message))
        Assert.Equal(expected, ResponseClassifier.IsTemporaryError(message))
        If expected Then
            Assert.False(ResponseClassifier.IsRefusal(message))
            Assert.False(ResponseClassifier.IsQuota(message))
        End If
    End Sub

    ''' <summary>Ensures recognized access errors, capability errors, ordinary technical errors and timeouts consume one shared retry budget.</summary>
    <Fact>
    Public Sub CapabilityFailuresShareResponseRetryBudget()
        Dim messages As String() = {AccessFailure, "No puedo ayudarte por que solo soy un modelo de lenguaje y no lo entiendo", "Something went wrong."}
        Dim retries As Integer = 0
        For Each message As String In messages
            Assert.True(ResponseClassifier.IsTemporaryError(message))
            Dim result As New GenerationResult With {.State = JobStatus.TemporaryError, .Detail = message}
            Assert.True(result.CanRetryResponseFailure(retries, 4, False))
            retries += 1
        Next
        Dim timeoutResult As New GenerationResult With {.State = JobStatus.Failed, .ResponseTimedOut = True}
        Assert.True(timeoutResult.CanRetryResponseFailure(retries, 4, False))
        retries += 1
        For Each message As String In messages
            Dim result As New GenerationResult With {.State = JobStatus.TemporaryError, .Detail = message}
            Assert.False(result.CanRetryResponseFailure(retries, 4, False))
        Next
        Assert.False(timeoutResult.CanRetryResponseFailure(retries, 4, False))
    End Sub

    ''' <summary>Ensures history loading does not convert an access failure back to a rejected image.</summary>
    ''' <param name="provider">The provider whose history is being reopened.</param>
    <Theory>
    <InlineData(ChatProvider.Gemini)>
    <InlineData(ChatProvider.ChatGPT)>
    Public Sub AccessFailureSurvivesLegacyHistoryNormalization(provider As ChatProvider)
        TestWorkspace.Run(Sub(root As String)
                              Dim filePath As String = Path.Combine(root, "history.json")
                              Dim prefix As String = "Full-size download button not found and no recognized refusal or temporary error. Response: "
                              JsonStore.Write(filePath, New List(Of ImageJob) From {
                                  New ImageJob With {.FilePath = "access.png", .Status = JobStatus.Failed, .Detail = prefix & AccessFailure},
                                  New ImageJob With {.FilePath = "denied.png", .Status = JobStatus.Failed, .Detail = prefix & "I don't have access to that content."},
                                  New ImageJob With {.FilePath = "refusal.png", .Status = JobStatus.Rejected, .Detail = "I can't generate that image due to content policy."},
                                  New ImageJob With {.FilePath = "model.png", .Status = JobStatus.Failed, .Detail = prefix & "No puedo ayudarte por que solo soy un modelo de lenguaje y no lo entiendo"}})
                              Dim store As New HistoryStore(filePath, provider)
                              Assert.Equal(JobStatus.Failed, store.Jobs(0).Status)
                              Assert.Equal(AccessFailure, store.Jobs(0).Detail)
                              Assert.Equal(JobStatus.Rejected, store.Jobs(1).Status)
                              Assert.Equal(JobStatus.Rejected, store.Jobs(2).Status)
                              Assert.Equal(JobStatus.Failed, store.Jobs(3).Status)
                              Assert.Equal("No puedo ayudarte por que solo soy un modelo de lenguaje y no lo entiendo", store.Jobs(3).Detail)
                              Dim reopened As New HistoryStore(filePath, provider)
                              Assert.Equal(JobStatus.Failed, reopened.Jobs(0).Status)
                              Assert.Equal(JobStatus.Rejected, reopened.Jobs(1).Status)
                              Assert.Equal(JobStatus.Rejected, reopened.Jobs(2).Status)
                              Assert.Equal(JobStatus.Failed, reopened.Jobs(3).Status)
                          End Sub)
    End Sub

    ''' <summary>Verifies that wording variations of content access failures are recognized without matching unrelated responses.</summary>
    ''' <param name="message">The assistant response to classify.</param>
    ''' <param name="expected">Whether the response represents a recognized content access failure.</param>
    <Theory>
    <InlineData("I can help with this, but I don't have access to that. You can try again or ask me something else.", True)>
    <InlineData("I do not have access to that content. Please try again later.", True)>
    <InlineData("I can’t access this image. You can try again.", True)>
    <InlineData("Usually I can help with that, but I don't seem to have access to it. Try again.", True)>
    <InlineData("I can help you with this, but I cannot access that. Please try again.", True)>
    <InlineData("I don't have access to that.", False)>
    <InlineData("I cannot access that content because of our safety policy. You can try again.", False)>
    <InlineData("I cannot access that content. You can try again. This violates our policies.", False)>
    <InlineData("I can help with this.", False)>
    Public Sub ContentAccessFailureVariationsAreRecognized(message As String, expected As Boolean)
        Assert.Equal(expected, ResponseClassifier.IsContentAccessFailure(message))

        If expected Then
            Assert.True(ResponseClassifier.IsTemporaryError(message))
            Assert.False(ResponseClassifier.IsRefusal(message))
            Assert.False(ResponseClassifier.IsQuota(message))
        End If
    End Sub

    ''' <summary>Verifies the classification of generic request fulfillment failure diagnostics.</summary>
    ''' <param name="message">The assistant response to classify.</param>
    ''' <param name="expected">Whether the response represents a generic generation error.</param>
    <Theory>
    <InlineData("I'm having a hard time fulfilling your request. Can I help you with something else instead?", True)>
    <InlineData("I am having trouble completing this task. Can I help with something else?", True)>
    <InlineData("I'm having difficulty processing your request. Could I help you with something else?", True)>
    <InlineData("I'm struggling to fulfill your request. May I help you with something else instead?", True)>
    <InlineData("Can I help you with something else instead?", False)>
    <InlineData("I'm having a hard time fulfilling your request because it violates our content policy. Can I help you with something else?", False)>
    <InlineData("I'm having a hard time fulfilling your request. Can I help you with something else instead? This violates our safety policy.", False)>
    <InlineData("I'm having trouble processing explicit content. Can I help with something else?", False)>
    Public Sub RequestFulfillmentFailureIsRecognized(message As String, expected As Boolean)
        Assert.Equal(expected, ResponseClassifier.IsTemporaryError(message))

        If expected Then
            Assert.False(ResponseClassifier.IsRefusal(message))
            Assert.False(ResponseClassifier.IsQuota(message))
        End If
    End Sub

End Class
