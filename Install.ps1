$ErrorActionPreference = 'Stop'
$dir = Join-Path $env:LOCALAPPDATA 'ROG-Key-Studio'
$exe = Join-Path $dir 'ROG-Key-Studio.exe'
if (Get-Process -Name 'ROG-Key-Studio','RogKeyChime' -ErrorAction SilentlyContinue) {
    throw 'Exit the running copy from its tray menu first.'
}
if ([IO.Path]::GetFullPath($PSScriptRoot) -ne $dir) {
    New-Item -ItemType Directory -Force -Path $dir | Out-Null
    foreach ($file in 'ROG-Key-Studio.exe','fah.wav','NAudio.Core.dll','NAudio.Wasapi.dll','THIRD-PARTY-NOTICES.txt') {
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot $file) -Destination $dir -Force
    }
}
$shortcut = Join-Path ([Environment]::GetFolderPath('Programs')) 'ROG Key Studio.lnk'
$shell = New-Object -ComObject WScript.Shell
$link = $shell.CreateShortcut($shortcut)
$link.TargetPath = $exe
$link.IconLocation = "$exe,0"
$link.Arguments = '--show'
$link.WorkingDirectory = $dir
$link.Save()
$registration = Start-Process -FilePath $exe -ArgumentList '--register-packs' -WindowStyle Hidden -Wait -PassThru
if ($registration.ExitCode) { Write-Warning 'Could not associate .rogpack files. Use Sound packs in Studio to import them.' }
Start-Process -FilePath $exe -ArgumentList '--show'
