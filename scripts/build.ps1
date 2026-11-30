$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$out = Join-Path $root 'dist'
[IO.Directory]::CreateDirectory($out) | Out-Null
$sources = @(Get-ChildItem (Join-Path $root 'src/*.cs') | ForEach-Object FullName)
. (Join-Path $PSScriptRoot 'ble-references.ps1')
& $csc @bleRefs /nologo /warnaserror /optimize+ /target:exe "/out:$out/ProMiibo.Cli.exe" $sources
if ($LASTEXITCODE -ne 0) { throw 'CLI build failed.' }
& $csc @bleRefs /nologo /warnaserror /optimize+ /target:winexe /main:Desktop /r:System.Windows.Forms.dll /r:System.Drawing.dll "/out:$out/ProMiibo.exe" $sources (Join-Path $root 'gui/Desktop.cs')
if ($LASTEXITCODE -ne 0) { throw 'GUI build failed.' }
