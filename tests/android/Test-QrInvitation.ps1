param([string] $JavaHome = $env:JAVA_HOME, [string] $HostQrImage, [string] $ExpectedInvitation)

$ErrorActionPreference = 'Stop'
if ([bool]$HostQrImage -ne [bool]$ExpectedInvitation) { throw 'Supply both -HostQrImage and -ExpectedInvitation to check a Host fixture.' }
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
. (Join-Path $repo 'android/Find-Jdk.ps1')
$javaBin = Find-JdkBin $JavaHome
$zxing = Join-Path $repo '.deps/zxing/core-3.5.4.jar'
$classes = (New-Item -ItemType Directory -Force -Path (Join-Path $repo 'android/build/qr-test')).FullName
$source = Join-Path $repo 'android/app/src/main/java/org/universaldisplay/client'
$production = @('ConnectionTarget.java', 'QrInvitation.java') | ForEach-Object {
    $path = Join-Path $source $_
    if (Test-Path -LiteralPath $path) { $path }
}
$compilerArguments = @('--release', '8', '-Xlint:-options', '-encoding', 'UTF-8', '-cp', $zxing, '-d', $classes,
    (Join-Path $PSScriptRoot 'QrInvitationTests.java')) + @($production)
& (Join-Path $javaBin 'javac.exe') @compilerArguments
if ($LASTEXITCODE -ne 0) { throw 'QR invitation test compilation failed.' }

$arguments = @()
if ($HostQrImage) { $arguments = @((Resolve-Path -LiteralPath $HostQrImage).Path, $ExpectedInvitation) }
& (Join-Path $javaBin 'java.exe') -cp "$classes;$zxing" org.universaldisplay.client.QrInvitationTests @arguments
if ($LASTEXITCODE -ne 0) { throw 'QR invitation tests failed.' }
