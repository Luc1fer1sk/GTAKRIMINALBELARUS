Set fso = CreateObject("Scripting.FileSystemObject")
Set shell = CreateObject("WScript.Shell")

baseDir = "C:\Users\dmitr\OneDrive\Desktop\гта беларусь"
exePath = baseDir & "\unity\BaranovichiGTA\Builds\BaranovichiGTA.exe"
unityExe = "C:\Program Files\Unity\Hub\Editor\6000.7.0f1\Editor\Unity.exe"
projPath = baseDir & "\unity\BaranovichiGTA"

If fso.FileExists(exePath) Then
    shell.Run """" & exePath & """", 1, False
Else
    shell.Run """" & unityExe & """ -projectPath """ & projPath & """", 1, False
End If
