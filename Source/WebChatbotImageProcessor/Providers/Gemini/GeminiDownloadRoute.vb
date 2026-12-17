#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " GeminiDownloadRoute "

''' <summary>Identifies the available download route for the current Gemini response.</summary>
Friend Enum GeminiDownloadRoute
    ''' <summary>No supported download control is available.</summary>
    None
    ''' <summary>Use the direct image download control.</summary>
    Direct
    ''' <summary>Open the image options menu and select its download action.</summary>
    Menu
    ''' <summary>More than one plausible download route or control was identified.</summary>
    Ambiguous
End Enum

#End Region
