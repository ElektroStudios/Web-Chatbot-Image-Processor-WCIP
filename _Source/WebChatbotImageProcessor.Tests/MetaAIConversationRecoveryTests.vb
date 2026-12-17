Option Strict On
Option Explicit On
Option Infer Off

Imports WebChatbotImageProcessor
Imports Xunit

''' <summary>Exercises the conversation identity and recovered message matching rules without opening a browser.</summary>
Public NotInheritable Class MetaAIConversationRecoveryTests
    Private Const FirstPath As String = "/prompt/11111111-1111-4111-8111-111111111111"
    Private Const SecondPath As String = "/prompt/22222222-2222-4222-8222-222222222222"
    Private Const ThirdPath As String = "/prompt/33333333-3333-4333-8333-333333333333"

    <Fact>
    Public Sub ConversationPathsAreCanonicalAndProviderLocal()
        Assert.Equal(FirstPath, ChatbotWebClient.MetaAIConversationPath(FirstPath))
        Assert.Equal(FirstPath, ChatbotWebClient.MetaAIConversationPath("https://meta.ai" & FirstPath & "?test=1"))
        Assert.Equal(FirstPath, ChatbotWebClient.MetaAIConversationPath("https://www.meta.ai" & FirstPath & "/"))
        Assert.Equal("", ChatbotWebClient.MetaAIConversationPath("https://meta.ai.example.com" & FirstPath))
        Assert.Equal("", ChatbotWebClient.MetaAIConversationPath("http://www.meta.ai" & FirstPath))
        Assert.Equal("", ChatbotWebClient.MetaAIConversationPath("https://www.meta.ai:444" & FirstPath))
        Assert.Equal("", ChatbotWebClient.MetaAIConversationPath("/prompt/not-a-guid"))
        Assert.Equal("", ChatbotWebClient.MetaAIConversationPath("/"))
    End Sub

    <Fact>
    Public Sub NewConversationDetectionIgnoresReorderingAndDuplicateLinks()
        Assert.Empty(ChatbotWebClient.NewMetaAIConversationPaths({FirstPath, SecondPath}, {SecondPath, FirstPath}))
        Assert.Equal(New String() {ThirdPath}, ChatbotWebClient.NewMetaAIConversationPaths({FirstPath, SecondPath}, {ThirdPath, FirstPath, "https://www.meta.ai" & ThirdPath, SecondPath}))
        Assert.Equal(2, ChatbotWebClient.NewMetaAIConversationPaths({FirstPath}, {ThirdPath, SecondPath, FirstPath}).Length)
        Assert.Empty(ChatbotWebClient.NewMetaAIConversationPaths(Nothing, {ThirdPath}))
    End Sub

    <Fact>
    Public Sub RecoveredMessageMustMatchFullPromptAndSingleOriginalAttachment()
        Const prompt As String = "First line" & vbLf & "Second line"
        Const fileName As String = "source.jpg"
        Assert.True(ChatbotWebClient.MetaAIRecoveredMessageMatches(prompt, fileName, {" First line  Second line ", fileName}))
        Assert.False(ChatbotWebClient.MetaAIRecoveredMessageMatches(prompt, fileName, {"First line", fileName}))
        Assert.False(ChatbotWebClient.MetaAIRecoveredMessageMatches(prompt, fileName, {"First line Second line", "other.jpg"}))
        Assert.False(ChatbotWebClient.MetaAIRecoveredMessageMatches(prompt, fileName, {"First line Second line"}))
        Assert.False(ChatbotWebClient.MetaAIRecoveredMessageMatches(prompt, fileName, {"First line Second line", fileName, fileName}))
        Assert.False(ChatbotWebClient.MetaAIRecoveredMessageMatches(prompt, fileName, Nothing))
    End Sub
End Class
