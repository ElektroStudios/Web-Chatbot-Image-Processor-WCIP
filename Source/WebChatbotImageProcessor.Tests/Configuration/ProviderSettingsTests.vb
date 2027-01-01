#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " Imports "

Imports System
Imports System.ComponentModel
Imports System.IO
Imports System.Text.Json

Imports WebChatbotImageProcessor

Imports Xunit

#End Region

#Region " ProviderSettingsTests "

''' <summary>Tests the common provider settings factory and provider-aware JSON loading without browser or form interaction.</summary>
Public NotInheritable Class ProviderSettingsTests
    ''' <summary>Initializes the provider settings regression fixture.</summary>
    Public Sub New()
    End Sub

    ''' <summary>Verifies missing properties inherit only the selected provider's defaults.</summary>
    ''' <param name="provider">The provider being loaded.</param>
    <Theory>
    <InlineData(ChatProvider.Gemini)>
    <InlineData(ChatProvider.ChatGPT)>
    <InlineData(ChatProvider.Grok)>
    <InlineData(ChatProvider.MetaAI)>
    Public Sub PartialJsonUsesSelectedProviderDefaults(provider As ChatProvider)
        TestWorkspace.Run(Sub(root As String)
                              Dim pathName As String = Path.Combine(root, "settings.json")
                              Dim defaults As AppSettings = AppSettings.Defaults(provider)
                              Dim fresh As AppSettings = JsonStore.ReadSettings(pathName, provider)
                              Assert.Equal(defaults.EditorSelector, fresh.EditorSelector)
                              File.WriteAllText(pathName, "{""editorselector"":""custom-editor"",""MaxWallpapersPerConversation"":7,""Provider"":""OtherProvider""}")
                              Dim loaded As AppSettings = JsonStore.ReadSettings(pathName, provider)
                              Assert.Equal(provider, loaded.Provider)
                              Assert.Equal("custom-editor", loaded.EditorSelector)
                              Assert.Equal(7, loaded.MaxImagesPerConversation)
                              Assert.Equal(1, loaded.MaxRejectsPerConversation)
                              Assert.False(loaded.RetryFailedJobsOnQueueStart)
                              Assert.Equal(defaults.OutputDirectory, loaded.OutputDirectory)
                              For Each prop As PropertyDescriptor In TypeDescriptor.GetProperties(defaults)
                                  If prop.Name.EndsWith("Selector", StringComparison.Ordinal) AndAlso Not String.Equals(prop.Name, NameOf(AppSettings.EditorSelector), StringComparison.Ordinal) Then
                                      Assert.Equal(DirectCast(prop.GetValue(defaults), String), DirectCast(prop.GetValue(loaded), String))
                                  End If
                              Next
                              loaded.NormalizeSelectors()
                              Assert.False(loaded.Definition.UpgradeSelectors(loaded))
                              Assert.Equal("custom-editor", loaded.EditorSelector)
                              loaded.MaxRejectsPerConversation = 3
                              loaded.RetryFailedJobsOnQueueStart = True
                              JsonStore.Write(pathName, loaded)
                              Dim reloaded As AppSettings = JsonStore.ReadSettings(pathName, provider)
                              Assert.Equal(provider, reloaded.Provider)
                              Assert.Equal("custom-editor", reloaded.EditorSelector)
                              Assert.Equal(7, reloaded.MaxImagesPerConversation)
                              Assert.Equal(3, reloaded.MaxRejectsPerConversation)
                              Assert.True(reloaded.RetryFailedJobsOnQueueStart)
                              Using document As JsonDocument = JsonDocument.Parse(File.ReadAllText(pathName))
                                  Dim ignored As JsonElement
                                  Assert.False(document.RootElement.TryGetProperty("Provider", ignored))
                                  Assert.True(document.RootElement.TryGetProperty("MaxWallpapersPerConversation", ignored))
                              End Using
                              reloaded.RestoreVisibleDefaults()
                              Assert.Equal(1, reloaded.MaxRejectsPerConversation)
                              Assert.False(reloaded.RetryFailedJobsOnQueueStart)
                              Assert.Equal(defaults.EditorSelector, reloaded.EditorSelector)
                          End Sub)
    End Sub

    ''' <summary>Preserves the previous migration behavior for explicitly unconfigured selectors.</summary>
    ''' <param name="provider">The provider whose migration policy is exercised.</param>
    ''' <param name="restores">Whether that provider historically restores explicitly unconfigured stock selectors.</param>
    <Theory>
    <InlineData(ChatProvider.Gemini, False)>
    <InlineData(ChatProvider.ChatGPT, True)>
    <InlineData(ChatProvider.Grok, True)>
    <InlineData(ChatProvider.MetaAI, True)>
    Public Sub ExplicitlyUnconfiguredSelectorsRetainMigrationPolicy(provider As ChatProvider, restores As Boolean)
        TestWorkspace.Run(Sub(root As String)
                              Dim pathName As String = Path.Combine(root, "settings.json")
                              File.WriteAllText(pathName, "{""SendSelector"":null,""DirectFileInputSelector"":""custom-file-input""}")
                              Dim loaded As AppSettings = JsonStore.ReadSettings(pathName, provider)
                              loaded.NormalizeSelectors()
                              Assert.Equal(restores, loaded.Definition.UpgradeSelectors(loaded))
                              Assert.Equal(If(restores, AppSettings.Defaults(provider).SendSelector, AppSettings.UnconfiguredSelector), loaded.SendSelector)
                              Assert.Equal("custom-file-input", loaded.DirectFileInputSelector)
                              Assert.False(loaded.Definition.UpgradeSelectors(loaded))
                          End Sub)
    End Sub

    ''' <summary>Checks disabled, below-limit and reached-limit rejection settings.</summary>
    ''' <param name="limit">The configured limit.</param>
    ''' <param name="rejectedImages">The number of finally rejected images.</param>
    ''' <param name="expected">Whether the next image needs a new conversation.</param>
    <Theory>
    <InlineData(0, 0, False)>
    <InlineData(0, 100, False)>
    <InlineData(1, 0, False)>
    <InlineData(1, 1, True)>
    <InlineData(3, 2, False)>
    <InlineData(3, 3, True)>
    <InlineData(3, 4, True)>
    <InlineData(100, 100, True)>
    Public Sub RejectionLimitUsesConfiguredThreshold(limit As Integer, rejectedImages As Integer, expected As Boolean)
        Dim settings As AppSettings = AppSettings.Defaults(ChatProvider.ChatGPT)
        settings.MaxRejectsPerConversation = limit
        settings.ValidateTiming()
        Assert.Equal(expected, settings.RejectionLimitReached(rejectedImages))
    End Sub

    ''' <summary>Rejects rejection limits outside the supported range.</summary>
    ''' <param name="limit">An invalid rejection limit.</param>
    <Theory>
    <InlineData(-1)>
    <InlineData(101)>
    Public Sub InvalidRejectionLimitsAreRejected(limit As Integer)
        Dim settings As AppSettings = AppSettings.Defaults(ChatProvider.ChatGPT)
        settings.MaxRejectsPerConversation = limit
        Assert.Throws(Of InvalidOperationException)(Sub() settings.ValidateTiming())
    End Sub

    ''' <summary>Rejects migration through the wrong provider definition.</summary>
    <Fact>
    Public Sub CannotApplyAnotherProvidersMigration()
        Dim settings As AppSettings = AppSettings.Defaults(ChatProvider.MetaAI)
        Dim editor As String = settings.EditorSelector
        Assert.Throws(Of ArgumentException)(Sub()
                                               Call ProviderCatalog.ForProvider(ChatProvider.Grok).UpgradeSelectors(settings)
                                           End Sub)
        Assert.Equal(editor, settings.EditorSelector)
    End Sub
End Class

#End Region
