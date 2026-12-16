# The Windows build ships these two managed DLLs next to the EXE.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$libs = @{
    'NAudio.Core'   = @('63EC0488354353F035764E2CAE470B04AFB790B0E5A9706ED1987B9AF3CFE02F','732EEEB80055A946962DF3334A0574627CAF54E3BB300D214EA1BD7E7722A83A')
    'NAudio.Wasapi' = @('AEC112D586ADF06C467F444AEC745BDE4932D7B44D77B393634FE5EA09E20B12','B3C3CF45593485FE07BE8EE120B6BC729B9FF6F9A3307880BB9189B46D3C52A4')
}
foreach($name in $libs.Keys){
    $dll = Join-Path $PSScriptRoot "$name.dll"
    if(Test-Path -LiteralPath $dll){
        if((Get-FileHash -LiteralPath $dll).Hash -ne $libs[$name][1]){throw "Unexpected $dll. Check the file before rebuilding."}
        continue
    }
    $id = $name.ToLowerInvariant()
    $tmp = Join-Path $PSScriptRoot "obj\$([guid]::NewGuid())"
    New-Item -ItemType Directory -Path $tmp -Force | Out-Null
    $package = Join-Path $tmp "$id.nupkg"
    $originalProtocol = [Net.ServicePointManager]::SecurityProtocol
    try {
        if ($originalProtocol -ne [Net.SecurityProtocolType]::SystemDefault) {
            [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        }
        Invoke-WebRequest -UseBasicParsing -Uri "https://api.nuget.org/v3-flatcontainer/$id/2.4.0/$id.2.4.0.nupkg" -OutFile $package
    } finally {
        [Net.ServicePointManager]::SecurityProtocol = $originalProtocol
    }
    if((Get-FileHash -LiteralPath $package).Hash -ne $libs[$name][0]){throw "Package verification failed for $name"}
    $archive = [IO.Compression.ZipFile]::OpenRead($package)
    $staged = Join-Path $tmp "$name.dll"
    try{
        [IO.Compression.ZipFileExtensions]::ExtractToFile($archive.GetEntry("lib/netstandard2.0/$name.dll"),$staged)
    }finally{$archive.Dispose()}
    if((Get-FileHash -LiteralPath $staged).Hash -ne $libs[$name][1]){throw "Assembly verification failed for $name"}
    Copy-Item -LiteralPath $staged -Destination $PSScriptRoot
}
