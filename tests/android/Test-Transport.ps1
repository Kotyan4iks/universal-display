param([string] $JavaHome = $env:JAVA_HOME)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$work = (New-Item -ItemType Directory -Force -Path (Join-Path $repo 'android/build/transport-test')).FullName
. (Join-Path $repo 'android/Find-Jdk.ps1')
$javaBin = Find-JdkBin $JavaHome
$source = Join-Path $repo 'android/app/src/main/java/org/universaldisplay/client'
$unit = Join-Path $PSScriptRoot 'TransportTests.java'
$production = @('ConnectionTarget.java', 'PinnedTls.java', 'WireProtocol.java') | ForEach-Object {
    $path = Join-Path $source $_
    if (Test-Path -LiteralPath $path) { $path }
}

& (Join-Path $javaBin 'javac.exe') --release 8 -Xlint:-options -encoding UTF-8 -d $work $unit @production
if ($LASTEXITCODE -ne 0) { throw 'Android transport test compilation failed.' }

$certificates = foreach ($name in @('current', 'expired')) {
    $fixture = Join-Path $work "$name.p12"
    if (Test-Path -LiteralPath $fixture) { Remove-Item -LiteralPath $fixture }
    $lifetime = if ($name -eq 'expired') { @('-startdate', '-2d', '-validity', '1') } else { @('-validity', '2') }
    & (Join-Path $javaBin 'keytool.exe') -genkeypair -alias transport-test -keyalg RSA -keysize 2048 -dname 'CN=Universal Display transport test' -storetype PKCS12 -keystore $fixture -storepass androidtest @lifetime
    if ($LASTEXITCODE -ne 0) { throw "Could not generate the $name TLS test certificate." }
    $fixture
}

& (Join-Path $javaBin 'java.exe') -cp $work org.universaldisplay.client.TransportTests @certificates
if ($LASTEXITCODE -ne 0) { throw 'Android transport tests failed.' }
