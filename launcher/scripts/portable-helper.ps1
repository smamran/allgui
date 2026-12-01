param(
    [Parameter(Mandatory = $true)]
    [ValidateSet('check', 'plan', 'record', 'finalize', 'refresh-path')]
    [string]$Action,

    [string]$Root = (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)),
    [string]$OutDir = '',
    [string]$StateFile = '',
    [string]$EnvFile = '',
    [string]$AppId = '',
    [string]$Status = '',
    [string]$Note = '',
    [string]$Mode = 'initial'
)

$ErrorActionPreference = 'Stop'

if (-not $OutDir) { $OutDir = Join-Path $Root 'allgui-release' }
if (-not $StateFile) { $StateFile = Join-Path $env:TEMP 'allgui-portable-build-state.json' }
$AppsOutDir = Join-Path $OutDir 'apps'
$ManifestPath = Join-Path $Root 'launcher\apps.json'
$HtmlPath = Join-Path $Root 'build.html'
$Utf8NoBom = New-Object System.Text.UTF8Encoding($false)

function Write-Utf8NoBom {
    param([string]$Path, [string]$Text)
    $parent = Split-Path -Parent $Path
    if ($parent -and -not (Test-Path -LiteralPath $parent)) {
        New-Item -ItemType Directory -Force -Path $parent | Out-Null
    }
    [System.IO.File]::WriteAllText($Path, $Text, $Utf8NoBom)
}

function Html-Escape {
    param([string]$Text)
    if ($null -eq $Text) { return '' }
    return [System.Net.WebUtility]::HtmlEncode($Text)
}

function Format-Bytes {
    param([long]$Bytes)
    if ($Bytes -ge 1GB) { return '{0:N2} GB' -f ($Bytes / 1GB) }
    if ($Bytes -ge 1MB) { return '{0:N1} MB' -f ($Bytes / 1MB) }
    if ($Bytes -ge 1KB) { return '{0:N0} KB' -f ($Bytes / 1KB) }
    return "$Bytes B"
}

function Invoke-QuickTool {
    param([string]$Exe, [string[]]$ToolArgs)
    try {
        $psi = New-Object System.Diagnostics.ProcessStartInfo
        $psi.FileName = $Exe
        $quotedArgs = $ToolArgs | ForEach-Object {
            if ($_ -match '[\s"]') {
                '"' + ($_ -replace '"', '\"') + '"'
            } else {
                $_
            }
        }
        $psi.Arguments = ($quotedArgs -join ' ')
        $psi.UseShellExecute = $false
        $psi.RedirectStandardOutput = $true
        $psi.RedirectStandardError = $true
        $psi.CreateNoWindow = $true
        $p = [System.Diagnostics.Process]::Start($psi)
        if (-not $p.WaitForExit(6000)) {
            try { $p.Kill() } catch {}
            return $null
        }
        $out = ($p.StandardOutput.ReadToEnd() + "`n" + $p.StandardError.ReadToEnd()).Trim()
        if ($p.ExitCode -eq 0) { return $out }
        return $null
    } catch {
        return $null
    }
}

function Find-CommandPath {
    param([string[]]$Names)
    foreach ($n in $Names) {
        $cmd = Get-Command $n -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($cmd) { return $cmd.Source }
    }
    return $null
}

function Find-QtSetup {
    $presetFile = Join-Path $Root 'qtgui\CMakePresets.json'
    $prefix = $env:CMAKE_PREFIX_PATH
    if (-not $prefix -and $env:QTDIR) { $prefix = $env:QTDIR }
    $cxx = $null

    if (-not $prefix -and (Test-Path -LiteralPath $presetFile)) {
        try {
            $preset = Get-Content -LiteralPath $presetFile -Raw | ConvertFrom-Json
            $rel = $preset.configurePresets | Where-Object { $_.name -eq 'llvm-mingw-release' } | Select-Object -First 1
            if ($rel -and $rel.cacheVariables) {
                if ($rel.cacheVariables.CMAKE_PREFIX_PATH) { $prefix = [string]$rel.cacheVariables.CMAKE_PREFIX_PATH }
                if ($rel.cacheVariables.CMAKE_CXX_COMPILER) { $cxx = [string]$rel.cacheVariables.CMAKE_CXX_COMPILER }
            }
        } catch {}
    }

    $ninja = Find-CommandPath @('ninja.exe', 'ninja')
    if (-not $ninja -and (Test-Path -LiteralPath 'D:\Programs\Qt\Tools\Ninja\ninja.exe')) {
        $ninja = 'D:\Programs\Qt\Tools\Ninja\ninja.exe'
    }

    $windeployqt = $null
    if ($prefix -and (Test-Path -LiteralPath (Join-Path $prefix 'bin\windeployqt.exe'))) {
        $windeployqt = Join-Path $prefix 'bin\windeployqt.exe'
    } else {
        $windeployqt = Find-CommandPath @('windeployqt.exe', 'windeployqt')
        if ($windeployqt -and -not $prefix) {
            $prefix = Split-Path -Parent (Split-Path -Parent $windeployqt)
        }
    }

    if (-not $cxx -or -not (Test-Path -LiteralPath $cxx)) {
        $cxx = Find-CommandPath @('clang++.exe', 'g++.exe')
    }

    $ok = ($null -ne $windeployqt) -and ($null -ne $cxx) -and (Test-Path -LiteralPath $cxx) -and ($null -ne $ninja)
    return [pscustomobject]@{
        Ok = $ok
        Prefix = $prefix
        Cxx = $cxx
        Ninja = $ninja
        Windeployqt = $windeployqt
    }
}

