#Region " Option Statements "

Option Strict On
Option Explicit On
Option Infer Off

#End Region

#Region " Imports "

Imports System
Imports System.Collections.Generic
Imports System.ComponentModel
Imports System.Linq

#End Region

#Region " ProviderSelectorSettings "

''' <summary>Applies provider stock selectors and exact legacy migrations independently of the browser workflow.</summary>
Friend NotInheritable Class ProviderSelectorSettings
    ''' <summary>The current stock selector values, indexed by property name.</summary>
    Private ReadOnly _defaults As IReadOnlyDictionary(Of String, String)
    ''' <summary>Exact previous stock values eligible for migration.</summary>
    Private ReadOnly _legacy As IReadOnlyDictionary(Of String, String())
    ''' <summary>Whether to restore explicitly unconfigured selectors during migration.</summary>
    Private ReadOnly _fillMissingOnUpgrade As Boolean

    ''' <summary>Initializes a provider-specific selector configuration.</summary>
    ''' <param name="defaults">Current stock selectors.</param>
    ''' <param name="legacy">Recognized previous stock values, grouped by property.</param>
    ''' <param name="fillMissingOnUpgrade">Whether explicitly unconfigured stock selectors are restored during migration.</param>
    ''' <exception cref="ArgumentNullException">A selector dictionary is Nothing.</exception>
    Public Sub New(defaults As IReadOnlyDictionary(Of String, String), legacy As IReadOnlyDictionary(Of String, String()), fillMissingOnUpgrade As Boolean)
        ArgumentNullException.ThrowIfNull(defaults)
        ArgumentNullException.ThrowIfNull(legacy)
        Me._defaults = defaults
        Me._legacy = legacy
        Me._fillMissingOnUpgrade = fillMissingOnUpgrade
    End Sub

    ''' <summary>Shared bilingual accessible names for the direct-image download control.</summary>
    Friend Const DirectDownloadNameSelector As String = "role=button[name=/^(?:Descargar(?: (?:la )?imagen)?(?: a tama[ñn]o completo)?|Download(?: (?:the )?image)?(?: (?:at|in) full[-\s\u2010\u2011]size)?|Download full[-\s\u2010\u2011]size(?: image)?)$/i]"

    ''' <summary>Installs the stock selectors on a newly constructed settings object.</summary>
    ''' <param name="settings">The new settings object.</param>
    Friend Sub Initialize(settings As AppSettings)
        Dim properties As PropertyDescriptorCollection = TypeDescriptor.GetProperties(settings)
        For Each entry As KeyValuePair(Of String, String) In Me._defaults
            properties(entry.Key).SetValue(settings, entry.Value)
        Next
    End Sub

    ''' <summary>Updates only known legacy values and, where historically supported, unconfigured selectors.</summary>
    ''' <param name="settings">The provider-local settings object.</param>
    ''' <returns>True when a selector was updated; otherwise, False.</returns>
    Friend Function Upgrade(settings As AppSettings) As Boolean
        Dim changed As Boolean = False
        Dim properties As PropertyDescriptorCollection = TypeDescriptor.GetProperties(settings)
        For Each entry As KeyValuePair(Of String, String) In Me._defaults
            Dim prop As PropertyDescriptor = properties(entry.Key)
            Dim current As String = TryCast(prop.GetValue(settings), String)
            Dim previous As String() = Nothing
            If (Me._fillMissingOnUpgrade AndAlso Not AppSettings.SelectorConfigured(current)) OrElse
               (Me._legacy.TryGetValue(entry.Key, previous) AndAlso previous.Contains(current, StringComparer.Ordinal)) Then
                prop.SetValue(settings, entry.Value)
                changed = True
            End If
        Next
        Return changed
    End Function
End Class

#End Region
