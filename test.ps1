param([switch]$Recovery, [switch]$Import, [switch]$Hook)
$ErrorActionPreference = "Stop"
$dir = Join-Path $env:TEMP ("RogKeyTests-" + [guid]::NewGuid())
New-Item -ItemType Directory -Path $dir | Out-Null
Copy-Item -LiteralPath "$PSScriptRoot\fah.wav" -Destination $dir
Write-Host "Test output in $dir"
Push-Location $PSScriptRoot
try {
    & "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /reference:System.IO.Compression.dll /platform:x64 /main:Tests /resource:Studio.ico,Studio.ico "/out:$dir\Tests.exe" Actions.cs Pads.cs PadListener.cs RogKeyChime.cs Studio.cs PadStudio.cs SoundLibrary.cs Appearance.cs SoundPack.cs PackStudio.cs Tests.cs LibraryTests.cs
    if ($LASTEXITCODE) { throw "Test compilation failed" }
    $options = @()
    if ($Recovery) { $options += '--recovery' }
    if ($Import) { $options += '--import' }
    if ($Hook) { $options += '--hook' }
    & "$dir\Tests.exe" @options
    if ($LASTEXITCODE) { throw "Tests failed" }
} finally { Pop-Location }
