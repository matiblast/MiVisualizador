' Lanza Ejecutar.cmd (de esta misma carpeta) sin ventana de consola.
Set fso = CreateObject("Scripting.FileSystemObject")
dir = fso.GetParentFolderName(WScript.ScriptFullName)
CreateObject("WScript.Shell").Run """" & dir & "\Ejecutar.cmd""", 0, False
