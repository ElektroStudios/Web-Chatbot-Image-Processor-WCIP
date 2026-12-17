#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " Imports "

Imports System
Imports System.Collections.Generic

#End Region

#Region " ProviderCatalog "

''' <summary>Registers all available chatbots in their UI order.</summary>
Friend Module ProviderCatalog
    ''' <summary>Gets the default provider for a fresh application session without a saved selection.</summary>
    Public Const DefaultProvider As ChatProvider = ChatProvider.ChatGPT
    ''' <summary>Gets the immutable ordered provider definitions.</summary>
    Public ReadOnly All As IReadOnlyList(Of ProviderDefinition) = Array.AsReadOnly(Of ProviderDefinition)(New ProviderDefinition() {
        New ProviderDefinition(ChatProvider.ChatGPT, "ChatGPT", "https://chatgpt.com/", "ChatGPT", "ChatGPT Generated Images", ProviderWorkflow.ChatGPT, AppSettings.CreateChatGPTSelectorSettings()),
        New ProviderDefinition(ChatProvider.Gemini, "Gemini", AppSettings.GeminiUrl, "Gemini", "Generated AI Images", ProviderWorkflow.Gemini, AppSettings.CreateGeminiSelectorSettings()),
        New ProviderDefinition(ChatProvider.Grok, "Grok", "https://grok.com/", "Grok", "Grok Generated Images", ProviderWorkflow.DirectImage, AppSettings.CreateGrokSelectorSettings(), directImage:=DirectImageProfile.Grok),
        New ProviderDefinition(ChatProvider.MetaAI, "Meta AI", "https://www.meta.ai/", "MetaAI", "Meta AI Generated Images", ProviderWorkflow.DirectImage, AppSettings.CreateMetaAISelectorSettings(), "meta.ai", DirectImageProfile.MetaAI)
    })

    ''' <summary>Resolves the registered definition for a persisted provider identifier.</summary>
    ''' <param name="provider">The provider identifier.</param>
    ''' <returns>The registered provider definition.</returns>
    ''' <exception cref="ArgumentOutOfRangeException">The provider is not registered.</exception>
    Public Function ForProvider(provider As ChatProvider) As ProviderDefinition
        For Each definition As ProviderDefinition In All
            If definition.Id = provider Then Return definition
        Next
        Throw New ArgumentOutOfRangeException(NameOf(provider))
    End Function
End Module

#End Region
