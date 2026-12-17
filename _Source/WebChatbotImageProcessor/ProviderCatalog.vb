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

''' <summary>Identifies the implemented browser workflow, independently of the provider's identity.</summary>
Friend Enum ProviderWorkflow
    ''' <summary>Browser sign-in and selector recording only; no automated submissions.</summary>
    CalibrationOnly
    ''' <summary>Uses the existing Gemini workflow.</summary>
    Gemini
    ''' <summary>Uses the existing ChatGPT workflow.</summary>
    ChatGPT
    ''' <summary>Uses the shared direct image download workflow.</summary>
    DirectImage
End Enum

''' <summary>Defines the stable identity, local data and browser capabilities of a chatbot.</summary>
Friend NotInheritable Class ProviderDefinition
    ''' <summary>Gets the persisted provider identifier.</summary>
    Public ReadOnly Property Id As ChatProvider
    ''' <summary>Gets the user-facing provider name.</summary>
    Public ReadOnly Property DisplayName As String
    ''' <summary>Gets the browser entry URL.</summary>
    Public ReadOnly Property HomeUrl As String
    ''' <summary>Gets the stable provider data directory name.</summary>
    Public ReadOnly Property DirectoryName As String
    ''' <summary>Gets the embedded logo resource name.</summary>
    Public ReadOnly Property LogoResourceName As String
    ''' <summary>Gets the default generated-image directory name.</summary>
    Public ReadOnly Property OutputDirectoryName As String
    ''' <summary>Gets the workflow implemented for this provider.</summary>
    Public ReadOnly Property Workflow As ProviderWorkflow
    ''' <summary>Gets the DOM contract for the direct image workflow, when applicable.</summary>
    Public ReadOnly Property DirectImage As DirectImageProfile
    ''' <summary>Additional explicitly accepted HTTPS hosts, if any.</summary>
    Private ReadOnly _alternateHost As String

    ''' <summary>Initializes a new instance of the <see cref="ProviderDefinition"/> class.</summary>
    ''' <param name="id">The persisted provider identifier.</param>
    ''' <param name="displayName">The user-facing name.</param>
    ''' <param name="homeUrl">The browser entry URL.</param>
    ''' <param name="directoryName">The stable data directory name.</param>
    ''' <param name="outputDirectoryName">The default image output folder name.</param>
    ''' <param name="workflow">The implemented browser workflow.</param>
    ''' <param name="alternateHost">An optional exact alternate HTTPS host.</param>
    ''' <param name="directImage">The optional direct image DOM contract.</param>
    '''
    ''' <exception cref="ArgumentNullException"></exception>
    Public Sub New(id As ChatProvider, displayName As String, homeUrl As String, directoryName As String,
                   outputDirectoryName As String, workflow As ProviderWorkflow, Optional alternateHost As String = "", Optional directImage As DirectImageProfile = Nothing)
        If workflow = ProviderWorkflow.DirectImage AndAlso directImage Is Nothing Then Throw New ArgumentNullException(NameOf(directImage))
        Me.Id = id
        Me.DisplayName = displayName
        Me.HomeUrl = homeUrl
        Me.DirectoryName = directoryName
        Me.LogoResourceName = $"WCIP.Providers.{directoryName}.png"
        Me.OutputDirectoryName = outputDirectoryName
        Me.Workflow = workflow
        Me.DirectImage = directImage
        Me._alternateHost = alternateHost
    End Sub

    ''' <summary>Gets whether the provider has an implemented automatic queue workflow.</summary>
    Public ReadOnly Property SupportsQueue As Boolean
        Get
            Return Me.Workflow = ProviderWorkflow.Gemini OrElse Me.Workflow = ProviderWorkflow.ChatGPT OrElse Me.Workflow = ProviderWorkflow.DirectImage
        End Get
    End Property

    ''' <summary>Checks an explicitly registered HTTPS host without accepting arbitrary subdomains.</summary>
    ''' <param name="value">The URL to validate.</param>
    ''' <returns>True when the URL belongs to the provider.</returns>
    Public Function IsProviderUrl(value As String) As Boolean
        Dim uri As Uri = Nothing
        Return Uri.TryCreate(value, UriKind.Absolute, uri) AndAlso uri.Scheme = Uri.UriSchemeHttps AndAlso
            (String.Equals(uri.Host, New Uri(Me.HomeUrl).Host, StringComparison.OrdinalIgnoreCase) OrElse
             (Me._alternateHost.Length > 0 AndAlso String.Equals(uri.Host, Me._alternateHost, StringComparison.OrdinalIgnoreCase)))
    End Function

    ''' <summary>Reports why an unimplemented workflow cannot start automatic processing.</summary>
    Public ReadOnly Property CalibrationMessage As String
        Get
            Return $"{Me.DisplayName}: selector calibration only. Use Sign in, Open Chrome and Codegen. Automatic processing is not implemented yet."
        End Get
    End Property

    ''' <summary>Rejects automatic processing for providers without an implemented workflow.</summary>
    ''' <exception cref="InvalidOperationException">The provider is available only for selector calibration.</exception>
    Public Sub EnsureQueueSupported()
        If Not Me.SupportsQueue Then Throw New InvalidOperationException(Me.CalibrationMessage)
    End Sub

    ''' <summary>Applies only the selector migrations belonging to this provider's implemented workflow.</summary>
    ''' <param name="settings">The provider-local settings to upgrade.</param>
    ''' <returns>True if a stored selector was updated.</returns>
    Public Function UpgradeSelectors(settings As AppSettings) As Boolean
        Select Case Me.Workflow
            Case ProviderWorkflow.Gemini
                Return settings.UpgradeSelectors()
            Case ProviderWorkflow.ChatGPT
                Return settings.ApplyChatGPTSelectorDefaults()
            Case ProviderWorkflow.DirectImage
                Return Me.DirectImage.ApplyDefaults(settings)
            Case Else
                Return False
        End Select
    End Function
End Class

''' <summary>Registers all available chatbots in their UI order.</summary>
Friend Module ProviderCatalog
    ''' <summary>Gets the immutable ordered provider definitions.</summary>
    Public ReadOnly All As IReadOnlyList(Of ProviderDefinition) = Array.AsReadOnly(Of ProviderDefinition)(New ProviderDefinition() {
        New ProviderDefinition(ChatProvider.Gemini, "Gemini", AppSettings.GeminiUrl, "Gemini", "Generated AI Images", ProviderWorkflow.Gemini),
        New ProviderDefinition(ChatProvider.ChatGPT, "ChatGPT", "https://chatgpt.com/", "ChatGPT", "ChatGPT Generated Images", ProviderWorkflow.ChatGPT),
        New ProviderDefinition(ChatProvider.Grok, "Grok", "https://grok.com/", "Grok", "Grok Generated Images", ProviderWorkflow.DirectImage, directImage:=DirectImageProfile.Grok),
        New ProviderDefinition(ChatProvider.MetaAI, "Meta AI", "https://www.meta.ai/", "MetaAI", "Meta AI Generated Images", ProviderWorkflow.DirectImage, "meta.ai", DirectImageProfile.MetaAI)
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
