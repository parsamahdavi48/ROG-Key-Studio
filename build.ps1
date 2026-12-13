$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
$csc="$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $csc /nologo /platform:x64 /target:winexe /win32icon:Studio.ico /resource:Studio.ico,Studio.ico /out:ROG-Key-Studio.exe RogKeyChime.cs Actions.cs Studio.cs
if($LASTEXITCODE){throw 'Compilation failed'}
} finally { Pop-Location }
