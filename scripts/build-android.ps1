[CmdletBinding()]
param(
    [string] $SdkRoot,
    [string] $JavaHome = $env:JAVA_HOME,
    [string] $OutputPath
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
if (!$SdkRoot) {
    $SdkRoot = Join-Path $repo '.deps/android-sdk'
    if (!(Test-Path -LiteralPath $SdkRoot)) {
        $SdkRoot = if ($env:ANDROID_HOME) { $env:ANDROID_HOME } else { $env:ANDROID_SDK_ROOT }
    }
}
if (!$SdkRoot) { throw 'Set -SdkRoot to an Android SDK containing platform API 35 and Build Tools 35.0.0.' }
if (!$OutputPath) { $OutputPath = Join-Path $repo 'artifacts/android/UniversalDisplay-Client-0.1.0.apk' }
$OutputPath = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputPath)

$sdk = (Resolve-Path -LiteralPath $SdkRoot).Path
$platform = @('platforms/android-35/android.jar', 'platforms/android-35-ext15/android.jar') |
    ForEach-Object { Join-Path $sdk $_ } | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
$tools = @('build-tools/35.0.0', 'build-tools/android-15') | ForEach-Object { Join-Path $sdk $_ } |
    Where-Object { (Test-Path -LiteralPath (Join-Path $_ 'aapt2.exe')) -and
        (Select-String -LiteralPath (Join-Path $_ 'source.properties') -Pattern '^Pkg\.Revision=35\.0\.0\s*$' -Quiet) } |
    Select-Object -First 1
if (!$platform -or !$tools) { throw 'Android platform API 35 or Build Tools 35.0.0 could not be found.' }

$zxing = Join-Path $repo '.deps/zxing/core-3.5.4.jar'
$zxingLicense = Join-Path $repo '.deps/zxing/LICENSE'
if (!(Test-Path -LiteralPath $zxing) -or !(Test-Path -LiteralPath $zxingLicense)) {
    throw 'Place ZXing Core 3.5.4 and its LICENSE in .deps/zxing. See the dependency inventory.'
}
if ((Get-FileHash -LiteralPath $zxing -Algorithm SHA256).Hash -ne '71DE5D89341B5FCF5DD89DA7F44E84D825D0E084CDF3EC77C9ABE26B0F0CEB13') {
    throw 'The downloaded ZXing Core 3.5.4 JAR does not match the pinned SHA-256.'
}

. (Join-Path $repo 'android/Find-Jdk.ps1')
$javaBin = Find-JdkBin $JavaHome
$java = Join-Path $javaBin 'java.exe'
$javac = Join-Path $javaBin 'javac.exe'
$jar = Join-Path $javaBin 'jar.exe'
$keytool = Join-Path $javaBin 'keytool.exe'
$aapt2 = Join-Path $tools 'aapt2.exe'
$aligner = Join-Path $tools 'zipalign.exe'
$dexer = Join-Path $tools 'lib/d8.jar'
$signer = Join-Path $tools 'lib/apksigner.jar'

function Invoke-BuildTool([string] $Executable, [string[]] $ToolArguments) {
    & $Executable @ToolArguments
    if ($LASTEXITCODE -ne 0) {
        throw "$(Split-Path $Executable -Leaf) exited with code $LASTEXITCODE."
    }
}

$signingFolder = (New-Item -ItemType Directory -Force -Path (Join-Path $repo '.local/android')).FullName
$keystore = Join-Path $signingFolder 'development.keystore'
if (!(Test-Path -LiteralPath $keystore)) {
    Invoke-BuildTool $keytool @('-genkeypair', '-alias', 'universal-display-dev', '-keyalg', 'RSA', '-keysize', '2048',
        '-validity', '10000', '-dname', 'CN=Universal Display Development,O=Universal Display', '-storetype', 'PKCS12',
        '-keystore', $keystore, '-storepass', 'android', '-keypass', 'android')
}

