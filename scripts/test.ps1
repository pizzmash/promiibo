$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot 'build.ps1')
$root = Split-Path $PSScriptRoot
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$sources = @(Get-ChildItem (Join-Path $root 'src/*.cs') | ForEach-Object FullName)
$testExe = Join-Path $root 'dist/Checks.exe'
. (Join-Path $PSScriptRoot 'ble-references.ps1')
& $csc @bleRefs /nologo /warnaserror /main:Checks "/out:$testExe" $sources (Join-Path $root 'tests/Checks.cs')
if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed.' }
& $testExe
if ($LASTEXITCODE -ne 0) { throw 'Checks failed.' }
