Imports System
Imports System.IO
Imports Microsoft.Win32

''' <summary>Locates an installed Chrome executable from configured paths and supported Windows installation locations.</summary>
Friend Module ChromeLocator
    ''' <summary>Finds Chrome from the configured path, standard locations or the registry; returns Nothing if not found.</summary>
    ''' <param name="configuredPath">The optional configured Chrome path.</param>
    ''' <returns>The absolute path of the Chrome executable, or Nothing if no usable installation is found.</returns>
    Public Function ResolveChrome(configuredPath As String) As String
        If Not String.IsNullOrWhiteSpace(configuredPath) Then
            Dim candidate As String = ResolveCandidate(configuredPath)
            If candidate IsNot Nothing Then Return candidate
        End If
        For Each folder As String In New String() {Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)}
            If String.IsNullOrWhiteSpace(folder) Then Continue For
            For Each relative As String In New String() {"Google\Chrome\Application\chrome.exe", "Google Chrome\GoogleChromePortable.exe", "GoogleChromePortable\GoogleChromePortable.exe"}
                Dim candidate As String = ResolveCandidate(Path.Combine(folder, relative))
                If candidate IsNot Nothing Then Return candidate
            Next
        Next
        For Each hive As RegistryKey In New RegistryKey() {Registry.CurrentUser, Registry.LocalMachine}
            Using key As RegistryKey = hive.OpenSubKey("SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\chrome.exe")
                Dim value As String = TryCast(key?.GetValue(Nothing), String)
                Dim candidate As String = ResolveCandidate(value)
                If candidate IsNot Nothing Then Return candidate
            End Using
        Next
        Return Nothing
    End Function

    ''' <summary>Resolves an optional executable or directory path; returns Nothing when no Chrome executable is found.</summary>
    ''' <param name="value">The optional candidate executable or directory path.</param>
    ''' <returns>The absolute path of the located Chrome executable, or Nothing when no candidate is usable.</returns>
    Public Function ResolveCandidate(value As String) As String
        ' A missing registry value or configuration is an ordinary lookup miss.
        Dim candidate As String = Nothing
        If Not String.IsNullOrWhiteSpace(value) Then candidate = ResolveNonemptyCandidate(value)
        Return candidate
    End Function

    ''' <summary>Validates a nonempty candidate Chrome executable path before returning it.</summary>
    ''' <param name="value">A nonempty candidate executable or directory path, possibly containing environment variables.</param>
    ''' <returns>The resolved executable path, or Nothing if the candidate is not usable.</returns>
    Private Function ResolveNonemptyCandidate(value As String) As String
        Dim fullPath As String = Environment.ExpandEnvironmentVariables(value.Trim().Trim(""""c))
        If File.Exists(fullPath) AndAlso String.Equals(Path.GetFileName(fullPath), "chrome.exe", StringComparison.OrdinalIgnoreCase) Then Return Path.GetFullPath(fullPath)
        Dim folder As String = If(Directory.Exists(fullPath), fullPath, Path.GetDirectoryName(fullPath))
        If String.IsNullOrWhiteSpace(folder) OrElse Not Directory.Exists(folder) Then Return Nothing
        For Each relative As String In New String() {"App\Chrome-bin\chrome.exe", "App\Chrome-bin64\chrome.exe", "App\Chrome-bin32\chrome.exe", "Application\chrome.exe", "chrome.exe"}
            Dim candidate As String = Path.Combine(folder, relative)
            If File.Exists(candidate) Then Return Path.GetFullPath(candidate)
        Next
        Return Nothing
    End Function
End Module
