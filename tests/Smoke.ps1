# Windows PowerShell 5.1, no iPhone or running UxPlay required.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$assembly = [Reflection.Assembly]::LoadFrom("$root\PhoneToDesk.exe")
$flags = [Reflection.BindingFlags]'Static,NonPublic'
$receiver = $assembly.GetType('Receiver', $true)
$instance = [Activator]::CreateInstance($receiver, $true)
$make = $receiver.GetMethod('MakeProfile', $flags)
$migrate = $receiver.GetMethod('MigrateProfile', $flags)
$parse = $receiver.GetMethod('ReadProfile', [Reflection.BindingFlags]'Instance,NonPublic')
$generated = $make.Invoke($null, $null)
if (!$generated.StartsWith('-n PhoneToDesk ') -or !$generated.Contains('host=127.0.0.1')) { throw 'Unexpected profile' }
$parse.Invoke($instance, @($generated))
$legacy = $generated.Replace('-n PhoneToDesk ','-n Tapveo-1234 ')
$migrated = $migrate.Invoke($null, @($legacy))
if (!$migrated.StartsWith('-n PhoneToDesk ') -or !$migrated.Contains('02:50:54:44:')) { throw 'Migration failed' }
if ($migrate.Invoke($null,@($migrated)) -ne $migrated) { throw 'Migration is not idempotent' }
if ($migrate.Invoke($null,@('-n Other')) -ne '-n Other') { throw 'Other profiles must be preserved' }
if ([regex]::Match($generated,'-pin (\d+)').Value -ne [regex]::Match($migrated,'-pin (\d+)').Value) {
    throw 'Pairing code changed'
}
$testDir = Join-Path "$root\.build" 'verify'
$prepare = $assembly.GetType('Package').GetMethod('Prepare', $flags)
$runtime = $prepare.Invoke($null, @([string]$testDir))
if ($prepare.Invoke($null, @([string]$testDir)) -ne $runtime) { throw 'Runtime not reused' }
if (Test-Path -LiteralPath "$runtime\D3DCompiler_47.dll") {
    throw 'The receiver must use the Windows copy of D3DCompiler_47.dll'
}
$env:GST_PLUGIN_PATH = "$runtime\lib\gstreamer-1.0"
$env:GST_PLUGIN_SYSTEM_PATH = ''
$env:GST_REGISTRY = "$testDir\gst.bin"
foreach ($plugin in 'avdec_h264','tcpserversink','jpegenc','d3d11videosink') {
    & "$runtime\gst-inspect-1.0.exe" $plugin | Out-Null
    if ($LASTEXITCODE -ne 0) {throw "GStreamer plugin unavailable: $plugin"}
}
Write-Host 'PASS: receiver profile, migration, runtime extraction and reuse, GStreamer plugins.'
