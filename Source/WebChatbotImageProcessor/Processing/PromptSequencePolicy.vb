#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " Imports "

Imports System
Imports System.Globalization
Imports System.IO

#End Region

#Region " PromptSequencePolicy "

''' <summary>Defines sequence-specific download and technical retry decisions without browser or UI dependencies.</summary>
Friend Module PromptSequencePolicy
    ''' <summary>Determines whether an eligible generated stage should be downloaded.</summary>
    ''' <param name="autoDownload">Whether automatic downloading is enabled.</param>
    ''' <param name="intermediate">Whether intermediate results should be saved.</param>
    ''' <param name="index">The zero-based stage index.</param>
    ''' <param name="count">The number of stages.</param>
    ''' <returns>True when the generated result should be saved.</returns>
    Friend Function ShouldDownload(autoDownload As Boolean, intermediate As Boolean, index As Integer, count As Integer) As Boolean
        Return autoDownload AndAlso (intermediate OrElse index = count - 1)
    End Function

    ''' <summary>Allows a new conversation only for a confirmed first-step technical failure, never an ambiguous send or a follow-up.</summary>
    ''' <param name="index">The zero-based stage index.</param>
    ''' <param name="responseConfirmed">Whether the response has a confirmed locator.</param>
    ''' <param name="state">The classified browser outcome.</param>
    ''' <param name="budgetAvailable">Whether the existing technical retry policy permits another request.</param>
    ''' <returns>True if another first-step attempt may be made.</returns>
    Friend Function CanRetryConfirmedFailure(index As Integer, responseConfirmed As Boolean, state As JobStatus, budgetAvailable As Boolean) As Boolean
        Return index = 0 AndAlso state = JobStatus.TemporaryError AndAlso responseConfirmed AndAlso budgetAvailable
    End Function

    ''' <summary>Builds a naming hint with a stage suffix retained within the existing download base-name limit.</summary>
    ''' <param name="sourcePath">The original source filename.</param>
    ''' <param name="provider">The provider whose name the download helper appends.</param>
    ''' <param name="stepNumber">The one-based stage number.</param>
    ''' <returns>A filename used only to derive the generated output name.</returns>
    Friend Function DownloadName(sourcePath As String, provider As ChatProvider, stepNumber As Integer) As String
        Dim suffix As String = $"_P{stepNumber.ToString("00", CultureInfo.InvariantCulture)}"
        Dim baseName As String = Path.GetFileNameWithoutExtension(sourcePath)
        Dim maximum As Integer = 110 - suffix.Length - provider.ToString().Length - 1
        If baseName.Length > maximum Then baseName = baseName.Substring(0, maximum)
        Return $"{baseName}{suffix}{Path.GetExtension(sourcePath)}"
    End Function
End Module

#End Region
