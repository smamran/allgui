param(
    [string]$ExePath
)

$ErrorActionPreference = 'Stop'

$launcherDir = Split-Path -Parent $PSScriptRoot
$repoRoot = Split-Path -Parent $launcherDir

if (-not $ExePath) {
    $ExePath = Join-Path $launcherDir 'target\release\allgui-launcher.exe'
}

if (-not (Test-Path -LiteralPath $ExePath)) {
    throw "Release executable not found at: $ExePath. Build it first with: cargo build --release"
}

$resolvedExe = (Resolve-Path -LiteralPath $ExePath).Path
$shortcutPath = Join-Path $repoRoot 'allgui Launcher.lnk'

$wsh = New-Object -ComObject WScript.Shell
$shortcut = $wsh.CreateShortcut($shortcutPath)
$shortcut.TargetPath = $resolvedExe
$shortcut.WorkingDirectory = $repoRoot
$shortcut.Description = 'Unified Launcher for allgui (13 GUI implementations)'
$shortcut.IconLocation = "$resolvedExe,0"
$shortcut.Save()

Write-Host "Created shortcut: $shortcutPath -> $resolvedExe (WorkingDirectory: $repoRoot)"
