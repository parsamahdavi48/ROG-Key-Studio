param([ValidateSet("ROG-Key-Studio.exe","RogKeyChime.exe")][string]$OutputName="ROG-Key-Studio.exe")
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
    & "$PSScriptRoot\Restore-Audio.ps1"
$csc="$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $csc /nologo /reference:System.IO.Compression.dll /reference:System.Web.Extensions.dll /reference:netstandard.dll /reference:NAudio.Core.dll /reference:NAudio.Wasapi.dll /platform:x64 /target:winexe /win32icon:Studio.ico /resource:Studio.ico,Studio.ico "/out:$OutputName" RogKeyChime.cs Actions.cs Pads.cs PadListener.cs Studio.cs PadStudio.cs SoundLibrary.cs Appearance.cs SoundPack.cs PackStudio.cs Playback.cs StudioTools.cs Overlay.cs Capture.cs Slices.cs History.cs Profiles.cs
if($LASTEXITCODE){throw 'Compilation failed'}
} finally { Pop-Location }
