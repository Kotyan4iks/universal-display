[CmdletBinding()]
param([switch]$IncludeCapture, [switch]$SkipMedia, [string]$Dotnet, [string]$Ffmpeg)

$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $PSScriptRoot
Push-Location -LiteralPath $project
try {
    if (-not $Dotnet) {
        $local = Join-Path $project '.deps/dotnet/dotnet.exe'
        $Dotnet = if (Test-Path -LiteralPath $local) { $local } else { 'dotnet' }
    }
    if (-not $Ffmpeg) { $Ffmpeg = Join-Path $project '.deps/ffmpeg9/bin/ffmpeg.exe' }
    $env:DOTNET_CLI_HOME = Join-Path $project '.deps/dotnet-home'
    $env:NUGET_PACKAGES = Join-Path $project '.deps/nuget'
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
    $env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
    $scratch = (New-Item -ItemType Directory -Force -Path (Join-Path $project '.local/tests')).FullName
    $qrFixture = Join-Path $scratch 'invitation.png'
    $dummyInvite = 'ud1:192.0.2.20:43117:AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA:AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAE'

    function Invoke-ManagedChecks([string]$Name, [string[]]$Arguments) {
        $testProject = "tests/UniversalDisplay.$Name.Tests"
        Write-Host "## $Name"
        & $Dotnet build $testProject -c Release --nologo -m:1
        if ($LASTEXITCODE) { throw "$Name build failed: $LASTEXITCODE" }
        & $Dotnet run --project $testProject -c Release --no-build -- @Arguments
        if ($LASTEXITCODE) { throw "$Name checks failed: $LASTEXITCODE" }
    }

    Invoke-ManagedChecks 'Core'
    Invoke-ManagedChecks 'Host' @($qrFixture)

    Write-Host '## Android transport'
    & './tests/android/Test-Transport.ps1'
    Write-Host '## Android QR and Host interoperability'
    & './tests/android/Test-QrInvitation.ps1' -HostQrImage $qrFixture -ExpectedInvitation $dummyInvite
    & './tests/android/Test-HostInterop.ps1' -DotNet $Dotnet

    if (-not $SkipMedia) { Invoke-ManagedChecks 'Media' @($Ffmpeg) }
    if ($IncludeCapture) {
        Invoke-ManagedChecks 'Capture'
        Invoke-ManagedChecks 'Audio'
    }
    Write-Host '## Roadmap'
    python scripts/generate-roadmap.py --check
    if ($LASTEXITCODE) { throw 'Roadmap checks failed' }
}
finally {
    Pop-Location
}
