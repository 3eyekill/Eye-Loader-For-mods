$ErrorActionPreference = 'Stop'
try {
 $src = $PSScriptRoot
 $dest = Join-Path $env:LOCALAPPDATA 'EyeLoader'
 New-Item -ItemType Directory -Force $dest | Out-Null
 $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
 if (!(Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
 if (!(Test-Path $csc)) { throw '.NET Framework 4 compiler not found.' }
 Copy-Item (Join-Path $src 'eye.ico') $dest -Force
 $exe = Join-Path $dest 'EyeLoader.exe'
 & $csc /nologo /target:winexe /codepage:65001 "/out:$exe" "/win32icon:$dest\eye.ico" "/resource:$dest\eye.ico,eye.ico" /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll (Join-Path $src 'EyeLoader.cs')
 if ($LASTEXITCODE -ne 0) { throw 'Compilation failed.' }
 $desktop = [Environment]::GetFolderPath('DesktopDirectory')
 $shell = New-Object -ComObject WScript.Shell
 $link = $shell.CreateShortcut((Join-Path $desktop 'EyeLoader.lnk'))
 $link.TargetPath = $exe
 $link.WorkingDirectory = $dest
 $link.IconLocation = "$exe,0"
 $link.Save()
 Add-Type -AssemblyName System.Windows.Forms
 [System.Windows.Forms.MessageBox]::Show('EyeLoader installed. Desktop shortcut created. / Ярлык создан.','EyeLoader') | Out-Null
} catch {
 Add-Type -AssemblyName System.Windows.Forms
 [System.Windows.Forms.MessageBox]::Show($_.Exception.Message,'EyeLoader Setup') | Out-Null
 exit 1
}