function Find-Jlink {
    $jl = Find-CommandPath @('jlink.exe', 'jlink')
    if ($jl) { return $jl }
    if ($env:JAVA_HOME) {
        $c = Join-Path $env:JAVA_HOME 'bin\jlink.exe'
        if (Test-Path -LiteralPath $c) { return $c }
    }
    $dirs = Get-ChildItem 'C:\Program Files\Java\jdk*' -Directory -ErrorAction SilentlyContinue | Sort-Object Name -Descending
    foreach ($d in $dirs) {
        $c = Join-Path $d.FullName 'bin\jlink.exe'
        if (Test-Path -LiteralPath $c) { return $c }
    }
    return $null
}

function Get-SdkStatuses {
    # 1. Rust
    $cargo = Find-CommandPath @('cargo.exe', 'cargo')
    $rustc = Find-CommandPath @('rustc.exe', 'rustc')
    $rustVer = if ($cargo) { Invoke-QuickTool $cargo @('--version') } else { $null }
    $rustOk = ($null -ne $cargo) -and ($null -ne $rustc) -and ($null -ne $rustVer)

    # 2. MSVC + Windows SDK
    $cl = Find-CommandPath @('cl.exe', 'cl')
    $vsPath = $null
    $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    if (Test-Path -LiteralPath $vswhere) {
        $vsPath = Invoke-QuickTool $vswhere @('-latest', '-products', '*', '-requires', 'Microsoft.VisualStudio.Component.VC.Tools.x86.x64', '-property', 'installationPath')
    }
    $msvcOk = ($null -ne $cl) -or (-not [string]::IsNullOrWhiteSpace($vsPath))
    $msvcDetail = if ($cl) { $cl } elseif ($vsPath) { "VS Tools: $vsPath" } else { 'Visual C++ Build Tools (cl.exe) not detected' }

    # 3. CMake
    $cmake = Find-CommandPath @('cmake.exe', 'cmake')
    $cmakeOut = if ($cmake) { Invoke-QuickTool $cmake @('--version') } else { $null }
    $cmakeVer = if ($cmakeOut) { ($cmakeOut -split "`r?`n")[0] } else { $null }
    $cmakeOk = ($null -ne $cmake) -and ($null -ne $cmakeVer)

    # 4. .NET SDKs (net48 + net11)
    $dotnet = Find-CommandPath @('dotnet.exe', 'dotnet')
    $dotnetSdks = if ($dotnet) { Invoke-QuickTool $dotnet @('--list-sdks') } else { $null }
    $hasNet11 = $false
    $net11Ver = ''
    if ($dotnetSdks) {
        foreach ($line in ($dotnetSdks -split "`r?`n")) {
            if ($line -match '^(11\.\S+)') {
                $hasNet11 = $true
                $net11Ver = $Matches[1]
                break
            }
        }
    }
    $ref48 = Test-Path -LiteralPath (Join-Path ${env:ProgramFiles(x86)} 'Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8\mscorlib.dll')
    $dotnet48Ok = ($null -ne $dotnet) -and ($ref48 -or $msvcOk)
    $dotnet48Detail = if (-not $dotnet) {
        'dotnet CLI not found'
    } elseif ($ref48) {
        'dotnet CLI + .NET 4.8 Targeting Pack'
    } elseif ($msvcOk) {
        'dotnet CLI + VS Build Tools'
    } else {
        '.NET Framework 4.8 Targeting Pack missing'
    }

    # 5. Node.js + npm
    $node = Find-CommandPath @('node.exe', 'node')
    $npm = Find-CommandPath @('npm.cmd', 'npm')
    $nodeVer = if ($node) { Invoke-QuickTool $node @('--version') } else { $null }
    $nodeOk = ($null -ne $node) -and ($null -ne $npm) -and ($null -ne $nodeVer)

    # 6. Go
    $go = Find-CommandPath @('go.exe', 'go')
    $goVer = if ($go) { Invoke-QuickTool $go @('version') } else { $null }
    $goOk = ($null -ne $go) -and ($null -ne $goVer)

    # 7. Java 25+ + Maven
    $mvn = Find-CommandPath @('mvn.cmd', 'mvn')
    $jlink = Find-Jlink
    $javaVerOk = $false
    $javaDetail = 'Maven or JDK 25+ (jlink) not found'
    if ($mvn -and $jlink) {
        $javaExe = Join-Path (Split-Path -Parent $jlink) 'java.exe'
        $jOut = if (Test-Path -LiteralPath $javaExe) { Invoke-QuickTool $javaExe @('-version') } else { $null }
        $major = 0
        if ($jOut -match 'version "(\d+)') { $major = [int]$Matches[1] }
        if ($major -ge 25) {
            $javaVerOk = $true
            $javaDetail = "JDK $major ($jlink) + Maven"
        } else {
            $javaDetail = "Found JDK $major at $jlink, but javagui requires JDK 25+"
        }
    } elseif ($mvn) {
        $javaDetail = 'Maven found, but jlink.exe (JDK 25+) not found'
    } elseif ($jlink) {
        $javaDetail = 'JDK found, but Maven (mvn) not found'
    }

    # 8. Python 3.11+
    $pyCandidates = @(Get-Command 'python.exe' -CommandType Application -All -ErrorAction SilentlyContinue |
        Where-Object { $_.Source -notlike '*\WindowsApps\*' } |
        Select-Object -ExpandProperty Source)
    $pyOk = $false
    $pyDetail = 'Python 3.11+ not found'
    foreach ($py in $pyCandidates) {
        $pyInfo = Invoke-QuickTool $py @('-c', 'import sys, pathlib; print(f"{sys.version_info.major}.{sys.version_info.minor}.{sys.version_info.micro}|{pathlib.Path(sys.executable).parent}")')
        if ($pyInfo -match '^(\d+)\.(\d+)\.\d+\|(.+)$') {
            $maj = [int]$Matches[1]; $min = [int]$Matches[2]; $pyDir = $Matches[3].Trim()
            if (($maj -gt 3 -or ($maj -eq 3 -and $min -ge 11)) -and (Test-Path -LiteralPath (Join-Path $pyDir "python$maj$min.dll"))) {
                $pyOk = $true
                $pyDetail = "Python $($Matches[1]).$($Matches[2]) ($pyDir)"
                break
            } else {
                $pyDetail = "Found Python $($Matches[1]).$($Matches[2]) at $pyDir (requires 3.11+ with python3XX.dll)"
            }
        }
    }

    # 9. Qt 6 + llvm-mingw
    $qt = Find-QtSetup
    $qtDetail = if ($qt.Ok) {
        "Qt6 ($($qt.Prefix)) + clang++ + ninja"
    } else {
        'Qt 6 + llvm-mingw + ninja not found (set CMAKE_PREFIX_PATH / QTDIR or check qtgui/CMakePresets.json)'
    }

    return @(
        [ordered]@{
            id = 'rust'
            name = 'Rust (cargo, rustc)'
            ok = $rustOk
            detail = $(if ($rustOk) { $rustVer } else { 'cargo / rustc not found in PATH' })
            apps = 'allgui.exe, rustgui, taurigui'
            installCmd = 'winget install Rustlang.Rustup  &&  rustup default stable-msvc'
        },
        [ordered]@{
            id = 'msvc'
            name = 'MSVC Build Tools and Windows SDK'
            ok = $msvcOk
            detail = $msvcDetail
            apps = 'allgui.exe, cgui, cppgui, rustgui, taurigui'
            installCmd = 'winget install Microsoft.VisualStudio.2022.BuildTools --override "--wait --passive --add Microsoft.VisualStudio.Workload.VCTools --includeRecommended"'
        },
        [ordered]@{
            id = 'cmake'
            name = 'CMake'
            ok = $cmakeOk
            detail = $(if ($cmakeOk) { $cmakeVer } else { 'cmake.exe not found in PATH' })
            apps = 'cgui, cppgui, qtgui'
            installCmd = 'winget install Kitware.CMake'
        },
        [ordered]@{
            id = 'dotnet48'
            name = '.NET Framework 4.8 Targeting'
            ok = $dotnet48Ok
            detail = $dotnet48Detail
            apps = 'dotgui'
            installCmd = 'winget install Microsoft.DotNet.SDK.11  (and VS Build Tools .NET 4.8 targeting pack)'
        },
        [ordered]@{
            id = 'dotnet11'
            name = '.NET 11 SDK'
            ok = $hasNet11
            detail = $(if ($hasNet11) { ".NET SDK $net11Ver" } else { '.NET 11.x SDK not installed (dotnet --list-sdks)' })
            apps = 'dotwinformgui, dotwinuigui, dotwpfgui'
            installCmd = 'winget install Microsoft.DotNet.SDK.11  (or: irm https://dot.net/v1/dotnet-install.ps1 | iex; dotnet-install -Channel 11.0)'
        },
        [ordered]@{
            id = 'node'
            name = 'Node.js and npm'
            ok = $nodeOk
            detail = $(if ($nodeOk) { "Node $nodeVer" } else { 'node / npm not found in PATH' })
            apps = 'electrongui, taurigui'
            installCmd = 'winget install OpenJS.NodeJS.LTS'
        },
        [ordered]@{
            id = 'go'
            name = 'Go'
            ok = $goOk
            detail = $(if ($goOk) { $goVer } else { 'go.exe not found in PATH' })
            apps = 'gogui'
            installCmd = 'winget install GoLang.Go'
        },
        [ordered]@{
            id = 'java'
            name = 'Java JDK 25+ and Maven'
            ok = $javaVerOk
            detail = $javaDetail
            apps = 'javagui'
            installCmd = 'winget install Oracle.JDK.27  &&  winget install Apache.Maven'
        },
        [ordered]@{
            id = 'python'
            name = 'Python 3.11+'
            ok = $pyOk
            detail = $pyDetail
            apps = 'pygui'
            installCmd = 'winget install Python.Python.3.13'
        },
        [ordered]@{
            id = 'qt6'
            name = 'Qt 6 + llvm-mingw + Ninja'
            ok = $qt.Ok
            detail = $qtDetail
            apps = 'qtgui'
            installCmd = 'Install Qt 6 llvm-mingw + Ninja (Qt Installer or: pip install aqtinstall && aqt install-qt windows desktop 6.12.1 win64_llvm_mingw) and set QTDIR'
        }
    )
}

