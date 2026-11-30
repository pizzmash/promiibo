param([string]$Archive)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$dist = Join-Path $root 'dist'
& (Join-Path $PSScriptRoot 'test.ps1')
if (!$Archive) {
    $Archive = Join-Path $dist 'amiitool-r2-upstream.zip'
    if (!(Test-Path -LiteralPath $Archive)) {
        Invoke-WebRequest -UseBasicParsing 'https://github.com/socram8888/amiitool/releases/download/r2/amiitool-win64.zip' -OutFile $Archive
    }
}
$expected = 'C81A5C569811A4EE3EDCD13FBBADAD44396315E9960D33FB5D24895874B13FA5'
if ((Get-FileHash -LiteralPath $Archive -Algorithm SHA256).Hash -ne $expected) { throw 'Unexpected verifier archive hash.' }
Expand-Archive -LiteralPath $Archive -DestinationPath (Join-Path $dist 'amiitool') -Force
$toolFiles = @(Get-ChildItem -LiteralPath (Join-Path $dist 'amiitool') -Force | ForEach-Object Name)
$expectedFiles = @('amiitool.exe','LICENSE-amiitool','LICENSE-mbedtls','apache-2.0.txt')
if (Compare-Object $expectedFiles $toolFiles) { throw 'Unexpected files in distribution helper directory.' }
& (Join-Path $dist 'Checks.exe') --amiitool
if ($LASTEXITCODE -ne 0) { throw 'Synthetic UID preparation test failed.' }
& (Join-Path $PSScriptRoot 'test-verifier.ps1')
Push-Location $root
try {
    Compress-Archive -Force -Path dist/ProMiibo.Cli.exe,dist/ProMiibo.exe,dist/amiitool,LICENSE,THIRD_PARTY_NOTICES.md,README.md,README.ja.md,docs -DestinationPath dist/ProMiibo-windows-cli.zip
} finally { Pop-Location }
