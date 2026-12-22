param([Parameter(Mandatory)][string]$Runtime)
$ErrorActionPreference = 'Stop'
$vendor = Join-Path (Split-Path $PSScriptRoot) 'vendor\packages'
[void][IO.Directory]::CreateDirectory($vendor)
$packages = Get-Content -LiteralPath "$PSScriptRoot\Packages.json" -Raw | ConvertFrom-Json
foreach ($pkg in $packages) {
    $path = Join-Path $vendor $pkg.file
    if (!(Test-Path -LiteralPath $path)) {
        Write-Host "Downloading $($pkg.file)"
        Invoke-WebRequest -UseBasicParsing -Uri $pkg.url -OutFile "$path.partial"
        if ((Get-FileHash -LiteralPath "$path.partial").Hash -ne $pkg.sha256) { throw "Wrong checksum for $path" }
        Move-Item -LiteralPath "$path.partial" -Destination $path
    }
    if ((Get-FileHash -LiteralPath $path).Hash -ne $pkg.sha256) { throw "Wrong checksum for $path" }
    if ($pkg.file.EndsWith('.zip')) {
        [IO.Compression.ZipFile]::ExtractToDirectory($path,$Runtime)
    } else {
        foreach ($item in $pkg.files) {
            # The MSYS2 bin/ DLLs sit beside UxPlay, plugins retain lib/gstreamer-1.0/.
            $strip = if ($item.StartsWith('bin/')) { 2 } else { 1 }
            & tar.exe -xf $path -C $Runtime "--strip-components=$strip" "ucrt64/$item"
            if ($LASTEXITCODE) { throw "Unable to unpack $item" }
        }
    }
}
