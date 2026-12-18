Option Infer Off

Imports System.Drawing
Imports System.Drawing.Drawing2D

Namespace Theming
    ''' <summary>Identifies the vector glyph displayed by a themed button or menu item.</summary>
    Public Enum ButtonGlyph
        ''' <summary>Displays no glyph.</summary>
        None
        ''' <summary>Displays a folder icon.</summary>
        Folder
        ''' <summary>Displays a folder with a log marker.</summary>
        LogFolder
        ''' <summary>Displays a magnifying glass for discovery.</summary>
        Search
        ''' <summary>Displays the square stop symbol.</summary>
        StopSquare
        ''' <summary>Displays a circular reset arrow.</summary>
        Reset
        ''' <summary>Displays the collapse chevron.</summary>
        Collapse
        ''' <summary>Displays the expand chevron.</summary>
        Expand
        ''' <summary>Displays the log collapse symbol.</summary>
        HideLog
        ''' <summary>Displays the log expand symbol.</summary>
        ShowLog
        ''' <summary>Displays a check mark for acceptance or completion.</summary>
        Accept
        ''' <summary>Displays a cross for rejection.</summary>
        Reject
        ''' <summary>Displays the previous item arrow.</summary>
        Previous
        ''' <summary>Displays the previous image navigation symbol.</summary>
        PreviousImage
        ''' <summary>Displays the next image navigation symbol.</summary>
        NextImage
        ''' <summary>Displays an undo arrow.</summary>
        Undo
        ''' <summary>Displays a cross for closing a window or action.</summary>
        Close
        ''' <summary>Displays the sign-in symbol.</summary>
        SignIn
        ''' <summary>Displays a browser window.</summary>
        Browser
        ''' <summary>Displays the code recording symbol.</summary>
        Code
        ''' <summary>Displays the start or play triangle.</summary>
        Play
        ''' <summary>Displays the download arrow.</summary>
        Download
        ''' <summary>Displays a save icon.</summary>
        Save
        ''' <summary>Displays a database cylinder.</summary>
        Database
        ''' <summary>Displays the edit symbol.</summary>
        Edit
        ''' <summary>Displays an image-related symbol for generated content.</summary>
        Generated
        ''' <summary>Displays a conversation bubble.</summary>
        Conversation
        ''' <summary>Displays the cut symbol.</summary>
        Cut
        ''' <summary>Displays the copy symbol.</summary>
        Copy
        ''' <summary>Displays the paste symbol.</summary>
        Paste
        ''' <summary>Displays the select-all symbol.</summary>
        SelectAll
        ''' <summary>Displays the provider switching symbol.</summary>
        SwitchChatbot
        ''' <summary>Displays a wastebasket for clearing the visible log.</summary>
        ClearLog
        ''' <summary>Displays the original image frame and landscape.</summary>
        OriginalImage
        ''' <summary>Displays a split image frame for side-by-side reveal comparison.</summary>
        CompareImages
        ''' <summary>Displays a list with an arrow indicating navigation to a history record.</summary>
        ViewHistory
        ''' <summary>Displays a plus sign for adding an item.</summary>
        Add
        ''' <summary>Displays a minus sign for removing an item.</summary>
        Remove
        ''' <summary>Displays an upward arrow for moving an item earlier.</summary>
        MoveUp
        ''' <summary>Displays a downward arrow for moving an item later.</summary>
        MoveDown
        ''' <summary>Displays a folder with a selected file marker.</summary>
        RevealFile
    End Enum

    ''' <summary>Draws consistent vector icons using the button's current foreground color.</summary>
    Friend Module ButtonGlyphs
        ''' <summary>Draws the selected vector glyph in the supplied rectangle while preserving the original graphics state.</summary>
        ''' <param name="canvas">The graphics surface on which the item is drawn.</param>
        ''' <param name="bounds">The client rectangle in which to draw the vector glyph.</param>
        ''' <param name="glyph">The vector glyph to draw.</param>
        ''' <param name="ink">The foreground color of the vector glyph.</param>
        Friend Sub Draw(canvas As Graphics, bounds As Rectangle, glyph As ButtonGlyph, ink As Color)
            If glyph = ButtonGlyph.None OrElse bounds.Width <= 0 OrElse bounds.Height <= 0 Then Return
            Dim saved As GraphicsState = canvas.Save()
            Try
                canvas.TranslateTransform(bounds.Left, bounds.Top)
                canvas.ScaleTransform(bounds.Width / 16.0F, bounds.Height / 16.0F)
                canvas.SmoothingMode = SmoothingMode.AntiAlias
                Using pen As New Pen(ink, 1.6F) With {.StartCap = LineCap.Round, .EndCap = LineCap.Round, .LineJoin = LineJoin.Round}
                    Select Case glyph
                        Case ButtonGlyph.Folder, ButtonGlyph.LogFolder
                            canvas.DrawLines(pen, {New Point(1, 13), New Point(1, 3), New Point(6, 3), New Point(8, 5), New Point(14, 5), New Point(14, 13), New Point(1, 13)})
                            If glyph = ButtonGlyph.LogFolder Then canvas.DrawLine(pen, 4, 9, 11, 9)
                        Case ButtonGlyph.RevealFile
                            canvas.DrawLines(pen, {New Point(1, 13), New Point(1, 3), New Point(6, 3), New Point(8, 5), New Point(14, 5), New Point(14, 13), New Point(1, 13)})
                            canvas.DrawRectangle(pen, 5, 7, 5, 4)
                        Case ButtonGlyph.Search
                            canvas.DrawEllipse(pen, 2, 2, 9, 9)
                            canvas.DrawLine(pen, 10, 10, 14, 14)
                        Case ButtonGlyph.StopSquare
                            canvas.DrawRectangle(pen, 3, 3, 10, 10)
                        Case ButtonGlyph.Reset
                            canvas.DrawArc(pen, 3, 3, 11, 11, -75, 285)
                            canvas.DrawLines(pen, {New Point(2, 2), New Point(2, 7), New Point(7, 7)})
                        Case ButtonGlyph.Add, ButtonGlyph.Remove
                            canvas.DrawLine(pen, 3, 8, 13, 8)
                            If glyph = ButtonGlyph.Add Then canvas.DrawLine(pen, 8, 3, 8, 13)
                        Case ButtonGlyph.MoveUp
                            canvas.DrawLine(pen, 8, 3, 8, 13)
                            canvas.DrawLines(pen, {New Point(3, 8), New Point(8, 3), New Point(13, 8)})
                        Case ButtonGlyph.MoveDown
                            canvas.DrawLine(pen, 8, 3, 8, 13)
                            canvas.DrawLines(pen, {New Point(3, 8), New Point(8, 13), New Point(13, 8)})
                        Case ButtonGlyph.Collapse
                            canvas.DrawLines(pen, {New Point(3, 10), New Point(8, 5), New Point(13, 10)})
                        Case ButtonGlyph.Expand
                            canvas.DrawLines(pen, {New Point(3, 5), New Point(8, 10), New Point(13, 5)})
                        Case ButtonGlyph.HideLog, ButtonGlyph.ShowLog
                            canvas.DrawRectangle(pen, 2, 2, 12, 12)
                            canvas.DrawLine(pen, 3, 10, 13, 10)
                            If glyph = ButtonGlyph.HideLog Then
                                canvas.DrawLines(pen, {New Point(5, 6), New Point(8, 3), New Point(11, 6)})
                            Else
                                canvas.DrawLines(pen, {New Point(5, 4), New Point(8, 7), New Point(11, 4)})
                            End If
                        Case ButtonGlyph.ClearLog
                            canvas.DrawLine(pen, 2, 4, 14, 4)
                            canvas.DrawLines(pen, {New Point(6, 4), New Point(6, 2), New Point(10, 2), New Point(10, 4)})
                            canvas.DrawLines(pen, {New Point(4, 6), New Point(5, 14), New Point(11, 14), New Point(12, 6)})
                            canvas.DrawLine(pen, 7, 7, 7, 11)
                            canvas.DrawLine(pen, 9, 7, 9, 11)
                        Case ButtonGlyph.Accept
                            canvas.DrawLines(pen, {New Point(2, 8), New Point(6, 12), New Point(14, 3)})
                        Case ButtonGlyph.Reject, ButtonGlyph.Close
                            canvas.DrawLine(pen, 3, 3, 13, 13)
                            canvas.DrawLine(pen, 13, 3, 3, 13)
                        Case ButtonGlyph.Previous
                            canvas.DrawLines(pen, {New Point(10, 3), New Point(5, 8), New Point(10, 13)})
                        Case ButtonGlyph.PreviousImage
                            canvas.DrawLine(pen, 2, 3, 2, 13)
                            canvas.DrawLines(pen, {New Point(12, 3), New Point(6, 8), New Point(12, 13)})
                        Case ButtonGlyph.NextImage
                            canvas.DrawLine(pen, 14, 3, 14, 13)
                            canvas.DrawLines(pen, {New Point(4, 3), New Point(10, 8), New Point(4, 13)})
                        Case ButtonGlyph.Undo
                            canvas.DrawLines(pen, {New Point(6, 2), New Point(2, 6), New Point(6, 10)})
                            canvas.DrawArc(pen, 2, 6, 12, 8, 270, 180)
                        Case ButtonGlyph.SignIn
                            canvas.DrawEllipse(pen, 2, 1, 6, 6)
                            canvas.DrawArc(pen, 1, 8, 9, 7, 180, 180)
                            canvas.DrawLine(pen, 9, 11, 15, 11)
                            canvas.DrawLines(pen, {New Point(12, 8), New Point(15, 11), New Point(12, 14)})
                        Case ButtonGlyph.SwitchChatbot
                            canvas.DrawLine(pen, 2, 5, 14, 5)
                            canvas.DrawLines(pen, {New Point(11, 2), New Point(14, 5), New Point(11, 8)})
                            canvas.DrawLine(pen, 14, 11, 2, 11)
                            canvas.DrawLines(pen, {New Point(5, 8), New Point(2, 11), New Point(5, 14)})
                        Case ButtonGlyph.Browser
                            canvas.DrawEllipse(pen, 1, 1, 14, 14)
                            canvas.DrawEllipse(pen, 5, 1, 6, 14)
                            canvas.DrawLine(pen, 1, 8, 15, 8)
                        Case ButtonGlyph.Code
                            canvas.DrawLines(pen, {New Point(5, 4), New Point(1, 8), New Point(5, 12)})
                            canvas.DrawLines(pen, {New Point(11, 4), New Point(15, 8), New Point(11, 12)})
                            canvas.DrawLine(pen, 9, 2, 7, 14)
                        Case ButtonGlyph.Play
                            canvas.DrawPolygon(pen, {New Point(4, 2), New Point(13, 8), New Point(4, 14)})
                        Case ButtonGlyph.Download
                            canvas.DrawLine(pen, 8, 1, 8, 10)
                            canvas.DrawLines(pen, {New Point(4, 6), New Point(8, 10), New Point(12, 6)})
                            canvas.DrawLines(pen, {New Point(2, 11), New Point(2, 14), New Point(14, 14), New Point(14, 11)})
                        Case ButtonGlyph.Save
                            canvas.DrawPolygon(pen, {New Point(2, 2), New Point(11, 2), New Point(14, 5), New Point(14, 14), New Point(2, 14)})
                            canvas.DrawRectangle(pen, 5, 2, 5, 4)
                            canvas.DrawRectangle(pen, 5, 9, 6, 5)
                        Case ButtonGlyph.Database
                            canvas.DrawEllipse(pen, 2, 1, 12, 5)
                            canvas.DrawLine(pen, 2, 4, 2, 12)
                            canvas.DrawLine(pen, 14, 4, 14, 12)
                            canvas.DrawArc(pen, 2, 6, 12, 5, 0, 180)
                            canvas.DrawArc(pen, 2, 10, 12, 5, 0, 180)
                        Case ButtonGlyph.Edit
                            canvas.DrawPolygon(pen, {New Point(2, 14), New Point(3, 10), New Point(12, 1), New Point(15, 4), New Point(6, 13)})
                            canvas.DrawLine(pen, 10, 3, 13, 6)
                        Case ButtonGlyph.OriginalImage
                            canvas.DrawRectangle(pen, 1, 2, 14, 12)
                            canvas.DrawEllipse(pen, 3, 4, 3, 3)
                            canvas.DrawLines(pen, {New Point(2, 12), New Point(7, 7), New Point(13, 12)})
                        Case ButtonGlyph.CompareImages
                            canvas.DrawRectangle(pen, 1, 2, 14, 12)
                            canvas.DrawLine(pen, 8, 1, 8, 15)
                            canvas.DrawLines(pen, {New Point(5, 6), New Point(3, 8), New Point(5, 10)})
                            canvas.DrawLines(pen, {New Point(11, 6), New Point(13, 8), New Point(11, 10)})
                        Case ButtonGlyph.Generated
                            canvas.DrawRectangle(pen, 1, 2, 14, 12)
                            canvas.DrawEllipse(pen, 4, 4, 3, 3)
                            canvas.DrawLines(pen, {New Point(2, 12), New Point(6, 8), New Point(9, 11), New Point(12, 7), New Point(14, 10)})
                        Case ButtonGlyph.Conversation
                            canvas.DrawPolygon(pen, {New Point(1, 2), New Point(15, 2), New Point(15, 11), New Point(7, 11), New Point(3, 15), New Point(3, 11), New Point(1, 11)})
                            canvas.DrawLine(pen, 4, 6, 12, 6)
                        Case ButtonGlyph.Cut
                            canvas.DrawEllipse(pen, 1, 9, 5, 5)
                            canvas.DrawEllipse(pen, 10, 9, 5, 5)
                            canvas.DrawLine(pen, 5, 10, 13, 2)
                            canvas.DrawLine(pen, 11, 10, 3, 2)
                        Case ButtonGlyph.ViewHistory
                            canvas.DrawRectangle(pen, 2, 2, 12, 12)
                            canvas.DrawLine(pen, 8, 5, 12, 5)
                            canvas.DrawLine(pen, 8, 8, 12, 8)
                            canvas.DrawLine(pen, 8, 11, 12, 11)
                            canvas.DrawLines(pen, {New PointF(3, 5), New PointF(6, 8), New PointF(3, 11)})
                        Case ButtonGlyph.Copy
                            canvas.DrawRectangle(pen, 5, 5, 9, 10)
                            canvas.DrawLines(pen, {New Point(2, 11), New Point(2, 1), New Point(11, 1)})
                        Case ButtonGlyph.Paste
                            canvas.DrawRectangle(pen, 3, 3, 10, 12)
                            canvas.DrawRectangle(pen, 5, 1, 6, 4)
                        Case ButtonGlyph.SelectAll
                            canvas.DrawRectangle(pen, 1, 1, 14, 14)
                            canvas.DrawLine(pen, 4, 5, 12, 5)
                            canvas.DrawLine(pen, 4, 8, 12, 8)
                            canvas.DrawLine(pen, 4, 11, 10, 11)
                    End Select
                End Using
            Finally
                canvas.Restore(saved)
            End Try
        End Sub
        ''' <summary>Creates a bitmap of the selected vector glyph.</summary>
        ''' <param name="glyph">The requested vector glyph.</param>
        ''' <returns>The generated bitmap, owned by the caller.</returns>
        Public Function CreateImage(glyph As ButtonGlyph) As Bitmap
            Dim result As New Bitmap(20, 20, Imaging.PixelFormat.Format32bppPArgb)
            Using canvas As Graphics = Graphics.FromImage(result)
                Draw(canvas, New Rectangle(2, 2, 16, 16), glyph, DarkTheme.TextColor)
            End Using
            Return result
        End Function
    End Module
End Namespace
