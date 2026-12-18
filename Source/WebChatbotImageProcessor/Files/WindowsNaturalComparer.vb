Imports System
Imports System.Collections.Generic

''' <summary>Compares strings using Windows logical sorting for human-friendly file ordering.</summary>
Friend NotInheritable Class WindowsNaturalComparer
    Implements IComparer(Of String)

    ''' <summary>The shared Windows natural-order string comparer.</summary>
    Public Shared ReadOnly Instance As New WindowsNaturalComparer()

    ''' <summary>Prevents a default instance of the <see cref="WindowsNaturalComparer"/> class from being created.</summary>
    ''' <remarks>Prevents additional instances of the shared natural string comparer from being constructed externally.</remarks>
    Private Sub New()
    End Sub

    ''' <summary>Compares two strings using Windows natural ordering.</summary>
    ''' <param name="x">The first string to compare.</param>
    ''' <param name="y">The second string to compare.</param>
    ''' <returns>A negative, zero or positive comparison result, using ordinal comparison to break ties between distinct strings and sorting Nothing before non-null strings.</returns>
    Public Function Compare(x As String, y As String) As Integer Implements IComparer(Of String).Compare
        If Object.ReferenceEquals(x, y) Then Return 0
        If x Is Nothing Then Return -1
        If y Is Nothing Then Return 1
        Dim result As Integer = NativeMethods.StrCmpLogicalW(x, y)
        If result <> 0 Then Return result
        ' Deterministic tie-break for distinct strings treated as equal by the Shell.
        Return StringComparer.Ordinal.Compare(x, y)
    End Function
End Class
