#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " Imports "

Imports System
Imports System.Drawing
Imports System.Runtime.InteropServices

#End Region

#Region " NativeMethods "

''' <summary>Centralizes the Windows native API declarations used by WCIP.</summary>
Friend NotInheritable Class NativeMethods
    ''' <summary>Prevents a default instance of the <see cref="NativeMethods"/> class from being created.</summary>
    Private Sub New()
    End Sub

    #Region " kernel32.dll "

    ''' <summary>Sets the calling Windows thread's execution requirements.</summary>
    ''' <param name="flags">The native execution state flags.</param>
    ''' <returns>The previous execution state, or zero on failure.</returns>
    <DllImport("kernel32.dll", ExactSpelling:=True)>
    Friend Shared Function SetThreadExecutionState(flags As UInteger) As UInteger
    End Function

    #End Region

    #Region " user32.dll "

    ''' <summary>Obtains a device context that includes the window's non-client area.</summary>
    ''' <param name="hwnd">The native window handle.</param>
    ''' <returns>A device context handle, or IntPtr.Zero if acquisition fails.</returns>
    <DllImport("user32.dll", ExactSpelling:=True)>
    Friend Shared Function GetWindowDC(hwnd As IntPtr) As IntPtr
    End Function

    ''' <summary>Releases a device context acquired from a window.</summary>
    ''' <param name="hwnd">The native window handle.</param>
    ''' <param name="dc">The window device context handle to release.</param>
    ''' <returns>The native success indicator, which is 1 on success and 0 on failure.</returns>
    <DllImport("user32.dll", ExactSpelling:=True)>
    Friend Shared Function ReleaseDC(hwnd As IntPtr, dc As IntPtr) As Integer
    End Function

    ''' <summary>Sends a native Rich Edit message with a point structure passed by reference.</summary>
    ''' <param name="hwnd">The Rich Edit window handle.</param>
    ''' <param name="message">The native message identifier.</param>
    ''' <param name="wParam">The message-specific first parameter.</param>
    ''' <param name="position">The pixel position supplied to or returned by the message.</param>
    ''' <returns>The native message result.</returns>
    <DllImport("user32.dll", EntryPoint:="SendMessageW", ExactSpelling:=True)>
    Friend Shared Function SendScrollMessage(hwnd As IntPtr, message As Integer, wParam As IntPtr, ByRef position As Point) As IntPtr
    End Function

    ''' <summary>Sends a window message whose parameters are native integer values.</summary>
    ''' <param name="hwnd">The destination window handle.</param>
    ''' <param name="message">The native message identifier.</param>
    ''' <param name="wParam">The message-specific first parameter.</param>
    ''' <param name="lParam">The message-specific second parameter.</param>
    ''' <returns>The native message result.</returns>
    <DllImport("user32.dll", EntryPoint:="SendMessageW", ExactSpelling:=True)>
    Friend Shared Function SendWindowMessage(hwnd As IntPtr, message As Integer, wParam As IntPtr, lParam As IntPtr) As IntPtr
    End Function

    ''' <summary>Invokes the native window redraw operation for the specified window and update region.</summary>
    ''' <param name="hwnd">The native window handle.</param>
    ''' <param name="updateRect">A pointer to the update rectangle, or IntPtr.Zero to use the entire window.</param>
    ''' <param name="updateRegion">A handle to the update region, or IntPtr.Zero when no explicit region is supplied.</param>
    ''' <param name="flags">The bitwise combination of native redraw flags.</param>
    ''' <returns>A nonzero value on success; otherwise, zero.</returns>
    <DllImport("user32.dll", ExactSpelling:=True)>
    Friend Shared Function RedrawWindow(hwnd As IntPtr, updateRect As IntPtr, updateRegion As IntPtr, flags As UInteger) As Integer
    End Function

    #End Region

    #Region " uxtheme.dll "

    ''' <summary>Calls the Windows theme API to associate a theme class with a native control.</summary>
    ''' <param name="hwnd">The native window handle.</param>
    ''' <param name="subAppName">The application theme class name to assign to the native window.</param>
    ''' <param name="subIdList">The optional semicolon-delimited list of theme identifiers.</param>
    ''' <returns>The HRESULT returned by the native theme API.</returns>
    <DllImport("uxtheme.dll", CharSet:=CharSet.Unicode, ExactSpelling:=True)>
    Friend Shared Function SetWindowTheme(hwnd As IntPtr, subAppName As String, subIdList As String) As Integer
    End Function

    #End Region

    #Region " dwmapi.dll "

    ''' <summary>Invokes the Desktop Window Manager API to set a native window attribute.</summary>
    ''' <param name="hwnd">The native window handle.</param>
    ''' <param name="attribute">The native window attribute identifier to set.</param>
    ''' <param name="value">The native attribute value passed by reference as a four-byte integer.</param>
    ''' <param name="valueSize">The size of the native attribute value in bytes.</param>
    ''' <returns>The HRESULT returned by the Desktop Window Manager.</returns>
    <DllImport("dwmapi.dll", ExactSpelling:=True, PreserveSig:=True)>
    Friend Shared Function DwmSetWindowAttribute(hwnd As IntPtr, attribute As Integer, ByRef value As Integer, valueSize As Integer) As Integer
    End Function

    #End Region

    #Region " shlwapi.dll "

    ''' <summary>Invokes the Windows logical string comparison function that treats digit sequences numerically.</summary>
    ''' <param name="x">The first string to compare.</param>
    ''' <param name="y">The second string to compare.</param>
    ''' <returns>A negative, zero or positive comparison result returned by Windows.</returns>
    <DllImport("shlwapi.dll", CharSet:=CharSet.Unicode, ExactSpelling:=True)>
    Friend Shared Function StrCmpLogicalW(x As String, y As String) As Integer
    End Function

    #End Region

    #Region " shell32.dll "

    ''' <summary>Resolves a Unicode file path to an absolute Shell item ID list.</summary>
    ''' <param name="displayName">The Unicode parsing name.</param>
    ''' <param name="bindingContext">The optional COM binding context.</param>
    ''' <param name="itemIdList">Receives the absolute item ID list allocated by the COM task allocator.</param>
    ''' <param name="attributesIn">The mask of Shell attributes to query.</param>
    ''' <param name="attributesOut">Receives the requested Shell attributes.</param>
    ''' <returns>The HRESULT returned by the Shell.</returns>
    <DllImport("shell32.dll", ExactSpelling:=True, CharSet:=CharSet.Unicode)>
    Friend Shared Function SHParseDisplayName(displayName As String, bindingContext As IntPtr, ByRef itemIdList As IntPtr,
                                               attributesIn As UInteger, ByRef attributesOut As UInteger) As Integer
    End Function

    ''' <summary>Asks Explorer to select a Shell item.</summary>
    ''' <param name="itemIdList">The absolute item ID list of the file when itemCount is zero.</param>
    ''' <param name="itemCount">The number of relative selection items supplied.</param>
    ''' <param name="items">A pointer to the relative item array, or zero for an absolute file item.</param>
    ''' <param name="flags">The selection flags.</param>
    ''' <returns>The HRESULT returned by the Shell.</returns>
    <DllImport("shell32.dll", ExactSpelling:=True)>
    Friend Shared Function SHOpenFolderAndSelectItems(itemIdList As IntPtr, itemCount As UInteger,
                                                      items As IntPtr, flags As UInteger) As Integer
    End Function

    #End Region
End Class

#End Region