$app = Join-Path $repo 'android/app/src/main'
$buildRoot = (New-Item -ItemType Directory -Force -Path (Join-Path $repo 'android/build')).FullName
$work = (New-Item -ItemType Directory -Path (Join-Path $buildRoot ([guid]::NewGuid().ToString('N')))).FullName
$classes = (New-Item -ItemType Directory -Path (Join-Path $work 'classes')).FullName
$generated = (New-Item -ItemType Directory -Path (Join-Path $work 'generated')).FullName
$dex = (New-Item -ItemType Directory -Path (Join-Path $work 'dex')).FullName
$assets = (New-Item -ItemType Directory -Path (Join-Path $work 'assets')).FullName
Copy-Item -LiteralPath $zxingLicense -Destination (Join-Path $assets 'ZXing-LICENSE.txt')
$compiledResources = Join-Path $work 'compiled-resources.zip'
$classArchive = Join-Path $work 'classes.jar'
$unsignedApk = Join-Path $work 'unsigned.apk'
$alignedApk = Join-Path $work 'aligned.apk'
$signedApk = Join-Path $work 'signed.apk'

Invoke-BuildTool $aapt2 @('compile', '--dir', (Join-Path $app 'res'), '-o', $compiledResources)
Invoke-BuildTool $aapt2 @('link', '-I', $platform, '-A', $assets, '--manifest', (Join-Path $app 'AndroidManifest.xml'),
    '--java', $generated, '-o', $unsignedApk, $compiledResources)
$sources = @(Get-ChildItem -Path (Join-Path $app 'java'), $generated -Recurse -Filter '*.java' -File | Sort-Object FullName | ForEach-Object FullName)
Invoke-BuildTool $javac (@('--release', '8', '-Xlint:-options', '-encoding', 'UTF-8', '-classpath', "$platform;$zxing", '-d', $classes) + $sources)
Invoke-BuildTool $jar @('cf', $classArchive, '-C', $classes, '.')
Invoke-BuildTool $java @('-cp', $dexer, 'com.android.tools.r8.D8', '--release', '--min-api', '24',
    '--lib', $platform, '--output', $dex, $classArchive, $zxing)
Invoke-BuildTool $jar @('uf', $unsignedApk, '-C', $dex, 'classes.dex')
Invoke-BuildTool $aligner @('-f', '4', $unsignedApk, $alignedApk)
Invoke-BuildTool $java @('--enable-native-access=ALL-UNNAMED', '-jar', $signer, 'sign', '--ks', $keystore,
    '--ks-key-alias', 'universal-display-dev', '--ks-pass', 'pass:android', '--key-pass', 'pass:android',
    '--out', $signedApk, $alignedApk)
Invoke-BuildTool $aligner @('-c', '4', $signedApk)
Invoke-BuildTool $java @('--enable-native-access=ALL-UNNAMED', '-jar', $signer, 'verify', '--verbose', '--print-certs', $signedApk)

$badging = @(Invoke-BuildTool $aapt2 @('dump', 'badging', $signedApk))
if (!($badging -match "^package: name='org\.universaldisplay\.client'.*versionName='0\.1\.0'") -or
    !($badging -match "^(minSdkVersion|sdkVersion):'24'$") -or !($badging -match "^targetSdkVersion:'35'$") -or
    !($badging -match "^launchable-activity: name='org\.universaldisplay\.client\.MainActivity'")) {
    throw 'The packaged ID, version, or SDK levels did not match the Android client contract.'
}
$apkFiles = @(Invoke-BuildTool $jar @('tf', $signedApk))
if (!($apkFiles -contains 'classes.dex') -or ($apkFiles -match '^lib/|\.so$')) {
    throw 'The APK must contain Java dex code without ABI-specific native libraries.'
}
if (!($apkFiles -contains 'assets/ZXing-LICENSE.txt')) {
    throw 'The ZXing license was absent from the APK.'
}
$badging | Where-Object { $_ -match '^package:|^minSdkVersion:|^sdkVersion:|^targetSdkVersion:|^launchable-activity:' }
Write-Output 'APK contains classes.dex and no ABI-specific native libraries.'

$null = New-Item -ItemType Directory -Force -Path (Split-Path $OutputPath -Parent)
Copy-Item -LiteralPath $signedApk -Destination $OutputPath -Force
Get-FileHash -LiteralPath $OutputPath -Algorithm SHA256

$resolvedWork = Get-Item -LiteralPath $work
$resolvedBuild = Get-Item -LiteralPath $buildRoot
if ($resolvedWork.Parent.FullName -eq $resolvedBuild.FullName -and
    !$resolvedWork.Attributes.HasFlag([System.IO.FileAttributes]::ReparsePoint) -and
    !$resolvedBuild.Attributes.HasFlag([System.IO.FileAttributes]::ReparsePoint)) {
    Remove-Item -LiteralPath $resolvedWork.FullName -Recurse
}
