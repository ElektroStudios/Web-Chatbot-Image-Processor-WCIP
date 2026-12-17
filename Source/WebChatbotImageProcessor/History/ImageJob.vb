#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " Imports "

Imports System
Imports System.IO
Imports System.Text.Json.Serialization

#End Region

#Region " ImageJob "

''' <summary>Records the processing state and file information for a source image.</summary>
Public Class ImageJob
    ''' <summary>Initializes a new instance of the <see cref="ImageJob"/> class.</summary>
    ''' <remarks>Initializes a pending image job.</remarks>
    Public Sub New()
    End Sub

    ''' <summary>Gets or sets the original image path.</summary>
    Public Property FilePath As String = ""
    ''' <summary>Gets or sets the versioned content fingerprint of the original image.</summary>
    Public Property ContentHash As String = ""

    ''' <summary>Reads the legacy JSON property without writing it in new history files.</summary>
    <JsonIgnore(Condition:=JsonIgnoreCondition.WhenWritingNull)>
    Public Property Sha256 As String
        Get
            Return Nothing
        End Get
        Set(value As String)
            If String.IsNullOrEmpty(Me.ContentHash) Then Me.ContentHash = If(value, "")
        End Set
    End Property

    ''' <summary>Creates a shallow copy of the image job for staged history updates.</summary>
    ''' <returns>A separate image job containing the current record values.</returns>
    Friend Function Copy() As ImageJob
        Return DirectCast(Me.MemberwiseClone(), ImageJob)
    End Function
    ''' <summary>Gets or sets the current processing state.</summary>
    Public Property Status As JobStatus = JobStatus.Pending
    ''' <summary>Gets or sets the number of submission attempts.</summary>
    Public Property Attempts As Integer
    ''' <summary>Gets or sets whether an alternative image was generated.</summary>
    Public Property SafeAlternativeGenerated As Boolean
    ''' <summary>Gets or sets the associated conversation URL.</summary>
    Public Property ConversationUrl As String = ""
    ''' <summary>Gets or sets the timestamp of the last history update.</summary>
    Public Property Updated As DateTimeOffset = DateTimeOffset.Now
    ''' <summary>Gets or sets the diagnostic details of the outcome.</summary>
    Public Property Detail As String = ""
    ''' <summary>Gets or sets the path to the downloaded generated image.</summary>
    Public Property DownloadPath As String = ""
    ''' <summary>Gets or sets the archive path of the original image.</summary>
    Public Property MovedPath As String = ""
    ''' <summary>Gets the file name of the source image.</summary>
    <JsonIgnore>
    Public ReadOnly Property FileName As String
        Get
            Return Path.GetFileName(Me.FilePath)
        End Get
    End Property
End Class

#End Region
