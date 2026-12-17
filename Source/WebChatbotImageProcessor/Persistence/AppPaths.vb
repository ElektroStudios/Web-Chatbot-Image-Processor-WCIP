#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " Imports "

Imports System
Imports System.IO

#End Region

#Region " AppPaths "

''' <summary>Defines the application data root and provider-specific settings, history and profile locations.</summary>
Friend Module AppPaths
    ''' <summary>The persistent application data directory.</summary>
    Public ReadOnly Root As String = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WebChatbotImageProcessor")
    ''' <summary>The activity log file path.</summary>
    Public ReadOnly LogFile As String = Path.Combine(Root, "activity.log")
    ''' <summary>The persisted provider selection file path.</summary>
    Public ReadOnly ModeFile As String = Path.Combine(Root, "provider.json")

    ''' <summary>Resolves the dedicated local data directory for the selected provider.</summary>
    ''' <param name="provider">The chatbot provider whose settings, history or logo are required.</param>
    ''' <returns>The provider-specific application data directory path.</returns>
    '''
    ''' <exception cref="ArgumentOutOfRangeException">The supplied provider is not supported.</exception>
    Private Function ProviderDirectory(provider As ChatProvider) As String
        Return Path.Combine(Root, ProviderCatalog.ForProvider(provider).DirectoryName)
    End Function

    ''' <summary>Gets the settings file path for the specified provider.</summary>
    ''' <param name="provider">The selected chatbot provider.</param>
    ''' <returns>The absolute path of the provider's settings JSON file.</returns>
    Public Function SettingsFor(provider As ChatProvider) As String
        Return Path.Combine(ProviderDirectory(provider), "settings.json")
    End Function
    ''' <summary>Gets the processing history file path for the specified provider.</summary>
    ''' <param name="provider">The selected chatbot provider.</param>
    ''' <returns>The absolute path of the provider's history JSON file.</returns>
    Public Function HistoryFor(provider As ChatProvider) As String
        Return Path.Combine(ProviderDirectory(provider), "history.json")
    End Function
    ''' <summary>Gets the dedicated Chrome profile directory for the specified provider.</summary>
    ''' <param name="provider">The selected chatbot provider.</param>
    ''' <returns>The absolute path of the provider's Chrome user data directory.</returns>
    Public Function ProfileFor(provider As ChatProvider) As String
        Return Path.Combine(ProviderDirectory(provider), "ChromeProfile")
    End Function
End Module

#End Region
