#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " Imports "

Imports System

Imports WebChatbotImageProcessor

Imports Xunit

#End Region

#Region " GrokArtifactSelectionTests "

''' <summary>Verifies selection of a uniquely identified workspace image artifact in Grok Expert responses.</summary>
Public NotInheritable Class GrokArtifactSelectionTests
    ''' <summary>Recognizes the explicit workspace result in the two-tile Expert diagnostic.</summary>
    <Fact>
    Public Sub UniqueWorkspaceImageArtifactIsSelected()
        Const label As String = "/workspace/artifacts/imagine_images/3281dae3-7b02-4610-a4d8-ecfc8d4d7d91.jpg"
        Assert.Equal(label, ChatbotWebClient.SelectGrokArtifactLabel({label}))
    End Sub

    ''' <summary>Rejects missing, duplicate, different or malformed workspace artifact labels.</summary>
    <Fact>
    Public Sub AmbiguousWorkspaceImageArtifactsAreRejected()
        Const label As String = "/workspace/artifacts/imagine_images/3281dae3-7b02-4610-a4d8-ecfc8d4d7d91.jpg"
        Const other As String = "/workspace/artifacts/imagine_images/00000000-0000-0000-0000-000000000001.jpg"
        Assert.Equal("", ChatbotWebClient.SelectGrokArtifactLabel(Nothing))
        Assert.Equal("", ChatbotWebClient.SelectGrokArtifactLabel(Array.Empty(Of String)()))
        Assert.Equal("", ChatbotWebClient.SelectGrokArtifactLabel({label, label}))
        Assert.Equal("", ChatbotWebClient.SelectGrokArtifactLabel({label, other}))
        Assert.Equal("", ChatbotWebClient.SelectGrokArtifactLabel({"/workspace/artifacts/imagine_images/invalid.jpg"}))
        Assert.Equal("", ChatbotWebClient.SelectGrokArtifactLabel({label & "?other"}))
        Assert.Equal("", ChatbotWebClient.SelectGrokArtifactLabel({"A photorealistic photograph"}))
    End Sub
End Class

#End Region
