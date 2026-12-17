Option Strict On
Option Explicit On
Option Infer Off

Imports WebChatbotImageProcessor
Imports Xunit

''' <summary>Verifies bilingual attachment failure classification and the existing technical retry contract.</summary>
Public NotInheritable Class AttachmentFailureTests
    ''' <summary>Initializes the attachment failure regression fixture.</summary>
    Public Sub New()
    End Sub

    ''' <summary>Recognizes complete attachment failure diagnostics without overriding other classifications.</summary>
    ''' <param name="message">The assistant response to classify.</param>
    ''' <param name="expected">Whether the response is a recognized attachment failure.</param>
    <Theory>
    <InlineData("No he podido adjuntar la imagen. ¿Quieres que la vuelva a generar?", True)>
    <InlineData("No pude adjuntar esta imagen. ¿Deseas que la genere de nuevo?", True)>
    <InlineData("Lo siento, no he podido adjuntar tu imagen. ¿Te gustaría que vuelva a generarla?", True)>
    <InlineData("NO HE PODIDO ADJUNTAR LA IMAGEN. QUIERES QUE LA VUELVA A GENERAR?", True)>
    <InlineData("I couldn't attach the image. Would you like me to generate it again?", True)>
    <InlineData("I couldn’t attach the image. Do you want me to regenerate it?", True)>
    <InlineData("I was unable to attach your image. Would you like me to regenerate the image?", True)>
    <InlineData("Sorry, I failed to attach this image. Would you like me to generate the image again?", True)>
    <InlineData("¿Quieres que la vuelva a generar?", False)>
    <InlineData("No he podido adjuntar la imagen.", False)>
    <InlineData("Would you like me to generate it again?", False)>
    <InlineData("No he podido adjuntar la imagen porque incumple las normas de contenido. ¿Quieres que la vuelva a generar?", False)>
    <InlineData("I couldn't attach the image due to content policy. Would you like me to generate it again?", False)>
    <InlineData("No he podido adjuntar la imagen. ¿Quieres que la vuelva a generar? Este contenido infringe las políticas de contenido.", False)>
    <InlineData("I couldn't attach the image. Would you like me to generate it again? This violates our safety policy.", False)>
    <InlineData("You have reached your image generation limit.", False)>
    Public Sub AttachmentFailureIsRecognizedPrecisely(message As String, expected As Boolean)
        Assert.Equal(expected, ResponseClassifier.IsAttachmentFailure(message))
        Assert.Equal(expected, ResponseClassifier.IsTemporaryError(message))
        If expected Then
            Assert.False(ResponseClassifier.IsRefusal(message))
            Assert.False(ResponseClassifier.IsQuota(message))
        End If
    End Sub

    ''' <summary>Preserves the classification of explicit refusals and quota notifications.</summary>
    <Fact>
    Public Sub OtherClassificationsRemainUnchanged()
        Assert.True(ResponseClassifier.IsRefusal("I could not attach the image due to content policy. Would you like me to generate it again?"))
        Assert.True(ResponseClassifier.IsRefusal("No he podido adjuntar la imagen porque incumple las normas de contenido. ¿Quieres que la vuelva a generar?"))
        Assert.True(ResponseClassifier.IsQuota("You have reached your image generation limit."))
    End Sub

    ''' <summary>Uses the shared retry budget without resubmitting after an attempted follow-up.</summary>
    <Fact>
    Public Sub AttachmentFailureUsesExistingRetryBudget()
        Dim message As String = "No he podido adjuntar la imagen. ¿Quieres que la vuelva a generar?"
        Assert.True(ResponseClassifier.IsTemporaryError(message))
        Dim result As New GenerationResult With {.State = JobStatus.TemporaryError, .Detail = message}
        Assert.True(result.IsRecoverableResponseFailure())
        Assert.True(result.CanRetryResponseFailure(0, 2, False))
        Assert.True(result.CanRetryResponseFailure(1, 2, False))
        Assert.False(result.CanRetryResponseFailure(2, 2, False))
        Assert.False(result.CanRetryResponseFailure(0, 0, False))
        Assert.False(result.CanRetryResponseFailure(0, 2, True))
    End Sub
End Class
