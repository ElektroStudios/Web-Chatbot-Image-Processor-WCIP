Option Strict On
Option Explicit On
Option Infer Off

Imports System
Imports System.IO

''' <summary>Provides isolated temporary file system workspaces for regression tests.</summary>
Friend Module TestWorkspace
    ''' <summary>Creates a temporary workspace, invokes the supplied test and removes the workspace in a finally block.</summary>
    ''' <param name="test">The test callback receiving the newly created temporary workspace path.</param>
    '''
    ''' <exception cref="ArgumentNullException">The test callback is Nothing.</exception>
    Friend Sub Run(test As Action(Of String))
        ArgumentNullException.ThrowIfNull(test)
        Dim root As String = Path.Combine(Path.GetTempPath(), "WCIP-Tests-" & Guid.NewGuid().ToString("N"))
        Directory.CreateDirectory(root)
        Try
            test(root)
        Finally
            Directory.Delete(root, recursive:=True)
        End Try
    End Sub
End Module
