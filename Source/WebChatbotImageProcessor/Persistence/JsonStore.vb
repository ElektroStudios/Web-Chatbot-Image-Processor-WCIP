#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " Imports "

Imports System
Imports System.Collections.Concurrent
Imports System.IO
Imports System.Text.Json
Imports System.Text.Json.Serialization
Imports System.Text.Json.Serialization.Metadata

#End Region

#Region " JsonStore "

''' <summary>Provides shared JSON serialization and atomic file persistence for application settings and history.</summary>
Friend Module JsonStore
    ''' <summary>The shared JSON serialization options used for compatible application data reads and writes.</summary>
    Private ReadOnly Options As JsonSerializerOptions = CreateOptions()

    ''' <summary>The cached settings serializer options, with a separate defaults factory for each provider.</summary>
    Private ReadOnly ProviderOptions As New ConcurrentDictionary(Of ChatProvider, JsonSerializerOptions)()

    ''' <summary>Creates the JSON serializer configuration used by the application data store.</summary>
    ''' <returns>The configured JSON serializer options.</returns>
    Private Function CreateOptions() As JsonSerializerOptions
        Dim result As New JsonSerializerOptions With {.WriteIndented = True, .PropertyNameCaseInsensitive = True}
        result.Converters.Add(New JsonStringEnumConverter())
        Return result
    End Function

    ''' <summary>Loads a JSON value, returning the supplied fallback if the file does not exist.</summary>
    ''' <typeparam name="T">The serialized value type.</typeparam>
    ''' <param name="filePath">The path of the file.</param>
    ''' <param name="fallback">The value returned when the file is absent.</param>
    ''' <returns>The deserialized value, or the supplied fallback when the file does not exist.</returns>
    '''
    ''' <exception cref="InvalidDataException">The JSON file does not contain a valid non-null value of the expected type.</exception>
    Public Function Read(Of T As Class)(filePath As String, fallback As T) As T
        If Not File.Exists(filePath) Then Return fallback
        Dim result As T = JsonSerializer.Deserialize(Of T)(File.ReadAllText(filePath, New Text.UTF8Encoding(encoderShouldEmitUTF8Identifier:=False)), Options)
        If result Is Nothing Then Throw New InvalidDataException("Invalid JSON: " & filePath)
        Return result
    End Function

    ''' <summary>Creates reusable settings serializer options with the selected provider's defaults factory.</summary>
    ''' <param name="provider">The provider whose defaults initialize each new settings object.</param>
    ''' <returns>Serializer options dedicated to this provider.</returns>
    Private Function CreateProviderOptions(provider As ChatProvider) As JsonSerializerOptions
        Dim resolver As New DefaultJsonTypeInfoResolver()
        resolver.Modifiers.Add(Sub(info As JsonTypeInfo)
                                   If info.Type Is GetType(AppSettings) Then
                                       info.CreateObject = Function() AppSettings.Defaults(provider)
                                   End If
                               End Sub)
        Return New JsonSerializerOptions(Options) With {.TypeInfoResolver = resolver}
    End Function

    ''' <summary>Loads settings using the selected provider's defaults for properties absent from JSON.</summary>
    ''' <param name="filePath">The provider-local settings file path.</param>
    ''' <param name="provider">The provider owning the file.</param>
    ''' <returns>The loaded settings or fresh provider defaults if the file is absent.</returns>
    ''' <exception cref="InvalidDataException">The settings file contains a JSON null value.</exception>
    Public Function ReadSettings(filePath As String, provider As ChatProvider) As AppSettings
        If Not File.Exists(filePath) Then Return AppSettings.Defaults(provider)
        Dim settingsOptions As JsonSerializerOptions = ProviderOptions.GetOrAdd(provider, AddressOf CreateProviderOptions)
        Dim result As AppSettings = JsonSerializer.Deserialize(Of AppSettings)(File.ReadAllText(filePath, New Text.UTF8Encoding(encoderShouldEmitUTF8Identifier:=False)), settingsOptions)
        If result Is Nothing Then Throw New InvalidDataException("Invalid JSON: " & filePath)
        Return result
    End Function

    ''' <summary>Serializes a value through a temporary file before replacing the destination.</summary>
    ''' <typeparam name="T">The serialized value type.</typeparam>
    ''' <param name="filePath">The path of the file.</param>
    ''' <param name="value">The value to serialize.</param>
    Public Sub Write(Of T)(filePath As String, value As T)
        Directory.CreateDirectory(Path.GetDirectoryName(filePath))
        Dim temp As String = filePath & ".tmp"
        Using stream As New FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None)
            JsonSerializer.Serialize(stream, value, Options)
            stream.Flush(True)
        End Using
        File.Move(temp, filePath, True)
    End Sub
End Module

#End Region
