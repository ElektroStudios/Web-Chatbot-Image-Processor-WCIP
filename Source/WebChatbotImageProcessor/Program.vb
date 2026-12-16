Imports System
Imports System.Collections.Generic
Imports System.Linq
Imports System.Threading.Tasks
Imports System.IO
Imports System.Threading
Imports System.Windows.Forms

''' <summary>Defines the entry point and application-wide initialization for the WinForms process.</summary>
Friend Module Program
    ''' <summary>Starts the single-instance Windows Forms application.</summary>
    <STAThread>
    Public Sub Main()
        ' Keep the legacy mutex name so old and new versions cannot open the same profile simultaneously.
        Using instance As New Mutex(False, "Local\GeminiWallpaperProcessor_v1")
            Dim owned As Boolean = False
            Try
                Try
                    owned = instance.WaitOne(0)
                Catch ex As AbandonedMutexException
                    owned = True
                End Try
                If Not owned Then
                    MessageBox.Show("Another instance is already running.", "Web Chatbot Image Processor (WCIP)")
                    Return
                End If
                Application.SetHighDpiMode(HighDpiMode.PerMonitorV2)
                Application.EnableVisualStyles()
                Application.SetCompatibleTextRenderingDefault(False)
                Try
                    AppDataMigration.Migrate(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData))
                Catch ex As Exception
                    MessageBox.Show("Cannot migrate application data. Existing data has not been overwritten. Close WCIP's Chrome windows, resolve the reported problem and restart the application." & Environment.NewLine & Environment.NewLine & ex.Message, "Web Chatbot Image Processor (WCIP)", MessageBoxButtons.OK, MessageBoxIcon.Error)
                    Return
                End Try
                Application.Run(New MainForm())
            Finally
                If owned Then instance.ReleaseMutex()
            End Try
        End Using
    End Sub
End Module
