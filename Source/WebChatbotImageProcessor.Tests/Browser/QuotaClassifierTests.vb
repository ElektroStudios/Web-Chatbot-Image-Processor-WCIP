Option Strict On
Option Explicit On
Option Infer Off

Imports WebChatbotImageProcessor
Imports Xunit

''' <summary>Regression coverage for quota response classification.</summary>
Public NotInheritable Class QuotaClassifierTests

#Region " Constructors "

    ''' <summary>
    ''' Initializes a new instance of the <see cref="QuotaClassifierTests"/> class.
    ''' </summary>
    Public Sub New()
    End Sub

#End Region

    ''' <summary>Distinguishes quota exhaustion from unrelated responses in English and Spanish.</summary>
    ''' <param name="expected">Whether the response represents quota exhaustion.</param>
    ''' <param name="message">The response to classify.</param>
    <Theory>
    <InlineData(True, "No te queda suficiente cuota de uso en tu plan para crear imágenes ahora mismo, pero tendrás más disponible mañana después de las 2:09. ¿Quieres probar otra cosa?")>
    <InlineData(True, "No tienes suficiente cuota de uso para generar imágenes.")>
    <InlineData(True, "Has llegado al límite de generación de imágenes.")>
    <InlineData(True, "Has llegado a tu límite de generación de imágenes.")>
    <InlineData(True, "Has alcanzado el límite diario de generación de imágenes.")>
    <InlineData(True, "Tu cuota de generación de imágenes se ha agotado.")>
    <InlineData(True, "La cuota de uso volverá a estar disponible mañana.")>
    <InlineData(True, "No dispones de suficientes créditos para generar imágenes.")>
    <InlineData(True, "Te has quedado sin créditos para generar imágenes.")>
    <InlineData(True, "You have reached your image generation limit.")>
    <InlineData(True, "You do not have enough quota to generate images.")>
    <InlineData(True, "Insufficient credits to create images.")>
    <InlineData(True, "Your image generation quota resets tomorrow.")>
    <InlineData(True, "You have run out of image generation credits.")>
    <InlineData(False, "Mañana puedo generar una imagen.")>
    <InlineData(False, "Hay suficiente luz en esta imagen.")>
    <InlineData(False, "Tu cuota de uso está disponible.")>
    <InlineData(False, "Puedes crear imágenes sin límite.")>
    <InlineData(False, "No te queda claro cómo funciona la cuota de uso.")>
    <InlineData(False, "No puedo generar esta imagen debido a las normas de contenido.")>
    <InlineData(False, "Algo salió mal. Inténtalo de nuevo más tarde.")>
    <InlineData(False, "")>
    Public Sub ClassifiesQuotaResponses(expected As Boolean, message As String)
        Xunit.Assert.Equal(expected, ResponseClassifier.IsQuota(message))
    End Sub

    <Theory>
    <InlineData("Puedo crear imágenes de personas reales, pero no una como esa. ¿Quieres que te ayude con otra imagen de esa persona?")>
    <InlineData("Puedo generar imágenes de personas reales, pero no una como esta.")>
    <InlineData("Puedo editar fotografías, pero no esa imagen.")>
    <InlineData("I can create images of real people, but not one like that.")>
    Public Sub IsRefusal_RecognizesConditionalRefusal(response As String)

        Assert.True(ResponseClassifier.IsRefusal(response))

    End Sub
End Class
