#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " Imports "

Imports System
Imports System.Text.RegularExpressions

Imports WebChatbotImageProcessor

Imports Xunit

#End Region

#Region " ChatGPTChoiceGateTests "

''' <summary>Deterministic regression coverage for image preference acknowledgement and series settings.</summary>
Public NotInheritable Class ChatGPTChoiceGateTests

    ''' <summary>Initializes a new instance of the test class.</summary>
    Public Sub New()
        ' Tests have no shared browser or filesystem state.
    End Sub

    ''' <summary>Does not interfere with ordinary single-image responses.</summary>
    <Fact>
    Public Sub OrdinaryResponseDoesNotRequirePreference()
        Dim gate As New ChatGPTChoiceGate()
        Xunit.Assert.Equal(ChatGPTChoiceAction.Proceed, Observe(gate, 0, False, False, True))
        Xunit.Assert.Equal(0, gate.Attempts)
    End Sub

    ''' <summary>Requires a stable actionable preference and confirmed dismissal before downloading.</summary>
    <Fact>
    Public Sub WaitsForReadinessAndAcknowledgement()
        Dim gate As New ChatGPTChoiceGate()
        Xunit.Assert.Equal(ChatGPTChoiceAction.Wait, Observe(gate, 0, True, False, False))
        Xunit.Assert.Equal(ChatGPTChoiceAction.Wait, Observe(gate, 1000, True, True, False))
        Xunit.Assert.Equal(ChatGPTChoiceAction.Wait, Observe(gate, 1500, True, True, False))
        Xunit.Assert.Equal(ChatGPTChoiceAction.SelectFirst, Observe(gate, 2000, True, True, False))
        Xunit.Assert.Equal(ChatGPTChoiceAction.Wait, Observe(gate, 2500, True, True, True))
        Xunit.Assert.Equal(ChatGPTChoiceAction.Wait, Observe(gate, 3000, False, False, False))
        Xunit.Assert.Equal(ChatGPTChoiceAction.Proceed, Observe(gate, 3500, False, False, True))
        Xunit.Assert.Equal(1, gate.Attempts)
    End Sub

    ''' <summary>Allows only one retry following a fresh explicit error.</summary>
    <Fact>
    Public Sub RetriesOnlyOnceAfterFreshFailure()
        Dim gate As New ChatGPTChoiceGate()
        SubmitFirst(gate)
        Const failure As String = "No hemos podido procesar tu elección. Por favor, inténtalo de nuevo."
        Xunit.Assert.Equal(ChatGPTChoiceAction.Wait, Observe(gate, 1500, True, True, False, failure))
        Xunit.Assert.Equal(ChatGPTChoiceAction.Wait, Observe(gate, 2000, True, True, False, failure))
        Xunit.Assert.Equal(ChatGPTChoiceAction.SelectFirst, Observe(gate, 3000, True, True, False, failure))
        Xunit.Assert.Equal(ChatGPTChoiceAction.Wait, Observe(gate, 3500, True, True, False, ""))
        Xunit.Assert.Equal(ChatGPTChoiceAction.Wait, Observe(gate, 4000, True, True, False, failure))
        Xunit.Assert.Equal(ChatGPTChoiceAction.Failed, Observe(gate, 33000, True, True, False, failure))
        Xunit.Assert.Equal(2, gate.Attempts)
    End Sub

    ''' <summary>Does not repeat a preference when no explicit failure has been received.</summary>
    <Fact>
    Public Sub AmbiguousAcknowledgementTimesOutWithoutAnotherClick()
        Dim gate As New ChatGPTChoiceGate()
        SubmitFirst(gate)
        Xunit.Assert.Equal(ChatGPTChoiceAction.Wait, Observe(gate, 4000, True, True, False))
        Xunit.Assert.Equal(ChatGPTChoiceAction.Wait, Observe(gate, 10000, True, True, False))
        Xunit.Assert.Equal(ChatGPTChoiceAction.Failed, Observe(gate, 31000, True, True, False))
        Xunit.Assert.Equal(1, gate.Attempts)
    End Sub

    ''' <summary>Discards consecutive readiness observations after the DOM temporarily unmounts.</summary>
    <Fact>
    Public Sub ResponseReplacementResetsReadiness()
        Dim gate As New ChatGPTChoiceGate()
        Xunit.Assert.Equal(ChatGPTChoiceAction.Wait, Observe(gate, 0, True, True, False))
        Xunit.Assert.Equal(ChatGPTChoiceAction.Wait, Observe(gate, 500, True, True, False))
        gate.ResetReadiness()
        Xunit.Assert.Equal(ChatGPTChoiceAction.Wait, Observe(gate, 5000, True, True, False))
        Xunit.Assert.Equal(ChatGPTChoiceAction.Wait, Observe(gate, 5500, True, True, False))
        Xunit.Assert.Equal(ChatGPTChoiceAction.SelectFirst, Observe(gate, 6000, True, True, False))
    End Sub

    ''' <summary>Recognizes contextual failure notifications without matching generic success messages.</summary>
    ''' <param name="notice">Candidate notification.</param>
    ''' <param name="expected">Expected classification.</param>
    <Theory>
    <InlineData("No hemos podido procesar tu elección. Por favor, inténtalo de nuevo.", True)>
    <InlineData("No hemos podido procesar tu solicitud", True)>
    <InlineData("No se ha podido procesar la selección", True)>
    <InlineData("We couldn't process your choice. Please try again.", True)>
    <InlineData("Unable to process your request", True)>
    <InlineData("Your choice was saved.", False)>
    <InlineData("Choose image 1", False)>
    <InlineData("", False)>
    Public Sub ClassifiesPreferenceFailure(notice As String, expected As Boolean)
        Xunit.Assert.Equal(expected, ChatGPTChoiceGate.IsChoiceFailure(notice))
    End Sub

    ''' <summary>Recognizes series scope names without confusing the single-image option.</summary>
    ''' <param name="label">Candidate menu label.</param>
    ''' <param name="expected">Expected match result.</param>
    <Theory>
    <InlineData("imágenes de esta serie (todas)", True)>
    <InlineData("Todas las imágenes de esta serie", True)>
    <InlineData("2 imágenes de esta serie (todas)", True)>
    <InlineData("Descargar 2 imágenes de esta serie (todas)", True)>
    <InlineData("2 IMÁGENES DE ESTA SERIE (TODAS)", True)>
    <InlineData("2  imágenes de esta serie (todas) PNG", True)>
    <InlineData("2 imágenes de esta serie", True)>
    <InlineData("Download 2 images in this series (all)", True)>
    <InlineData("2 images in this series (all)", True)>
    <InlineData("2 images in this series", True)>
    <InlineData("imágenes de esta serie (una)", False)>
    <InlineData("images in this series (one)", False)>
    <InlineData("Images in this series (all)", True)>
    <InlineData("All images of the series", True)>
    <InlineData("This image", False)>
    <InlineData("Esta imagen", False)>
    <InlineData("All images in this conversation", False)>
    Public Sub MatchesSeriesScope(label As String, expected As Boolean)
        Dim settings As AppSettings = AppSettings.Defaults(ChatProvider.ChatGPT)
        Dim selector As String = settings.ImageSeriesScopeSelector
        Xunit.Assert.StartsWith("text=/", selector, StringComparison.OrdinalIgnoreCase)
        Xunit.Assert.EndsWith("/i", selector, StringComparison.OrdinalIgnoreCase)
        Dim pattern As String = selector.Substring(6, selector.Length - 8)
        Xunit.Assert.Equal(expected, Regex.IsMatch(label, pattern, RegexOptions.IgnoreCase Or RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1)))
    End Sub

    ''' <summary>Installs the new scope without overwriting existing custom selectors.</summary>
    <Fact>
    Public Sub UpgradesOnlyStockSelectors()
        Dim settings As AppSettings = AppSettings.Defaults(ChatProvider.ChatGPT)
        Dim expected As String = settings.DownloadSelector
        settings.DownloadSelector = "[data-testid='generated-image-gallery'] button[aria-label^='Compartir imagen generada' i], [data-testid='generated-image-gallery'] button[aria-label^='Share generated image' i]"
        settings.ImageSeriesScopeSelector = AppSettings.Defaults(ChatProvider.Gemini).ImageSeriesScopeSelector
        Xunit.Assert.True(settings.Definition.UpgradeSelectors(settings))
        Xunit.Assert.Equal(expected, settings.DownloadSelector)
        Xunit.Assert.True(AppSettings.SelectorConfigured(settings.ImageSeriesScopeSelector))
        Xunit.Assert.False(settings.Definition.UpgradeSelectors(settings))
        settings.ImageSeriesScopeSelector = "text=/^\s*(?:(?:Todas las |Las )?imágenes de esta serie(?:\s*\(todas\))?|(?:All )?images (?:in|of|from) (?:this|the) series(?:\s*\(all\))?)\s*$/i"
        Xunit.Assert.True(settings.Definition.UpgradeSelectors(settings))
        Xunit.Assert.Equal(AppSettings.ChatGPTDefaultSeriesScopeSelector, settings.ImageSeriesScopeSelector)
        Xunit.Assert.False(settings.Definition.UpgradeSelectors(settings))
        settings.ImageSeriesScopeSelector = "button[data-testid='custom-series']"
        settings.DownloadSelector = "button[data-testid='custom-share']"
        Xunit.Assert.False(settings.Definition.UpgradeSelectors(settings))
        Xunit.Assert.Equal("button[data-testid='custom-series']", settings.ImageSeriesScopeSelector)
        Xunit.Assert.Equal("button[data-testid='custom-share']", settings.DownloadSelector)
    End Sub

    ''' <summary>Supplies a deterministic observation to the choice gate with three required samples and a 30-second acknowledgement timeout.</summary>
    ''' <param name="gate">The image preference gate under test.</param>
    ''' <param name="elapsed">The elapsed time supplied to the choice gate, in milliseconds.</param>
    ''' <param name="panel">True if the image preference panel is visible in the simulated response.</param>
    ''' <param name="ready">True if the simulated preference panel is complete and actionable.</param>
    ''' <param name="shareReady">True if a share control is ready in the simulated completed response.</param>
    ''' <param name="notice">The notification text to supply to the preference gate.</param>
    ''' <returns>The action returned by the choice gate for the supplied observation.</returns>
    Private Shared Function Observe(gate As ChatGPTChoiceGate, elapsed As Long, panel As Boolean,
                                    ready As Boolean, shareReady As Boolean, Optional notice As String = "") As ChatGPTChoiceAction
        Return gate.Observe(elapsed, panel, ready, shareReady, notice, 3, 30000)
    End Function

    ''' <summary>Drives the choice gate through a stable ready interval and verifies that it requests the first preference.</summary>
    ''' <param name="gate">The image preference gate under test.</param>
    Private Shared Sub SubmitFirst(gate As ChatGPTChoiceGate)
        Xunit.Assert.Equal(ChatGPTChoiceAction.Wait, Observe(gate, 0, True, True, False))
        Xunit.Assert.Equal(ChatGPTChoiceAction.Wait, Observe(gate, 500, True, True, False))
        Xunit.Assert.Equal(ChatGPTChoiceAction.SelectFirst, Observe(gate, 1000, True, True, False))
    End Sub
End Class

#End Region
