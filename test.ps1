param([switch]$Recovery, [switch]$Import, [switch]$Hook, [switch]$Audio)
$ErrorActionPreference = "Stop"
$dir = Join-Path $env:TEMP ("RogKeyTests-" + [guid]::NewGuid())
New-Item -ItemType Directory -Path $dir | Out-Null
Copy-Item -LiteralPath "$PSScriptRoot\fah.wav" -Destination $dir
Write-Host "Test output in $dir"
Push-Location $PSScriptRoot
try {
    & "$PSScriptRoot\Restore-Audio.ps1"
    Copy-Item -LiteralPath .\NAudio.Core.dll,.\NAudio.Wasapi.dll -Destination $dir
    & "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /reference:System.IO.Compression.dll /reference:System.Web.Extensions.dll /reference:netstandard.dll /reference:NAudio.Core.dll /reference:NAudio.Wasapi.dll /platform:x64 /main:Tests /resource:Studio.ico,Studio.ico "/out:$dir\Tests.exe" Actions.cs Pads.cs PadListener.cs RogKeyChime.cs Studio.cs PadStudio.cs SoundLibrary.cs Appearance.cs SoundPack.cs PackStudio.cs Playback.cs StudioTools.cs Overlay.cs Capture.cs Slices.cs History.cs Profiles.cs LiveTests.cs Tests.cs LibraryTests.cs
    if ($LASTEXITCODE) { throw "Test compilation failed" }
    $options = @()
    if ($Audio) { $options += '--audio' }
    if ($Recovery) { $options += '--recovery' }
    if ($Import) { $options += '--import' }
    if ($Hook) { $options += '--hook' }
    & "$dir\Tests.exe" @options
    if ($LASTEXITCODE) { throw "Tests failed" }
} finally { Pop-Location }
