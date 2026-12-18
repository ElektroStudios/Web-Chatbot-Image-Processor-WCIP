#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " NativeConstants "

''' <summary>Defines Windows native constants grouped by API contract.</summary>
Friend NotInheritable Class NativeConstants
    ''' <summary>Prevents a default instance of the <see cref="NativeConstants"/> class from being created.</summary>
    Private Sub New()
    End Sub

    #Region " Execution state "

    ''' <summary>Specifies a continuous execution state until explicitly cleared.</summary>
    Friend Const ES_CONTINUOUS As UInteger = 1UI << 31

    ''' <summary>Indicates that the system must remain awake; the display may turn off.</summary>
    Friend Const ES_SYSTEM_REQUIRED As UInteger = 1UI << 0

    #End Region

    #Region " Window messages "

    ''' <summary>Rich Edit message that retrieves the current scroll position in pixels.</summary>
    Friend Const EM_GETSCROLLPOS As Integer = &H4DD

    ''' <summary>Rich Edit message that restores the current scroll position in pixels.</summary>
    Friend Const EM_SETSCROLLPOS As Integer = &H4DE

    ''' <summary>Window message that temporarily suspends native painting during an atomic visual update.</summary>
    Friend Const WM_SETREDRAW As Integer = &HB

    ''' <summary>Windows message identifier for release of the left mouse button.</summary>
    Friend Const WM_LBUTTONUP As Integer = &H202

    ''' <summary>Window message requesting non-client painting.</summary>
    Friend Const WM_NCPAINT As Integer = &H85

    ''' <summary>Window message reporting a key press.</summary>
    Friend Const WM_KEYDOWN As Integer = &H100

    #End Region

    #Region " Window styles "

    ''' <summary>Extended window style that enables bottom-to-top composited painting of descendant windows.</summary>
    Friend Const WS_EX_COMPOSITED As Integer = &H2000000

    ''' <summary>Window style that excludes child-window areas when painting the parent.</summary>
    Friend Const WS_CLIPCHILDREN As Integer = &H2000000

    #End Region

    #Region " Redraw flags "

    ''' <summary>RedrawWindow flag requesting invalidation of the update region.</summary>
    Friend Const RDW_INVALIDATE As UInteger = &H1UI

    ''' <summary>RedrawWindow flag requesting background erasure for the invalidated region.</summary>
    Friend Const RDW_ERASE As UInteger = &H4UI

    ''' <summary>RedrawWindow flag including child windows in the redraw operation.</summary>
    Friend Const RDW_ALLCHILDREN As UInteger = &H80UI

    ''' <summary>RedrawWindow flag requesting immediate processing of pending paint messages.</summary>
    Friend Const RDW_UPDATENOW As UInteger = &H100UI

    #End Region

    #Region " DWM attributes "

    ''' <summary>DWM window attribute for immersive dark mode.</summary>
    Friend Const DWMWA_USE_IMMERSIVE_DARK_MODE As Integer = 20

    ''' <summary>Legacy DWM dark-mode attribute used on earlier Windows 10 builds.</summary>
    Friend Const DWMWA_USE_IMMERSIVE_DARK_MODE_LEGACY As Integer = 19

    #End Region

    #Region " HRESULT values "

    ''' <summary>Windows HRESULT indicating that the destination file already exists.</summary>
    Friend Const HRESULT_ERROR_FILE_EXISTS As Integer = &H80070050

    ''' <summary>Windows HRESULT indicating that the requested destination name is already in use.</summary>
    Friend Const HRESULT_ERROR_ALREADY_EXISTS As Integer = &H800700B7

    #End Region
End Class

#End Region
