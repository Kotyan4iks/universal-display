function Find-JdkBin([string] $JavaHome) {
    $requiredTools = @('java.exe', 'javac.exe', 'jar.exe', 'keytool.exe')
    if ($JavaHome) {
        $candidates = @(Join-Path $JavaHome 'bin')
    } else {
        $candidates = @(
            $compiler = Get-Command javac.exe -ErrorAction SilentlyContinue
            if ($compiler) { Split-Path $compiler.Source }
            $oracleRoot = Join-Path $env:ProgramFiles 'Java'
            if (Test-Path -LiteralPath $oracleRoot) {
                Get-ChildItem -LiteralPath $oracleRoot -Filter 'jdk-*' -Directory |
                    Sort-Object Name -Descending | ForEach-Object { Join-Path $_.FullName 'bin' }
            }
        )
    }
    foreach ($candidate in $candidates) {
        $missing = $requiredTools | Where-Object { !(Test-Path -LiteralPath (Join-Path $candidate $_) -PathType Leaf) }
        if (!$missing) { return $candidate }
    }
    throw 'Set -JavaHome or JAVA_HOME to a complete JDK (version 17 or later).'
}
