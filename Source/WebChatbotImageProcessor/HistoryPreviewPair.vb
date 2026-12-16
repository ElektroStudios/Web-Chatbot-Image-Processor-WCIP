Option Strict On
Option Explicit On
Option Infer Off

Imports System

''' <summary>Owns the independently rendered original and AI-generated history previews until their bitmaps transfer to the viewport.</summary>
Friend NotInheritable Class HistoryPreviewPair
    Implements IDisposable

    ''' <summary>Initializes an empty pair that can independently own two preview frames.</summary>
    Public Sub New()
    End Sub

    ''' <summary>Gets or sets the fitted original preview, or Nothing when it could not be loaded.</summary>
    Friend Property Original As PreviewFrame
    ''' <summary>Gets or sets the fitted generated preview, or Nothing when it could not be loaded.</summary>
    Friend Property Generated As PreviewFrame
    ''' <summary>Gets or sets the actual original or archive path used to load the original preview.</summary>
    Friend Property OriginalPath As String = ""
    ''' <summary>Gets or sets the recorded download path used to load the generated preview.</summary>
    Friend Property GeneratedPath As String = ""

    ''' <summary>Disposes any bitmaps still owned by this pair; transferred bitmaps have already been cleared from their frames.</summary>
    Public Sub Dispose() Implements IDisposable.Dispose
        If Me.Original IsNot Nothing Then
            Me.Original.Bitmap?.Dispose()
            Me.Original.Bitmap = Nothing
        End If
        If Me.Generated IsNot Nothing Then
            Me.Generated.Bitmap?.Dispose()
            Me.Generated.Bitmap = Nothing
        End If
    End Sub
End Class
