[CmdletBinding()]
param([switch]$FrameworkDependent, [switch]$NoZip, [string]$Dotnet)

$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $PSScriptRoot
$scratch = [IO.Path]::GetFullPath((Join-Path $project '.local'))
$stage = Join-Path $scratch ("publish-" + [Guid]::NewGuid().ToString('N'))
Push-Location -LiteralPath $project
try {
    $dependencies = Join-Path $project '.deps'
    if (-not $Dotnet) {
        $local = Join-Path $dependencies 'dotnet/dotnet.exe'
        $Dotnet = if (Test-Path -LiteralPath $local) { $local } else { 'dotnet' }
    }
    $env:DOTNET_CLI_HOME = Join-Path $dependencies 'dotnet-home'
    $env:NUGET_PACKAGES = Join-Path $dependencies 'nuget'
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
    $env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
    $hostProject = Join-Path $project 'src/UniversalDisplay.Host/UniversalDisplay.Host.csproj'
    $suffix = if ($FrameworkDependent) { 'win-x64-fdd' } else { 'win-x64' }
    $name = "UniversalDisplay-Host-0.1.0-$suffix"
    $destination = Join-Path $project "artifacts/windows/$name"
    New-Item -ItemType Directory -Force -Path $scratch | Out-Null
    if ((Get-Item -LiteralPath $scratch -Force).Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)) {
        throw 'The project .local build directory must be a regular directory.'
    }
    $publish = (New-Item -ItemType Directory -Force -Path (Join-Path $stage $name)).FullName
    $parameters = @($hostProject, '-c', 'Release', '-r', 'win-x64', '--output', $publish, '-m:1',
        '-p:DisableTransitiveFrameworkReferenceDownloads=true', "-p:RestoreConfigFile=$(Join-Path $project 'NuGet.Config')")
    if ($FrameworkDependent) { $parameters += @('--self-contained', 'false') }
    else { $parameters += @('--self-contained', 'true', '-p:RuntimeFrameworkVersion=10.0.16') }
    & $Dotnet publish @parameters
    if ($LASTEXITCODE -ne 0) { throw "Host publish failed with exit code $LASTEXITCODE" }
    foreach ($document in @('README.md', 'THIRD-PARTY-NOTICES.md')) {
        Copy-Item -LiteralPath (Join-Path $project $document) -Destination $publish -Force
    }
    $dotnetDistribution = Join-Path $dependencies 'dotnet'
    if (-not $FrameworkDependent -and (Test-Path (Join-Path $dotnetDistribution 'LICENSE.txt'))) {
        Copy-Item -LiteralPath (Join-Path $dotnetDistribution 'LICENSE.txt') -Destination (Join-Path $publish 'DOTNET-LICENSE.txt') -Force
        Copy-Item -LiteralPath (Join-Path $dotnetDistribution 'ThirdPartyNotices.txt') -Destination (Join-Path $publish 'DOTNET-NOTICES.txt') -Force
    }
    New-Item -ItemType Directory -Force -Path $destination | Out-Null
    Get-ChildItem -LiteralPath $publish -Force | Copy-Item -Destination $destination -Recurse -Force
    if (-not $NoZip) {
        $stagedZip = Join-Path $stage "$name.zip"
        Compress-Archive -LiteralPath $publish -DestinationPath $stagedZip
        Move-Item -LiteralPath $stagedZip -Destination "$destination.zip" -Force
        Get-FileHash -LiteralPath "$destination.zip" -Algorithm SHA256 | Format-List
    }
    Get-Item -LiteralPath (Join-Path $destination 'UniversalDisplay.Host.exe') | Select-Object -ExpandProperty FullName
}
finally {
    Pop-Location
    if (Test-Path -LiteralPath $stage) {
        $resolved = (Resolve-Path -LiteralPath $stage).Path
        if ((Split-Path -Parent $resolved) -eq $scratch -and
            -not (Get-Item -LiteralPath $resolved -Force).Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)) {
            Remove-Item -LiteralPath $resolved -Recurse -Force
        }
    }
}