function Get-AppPortableMeta {
    param([object]$App)
    $id = [string]$App.id
    switch ($id) {
        'javagui' {
            return [ordered]@{
                reqSdks = @('java')
                binaryPath = 'javagui.jar'
                runCmd = 'runtime\bin\javaw.exe -jar javagui.jar'
                verifyFiles = @('javagui.jar', 'runtime\bin\javaw.exe')
            }
        }
        'pygui' {
            return [ordered]@{
                reqSdks = @('python')
                binaryPath = 'pythonw.exe'
                runCmd = 'pythonw.exe -m pygui'
                verifyFiles = @('pythonw.exe', 'src\pygui\__main__.py')
            }
        }
        'cgui'          { return [ordered]@{ reqSdks = @('cmake', 'msvc'); binaryPath = 'cgui.exe'; runCmd = 'cgui.exe'; verifyFiles = @('cgui.exe') } }
        'cppgui'        { return [ordered]@{ reqSdks = @('cmake', 'msvc'); binaryPath = 'cppgui.exe'; runCmd = 'cppgui.exe'; verifyFiles = @('cppgui.exe') } }
        'dotgui'        { return [ordered]@{ reqSdks = @('dotnet48'); binaryPath = 'dotgui.exe'; runCmd = 'dotgui.exe'; verifyFiles = @('dotgui.exe') } }
        'dotwinformgui' { return [ordered]@{ reqSdks = @('dotnet11'); binaryPath = 'dotwinformgui.exe'; runCmd = 'dotwinformgui.exe'; verifyFiles = @('dotwinformgui.exe') } }
        'dotwinuigui'   { return [ordered]@{ reqSdks = @('dotnet11'); binaryPath = 'dotwinuigui.exe'; runCmd = 'dotwinuigui.exe'; verifyFiles = @('dotwinuigui.exe') } }
        'dotwpfgui'     { return [ordered]@{ reqSdks = @('dotnet11'); binaryPath = 'dotwpfgui.exe'; runCmd = 'dotwpfgui.exe'; verifyFiles = @('dotwpfgui.exe') } }
        'electrongui'   { return [ordered]@{ reqSdks = @('node'); binaryPath = 'electrongui.exe'; runCmd = 'electrongui.exe'; verifyFiles = @('electrongui.exe') } }
        'gogui'         { return [ordered]@{ reqSdks = @('go'); binaryPath = 'gogui.exe'; runCmd = 'gogui.exe'; verifyFiles = @('gogui.exe') } }
        'qtgui'         { return [ordered]@{ reqSdks = @('cmake', 'qt6'); binaryPath = 'qtgui.exe'; runCmd = 'qtgui.exe'; verifyFiles = @('qtgui.exe', 'platforms\qwindows.dll') } }
        'rustgui'       { return [ordered]@{ reqSdks = @('rust', 'msvc'); binaryPath = 'rustgui.exe'; runCmd = 'rustgui.exe'; verifyFiles = @('rustgui.exe') } }
        'taurigui'      { return [ordered]@{ reqSdks = @('rust', 'msvc', 'node'); binaryPath = 'taurigui.exe'; runCmd = 'taurigui.exe'; verifyFiles = @('taurigui.exe') } }
        default {
            # Extensible default for future stacks (flutter, react-native, etc.)
            $bin = if ($App.PSObject.Properties['portableBinaryPath'] -and $App.portableBinaryPath) {
                [string]$App.portableBinaryPath
            } elseif ($App.binaryPath) {
                Split-Path -Leaf ([string]$App.binaryPath)
            } else {
                "$id.exe"
            }
            $rcmd = if ($App.PSObject.Properties['portableRunCmd'] -and $App.portableRunCmd) {
                [string]$App.portableRunCmd
            } else {
                $bin
            }
            $req = @()
            if ($App.PSObject.Properties['requiredSdks'] -and $App.requiredSdks) {
                $req = @($App.requiredSdks)
            }
            return [ordered]@{
                reqSdks = $req
                binaryPath = $bin
                runCmd = $rcmd
                verifyFiles = @($bin)
            }
        }
    }
}

