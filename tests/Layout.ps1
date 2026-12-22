# Offline WinForms regression check. No receiver is launched.
param([string]$PreviewDir)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms,System.Drawing
[Windows.Forms.Application]::EnableVisualStyles()
$root = Split-Path $PSScriptRoot
$assembly = [Reflection.Assembly]::LoadFrom("$root\PhoneToDesk.exe")
$type = $assembly.GetType('ReceiverWindow', $true)
$flags = [Reflection.BindingFlags]'NonPublic,Instance'
$ctor = $type.GetConstructor($flags, $null, [type[]]@([int]), $null)
foreach ($dpi in 144,96,192) {
    $form = $ctor.Invoke(@([int]$dpi))
    try {
        $form.ShowInTaskbar = $false
        $form.StartPosition = 'Manual'
        $form.Location = [Drawing.Point]::new(-10000,-10000)
        $form.Show()
        $form.PerformLayout()
        $scale = $dpi / 96.0
        $heading = $type.GetField('heading', $flags).GetValue($form)
        $hint = $type.GetField('hint', $flags).GetValue($form)
        if ($heading.Left -lt 78 * $scale -or $heading.Bottom -gt $hint.Top) {
            throw "Header overlaps the icon or status at $dpi DPI"
        }
        $type.GetMethod('Stopped', $flags).Invoke($form, $null)
        foreach ($parent in @($form) + @($form.Controls | Where-Object { $_ -is [Windows.Forms.Panel] })) {
            foreach ($control in $parent.Controls) {
                if (!$parent.ClientRectangle.Contains($control.Bounds)) { throw "Outside window at $dpi DPI" }
                if ($control -is [Windows.Forms.Label]) {
                    $size = $control.GetPreferredSize([Drawing.Size]::new($control.Width,0))
                    if ($size.Height -gt $control.Height) { throw "Clipped at $dpi DPI - $($control.Text)" }
                }
            }
        }
        if ($PreviewDir) {
            $bitmap = [Drawing.Bitmap]::new($form.Width,$form.Height)
            try {
                $form.DrawToBitmap($bitmap, [Drawing.Rectangle]::new(0,0,$form.Width,$form.Height))
                $bitmap.Save("$PreviewDir\layout-$dpi.png",[Drawing.Imaging.ImageFormat]::Png)
            } finally { $bitmap.Dispose() }
        }
        Write-Host "PASS $dpi DPI" $form.ClientSize
    } finally { $form.Dispose() }
}
