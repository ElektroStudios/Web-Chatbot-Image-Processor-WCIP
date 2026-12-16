Option Strict On
Option Explicit On
Option Infer Off

Imports System
Imports System.IO

Imports WebChatbotImageProcessor

Imports Xunit

''' <summary>Regression coverage for optional Chrome lookup candidates.</summary>
Public NotInheritable Class ChromeLocatorTests

#Region " Constructors "

    ''' <summary>
    ''' Initializes a new instance of the <see cref="ChromeLocatorTests"/> class.
    ''' </summary>
    Public Sub New()
    End Sub

#End Region

    ''' <summary>A missing candidate is a lookup miss, not an invalid argument.</summary>
    ''' <param name="candidate">Optional configured or registry path.</param>
    <Theory>
    <InlineData("")>
    <InlineData(" ")>
    Public Sub MissingCandidateReturnsNothing(candidate As String)
        Xunit.Assert.Null(ChromeLocator.ResolveCandidate(candidate))
    End Sub

    ''' <summary>A missing registry value is accepted.</summary>
    <Fact>
    Public Sub NullCandidateReturnsNothing()
        Xunit.Assert.Null(ChromeLocator.ResolveCandidate(Nothing))
    End Sub

    ''' <summary>Resolves an existing Chrome executable in an isolated directory.</summary>
    <Fact>
    Public Sub ExistingCandidateIsResolved()
        TestWorkspace.Run(Sub(root As String)
                              Dim filePath As String = Path.Combine(root, "chrome.exe")
                              File.WriteAllText(filePath, "test executable path", New Text.UTF8Encoding(encoderShouldEmitUTF8Identifier:=False))
                              Xunit.Assert.Equal(filePath, ChromeLocator.ResolveCandidate(filePath))
                              Xunit.Assert.Equal(filePath, ChromeLocator.ResolveCandidate(root))
                          End Sub)
    End Sub
End Class
