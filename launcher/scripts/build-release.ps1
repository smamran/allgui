$ErrorActionPreference = 'Stop'

$launcherDir = Split-Path -Parent $PSScriptRoot
Push-Location $launcherDir
try {
    cargo build --release
    if ($LASTEXITCODE -ne 0) {
        exit $LASTEXITCODE
    }
}
finally {
    Pop-Location
}

& (Join-Path $PSScriptRoot 'create-root-shortcut.ps1')