function Test-AppBuiltInRelease {
    param([string]$Id, [string[]]$VerifyFiles)
    $dir = Join-Path $AppsOutDir $Id
    if (-not (Test-Path -LiteralPath $dir)) { return $false }
    foreach ($rel in $VerifyFiles) {
        if (-not (Test-Path -LiteralPath (Join-Path $dir $rel))) {
            return $false
        }
    }
    return $true
}

function Write-BuildHtml {
    param([object]$State, [string]$PhaseTitle)
    $ts = (Get-Date).ToString('yyyy-MM-dd HH:mm:ss')
    $sdks = @($State.sdks)
    $apps = @($State.apps)
    $okSdks = @($sdks | Where-Object { $_.ok }).Count
    $missSdks = $sdks.Count - $okSdks
    $includedApps = @($apps | Where-Object { $_.status -eq 'Built (New)' -or $_.status -eq 'Reused (Already Built)' }).Count
    $skippedApps = @($apps | Where-Object { $_.status -like 'Skipped*' }).Count
    $failedApps = @($apps | Where-Object { $_.status -eq 'Failed' }).Count

    $sdkRows = New-Object System.Text.StringBuilder
    foreach ($s in $sdks) {
        $badge = if ($s.ok) { '<span class="badge ok">OK</span>' } else { '<span class="badge miss">MISSING</span>' }
        $cmdHtml = if ($s.ok) { '<span class="muted">—</span>' } else { '<code>' + (Html-Escape $s.installCmd) + '</code>' }
        [void]$sdkRows.AppendLine("<tr><td><strong>$(Html-Escape $s.name)</strong></td><td>$badge</td><td>$(Html-Escape $s.detail)</td><td>$(Html-Escape $s.apps)</td><td>$cmdHtml</td></tr>")
    }

    $appRows = New-Object System.Text.StringBuilder
    foreach ($a in $apps) {
        $st = [string]$a.status
        $cls = if ($st -eq 'Built (New)' -or $st -eq 'Reused (Already Built)' -or $st -eq 'Ready to Build' -or $st -eq 'Already Built') {
            'ok'
        } elseif ($st -like 'Skipped*' -or $st -like 'Missing SDK*') {
            'warn'
        } else {
            'miss'
        }
        $sz = if ($a.sizeText) { Html-Escape $a.sizeText } else { '—' }
        $inc = if ($a.included) { '<span class="badge ok">Yes</span>' } else { '<span class="badge muted-b">No</span>' }
        [void]$appRows.AppendLine("<tr><td><strong>$(Html-Escape $a.id)</strong></td><td>$(Html-Escape $a.language)</td><td><span class=`"badge $cls`">$(Html-Escape $st)</span></td><td>$inc</td><td>$sz</td><td>$(Html-Escape $a.note)</td></tr>")
    }

    $launcherBadge = if ($State.launcherOk) { '<span class="badge ok">Ready</span>' } else { '<span class="badge miss">Missing</span>' }
    $html = @"
<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8" />
<title>allgui Portable Build Report</title>
<style>
  body { font-family: Segoe UI, system-ui, sans-serif; background: #0b0c0f; color: #f1f4f9; margin: 0; padding: 28px; }
  .wrap { max-width: 1180px; margin: 0 auto; }
  h1 { margin: 0 0 6px; color: #ffc107; font-size: 26px; }
  .sub { color: #98a0b3; margin-bottom: 20px; font-size: 13px; }
  .cards { display: grid; grid-template-columns: repeat(auto-fit, minmax(170px, 1fr)); gap: 12px; margin-bottom: 22px; }
  .card { background: #131418; border: 1px solid #282c38; border-radius: 8px; padding: 12px 14px; }
  .card .k { color: #98a0b3; font-size: 12px; }
  .card .v { font-size: 20px; font-weight: 700; margin-top: 4px; }
  h2 { margin: 22px 0 10px; font-size: 17px; border-left: 4px solid #c92320; padding-left: 10px; }
  table { width: 100%; border-collapse: collapse; background: #131418; border: 1px solid #282c38; border-radius: 8px; overflow: hidden; font-size: 13px; }
  th, td { padding: 9px 11px; border-bottom: 1px solid #222633; text-align: left; vertical-align: top; }
  th { background: #1b1e26; color: #cbd5e1; font-weight: 600; }
  code { background: #0b0c0f; border: 1px solid #282c38; padding: 2px 6px; border-radius: 4px; font-family: Consolas, monospace; font-size: 12px; color: #ffc107; display: inline-block; }
  .badge { display: inline-block; padding: 2px 8px; border-radius: 999px; font-size: 11px; font-weight: 700; }
  .ok { background: rgba(34,197,94,0.18); color: #4ade80; }
  .warn { background: rgba(255,193,7,0.18); color: #ffc107; }
  .miss { background: rgba(248,113,113,0.18); color: #f87171; }
  .muted-b { background: #1f2430; color: #98a0b3; }
  .muted { color: #98a0b3; }
  .footer { margin-top: 20px; padding: 12px 14px; background: #131418; border: 1px solid #282c38; border-radius: 8px; font-size: 13px; }
</style>
</head>
<body>
<div class="wrap">
  <h1>allgui Portable Release Report</h1>
  <div class="sub">Phase: $(Html-Escape $PhaseTitle) &bull; Generated: $(Html-Escape $ts) &bull; Output: <code>$(Html-Escape $OutDir)</code></div>
  <div class="cards">
    <div class="card"><div class="k">Launcher (allgui.exe)</div><div class="v">$launcherBadge</div></div>
    <div class="card"><div class="k">SDKs Found</div><div class="v">$okSdks / $($sdks.Count)</div></div>
    <div class="card"><div class="k">SDKs Missing</div><div class="v">$missSdks</div></div>
    <div class="card"><div class="k">GUIs Included in apps.json</div><div class="v">$includedApps / $($apps.Count)</div></div>
    <div class="card"><div class="k">Skipped / Failed</div><div class="v">$skippedApps / $failedApps</div></div>
  </div>

  <h2>1. SDK &amp; Toolchain Check</h2>
  <table>
    <thead><tr><th>SDK / Tool</th><th>Status</th><th>Detected Path / Version</th><th>Used By</th><th>How to Install (if missing)</th></tr></thead>
    <tbody>
$($sdkRows.ToString())    </tbody>
  </table>

  <h2>2. GUI Implementations</h2>
  <table>
    <thead><tr><th>ID</th><th>Language</th><th>Status</th><th>In apps/apps.json</th><th>Binary Size</th><th>Notes</th></tr></thead>
    <tbody>
$($appRows.ToString())    </tbody>
  </table>

  <div class="footer">
    <strong>Run portable showcase:</strong> <code>allgui-release\allgui.exe</code> &nbsp;|&nbsp;
    <strong>Portable manifest:</strong> <code>allgui-release\apps\apps.json</code>
  </div>
</div>
</body>
</html>
"@
    Write-Utf8NoBom -Path $HtmlPath -Text $html
    if (($Mode -eq 'final') -and (Test-Path -LiteralPath $OutDir)) {
        Write-Utf8NoBom -Path (Join-Path $OutDir 'build.html') -Text $html
    }
}

switch ($Action) {
    'refresh-path' {
        $m = [Environment]::GetEnvironmentVariable('Path', 'Machine')
        $u = [Environment]::GetEnvironmentVariable('Path', 'User')
        $parts = @()
        if ($m) { $parts += $m }
        if ($u) { $parts += $u }
        Write-Output ($parts -join ';')
        exit 0
    }

    'check' {
        $sdks = Get-SdkStatuses
        $sdkMap = @{}
        foreach ($s in $sdks) { $sdkMap[$s.id] = $s }

        $manifest = Get-Content -LiteralPath $ManifestPath -Raw | ConvertFrom-Json
        $launcherExe = Join-Path $OutDir 'allgui.exe'
        $launcherBuilt = Test-Path -LiteralPath $launcherExe

        $appList = @()
        $alreadyBuiltCount = 0
        $readyToBuildCount = 0
        $skippedCount = 0

        foreach ($app in $manifest.apps) {
            $meta = Get-AppPortableMeta $app
            $missing = @()
            foreach ($req in $meta.reqSdks) {
                if ($sdkMap.ContainsKey($req) -and (-not $sdkMap[$req].ok)) {
                    $missing += $sdkMap[$req].name
                }
            }
            $sdkOk = ($missing.Count -eq 0)
            $built = Test-AppBuiltInRelease -Id ([string]$app.id) -VerifyFiles $meta.verifyFiles
            if ($built) {
                $alreadyBuiltCount++
                $st = 'Already Built'
                $note = 'Found in allgui-release\apps\' + $app.id
            } elseif ($sdkOk) {
                $readyToBuildCount++
                $st = 'Ready to Build'
                $note = 'All required SDKs detected'
            } else {
                $skippedCount++
                $st = 'Missing SDK'
                $note = 'Missing: ' + ($missing -join ', ')
            }

            $sizeText = ''
            if ($built) {
                $binFile = Join-Path (Join-Path $AppsOutDir $app.id) $meta.binaryPath
                if (Test-Path -LiteralPath $binFile) {
                    $sizeText = Format-Bytes (Get-Item -LiteralPath $binFile).Length
                }
            }

            $appList += [ordered]@{
                id = [string]$app.id
                name = [string]$app.name
                language = [string]$app.language
                framework = [string]$app.framework
                cwd = [string]$app.cwd
                binaryPath = $meta.binaryPath
                runCmd = $meta.runCmd
                verifyFiles = $meta.verifyFiles
                reqSdks = $meta.reqSdks
                sdkOk = $sdkOk
                missingSdks = ($missing -join ', ')
                alreadyBuilt = $built
                status = $st
                included = $false
                sizeText = $sizeText
                note = $note
            }
        }

        $qtInfo = Find-QtSetup
        $state = [ordered]@{
            launcherBuilt = $launcherBuilt
            launcherOk = ($launcherBuilt -or ($sdkMap['rust'].ok -and $sdkMap['msvc'].ok))
            rustOk = $sdkMap['rust'].ok
            msvcOk = $sdkMap['msvc'].ok
            qtPrefix = $qtInfo.Prefix
            qtCxx = $qtInfo.Cxx
            qtNinja = $qtInfo.Ninja
            sdks = $sdks
            apps = $appList
        }
        Write-Utf8NoBom -Path $StateFile -Text ($state | ConvertTo-Json -Depth 6)
        Write-BuildHtml -State $state -PhaseTitle 'Pre-Build SDK Inspection'

        Write-Host ""
        Write-Host "=== SDK Pre-Flight Check ===" -ForegroundColor Cyan
        foreach ($s in $sdks) {
            if ($s.ok) {
                Write-Host ("  [OK]      {0,-32} {1}" -f $s.name, $s.detail) -ForegroundColor Green
            } else {
                Write-Host ("  [MISSING] {0,-32} {1}" -f $s.name, $s.detail) -ForegroundColor Red
                Write-Host ("            Affects: {0}" -f $s.apps) -ForegroundColor Yellow
                Write-Host ("            Install: {0}" -f $s.installCmd) -ForegroundColor DarkYellow
            }
        }
        Write-Host ""
        Write-Host "=== GUI Readiness Summary ===" -ForegroundColor Cyan
        foreach ($a in $appList) {
            $color = if ($a.alreadyBuilt) { 'Cyan' } elseif ($a.sdkOk) { 'Green' } else { 'Yellow' }
            Write-Host ("  - {0,-15} | {1,-16} | {2}" -f $a.id, $a.status, $a.note) -ForegroundColor $color
        }
        Write-Host ""
        Write-Host "HTML report written to: $HtmlPath" -ForegroundColor Gray

        $missSdkCount = @($sdks | Where-Object { -not $_.ok }).Count
        $canBuildLauncher = [int]($sdkMap['rust'].ok -and $sdkMap['msvc'].ok)
        if ($EnvFile) {
            $envLines = @(
                "@echo off"
                "set `"LAUNCHER_BUILT=$([int]$launcherBuilt)`""
                "set `"LAUNCHER_CAN_BUILD=$canBuildLauncher`""
                "set `"ALREADY_BUILT=$alreadyBuiltCount`""
                "set `"READY_TO_BUILD=$readyToBuildCount`""
                "set `"SKIPPED=$skippedCount`""
                "set `"MISSING_SDKS=$missSdkCount`""
                "set `"QT_PREFIX=$($qtInfo.Prefix)`""
                "set `"QT_CXX=$($qtInfo.Cxx)`""
                "set `"QT_NINJA=$($qtInfo.Ninja)`""
            )
            Write-Utf8NoBom -Path $EnvFile -Text ($envLines -join "`r`n")
        }
    }

    'plan' {
        $state = Get-Content -LiteralPath $StateFile -Raw | ConvertFrom-Json
        foreach ($a in $state.apps) {
            $sdkInt = if ($a.sdkOk) { 1 } else { 0 }
            $builtInt = if ($a.alreadyBuilt) { 1 } else { 0 }
            Write-Output "$($a.id)|$($a.cwd)|$sdkInt|$builtInt|$($a.missingSdks)"
        }
    }

    'record' {
        $state = Get-Content -LiteralPath $StateFile -Raw | ConvertFrom-Json
        foreach ($a in $state.apps) {
            if ($a.id -eq $AppId) {
                $a.status = $Status
                if ($Note) { $a.note = $Note }
                break
            }
        }
        Write-Utf8NoBom -Path $StateFile -Text ($state | ConvertTo-Json -Depth 6)
    }

    'finalize' {
        $state = Get-Content -LiteralPath $StateFile -Raw | ConvertFrom-Json
        $launcherExe = Join-Path $OutDir 'allgui.exe'
        $state.launcherOk = (Test-Path -LiteralPath $launcherExe)

        $includedEntries = @()
        foreach ($a in $state.apps) {
            $builtOk = Test-AppBuiltInRelease -Id ([string]$a.id) -VerifyFiles $a.verifyFiles
            if (($a.status -eq 'Built (New)' -or $a.status -eq 'Reused (Already Built)') -and $builtOk) {
                $a.included = $true
                $binFile = Join-Path (Join-Path $AppsOutDir $a.id) $a.binaryPath
                if (Test-Path -LiteralPath $binFile) {
                    $a.sizeText = Format-Bytes (Get-Item -LiteralPath $binFile).Length
                }
                $includedEntries += [ordered]@{
                    id = $a.id
                    name = $a.name
                    language = $a.language
                    framework = $a.framework
                    cwd = "apps/$($a.id)"
                    binaryPath = $a.binaryPath
                    buildCmd = $null
                    runCmd = $a.runCmd
                    env = @{}
                }
            } else {
                $a.included = $false
                if ($a.status -eq 'Built (New)' -and (-not $builtOk)) {
                    $a.status = 'Failed'
                    $a.note = 'Expected output binary missing after build'
                }
            }
        }

        if (-not (Test-Path -LiteralPath $AppsOutDir)) {
            New-Item -ItemType Directory -Force -Path $AppsOutDir | Out-Null
        }
        $portableManifest = [ordered]@{ apps = $includedEntries }
        Write-Utf8NoBom -Path (Join-Path $AppsOutDir 'apps.json') -Text ($portableManifest | ConvertTo-Json -Depth 5)
        Write-Utf8NoBom -Path $StateFile -Text ($state | ConvertTo-Json -Depth 6)
        Write-BuildHtml -State $state -PhaseTitle 'Final Build Summary'

        Write-Host ""
        Write-Host "=== Final Portable Release Summary ===" -ForegroundColor Cyan
        Write-Host ("  Included in apps\apps.json: {0} / {1} GUI(s)" -f $includedEntries.Count, @($state.apps).Count)
        foreach ($a in $state.apps) {
            $color = if ($a.included) { 'Green' } elseif ($a.status -like 'Skipped*') { 'Yellow' } else { 'Red' }
            Write-Host ("  - {0,-15} | {1,-22} | {2}" -f $a.id, $a.status, $a.sizeText) -ForegroundColor $color
        }
        Write-Host "HTML report updated: $HtmlPath" -ForegroundColor Gray
    }
}
