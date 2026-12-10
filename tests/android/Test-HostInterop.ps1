param([string] $JavaHome = $env:JAVA_HOME, [string] $DotNet)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
. (Join-Path $repo 'android/Find-Jdk.ps1')
$javaBin = Find-JdkBin $JavaHome
$classes = (New-Item -ItemType Directory -Force -Path (Join-Path $repo 'android/build/host-interop')).FullName
$fixtures = Join-Path $PSScriptRoot 'host-interop'
$source = Join-Path $repo 'android/app/src/main/java/org/universaldisplay/client'
$transport = @('ConnectionTarget.java', 'PinnedTls.java', 'WireProtocol.java') | ForEach-Object { Join-Path $source $_ }
& (Join-Path $javaBin 'javac.exe') --release 8 -Xlint:-options -d $classes (Join-Path $fixtures 'JavaClientCheck.java') @transport
if ($LASTEXITCODE -ne 0) { throw 'Java interoperability fixture compilation failed.' }

if (!$DotNet) {
    $DotNet = Join-Path $repo '.deps/dotnet/dotnet.exe'
    if (!(Test-Path -LiteralPath $DotNet)) { $DotNet = (Get-Command dotnet.exe -ErrorAction Stop).Source }
}
$localHome = (New-Item -ItemType Directory -Force -Path (Join-Path $classes 'dotnet-home')).FullName
$options = @{
    'DOTNET_CLI_HOME' = $localHome
    'DOTNET_CLI_TELEMETRY_OPTOUT' = '1'
    'DOTNET_GENERATE_ASPNET_CERTIFICATE' = 'false'
    'DOTNET_ADD_GLOBAL_TOOLS_TO_PATH' = 'false'
    'DOTNET_NOLOGO' = '1'
}
$previous = @{}
foreach ($key in $options.Keys) {
    $previous[$key] = [Environment]::GetEnvironmentVariable($key)
    [Environment]::SetEnvironmentVariable($key, $options[$key])
}
try {
    & $DotNet run --project (Join-Path $fixtures 'Fixture.csproj') --configuration Release -- (Join-Path $javaBin 'java.exe') $classes
    if ($LASTEXITCODE -ne 0) { throw 'The Android Java transport and Host interoperability test failed.' }
} finally {
    foreach ($key in $options.Keys) { [Environment]::SetEnvironmentVariable($key, $previous[$key]) }
}
