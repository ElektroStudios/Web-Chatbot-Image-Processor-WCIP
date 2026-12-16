#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " Imports "

Imports System
Imports System.ComponentModel
Imports System.Drawing
Imports System.IO
Imports System.Linq

Imports WebChatbotImageProcessor

Imports Xunit

#End Region

#Region " ProviderCatalogTests "

''' <summary>Verifies provider registration, isolated settings and calibration-only workflows without launching the application.</summary>
Public NotInheritable Class ProviderCatalogTests
    ''' <summary>Initializes a new instance of the <see cref="ProviderCatalogTests"/> class.</summary>
    Public Sub New()
    End Sub

    ''' <summary>Verifies that every persisted provider has exactly one registration and an embedded logo.</summary>
    <Fact>
    Public Sub EveryProviderHasAUniqueDefinitionAndLogo()
        Assert.Equal([Enum].GetValues(Of ChatProvider)().Length, ProviderCatalog.All.Count)
        Assert.Equal(ProviderCatalog.All.Count, ProviderCatalog.All.Select(Function(item As ProviderDefinition) item.Id).Distinct().Count())
        Assert.Equal(ProviderCatalog.All.Count, ProviderCatalog.All.Select(Function(item As ProviderDefinition) item.DirectoryName).Distinct(StringComparer.OrdinalIgnoreCase).Count())
        For Each definition As ProviderDefinition In ProviderCatalog.All
            Assert.Same(definition, ProviderCatalog.ForProvider(definition.Id))
            Using resource As Stream = GetType(AppSettings).Assembly.GetManifestResourceStream(definition.LogoResourceName)
                Assert.NotNull(resource)
                Using logo As New Bitmap(resource)
                    Assert.Equal(New Size(128, 128), logo.Size)
                    Assert.Equal(0, CInt(logo.GetPixel(0, 0).A))
                    Assert.Equal(0, CInt(logo.GetPixel(127, 127).A))
                    Assert.Equal(255, CInt(logo.GetPixel(64, 64).A))
                End Using
            End Using
        Next
    End Sub

    ''' <summary>Verifies stable per-provider paths and home URLs.</summary>
    ''' <param name="provider">The provider to check.</param>
    ''' <param name="folder">Its stable data directory name.</param>
    ''' <param name="home">Its home URL.</param>
    <Theory>
    <InlineData(ChatProvider.Gemini, "Gemini", "https://gemini.google.com/app")>
    <InlineData(ChatProvider.ChatGPT, "ChatGPT", "https://chatgpt.com/")>
    <InlineData(ChatProvider.Grok, "Grok", "https://grok.com/")>
    <InlineData(ChatProvider.MetaAI, "MetaAI", "https://meta.ai/")>
    Public Sub ProviderDataRemainsIsolated(provider As ChatProvider, folder As String, home As String)
        Dim settings As AppSettings = AppSettings.Defaults(provider)
        Assert.Equal(provider, settings.Provider)
        Assert.Equal(home, settings.HomeUrl)
        Assert.Equal(Path.Combine(AppPaths.Root, folder, "settings.json"), AppPaths.SettingsFor(provider))
        Assert.Equal(Path.Combine(AppPaths.Root, folder, "history.json"), AppPaths.HistoryFor(provider))
        Assert.Equal(Path.Combine(AppPaths.Root, folder, "ChromeProfile"), AppPaths.ProfileFor(provider))
        Assert.True(settings.IsProviderUrl(home))
        Assert.False(settings.IsProviderUrl("https://example.com/"))
        Assert.False(settings.IsProviderUrl("http://" & New Uri(home).Host & "/"))
        For Each other As ProviderDefinition In ProviderCatalog.All
            If other.Id <> provider Then Assert.False(settings.IsProviderUrl(other.HomeUrl))
        Next
    End Sub

    ''' <summary>Verifies that uncalibrated providers cannot inherit existing automation or lose user-entered selectors.</summary>
    ''' <param name="provider">The uncalibrated provider.</param>
    <Theory>
    <InlineData(ChatProvider.Grok)>
    <InlineData(ChatProvider.MetaAI)>
    Public Sub CalibrationProvidersDoNotInheritSelectors(provider As ChatProvider)
        Dim settings As AppSettings = AppSettings.Defaults(provider)
        Assert.False(settings.Definition.SupportsQueue)
        Assert.Throws(Of InvalidOperationException)(Sub() settings.Definition.EnsureQueueSupported())
        For Each prop As PropertyDescriptor In TypeDescriptor.GetProperties(settings)
            If prop.Name.EndsWith("Selector", StringComparison.Ordinal) AndAlso Not prop.IsReadOnly Then
                Assert.Equal(AppSettings.UnconfiguredSelector, DirectCast(prop.GetValue(settings), String))
            End If
        Next
        settings.EditorSelector = "button[data-testid='custom-control']"
        Assert.False(settings.Definition.UpgradeSelectors(settings))
        Assert.Equal("button[data-testid='custom-control']", settings.EditorSelector)
        settings.RestoreVisibleDefaults()
        Assert.Equal(AppSettings.UnconfiguredSelector, settings.EditorSelector)
    End Sub

    ''' <summary>Verifies that the existing workflows remain enabled and keep their original defaults.</summary>
    <Fact>
    Public Sub ExistingProvidersRemainAvailable()
        Dim gemini As AppSettings = AppSettings.Defaults(ChatProvider.Gemini)
        Dim chatGpt As AppSettings = AppSettings.Defaults(ChatProvider.ChatGPT)
        Assert.True(gemini.Definition.SupportsQueue)
        Assert.True(chatGpt.Definition.SupportsQueue)
        gemini.Definition.EnsureQueueSupported()
        chatGpt.Definition.EnsureQueueSupported()
        Assert.Equal(New AppSettings().EditorSelector, gemini.EditorSelector)
        Assert.True(AppSettings.SelectorConfigured(chatGpt.EditorSelector))
        Assert.NotEqual(gemini.EditorSelector, chatGpt.EditorSelector)
        Assert.True(AppSettings.Defaults(ChatProvider.MetaAI).IsProviderUrl("https://www.meta.ai/"))
        Assert.False(AppSettings.Defaults(ChatProvider.MetaAI).IsProviderUrl("https://meta.ai.example.com/"))
    End Sub
End Class

#End Region
