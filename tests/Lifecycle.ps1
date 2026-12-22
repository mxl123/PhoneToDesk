# Integration test. Run in a desktop session with no receiver or mirroring session active.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Windows.Forms
[Windows.Forms.Application]::EnableVisualStyles()
$root = Split-Path $PSScriptRoot
$assembly = [Reflection.Assembly]::LoadFrom("$root\PhoneToDesk.exe")
$type = $assembly.GetType('ReceiverWindow',$true)
$flags = [Reflection.BindingFlags]'Instance,NonPublic'
function Wait-ForUi([scriptblock]$check, [string]$timeout) {
    $end = [DateTime]::UtcNow.AddSeconds(15)
    do {
        [Windows.Forms.Application]::DoEvents()
        if (& $check) { return }
        Start-Sleep -Milliseconds 40
    } while ([DateTime]::UtcNow -lt $end)
    throw $timeout
}
foreach ($mode in 'open','startup','button') {
    if ((Get-Process PhoneToDesk,uxplay-windows -ErrorAction SilentlyContinue)) {
        throw 'Close existing receivers before this test.'
    }
    $form = [Activator]::CreateInstance($type, $true)
    $form.ShowInTaskbar = $false
    $form.StartPosition = 'Manual'
    $form.Location = [Drawing.Point]::new(-10000,-10000)
    $form.Show()
    try {
        Wait-ForUi { $null -ne $type.GetField('startup',$flags).GetValue($form) } 'Startup did not begin'
        if ($mode -ne 'startup') {
            $heading = $type.GetField('heading',$flags).GetValue($form)
            Wait-ForUi { $heading.Text -eq '等待 iPhone 连接' } 'Receiver not ready'
            $service = Get-Process uxplay-windows -ErrorAction Stop
            if (!($service.Modules | Where-Object ModuleName -eq 'd3dcompiler_47.dll' | Where-Object FileName -eq "$env:SystemRoot\System32\d3dcompiler_47.dll")) {
                throw 'System D3D compiler is not loaded.'
            }
            $form.WindowState = 'Minimized'
            [Windows.Forms.Application]::DoEvents()
            if ($service.HasExited) { throw 'Receiver exited on minimize' }
            $form.WindowState = 'Normal'
        }
    } finally {
        if ($mode -eq 'button') {
            ($form.Controls | Where-Object Text -eq '退出程序').PerformClick()
        } else { $form.Close() }
        Wait-ForUi { $form.IsDisposed } 'Form did not close'
    }
    if (Get-Process uxplay-windows -ErrorAction SilentlyContinue) { throw 'Receiver still running' }
    if ([Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveTcpListeners().Port -contains 7123) {
        throw 'Port still occupied'
    }
    Write-Host "PASS $mode - receiver and tray closed"
}
