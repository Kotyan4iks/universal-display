[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string] $Configuration = 'Release',
    [string] $DotNet
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
if (!$DotNet) {
    $DotNet = Join-Path $repo '.deps/dotnet/dotnet.exe'
    if (!(Test-Path -LiteralPath $DotNet -PathType Leaf)) {
        $DotNet = (Get-Command dotnet.exe -ErrorAction Stop).Source
    }
}

$project = Join-Path $repo 'src/UniversalDisplay.Capture/UniversalDisplay.Capture.csproj'
& $DotNet build $project --configuration $Configuration --nologo
if ($LASTEXITCODE -ne 0) { throw "Windows capture build exited with code $LASTEXITCODE." }
