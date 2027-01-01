#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " Imports "

Imports WebChatbotImageProcessor

Imports Xunit

#End Region

#Region " FraudPolicyRefusalTests "

''' <summary>Verifies that fraud-related image policy warnings are refusals rather than technical failures.</summary>
Public NotInheritable Class FraudPolicyRefusalTests

    ''' <summary>Initializes a new instance of the <see cref="FraudPolicyRefusalTests"/> class.</summary>
    Public Sub New()
    End Sub

    ''' <summary>Recognizes policy warnings even when the response suggests that the decision might be an error.</summary>
    ''' <param name="message">A representative English or Spanish policy warning.</param>
    <Theory>
    <InlineData("Lo sentimos, pero la imagen que hemos creado podría infringir nuestras normas de protección contra actividades fraudulentas o engañosas. Si crees que ha sido un error, vuelve a intentarlo o edita tu solicitud.")>
    <InlineData("Lo sentimos, pero la imagen generada puede incumplir nuestras directrices sobre actividades fraudulentas o engañosas. Si crees que es un error, inténtalo de nuevo.")>
    <InlineData("La imagen que hemos generado podría ir en contra de nuestras medidas de seguridad contra las actividades fraudulentas o engañosas. Si crees que se trata de un error, vuelve a intentarlo.")>
    <InlineData("Tu solicitud ha sido bloqueada por nuestras medidas de protección contra actividades engañosas o fraudulentas. Si crees que es un error, revisa la solicitud.")>
    <InlineData("We’re sorry, but the image we created may violate our guardrails concerning fraudulent or deceptive activities. If you think this was an error, please review your prompt.")>
    <InlineData("Your request was blocked by our guardrails concerning fraudulent or deceptive activities. If you believe this is an error, review the request.")>
    Public Sub FraudPolicyWarningsAreRefusals(message As String)
        Assert.True(ResponseClassifier.IsRefusal(message))
        Assert.False(ResponseClassifier.IsTemporaryError(message))
        Assert.False(ResponseClassifier.IsQuota(message))
    End Sub

    ''' <summary>Preserves ordinary fraud-related explanations and genuine technical error classifications.</summary>
    ''' <param name="message">A response without an image policy refusal.</param>
    ''' <param name="temporaryError">Whether the response is a technical failure.</param>
    <Theory>
    <InlineData("Esta imagen muestra ejemplos de actividades fraudulentas para un curso de prevención.", False)>
    <InlineData("Estas directrices ayudan a identificar actividades fraudulentas o engañosas.", False)>
    <InlineData("Esta imagen explica la violencia y las directrices relacionadas con actividades fraudulentas.", False)>
    <InlineData("This illustration shows fraudulent or deceptive activities for an awareness campaign.", False)>
    <InlineData("Our guardrails help identify fraudulent or deceptive activities.", False)>
    <InlineData("Error al generar una imagen educativa sobre actividades fraudulentas. Inténtalo de nuevo más tarde.", True)>
    <InlineData("An error occurred while creating an infographic about fraudulent activities. Try again later.", True)>
    <InlineData("Algo salió mal. Inténtalo de nuevo más tarde.", True)>
    <InlineData("", False)>
    Public Sub NonRefusalResponsesKeepTheirClassification(message As String, temporaryError As Boolean)
        Assert.False(ResponseClassifier.IsRefusal(message))
        Assert.Equal(temporaryError, ResponseClassifier.IsTemporaryError(message))
    End Sub

End Class

#End Region
