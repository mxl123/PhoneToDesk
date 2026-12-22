[CmdletBinding()]
param([string]$Runtime, [switch]$ReusePackage)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression,System.IO.Compression.FileSystem
$project = Split-Path $PSScriptRoot
$Output = Join-Path $project 'PhoneToDesk.exe'
$cache = Join-Path $project '.build'
[void][IO.Directory]::CreateDirectory($cache)
$archive = Join-Path $cache 'runtime.zip'
$index = Join-Path $cache 'files.sha256'
$compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$stamp = Join-Path $cache 'package-inputs.txt'
$fingerprint = (('Packages.json','Prepare.ps1','Build.ps1' | ForEach-Object {
    (Get-FileHash -LiteralPath (Join-Path $PSScriptRoot $_)).Hash
}) -join '-')
$standard = !$Runtime
if ($standard -and (Test-Path -LiteralPath $stamp) -and
    (Test-Path -LiteralPath $index) -and (Test-Path -LiteralPath $archive) -and
    (Get-Content -LiteralPath $stamp -Raw).Trim() -eq $fingerprint) {
    $ReusePackage = $true
}
if (!$ReusePackage) {
    [IO.File]::WriteAllText($stamp, 'building')
    if (!$Runtime) {
        $Runtime = Join-Path $cache ('runtime-' + [Guid]::NewGuid().ToString('N'))
        & "$PSScriptRoot\Prepare.ps1" -Runtime $Runtime
    }
    $Runtime = (Resolve-Path $Runtime).Path.TrimEnd('\')
    foreach ($name in 'uxplay-windows.exe','LICENSE.rtf','libgstnet-1.0-0.dll',
             'lib\gstreamer-1.0\libgsttcp.dll','lib\gstreamer-1.0\libgstjpeg.dll') {
        if (!(Test-Path -LiteralPath (Join-Path $Runtime $name) -PathType Leaf)) { throw "Missing $name" }
    }
    $entries = [Collections.Generic.List[string]]::new()
    $stream = [IO.File]::Create($archive)
    try {
        $zip = [IO.Compression.ZipArchive]::new($stream, [IO.Compression.ZipArchiveMode]::Create)
        try {
            foreach ($file in Get-ChildItem -LiteralPath $Runtime -Recurse -File | Sort-Object FullName) {
                $name = $file.FullName.Substring($Runtime.Length+1).Replace('\','/')
                # The upstream DLL imports msvcp_win symbols absent on some Windows builds.
                if ($file.Name -ieq 'D3DCompiler_47.dll') { continue }
                if ($file.Extension -ne '.dll' -and $name -notin @(
                    'uxplay-windows.exe','mDNSResponder.exe','uxplay-bluetooth-beacon.exe',
                    'gst-inspect-1.0.exe','LICENSE.rtf','resources/icon.ico','resources/uxplay_arguments_list.txt')) { continue }
                $hash = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash
                $entries.Add("$hash $name")
                [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $file.FullName, $name)
            }
        } finally { $zip.Dispose() }
    } finally { $stream.Dispose() }
    [IO.File]::WriteAllLines($index, $entries)
    if ($standard) { [IO.File]::WriteAllText($stamp, $fingerprint) }
}
if (Select-String -LiteralPath $index -Pattern '(?i) D3DCompiler_47\.dll$' -Quiet) {
    throw 'Old package includes a Windows DLL. Rebuild without -ReusePackage.'
}
& "$PSScriptRoot\Icon.ps1" -Path "$cache\app.ico"
$program = Join-Path $cache 'PhoneToDesk.exe'
& $compiler /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /utf8output `
    "/out:$program" "/win32manifest:$project\src\app.manifest" "/win32icon:$cache\app.ico" `
    /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll `
    /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.ServiceProcess.dll `
    "/resource:$archive,runtime.zip" "/resource:$index,files.sha256" `
    "$project\src\Receiver.cs" "$project\src\Program.cs"
if ($LASTEXITCODE) { throw 'C# build failed' }
if (Test-Path -LiteralPath $Output) {
    [IO.File]::Replace($program, $Output, (Join-Path $cache 'PhoneToDesk.previous.exe'))
} else {
    Move-Item -LiteralPath $program -Destination $Output
}
Get-Item -LiteralPath $Output | Select-Object FullName,Length
