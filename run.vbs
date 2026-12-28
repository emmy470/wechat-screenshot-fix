Option Explicit

Dim shell, fileSystem, projectDirectory, executablePath
Set shell = CreateObject("WScript.Shell")
Set fileSystem = CreateObject("Scripting.FileSystemObject")
projectDirectory = fileSystem.GetParentFolderName(WScript.ScriptFullName)
executablePath = fileSystem.BuildPath(projectDirectory, "dist\StartWechatTray.exe")

If Not fileSystem.FileExists(executablePath) Then
    executablePath = fileSystem.BuildPath(projectDirectory, "StartWechatTray.exe")
End If

If Not fileSystem.FileExists(executablePath) Then
    MsgBox "StartWechatTray.exe was not found. Download a release or run build.ps1 first.", _
        vbExclamation, "Start WeChat Tray"
    WScript.Quit 1
End If

shell.Run Chr(34) & executablePath & Chr(34), 0, False
