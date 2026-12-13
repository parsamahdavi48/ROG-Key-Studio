$ErrorActionPreference = "Stop"
$dir = Join-Path $env:TEMP ("RogKeyTests-" + [guid]::NewGuid())
New-Item -ItemType Directory -Path $dir | Out-Null
Copy-Item "$PSScriptRoot\chime.wav" $dir
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo "/out:$dir\Tests.exe" "$PSScriptRoot\Actions.cs" "$PSScriptRoot\Tests.cs"
if ($LASTEXITCODE) { throw "Test compilation failed" }
& "$dir\Tests.exe"
if ($LASTEXITCODE) { throw "Tests failed" }
