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

''' <summary>Verifies provider registration, isolated settings and direct image workflows without launching the application.</summary>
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
    <InlineData(ChatProvider.MetaAI, "MetaAI", "https://www.meta.ai/")>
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

    ''' <summary>Verifies direct image provider defaults and preservation of custom selectors.</summary>
    ''' <param name="provider">The direct image provider.</param>
    <Theory>
    <InlineData(ChatProvider.Grok)>
    <InlineData(ChatProvider.MetaAI)>
    Public Sub DirectImageProvidersHaveIndependentSelectors(provider As ChatProvider)
        Dim settings As AppSettings = AppSettings.Defaults(provider)
        Assert.True(settings.Definition.SupportsQueue)
        Assert.Equal(ProviderWorkflow.DirectImage, settings.Definition.Workflow)
        settings.Definition.EnsureQueueSupported()
        For Each selector As String In {settings.EditorSelector, settings.AttachmentMenuSelector, settings.UploadActionSelector, settings.AttachmentPreviewSelector, settings.SendSelector, settings.UserTurnSelector, settings.ResponseSelector, settings.BusySelector, settings.CompletionSelector, settings.GeneratedImageSelector, settings.DownloadSelector, settings.NewChatSelector, settings.SidebarMenuSelector}
            Assert.True(AppSettings.SelectorConfigured(selector))
        Next
        Assert.False(AppSettings.SelectorConfigured(settings.ImageModeSelector))
        Assert.False(AppSettings.SelectorConfigured(settings.DirectFileInputSelector))
        Assert.False(AppSettings.SelectorConfigured(settings.DownloadDialogSelector))
        Dim editor As String = settings.EditorSelector
        settings.EditorSelector = "button[data-testid='custom-control']"
        settings.SendSelector = AppSettings.UnconfiguredSelector
        Assert.True(settings.Definition.UpgradeSelectors(settings))
        Assert.Equal("button[data-testid='custom-control']", settings.EditorSelector)
        Assert.True(AppSettings.SelectorConfigured(settings.SendSelector))
        Assert.False(settings.Definition.UpgradeSelectors(settings))
        settings.RestoreVisibleDefaults()
        Assert.Equal(editor, settings.EditorSelector)
    End Sub

    ''' <summary>Upgrades the old Meta AI blob-only preview selector without resetting custom settings or affecting Grok.</summary>
    <Fact>
    Public Sub MetaAttachmentPreviewMigrationPreservesCustomSelectors()
        Const legacy As String = "img[alt][src^='blob:']:not([data-message-item='true'] *):visible"
        Dim settings As AppSettings = AppSettings.Defaults(ChatProvider.MetaAI)
        Dim expected As String = settings.AttachmentPreviewSelector
        Assert.NotEqual(legacy, expected)
        settings.AttachmentPreviewSelector = legacy
        settings.MaxImagesPerConversation = 7
        Assert.True(settings.Definition.UpgradeSelectors(settings))
        Assert.Equal(expected, settings.AttachmentPreviewSelector)
        Assert.Equal(7, settings.MaxImagesPerConversation)
        Assert.False(settings.Definition.UpgradeSelectors(settings))
        Const custom As String = "img[data-testid='custom-preview']"
        settings.AttachmentPreviewSelector = custom
        Assert.False(settings.Definition.UpgradeSelectors(settings))
        Assert.Equal(custom, settings.AttachmentPreviewSelector)

        Dim grok As AppSettings = AppSettings.Defaults(ChatProvider.Grok)
        grok.AttachmentPreviewSelector = legacy
        Assert.False(grok.Definition.UpgradeSelectors(grok))
        Assert.Equal(legacy, grok.AttachmentPreviewSelector)
    End Sub

    ''' <summary>Verifies that reordered, replaced, duplicate or unmounted messages cannot be confused with the next response.</summary>
    <Fact>
    Public Sub DirectMessageIdentityChecksRejectAmbiguousSnapshots()
        Dim baseline As String() = {"a", "b"}
        Assert.True(ChatbotWebClient.DirectSequenceConsistent(baseline, {"a", "b"}))
        Assert.True(ChatbotWebClient.DirectSequenceConsistent(baseline, {"a", "b", "c"}))
        Assert.False(ChatbotWebClient.DirectSequenceConsistent(baseline, {"b", "a", "c"}))
        Assert.False(ChatbotWebClient.DirectSequenceConsistent(baseline, {"b", "c"}))
        Assert.False(ChatbotWebClient.DirectSequenceConsistent(baseline, {"a", "b", "b"}))
        Assert.False(ChatbotWebClient.DirectSequenceConsistent(baseline, {"a", "b", "c", "d"}))
        Assert.False(ChatbotWebClient.DirectSequenceConsistent(baseline, Nothing))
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
