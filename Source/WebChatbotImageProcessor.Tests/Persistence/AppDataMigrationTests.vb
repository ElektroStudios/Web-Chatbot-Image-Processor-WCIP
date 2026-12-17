Option Strict On
Option Explicit On
Option Infer Off

Imports System
Imports System.IO
Imports System.Runtime.ExceptionServices
Imports WebChatbotImageProcessor
Imports Xunit

''' <summary>Regression coverage for provider-local data migration.</summary>
Public NotInheritable Class AppDataMigrationTests

#Region " Constructors "

    ''' <summary>
    ''' Initializes a new instance of the <see cref="AppDataMigrationTests"/> class.
    ''' </summary>
    Public Sub New()
    End Sub

#End Region

    ''' <summary>Creates both provider directories on a fresh installation.</summary>
    <Fact>
    Public Sub FreshInstallationCreatesProviderDirectories()
        TestWorkspace.Run(AddressOf Fresh)
    End Sub

    ''' <summary>Verifies that missing legacy paths do not raise first-chance I/O exceptions during startup.</summary>
    <Fact>
    Public Sub MissingLegacyPathsDoNotThrowFirstChanceExceptions()
        TestWorkspace.Run(AddressOf VerifyMissingLegacyPaths)
    End Sub

    ''' <summary>Observes first-chance exceptions on the migration thread during fresh and repeated startup.</summary>
    ''' <param name="local">The isolated local application data directory used by the migration fixture.</param>
    Private Shared Sub VerifyMissingLegacyPaths(local As String)
        Dim threadId As Integer = Environment.CurrentManagedThreadId
        Dim missingPathExceptions As Integer = 0
        Dim handler As EventHandler(Of FirstChanceExceptionEventArgs) =
            Sub(sender As Object, args As FirstChanceExceptionEventArgs)
                If Environment.CurrentManagedThreadId = threadId AndAlso
                   (TypeOf args.Exception Is FileNotFoundException OrElse TypeOf args.Exception Is DirectoryNotFoundException) Then
                    missingPathExceptions += 1
                End If
            End Sub
        AddHandler AppDomain.CurrentDomain.FirstChanceException, handler
        Try
            AppDataMigration.Migrate(local)
            AppDataMigration.Migrate(local)
        Finally
            RemoveHandler AppDomain.CurrentDomain.FirstChanceException, handler
        End Try
        Xunit.Assert.Equal(0, missingPathExceptions)
    End Sub

    ''' <summary>Migrates each historical application data layout without losing content.</summary>
    ''' <param name="oldName">Historical application directory name.</param>
    <Theory>
    <InlineData("GeminiWallpaperProcessor")>
    <InlineData("GeminiRemoteImageProcessor")>
    <InlineData("WebChatbotImageProcessor")>
    Public Sub MigratesLegacyLayout(oldName As String)
        TestWorkspace.Run(Sub(local As String) FullMigration(local, oldName))
    End Sub

    ''' <summary>Does not move any files when a destination already exists.</summary>
    <Fact>
    Public Sub ExistingDestinationConflictPreservesFiles()
        TestWorkspace.Run(AddressOf ExistingConflict)
    End Sub

    ''' <summary>Rejects conflicting legacy sources without changing either.</summary>
    <Fact>
    Public Sub DuplicateSourcesPreserveFiles()
        TestWorkspace.Run(AddressOf DuplicateSources)
    End Sub

    ''' <summary>Resumes an interrupted migration.</summary>
    <Fact>
    Public Sub ResumesPartialMigration()
        TestWorkspace.Run(AddressOf ResumeMigration)
    End Sub

    ''' <summary>Leaves unrelated legacy files untouched.</summary>
    <Fact>
    Public Sub PreservesUnknownData()
        TestWorkspace.Run(AddressOf UnknownData)
    End Sub

    ''' <summary>Rejects invalid destination directory types.</summary>
    <Fact>
    Public Sub RejectsInvalidDestinationDirectory()
        TestWorkspace.Run(AddressOf InvalidDirectory)
    End Sub

    ''' <summary>Builds the path of the current application data directory inside the test workspace.</summary>
    ''' <param name="local">The isolated local application data directory used by the migration fixture.</param>
    ''' <returns>The expected current data root.</returns>
    Private Shared Function Root(local As String) As String
        Return Path.Combine(local, "WebChatbotImageProcessor")
    End Function

    ''' <summary>Creates a fixture file with the supplied relative path and contents.</summary>
    ''' <param name="rootPath">The fixture directory containing the relative file path.</param>
    ''' <param name="relative">The relative path of the fixture file within its root directory.</param>
    ''' <param name="value">The text to write to the fixture file.</param>
    Private Shared Sub Write(rootPath As String, relative As String, value As String)
        Dim filePath As String = Path.Combine(rootPath, relative.Replace("/"c, Path.DirectorySeparatorChar))
        Directory.CreateDirectory(Path.GetDirectoryName(filePath))
        File.WriteAllText(filePath, value, New Text.UTF8Encoding(encoderShouldEmitUTF8Identifier:=False))
    End Sub

    ''' <summary>Asserts that the specified fixture contains the expected text.</summary>
    ''' <param name="rootPath">The fixture directory containing the relative file path.</param>
    ''' <param name="relative">The relative path of the fixture file within its root directory.</param>
    ''' <param name="expected">The expected text contents of the fixture file.</param>
    Private Shared Sub Expect(rootPath As String, relative As String, expected As String)
        Dim filePath As String = Path.Combine(rootPath, relative.Replace("/"c, Path.DirectorySeparatorChar))
        Xunit.Assert.True(File.Exists(filePath), "Missing: " & filePath)
        Xunit.Assert.True(File.ReadAllText(filePath, New Text.UTF8Encoding(encoderShouldEmitUTF8Identifier:=False)) = expected, "Content changed: " & filePath)
    End Sub

    ''' <summary>Verifies migration behavior for a fresh application data directory.</summary>
    ''' <param name="local">The isolated local application data directory used by the migration fixture.</param>
    Private Shared Sub Fresh(local As String)
        AppDataMigration.Migrate(local)
        Xunit.Assert.True(Directory.Exists(Path.Combine(Root(local), "Gemini")), "Missing Gemini directory")
        Xunit.Assert.True(Directory.Exists(Path.Combine(Root(local), "ChatGPT")), "Missing ChatGPT directory")
        AppDataMigration.Migrate(local)
    End Sub

    ''' <summary>Verifies that a complete legacy data layout is moved into the current provider-specific directories.</summary>
    ''' <param name="local">The isolated local application data directory used by the migration fixture.</param>
    ''' <param name="oldName">The historical application directory name used to construct the migration fixture.</param>
    Private Shared Sub FullMigration(local As String, oldName As String)
        Dim oldRoot As String = Path.Combine(local, oldName)
        Dim newRoot As String = Root(local)
        Dim sources As String() = {"settings.json", "history.json", "ChromeProfile/Default/Network/Cookies", "ChromeProfile/Local State", "chatgpt.settings.json", "chatgpt.history.json", "ChatGPTChromeProfile/Default/Extensions/example/manifest.json", "ChatGPTChromeProfile/Local State", "provider.json", "activity.log", "chatgpt.history.json.tmp"}
        Dim targets As String() = {"Gemini/settings.json", "Gemini/history.json", "Gemini/ChromeProfile/Default/Network/Cookies", "Gemini/ChromeProfile/Local State", "ChatGPT/settings.json", "ChatGPT/history.json", "ChatGPT/ChromeProfile/Default/Extensions/example/manifest.json", "ChatGPT/ChromeProfile/Local State", "provider.json", "activity.log", "ChatGPT/history.json.tmp"}
        For i As Integer = 0 To sources.Length - 1
            Write(oldRoot, sources(i), sources(i))
        Next
        AppDataMigration.Migrate(local)
        AppDataMigration.Migrate(local)
        For i As Integer = 0 To targets.Length - 1
            Expect(newRoot, targets(i), sources(i))
        Next
        If oldName <> "WebChatbotImageProcessor" Then
            Xunit.Assert.True(Not Directory.Exists(oldRoot), "Empty legacy root was not removed")
        Else
            Xunit.Assert.True(Not File.Exists(Path.Combine(oldRoot, "settings.json")), "Flat settings remain")
            Xunit.Assert.True(Not Directory.Exists(Path.Combine(oldRoot, "ChromeProfile")), "Flat profile remains")
        End If
    End Sub

    ''' <summary>Asserts that an ambiguous or occupied migration destination produces an I/O exception.</summary>
    ''' <param name="local">The isolated local application data directory used by the migration fixture.</param>
    Private Shared Sub ExpectConflict(local As String)
        Xunit.Assert.Throws(Of IOException)(Sub() AppDataMigration.Migrate(local))
    End Sub

    ''' <summary>Verifies that migration does not overwrite an existing destination.</summary>
    ''' <param name="local">The isolated local application data directory used by the migration fixture.</param>
    Private Shared Sub ExistingConflict(local As String)
        Dim oldRoot As String = Path.Combine(local, "GeminiWallpaperProcessor")
        Write(oldRoot, "settings.json", "old settings")
        Write(oldRoot, "history.json", "old history")
        Write(Root(local), "Gemini/history.json", "new history")
        ExpectConflict(local)
        Expect(oldRoot, "settings.json", "old settings")
        Expect(oldRoot, "history.json", "old history")
        Expect(Root(local), "Gemini/history.json", "new history")
        Xunit.Assert.True(Not File.Exists(Path.Combine(Root(local), "Gemini", "settings.json")), "A move happened before preflight finished")
    End Sub

    ''' <summary>Verifies that two legacy items mapping to the same destination are rejected.</summary>
    ''' <param name="local">The isolated local application data directory used by the migration fixture.</param>
    Private Shared Sub DuplicateSources(local As String)
        Dim first As String = Path.Combine(local, "GeminiWallpaperProcessor")
        Dim second As String = Path.Combine(local, "GeminiRemoteImageProcessor")
        Write(first, "settings.json", "first")
        Write(second, "settings.json", "second")
        ExpectConflict(local)
        Expect(first, "settings.json", "first")
        Expect(second, "settings.json", "second")
    End Sub

    ''' <summary>Verifies that migration can continue after some legacy items have already been moved.</summary>
    ''' <param name="local">The isolated local application data directory used by the migration fixture.</param>
    Private Shared Sub ResumeMigration(local As String)
        Dim oldRoot As String = Path.Combine(local, "GeminiWallpaperProcessor")
        Write(Root(local), "Gemini/settings.json", "already moved")
        Write(oldRoot, "history.json", "remaining")
        AppDataMigration.Migrate(local)
        Expect(Root(local), "Gemini/settings.json", "already moved")
        Expect(Root(local), "Gemini/history.json", "remaining")
        Xunit.Assert.True(Not Directory.Exists(oldRoot), "Old root remains")
    End Sub

    ''' <summary>Verifies that unrecognized files in the legacy directory survive migration.</summary>
    ''' <param name="local">The isolated local application data directory used by the migration fixture.</param>
    Private Shared Sub UnknownData(local As String)
        Dim oldRoot As String = Path.Combine(local, "GeminiWallpaperProcessor")
        Write(oldRoot, "notes.txt", "keep me")
        Write(oldRoot, "settings.json", "settings")
        AppDataMigration.Migrate(local)
        Expect(oldRoot, "notes.txt", "keep me")
        Expect(Root(local), "Gemini/settings.json", "settings")
    End Sub

    ''' <summary>Verifies that an invalid directory entry prevents migration.</summary>
    ''' <param name="local">The isolated local application data directory used by the migration fixture.</param>
    Private Shared Sub InvalidDirectory(local As String)
        Dim oldRoot As String = Path.Combine(local, "GeminiWallpaperProcessor")
        Write(oldRoot, "settings.json", "original")
        Write(Root(local), "Gemini", "not a directory")
        ExpectConflict(local)
        Expect(oldRoot, "settings.json", "original")
        Expect(Root(local), "Gemini", "not a directory")
    End Sub
End Class
