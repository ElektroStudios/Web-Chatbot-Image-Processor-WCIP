Imports System.Globalization

''' <summary>Formats user-visible integer quantities consistently, independent of the Windows regional settings.</summary>
Friend Module DisplayFormatting
    ''' <summary>Formats an integer with English-style thousands separators and no decimal places.</summary>
    ''' <param name="value">The numeric quantity to display.</param>
    ''' <returns>The culture-independent display text.</returns>
    Friend Function Number(value As Integer) As String
        Return value.ToString("N0", CultureInfo.InvariantCulture)
    End Function
End Module
