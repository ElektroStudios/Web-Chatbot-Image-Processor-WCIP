Imports System
Imports System.Collections.Generic
Imports System.IO

''' <summary>Migrates flat application data to provider-specific directories without replacing existing data.</summary>
Friend Module AppDataMigration
    ''' <summary>Describes a validated file or directory move in the application data migration plan.</summary>
    Private NotInheritable Class MigrationItem
        ''' <summary>Initializes a new instance of the <see cref="MigrationItem"/> class.</summary>
        ''' <param name="source">The original path.</param>
        ''' <param name="destination">The new path.</param>
        ''' <param name="isDirectory">Whether the item is a directory.</param>
        ''' <remarks>Initializes a planned file or directory move.</remarks>
        Public Sub New(source As String, destination As String, isDirectory As Boolean)
            Me.Source = source
            Me.Destination = destination
            Me.IsDirectory = isDirectory
        End Sub

        ''' <summary>Gets the original path.</summary>
        Public ReadOnly Property Source As String
        ''' <summary>Gets the new path.</summary>
        Public ReadOnly Property Destination As String
        ''' <summary>Gets whether the item is a directory.</summary>
        Public ReadOnly Property IsDirectory As Boolean
    End Class

    ''' <summary>Preflights all known legacy paths, then moves their contents into the current data directory.</summary>
    ''' <param name="localDirectory">The local application data directory.</param>
    ''' <remarks>Each move is independent. A subsequent launch can resume an interrupted migration. Unknown files are preserved.</remarks>
    ''' <exception cref="IOException">A migration conflict, invalid path type or failed move prevents migration.</exception>
    Public Sub Migrate(localDirectory As String)
        Dim root As String = Path.Combine(localDirectory, "WebChatbotImageProcessor")
        Dim gemini As String = Path.Combine(root, "Gemini")
        Dim chatGpt As String = Path.Combine(root, "ChatGPT")
        Dim oldRoots As String() = {
            Path.Combine(localDirectory, "GeminiWallpaperProcessor"),
            Path.Combine(localDirectory, "GeminiRemoteImageProcessor")
        }
        Dim items As New List(Of MigrationItem)()
        Dim destinations As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)

        ValidateDirectory(root)
        ValidateDirectory(gemini)
        ValidateDirectory(chatGpt)

        ' Include both historical application names and the flat layout used by fresh installations.
        For Each sourceRoot As String In New String() {root, oldRoots(0), oldRoots(1)}
            ValidateDirectory(sourceRoot)
            Plan(items, destinations, sourceRoot, "settings.json", gemini, "settings.json", False)
            Plan(items, destinations, sourceRoot, "history.json", gemini, "history.json", False)
            Plan(items, destinations, sourceRoot, "ChromeProfile", gemini, "ChromeProfile", True)
            Plan(items, destinations, sourceRoot, "chatgpt.settings.json", chatGpt, "settings.json", False)
            Plan(items, destinations, sourceRoot, "chatgpt.history.json", chatGpt, "history.json", False)
            Plan(items, destinations, sourceRoot, "ChatGPTChromeProfile", chatGpt, "ChromeProfile", True)
            Plan(items, destinations, sourceRoot, "settings.json.tmp", gemini, "settings.json.tmp", False)
            Plan(items, destinations, sourceRoot, "history.json.tmp", gemini, "history.json.tmp", False)
            Plan(items, destinations, sourceRoot, "chatgpt.settings.json.tmp", chatGpt, "settings.json.tmp", False)
            Plan(items, destinations, sourceRoot, "chatgpt.history.json.tmp", chatGpt, "history.json.tmp", False)
            If Not String.Equals(sourceRoot, root, StringComparison.OrdinalIgnoreCase) Then
                Plan(items, destinations, sourceRoot, "provider.json", root, "provider.json", False)
                Plan(items, destinations, sourceRoot, "provider.json.tmp", root, "provider.json.tmp", False)
                Plan(items, destinations, sourceRoot, "activity.log", root, "activity.log", False)
            End If
        Next

        Directory.CreateDirectory(root)
        Directory.CreateDirectory(gemini)
        Directory.CreateDirectory(chatGpt)
        For Each item As MigrationItem In items
            Try
                If item.IsDirectory Then
                    Directory.Move(item.Source, item.Destination)
                Else
                    File.Move(item.Source, item.Destination, False)
                End If
            Catch ex As IOException
                Throw New IOException($"Cannot move '{item.Source}' to '{item.Destination}'. Close the Chrome windows used by WCIP and try again. Previously moved items remain in their new locations.", ex)
            Catch ex As UnauthorizedAccessException
                Throw New IOException($"Cannot move '{item.Source}' to '{item.Destination}'. Check permissions and close the Chrome windows used by WCIP. Previously moved items remain in their new locations.", ex)
            End Try
        Next

        ' Never delete unknown legacy contents or recursively remove a profile.
        For Each oldRoot As String In oldRoots
            If Directory.Exists(oldRoot) Then
                Using entries As IEnumerator(Of String) = Directory.EnumerateFileSystemEntries(oldRoot).GetEnumerator()
                    If entries.MoveNext() Then Continue For
                End Using
                Directory.Delete(oldRoot, recursive:=False)
            End If
        Next
    End Sub

    ''' <summary>Adds an existing legacy item to the migration plan after checking its type and reserving a unique destination.</summary>
    ''' <param name="items">The migration plan to which the validated item is appended.</param>
    ''' <param name="destinations">The set of destination paths already reserved by this migration plan.</param>
    ''' <param name="sourceRoot">The directory containing the legacy item.</param>
    ''' <param name="sourceName">The legacy file or directory name relative to the source root.</param>
    ''' <param name="destinationRoot">The directory that will receive the migrated item.</param>
    ''' <param name="destinationName">The file or directory name at the new location.</param>
    ''' <param name="isDirectory">True if the expected entry is a directory; False if it must be a file.</param>
    '''
    ''' <exception cref="IOException">A destination already exists or multiple legacy entries map to the same destination.</exception>
    Private Sub Plan(items As List(Of MigrationItem), destinations As HashSet(Of String), sourceRoot As String, sourceName As String, destinationRoot As String, destinationName As String, isDirectory As Boolean)
        Dim source As String = Path.Combine(sourceRoot, sourceName)
        Dim destination As String = Path.Combine(destinationRoot, destinationName)
        Dim attributes As FileAttributes? = ReadAttributes(source)
        If Not attributes.HasValue Then Return
        ValidateAttributes(source, attributes.Value, isDirectory)
        If ReadAttributes(destination).HasValue OrElse Not destinations.Add(destination) Then
            Throw New IOException($"Migration conflict: '{source}' cannot be moved to '{destination}' because that destination already exists or another legacy item maps to it. Back up both locations and resolve the conflict before restarting WCIP. No migration moves have been performed.")
        End If
        items.Add(New MigrationItem(source, destination, isDirectory))
    End Sub

    ''' <summary>Checks that an existing directory is an ordinary directory rather than a file or reparse point.</summary>
    ''' <param name="directoryPath">The directory path to validate if it exists.</param>
    Private Sub ValidateDirectory(directoryPath As String)
        Dim attributes As FileAttributes? = ReadAttributes(directoryPath)
        If attributes.HasValue Then ValidateAttributes(directoryPath, attributes.Value, True)
    End Sub

    ''' <summary>Rejects unexpected file system entry types and reparse points before migration begins.</summary>
    ''' <param name="pathValue">The path of the file system entry being inspected.</param>
    ''' <param name="attributes">The file system attributes read for the entry.</param>
    ''' <param name="isDirectory">True if the expected entry is a directory; False if it must be a file.</param>
    '''
    ''' <exception cref="IOException">The entry is a reparse point or does not have the expected file or directory type.</exception>
    Private Sub ValidateAttributes(pathValue As String, attributes As FileAttributes, isDirectory As Boolean)
        If ((attributes And FileAttributes.Directory) = FileAttributes.Directory) <> isDirectory OrElse
           (attributes And FileAttributes.ReparsePoint) = FileAttributes.ReparsePoint Then
            Throw New IOException($"Unexpected file type or reparse point at '{pathValue}'. No migration moves have been performed.")
        End If
    End Sub

    ''' <summary>Reads the file system attributes without treating a missing path as an error.</summary>
    ''' <param name="pathValue">The path of the file system entry being inspected.</param>
    ''' <returns>The entry attributes, or Nothing if the entry does not exist.</returns>
    Private Function ReadAttributes(pathValue As String) As FileAttributes?
        ' FileSystemInfo reports missing paths with an invalid attribute value on Windows.
        ' Unlike File.Exists, Attributes also distinguishes unexpected entry types and
        ' propagates access failures instead of reporting them as missing files.
        Dim info As New FileInfo(pathValue)
        Dim attributes As FileAttributes = info.Attributes
        If attributes = CType(-1, FileAttributes) Then Return Nothing
        Return attributes
    End Function
End Module
