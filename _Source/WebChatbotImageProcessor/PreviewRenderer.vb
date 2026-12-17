Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Drawing.Imaging
Imports System.IO
Imports System.Threading
Imports SkiaSharp

''' <summary>Contains an independently owned fitted preview bitmap and the dimensions of its original image.</summary>
Friend NotInheritable Class PreviewFrame
    ''' <summary>Initializes a new instance of the <see cref="PreviewFrame"/> class.</summary>
    ''' <remarks>Initializes an empty preview frame.</remarks>
    Public Sub New()
    End Sub

    ''' <summary>Gets or sets the independently owned preview bitmap.</summary>
    Public Property Bitmap As Bitmap
    ''' <summary>Gets or sets the source image dimensions in pixels.</summary>
    Public Property OriginalSize As Size
End Class

' Adapted from the supplied WallpaperMatcher preview renderer: fit to current bounds,
' render an independently owned bitmap and keep the original file untouched.
''' <summary>Creates fitted image previews without retaining the source file handle or upscaling the original image.</summary>
Friend NotInheritable Class PreviewRenderer
    ''' <summary>Prevents a default instance of the <see cref="PreviewRenderer"/> class from being created.</summary>
    ''' <remarks>Prevents construction of this static preview rendering helper.</remarks>
    Private Sub New()
    End Sub

    ''' <summary>Calculates the largest aspect-preserving size that fits the supplied bounds without enlarging the source.</summary>
    ''' <param name="source">The original image dimensions in pixels.</param>
    ''' <param name="bounds">The maximum permitted preview width and height in pixels.</param>
    ''' <returns>The fitted image dimensions in pixels.</returns>
    '''
    ''' <exception cref="ArgumentOutOfRangeException">The source dimensions or available preview bounds are not positive.</exception>
    Friend Shared Function Fit(source As Size, bounds As Size) As Size
        If source.Width <= 0 OrElse source.Height <= 0 OrElse bounds.Width <= 0 OrElse bounds.Height <= 0 Then
            Throw New ArgumentOutOfRangeException(NameOf(bounds))
        End If
        Dim scale As Double = Math.Min(1.0, Math.Min(bounds.Width / CDbl(source.Width), bounds.Height / CDbl(source.Height)))
        Return New Size(Math.Max(1, CInt(Math.Floor(source.Width * scale))), Math.Max(1, CInt(Math.Floor(source.Height * scale))))
    End Function

    ''' <summary>Loads and renders an independently owned image preview within the supplied bounds, releasing the source image and stream.</summary>
    ''' <param name="filePath">The source image file to decode and render.</param>
    ''' <param name="bounds">The maximum permitted preview width and height in pixels.</param>
    ''' <param name="token">The cancellation token used to observe a request to stop the operation.</param>
    ''' <returns>The fitted preview frame, or Nothing if the source file is missing.</returns>
    '''
    ''' <exception cref="OperationCanceledException">Cancellation has been requested.</exception>
    Friend Shared Function Load(filePath As String, bounds As Size, token As CancellationToken) As PreviewFrame
        token.ThrowIfCancellationRequested()
        If Not File.Exists(filePath) Then Return Nothing
        Dim stream As FileStream
        Try
            stream = New FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite Or FileShare.Delete)
        Catch ex As FileNotFoundException
            Return Nothing
        Catch ex As DirectoryNotFoundException
            Return Nothing
        End Try
        Using stream
            If IsWebP(stream) Then
                Return LoadWebP(stream, bounds, token)
            End If
            Using source As Image = Image.FromStream(stream, False, False)
                Return Render(source, bounds, token)
            End Using
        End Using
    End Function

    ''' <summary>Recognizes WebP by its RIFF signature rather than its file extension.</summary>
    Private Shared Function IsWebP(stream As FileStream) As Boolean
        If stream.Length < 12 Then Return False
        Dim header(11) As Byte
        stream.ReadExactly(header)
        stream.Position = 0
        Return System.Text.Encoding.ASCII.GetString(header, 0, 4) = "RIFF" AndAlso
               System.Text.Encoding.ASCII.GetString(header, 8, 4) = "WEBP"
    End Function

    ''' <summary>Decodes WebP independently of installed Windows image codecs and preserves the original file.</summary>
    '''
    ''' <exception cref="IOException"></exception>
    Private Shared Function LoadWebP(stream As Stream, bounds As Size, token As CancellationToken) As PreviewFrame
        token.ThrowIfCancellationRequested()
        Using decoded As SKBitmap = SKBitmap.Decode(stream)
            If decoded Is Nothing Then Throw New IOException("Invalid or unsupported WebP image.")
            Dim originalSize As New Size(decoded.Width, decoded.Height)
            Dim fittedSize As Size = Fit(originalSize, bounds)
            token.ThrowIfCancellationRequested()
            ' Bridge the fitted pixels to GDI+ in memory; no downloaded file is converted on disk.
            Using fitted As New SKBitmap(fittedSize.Width, fittedSize.Height, SKColorType.Bgra8888, SKAlphaType.Premul)
                Using canvas As New SKCanvas(fitted)
                    canvas.Clear(SKColors.Transparent)
                    Using image As SKImage = SKImage.FromBitmap(decoded)
                        canvas.DrawImage(image, New SKRect(0, 0, fittedSize.Width, fittedSize.Height), New SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None))
                    End Using
                    canvas.Flush()
                End Using
                token.ThrowIfCancellationRequested()
                Using view As New Bitmap(fitted.Width, fitted.Height, fitted.RowBytes, PixelFormat.Format32bppPArgb, fitted.GetPixels())
                    Dim frame As PreviewFrame = Render(view, bounds, token)
                    frame.OriginalSize = originalSize
                    Return frame
                End Using
            End Using
        End Using
    End Function

    ''' <summary>Renders an independently owned GDI+ bitmap without retaining the source image.</summary>
    Private Shared Function Render(source As Image, bounds As Size, token As CancellationToken) As PreviewFrame
        Dim size As Size = Fit(source.Size, bounds)
        token.ThrowIfCancellationRequested()
        Dim output As New Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb)
        Try
            Using canvas As Graphics = Graphics.FromImage(output)
                canvas.CompositingMode = CompositingMode.SourceCopy
                canvas.InterpolationMode = InterpolationMode.HighQualityBilinear
                canvas.PixelOffsetMode = PixelOffsetMode.HighQuality
                canvas.DrawImage(source, New Rectangle(Point.Empty, size))
            End Using
            token.ThrowIfCancellationRequested()
            Return New PreviewFrame With {.Bitmap = output, .OriginalSize = source.Size}
        Catch
            output.Dispose()
            Throw
        End Try
    End Function
End Class
