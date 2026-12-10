[CmdletBinding()]
param([ValidateSet("Windows", "Android", "Media")][string[]]$Components = @("Windows", "Android", "Media"))

$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $PSScriptRoot
$dependencies = Join-Path $project '.deps'
$cache = Join-Path $dependencies 'downloads'
New-Item -ItemType Directory -Force -Path $cache | Out-Null
$packages = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot 'toolchain.json') | ConvertFrom-Json

foreach ($package in $packages) {
    if ($package.component -notin $Components) { continue }
    $target = Join-Path $dependencies $package.target
    $check = if ($package.probe) { Join-Path $target $package.probe } else { $target }
    if ((Test-Path -LiteralPath $check) -and $package.archive) {
        Write-Host "$($package.name) available at $check"
        continue
    }

    $download = Join-Path $cache $package.file
    $original = Join-Path $dependencies $package.file
    if (Test-Path -LiteralPath $target -PathType Leaf) { $download = $target }
    elseif (Test-Path -LiteralPath $original -PathType Leaf) { $download = $original }
    if (-not (Test-Path -LiteralPath $download)) {
        $pending = "$download.part"
        Write-Host "Downloading $($package.name)"
        Invoke-WebRequest -Uri $package.url -OutFile $pending -UseBasicParsing -TimeoutSec 300
        $sum = (Get-FileHash -LiteralPath $pending -Algorithm $package.algorithm).Hash
        if ($sum -ne $package.hash) { throw "Checksum mismatch for $($package.name)" }
        Move-Item -LiteralPath $pending -Destination $download -Force
    }
    if ((Get-FileHash -LiteralPath $download -Algorithm $package.algorithm).Hash -ne $package.hash) {
        throw "Checksum mismatch for $download"
    }

    if ($package.archive) {
        if ($package.folder) {
            $unpacked = Join-Path $cache ([IO.Path]::GetFileNameWithoutExtension($package.file))
            New-Item -ItemType Directory -Force -Path $unpacked | Out-Null
            tar.exe -xf $download -C $unpacked
            if ($LASTEXITCODE) { throw "Cannot unpack $download" }
            New-Item -ItemType Directory -Force -Path $target | Out-Null
            Get-ChildItem -LiteralPath (Join-Path $unpacked $package.folder) -Force |
                Copy-Item -Destination $target -Recurse -Force
        }
        else {
            New-Item -ItemType Directory -Force -Path $target | Out-Null
            tar.exe -xf $download -C $target
            if ($LASTEXITCODE) { throw "Cannot unpack $download" }
        }
    }
    elseif ($download -ne $target) {
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $target) | Out-Null
        Copy-Item -LiteralPath $download -Destination $target -Force
    }
    if (-not (Test-Path -LiteralPath $check)) { throw "Missing $check after setup" }
    Write-Host "$($package.name) ready at $check"
}
