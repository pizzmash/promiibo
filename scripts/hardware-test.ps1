$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$cli = Join-Path $root 'dist/ProMiibo.Cli.exe'
$logs = Join-Path $root 'logs'
[IO.Directory]::CreateDirectory($logs) | Out-Null
$log = Join-Path $logs ("probe-" + (Get-Date -Format yyyyMMdd-HHmmss-ffff) + ".log")
foreach ($operation in 'scan','status') {
    & $cli $operation | Tee-Object -FilePath $log -Append
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}
