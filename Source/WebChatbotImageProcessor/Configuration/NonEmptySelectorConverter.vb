#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " Imports "

Imports System
Imports System.ComponentModel
Imports System.Globalization

#End Region

#Region " NonEmptySelectorConverter "

''' <summary>Validates and trims selectors entered through the property grid.</summary>
Public NotInheritable Class NonEmptySelectorConverter
    Inherits StringConverter

    ''' <summary>Initializes a new instance of the <see cref="NonEmptySelectorConverter"/> class.</summary>
    ''' <remarks>Initializes the selector converter.</remarks>
    Public Sub New()
    End Sub

    ''' <summary>Validates text supplied for a selector property and delegates conversion to the base string converter.</summary>
    ''' <param name="context">The property descriptor context for the type conversion, if available.</param>
    ''' <param name="culture">The culture supplied by the caller for type conversion.</param>
    ''' <param name="value">The source object to convert to a selector value.</param>
    ''' <returns>The trimmed nonempty selector text, or the result of the base converter for a non-string value.</returns>
    '''
    ''' <exception cref="ArgumentException">The supplied selector string is empty or consists only of whitespace.</exception>
    Public Overrides Function ConvertFrom(context As ITypeDescriptorContext, culture As CultureInfo, value As Object) As Object
        Dim textValue As String = TryCast(value, String)
        If textValue IsNot Nothing Then
            If String.IsNullOrWhiteSpace(textValue) Then Throw New ArgumentException("A selector cannot be empty. Enter a verified selector, or use (Not configured) for an unavailable control.")
            Return textValue.Trim()
        End If
        Return MyBase.ConvertFrom(context, culture, value)
    End Function
End Class

#End Region
