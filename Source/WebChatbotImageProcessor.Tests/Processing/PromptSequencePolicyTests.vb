#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " Imports "

Imports System
Imports System.IO

Imports WebChatbotImageProcessor

Imports Xunit

#End Region

#Region " PromptSequencePolicyTests "

''' <summary>Tests sequence decisions without accessing a chatbot or starting a form.</summary>
Public NotInheritable Class PromptSequencePolicyTests
    ''' <summary>Initializes a new instance of the <see cref="PromptSequencePolicyTests"/> class.</summary>
    Public Sub New()
    End Sub

    <Theory>
    <InlineData(False, True, 0, False)>
    <InlineData(False, False, 2, False)>
    <InlineData(True, True, 0, True)>
    <InlineData(True, False, 0, False)>
    <InlineData(True, False, 1, False)>
    <InlineData(True, False, 2, True)>
    Public Sub DownloadPolicy(autoDownload As Boolean, intermediate As Boolean, index As Integer, expected As Boolean)
        Assert.Equal(expected, PromptSequencePolicy.ShouldDownload(autoDownload, intermediate, index, 3))
    End Sub

    <Theory>
    <InlineData(0, True, JobStatus.TemporaryError, True, True)>
    <InlineData(0, False, JobStatus.TemporaryError, True, False)>
    <InlineData(0, True, JobStatus.TemporaryError, False, False)>
    <InlineData(1, True, JobStatus.TemporaryError, True, False)>
    <InlineData(0, True, JobStatus.Failed, True, False)>
    <InlineData(0, True, JobStatus.Rejected, True, False)>
    <InlineData(0, True, JobStatus.QuotaExceeded, True, False)>
    Public Sub OnlyConfirmedFirstStepTechnicalErrorsCanRestart(index As Integer, confirmed As Boolean, state As JobStatus, budgetAvailable As Boolean, expected As Boolean)
        Assert.Equal(expected, PromptSequencePolicy.CanRetryConfirmedFailure(index, confirmed, state, budgetAvailable))
    End Sub

    <Fact>
    Public Sub OutputNameRetainsStageNumberForLongSourceNames()
        Assert.Equal("image_P02.jpg", PromptSequencePolicy.DownloadName("image.jpg", ChatProvider.ChatGPT, 2))
        Dim longName As String = New String("x"c, 160) & ".png"
        Dim hint As String = PromptSequencePolicy.DownloadName(longName, ChatProvider.ChatGPT, 100)
        Dim baseName As String = Path.GetFileNameWithoutExtension(hint)
        Assert.True(baseName.EndsWith("_P100", StringComparison.Ordinal))
        Assert.True(baseName.Length + 1 + ChatProvider.ChatGPT.ToString().Length <= 110)
    End Sub
End Class

#End Region
