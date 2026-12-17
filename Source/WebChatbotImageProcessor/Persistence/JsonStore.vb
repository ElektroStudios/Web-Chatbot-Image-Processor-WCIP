#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " Imports "

Imports System
Imports System.IO
Imports System.Text.Json
Imports System.Text.Json.Serialization

#End Region

#Region " JsonStore "

''' <summary>Provides shared JSON serialization and atomic file persistence for application settings and history.</summary>
Friend Module JsonStore
    ''' <summary>The shared JSON serialization options used for compatible application data reads and writes.</summary>
    Private ReadOnly Options As JsonSerializerOptions = CreateOptions()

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
