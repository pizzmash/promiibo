$metadata = Join-Path $env:WINDIR 'System32/WinMetadata'
$framework = Split-Path $csc
$bleRefs = @(
    "/r:$metadata/Windows.Devices.winmd"
    "/r:$metadata/Windows.Foundation.winmd"
    "/r:$metadata/Windows.Storage.winmd"
    "/r:$framework/System.Runtime.dll"
    "/r:$framework/System.Runtime.InteropServices.WindowsRuntime.dll"
)
