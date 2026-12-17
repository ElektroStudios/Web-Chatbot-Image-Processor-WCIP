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

#Region " AppSettings.Gemini "

''' <summary>Maintains the stock Gemini selectors and their compatibility migrations.</summary>
Partial Public Class AppSettings
    ''' <summary>The default Gemini web application URL.</summary>
    Public Const GeminiUrl As String = "https://gemini.google.com/app"

    ''' <summary>Upgrades known Gemini selector defaults while retaining custom values.</summary>
    ''' <returns>True when a stored selector was updated; otherwise, False.</returns>
    Friend Function UpgradeSelectors() As Boolean
        Dim defaults As New AppSettings()
        Dim changed As Boolean = False
        changed = Me.UpgradeStockSelector(NameOf(EditorSelector), defaults.EditorSelector,
            "rich-textarea [contenteditable='true']:visible, .ql-editor[contenteditable='true']:visible",
            "role=textbox[name=/Introduce una petición para|Enter a prompt|Type a prompt/i]") OrElse changed
        changed = Me.UpgradeStockSelector(NameOf(SendSelector), defaults.SendSelector,
            "button[aria-label='Send message']:visible, button[aria-label='Send prompt']:visible, button[aria-label='Send']:visible",
            "role=button[name=/^(Enviar mensaje|Send message|Send prompt|Send)$/i]") OrElse changed
        changed = Me.UpgradeStockSelector(NameOf(ResponseSelector), defaults.ResponseSelector,
            "model-response") OrElse changed
        changed = Me.UpgradeStockSelector(NameOf(AttachmentMenuSelector), defaults.AttachmentMenuSelector,
            "button[aria-label='Open upload file menu']:visible, button[aria-label='Add files']:visible, button[aria-label='Upload files']:visible",
            "role=button[name=/^(Abrir menú de subida de archivos|Abrir menú para subir archivos|Añadir archivos|Adjuntar archivos|Subir archivos|Open upload file menu|Add files|Upload files|Attach files)$/i]",
            "role=button[name=/^(Subidas y herramientas|Uploads and tools|Upload files|Add files|Attach files)$/i]") OrElse changed
        changed = Me.UpgradeStockSelector(NameOf(UploadActionSelector), defaults.UploadActionSelector,
            "button:has-text('Upload files'):visible, [role='menuitem']:has-text('Upload files'):visible",
            "button:has-text('Subir archivos'):visible, [role='menuitem']:has-text('Subir archivos'):visible, button:has-text('Upload files'):visible, [role='menuitem']:has-text('Upload files'):visible",
            "role=menuitem[name=/^\s*(?:Archivos|Files|Upload files|Subir archivos)\b/i]",
            "role=menuitem[name=/^Archivos\.\s*Documentos,\s*datos,|^Files\b|^Upload files\b/i]") OrElse changed
        changed = Me.UpgradeStockSelector(NameOf(AttachmentPreviewSelector), defaults.AttachmentPreviewSelector,
            "button[aria-label*='Remove file' i]:visible, button[aria-label*='Remove attachment' i]:visible, button[aria-label*='Remove image' i]:visible, button[aria-label*='Remove uploaded' i]:visible",
            "[data-test-id='textarea-wrapper'] button[aria-label*='Remove' i]:visible, [data-test-id='textarea-wrapper'] button[aria-label*='Quitar' i]:visible, [data-test-id='textarea-wrapper'] button[aria-label*='Eliminar' i]:visible, button[aria-label*='Remove file' i]:visible, button[aria-label*='Remove attachment' i]:visible, button[aria-label*='Remove image' i]:visible, button[aria-label*='Quitar archivo' i]:visible, button[aria-label*='Quitar imagen' i]:visible, button[aria-label*='Eliminar archivo' i]:visible, button[aria-label*='Eliminar imagen' i]:visible",
            "role=button[name=/^(Eliminar archivo adjunto|Remove attachment|Remove file)$/i]") OrElse changed
        changed = Me.UpgradeStockSelector(NameOf(BusySelector), defaults.BusySelector,
            "button[aria-label='Stop response']:visible, button[aria-label='Stop generating']:visible, button[aria-label='Stop']:visible",
            "role=button[name=/^(Detener respuesta|Detener generación|Detener|Parar respuesta|Stop response|Stop generating|Stop)$/i]") OrElse changed
        changed = Me.UpgradeStockSelector(NameOf(CompletionSelector), defaults.CompletionSelector,
            "button[aria-label*='Good response' i]:visible, button[aria-label*='Bad response' i]:visible, button[aria-label='Copy']:visible, button[aria-label='Copy response']:visible",
            "role=button[name=/^(Buena respuesta|Mala respuesta|Good response|Bad response)$/i]",
            "role=button[name=/^(Buena respuesta|Mala respuesta|Respuesta buena|Respuesta mala|Me gusta|No me gusta|Copiar|Copiar respuesta|Good response|Bad response|Copy|Copy response)$/i]") OrElse changed
        changed = Me.UpgradeStockSelector(NameOf(DownloadSelector), defaults.DownloadSelector,
            "button[aria-label*='Download full size' i], button[title*='Download full size' i], [role='button'][aria-label*='Download full size' i]",
            "role=button[name=/Descargar imagen a tamaño|Download full.size/i]") OrElse changed
        Return changed
    End Function

    ''' <summary>Replaces a stored selector only when it exactly matches a recognized stock value.</summary>
    ''' <param name="propertyName">Name of the selector property.</param>
    ''' <param name="replacement">Current stock selector.</param>
    ''' <param name="previousValues">Known previous stock selectors.</param>
    ''' <returns>True when the property was updated; otherwise, False.</returns>
    Private Function UpgradeStockSelector(propertyName As String, replacement As String, ParamArray previousValues As String()) As Boolean
        Dim prop As PropertyDescriptor = TypeDescriptor.GetProperties(Me)(propertyName)
        Dim current As String = TryCast(prop.GetValue(Me), String)
        If Not previousValues.Contains(current, StringComparer.Ordinal) Then Return False
        prop.SetValue(Me, replacement)
        Return True
    End Function
End Class

#End Region
