$ErrorActionPreference = 'Stop'
$dist = Join-Path (Split-Path $PSScriptRoot) 'dist'
$cli = Join-Path $dist 'ProMiibo.Cli.exe'
$helper = Join-Path $dist 'amiitool/amiitool.exe'
$temp = Join-Path ([IO.Path]::GetTempPath()) ('promiibo-synthetic-' + [Guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($temp) | Out-Null
$key = Join-Path $temp 'synthetic keys.bin'
$plain = Join-Path $temp 'synthetic plain.bin'
$tag = Join-Path $temp 'synthetic tag.bin'
try {
    $records = New-Object byte[] 160
    $records[16]=65; $records[96]=66
    $records[0]=1; $records[80]=2
    [IO.File]::WriteAllBytes($key,$records)
    $bytes = New-Object byte[] 540
    $bytes[0x1d4]=4; $bytes[0x1d7]=0x8c
    [IO.File]::WriteAllBytes($plain,$bytes)
    & $helper -e -k $key -i $plain -o $tag
    if ($LASTEXITCODE -ne 0) { throw 'Synthetic pack failed.' }
    & $cli verify $key $tag
    if ($LASTEXITCODE -ne 0) { throw 'Synthetic valid image rejected.' }
    $bytes=[IO.File]::ReadAllBytes($tag)
    $bytes[160]=$bytes[160] -bxor 1
    [IO.File]::WriteAllBytes($tag,$bytes)
    $output = & $cli verify $key $tag
    if ($LASTEXITCODE -ne 4 -or !($output -match 'integrity_check_failed')) { throw 'Synthetic corruption was not identified.' }
    Write-Output 'Verified synthetic image and rejected authenticated-data corruption.'
} finally {
    foreach ($file in $key,$plain,$tag) { [IO.File]::Delete($file) }
    [IO.Directory]::Delete($temp)
}
# The last native invocation intentionally rejected the corrupted fixture.
exit 0
