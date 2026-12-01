@echo off
setlocal EnableExtensions EnableDelayedExpansion

cd /d "%~dp0"
set "ROOT=%CD%"
set "OUT=%ROOT%\allgui-release"
set "APPS=%OUT%\apps"
set "HELPER=%ROOT%\launcher\scripts\portable-helper.ps1"
set "STATE_FILE=%TEMP%\allgui-portable-state-%RANDOM%.json"
set "ENV_CMD=%TEMP%\allgui-portable-env-%RANDOM%.cmd"
set "DOTNET_CLI_TELEMETRY_OPTOUT=1"
set "RUSTFLAGS=-C target-feature=+crt-static -C strip=symbols"

set "ARG_CHECK=0"
set "ARG_YES=0"
set "ARG_MODE="

:parse_args
if "%~1"=="" goto :args_done
if /i "%~1"=="--check" ( set "ARG_CHECK=1" & shift & goto :parse_args )
if /i "%~1"=="--yes" ( set "ARG_YES=1" & shift & goto :parse_args )
if /i "%~1"=="-y" ( set "ARG_YES=1" & shift & goto :parse_args )
if /i "%~1"=="--remaining" ( set "ARG_MODE=remaining" & shift & goto :parse_args )
if /i "%~1"=="-m" ( set "ARG_MODE=remaining" & shift & goto :parse_args )
if /i "%~1"=="--rebuild-all" ( set "ARG_MODE=rebuild" & shift & goto :parse_args )
if /i "%~1"=="-a" ( set "ARG_MODE=rebuild" & shift & goto :parse_args )
if /i "%~1"=="--help" goto :usage
if /i "%~1"=="-h" goto :usage
echo Unknown option: %~1
goto :usage

:usage
echo Usage: build-portable-release.bat [options]
echo   --check         Inspect SDKs, generate build.html, and exit without building
echo   --remaining     Build only missing/remaining GUIs (reuse existing allgui-release\apps\*)
echo   --rebuild-all   Clean allgui-release\ and rebuild all SDK-ready GUIs from scratch
echo   --yes, -y       Skip interactive confirmation prompt
echo.
echo Extensibility (adding a new GUI such as flutter or react-native):
echo   1. Add your app directory under the repository root (e.g. fluttergui\).
echo   2. Add its entry to launcher\apps.json (optionally with requiredSdks / portableBinaryPath / portableRunCmd).
echo   3. Either add pack-portable.bat or pack-portable.ps1 inside the app directory,
echo      or add a :pack_^<id^> subroutine in this script.
exit /b 0

:args_done
if not exist "%HELPER%" (
    echo ERROR: Missing helper script "%HELPER%".
    exit /b 1
)

:sdk_check_loop
echo ============================================================================
echo  allgui Portable Release Builder
echo  Output: "%OUT%"
echo ============================================================================
powershell -NoProfile -ExecutionPolicy Bypass -File "%HELPER%" -Action check -Root "%ROOT%" -OutDir "%OUT%" -StateFile "%STATE_FILE%" -EnvFile "%ENV_CMD%"
if errorlevel 1 goto :cleanup_fail
if exist "%ENV_CMD%" call "%ENV_CMD%"

if "%ARG_CHECK%"=="1" (
    echo Check complete. Open "%ROOT%\build.html" for full SDK and install details.
    goto :cleanup_ok
)

if "%LAUNCHER_BUILT%"=="0" if "%LAUNCHER_CAN_BUILD%"=="0" (
    echo.
    echo ERROR: allgui.exe is not built yet, and Rust + MSVC Build Tools are required to build it.
    echo Please install the missing SDKs shown above ^(or in build.html^).
    if "%ARG_YES%"=="1" goto :cleanup_fail
    choice /c RQ /n /m "Choose [R] Re-check SDKs after installing, or [Q] Quit: "
    if errorlevel 2 goto :cleanup_ok
    call :refresh_path
    goto :sdk_check_loop
)

set "BUILD_MODE=%ARG_MODE%"
if "%ARG_YES%"=="1" (
    if not defined BUILD_MODE (
        if %ALREADY_BUILT% GTR 0 (
            set "BUILD_MODE=remaining"
        ) else (
            set "BUILD_MODE=rebuild"
        )
    )
    goto :begin_build
)

echo.
if %ALREADY_BUILT% GTR 0 (
    echo Existing builds found in "%APPS%": %ALREADY_BUILT% already built, %READY_TO_BUILD% ready to build, %SKIPPED% skipped ^(missing SDK^).
    if /i "%BUILD_MODE%"=="remaining" (
        choice /c PRQ /n /m "Mode: Build remaining only. [P] Proceed, [R] Re-check SDKs, or [Q] Quit: "
        if errorlevel 3 goto :cleanup_ok
        if errorlevel 2 ( call :refresh_path & goto :sdk_check_loop )
        goto :begin_build
    )
    if /i "%BUILD_MODE%"=="rebuild" (
        choice /c PRQ /n /m "Mode: Rebuild all. [P] Proceed, [R] Re-check SDKs, or [Q] Quit: "
        if errorlevel 3 goto :cleanup_ok
        if errorlevel 2 ( call :refresh_path & goto :sdk_check_loop )
        goto :begin_build
    )
    choice /c MARQ /n /m "Choose [M] Build missing/remaining only, [A] Rebuild all, [R] Re-check SDKs, or [Q] Quit: "
    if errorlevel 4 goto :cleanup_ok
    if errorlevel 3 ( call :refresh_path & goto :sdk_check_loop )
    if errorlevel 2 ( set "BUILD_MODE=rebuild" & goto :begin_build )
    set "BUILD_MODE=remaining"
    goto :begin_build
) else (
    if not defined BUILD_MODE set "BUILD_MODE=rebuild"
    echo Summary: %READY_TO_BUILD% GUI^(s^) ready to build, %SKIPPED% will be skipped ^(missing SDK^).
    choice /c PRQ /n /m "Choose [P] Proceed to build available GUIs, [R] Re-check SDKs, or [Q] Quit: "
    if errorlevel 3 goto :cleanup_ok
    if errorlevel 2 ( call :refresh_path & goto :sdk_check_loop )
    goto :begin_build
)

:begin_build
echo.
echo Build Mode: %BUILD_MODE%
if /i "%BUILD_MODE%"=="rebuild" (
    if exist "%OUT%" (
        echo Cleaning "%OUT%"...
        rmdir /s /q "%OUT%"
        if exist "%OUT%" (
            echo ERROR: Could not remove "%OUT%". Make sure no app inside it is running.
            goto :cleanup_fail
        )
    )
)
if not exist "%APPS%" mkdir "%APPS%" || goto :cleanup_fail

echo.
if /i "%BUILD_MODE%"=="remaining" if "%LAUNCHER_BUILT%"=="1" (
    echo [Launcher] Reusing existing "%OUT%\allgui.exe".
    goto :build_apps
)

if "%LAUNCHER_CAN_BUILD%"=="0" (
    echo [Launcher] WARNING: Rust/MSVC missing, reusing existing "%OUT%\allgui.exe" if present.
    if not exist "%OUT%\allgui.exe" goto :cleanup_fail
    goto :build_apps
)

echo [Launcher] Building portable allgui.exe ^(static CRT, LTO, stripped^)...
cargo build --release --manifest-path "%ROOT%\launcher\Cargo.toml"
if errorlevel 1 (
    echo ERROR: Failed to build allgui.exe.
    goto :cleanup_fail
)
copy /y "%ROOT%\launcher\target\release\allgui.exe" "%OUT%\allgui.exe" >nul || goto :cleanup_fail

:build_apps
set "PLAN_FILE=%TEMP%\allgui-portable-plan-%RANDOM%.txt"
powershell -NoProfile -ExecutionPolicy Bypass -File "%HELPER%" -Action plan -Root "%ROOT%" -OutDir "%OUT%" -StateFile "%STATE_FILE%" > "%PLAN_FILE%" || goto :cleanup_fail

for /f "usebackq tokens=1-5 delims=|" %%A in ("%PLAN_FILE%") do (
    set "CUR_ID=%%A"
    set "CUR_CWD=%%B"
    set "CUR_SDK_OK=%%C"
    set "CUR_BUILT=%%D"
    set "CUR_MISS=%%E"
    call :process_app "!CUR_ID!" "!CUR_CWD!" "!CUR_SDK_OK!" "!CUR_BUILT!" "!CUR_MISS!"
)
del /q "%PLAN_FILE%" 2>nul

echo.
echo Finalizing filtered apps\apps.json and build.html...
powershell -NoProfile -ExecutionPolicy Bypass -File "%HELPER%" -Action finalize -Mode final -Root "%ROOT%" -OutDir "%OUT%" -StateFile "%STATE_FILE%" || goto :cleanup_fail

if exist "%OUT%\allgui.exe" (
    echo.
    echo Verifying portable bundle...
    powershell -NoProfile -ExecutionPolicy Bypass -Command "& '%OUT%\allgui.exe' --verify | Write-Output"
)

echo.
echo ============================================================================
echo  Done. Portable bundle: "%OUT%"
echo  Build report:          "%ROOT%\build.html"
echo ============================================================================
goto :cleanup_ok

:process_app
set "APP_ID=%~1"
set "APP_CWD=%~2"
set "APP_SDK_OK=%~3"
set "APP_BUILT=%~4"
set "APP_MISS=%~5"
set "APP_SRC=%ROOT%\%APP_CWD%"
set "APP_DST=%APPS%\%APP_ID%"

if /i "%BUILD_MODE%"=="remaining" if "%APP_BUILT%"=="1" (
    echo [%APP_ID%] Reusing existing build.
    powershell -NoProfile -ExecutionPolicy Bypass -File "%HELPER%" -Action record -Root "%ROOT%" -OutDir "%OUT%" -StateFile "%STATE_FILE%" -AppId "%APP_ID%" -Status "Reused (Already Built)" -Note "Preserved existing portable build"
    exit /b 0
)

if "%APP_SDK_OK%"=="0" (
    echo [%APP_ID%] Skipping - missing SDK: %APP_MISS%
    if exist "%APP_DST%" if "%APP_BUILT%"=="0" rmdir /s /q "%APP_DST%" 2>nul
    powershell -NoProfile -ExecutionPolicy Bypass -File "%HELPER%" -Action record -Root "%ROOT%" -OutDir "%OUT%" -StateFile "%STATE_FILE%" -AppId "%APP_ID%" -Status "Skipped (Missing SDK)" -Note "Missing: %APP_MISS%"
    exit /b 0
)

if exist "%APP_DST%" rmdir /s /q "%APP_DST%" 2>nul
mkdir "%APP_DST%" || (
    powershell -NoProfile -ExecutionPolicy Bypass -File "%HELPER%" -Action record -Root "%ROOT%" -OutDir "%OUT%" -StateFile "%STATE_FILE%" -AppId "%APP_ID%" -Status "Failed" -Note "Could not create %APP_DST%"
    exit /b 0
)

if exist "%APP_SRC%\pack-portable.bat" (
    echo [%APP_ID%] Running custom pack-portable.bat hook...
    call "%APP_SRC%\pack-portable.bat" "%APP_DST%"
) else if exist "%APP_SRC%\pack-portable.ps1" (
    echo [%APP_ID%] Running custom pack-portable.ps1 hook...
    powershell -NoProfile -ExecutionPolicy Bypass -File "%APP_SRC%\pack-portable.ps1" -OutDir "%APP_DST%"
) else (
    findstr /b /i /c:":pack_%APP_ID%" "%~f0" >nul 2>nul
    if errorlevel 1 (
        echo [%APP_ID%] ERROR: No :pack_%APP_ID% subroutine or pack-portable hook found.
        rmdir /s /q "%APP_DST%" 2>nul
        powershell -NoProfile -ExecutionPolicy Bypass -File "%HELPER%" -Action record -Root "%ROOT%" -OutDir "%OUT%" -StateFile "%STATE_FILE%" -AppId "%APP_ID%" -Status "Failed" -Note "No pack hook or :pack_%APP_ID% defined"
        exit /b 0
    )
    call :pack_%APP_ID%
)

if errorlevel 1 (
    echo [%APP_ID%] FAILED during build/packaging. Removing partial output and excluding from apps.json.
    if exist "%APP_DST%" rmdir /s /q "%APP_DST%" 2>nul
    powershell -NoProfile -ExecutionPolicy Bypass -File "%HELPER%" -Action record -Root "%ROOT%" -OutDir "%OUT%" -StateFile "%STATE_FILE%" -AppId "%APP_ID%" -Status "Failed" -Note "Build or packaging failed; see console output"
    exit /b 0
)

echo [%APP_ID%] Built successfully.
powershell -NoProfile -ExecutionPolicy Bypass -File "%HELPER%" -Action record -Root "%ROOT%" -OutDir "%OUT%" -StateFile "%STATE_FILE%" -AppId "%APP_ID%" -Status "Built (New)" -Note "Compiled and packaged in portable release mode"
exit /b 0

:refresh_path
for /f "usebackq delims=" %%P in (`powershell -NoProfile -ExecutionPolicy Bypass -File "%HELPER%" -Action refresh-path`) do set "PATH=%%P"
exit /b 0

REM ============================================================================
REM  Per-App Pack Subroutines (:pack_<id>)
REM  Add new :pack_<id> subroutines below, or drop pack-portable.bat/.ps1
REM  inside the new implementation directory.
REM ============================================================================

:pack_cgui
echo [cgui] Building CMake Release + static MSVC CRT /MT...
cmake -S "%ROOT%\cgui" -B "%ROOT%\cgui\build\portable" -DCMAKE_MSVC_RUNTIME_LIBRARY=MultiThreaded || exit /b 1
cmake --build "%ROOT%\cgui\build\portable" --config Release || exit /b 1
copy /y "%ROOT%\cgui\build\portable\Release\cgui.exe" "%APPS%\cgui\cgui.exe" >nul || exit /b 1
exit /b 0

:pack_cppgui
echo [cppgui] Building CMake Release + static MSVC CRT /MT...
cmake -S "%ROOT%\cppgui" -B "%ROOT%\cppgui\build\portable" -DCMAKE_MSVC_RUNTIME_LIBRARY=MultiThreaded || exit /b 1
cmake --build "%ROOT%\cppgui\build\portable" --config Release || exit /b 1
copy /y "%ROOT%\cppgui\build\portable\Release\cppgui.exe" "%APPS%\cppgui\cppgui.exe" >nul || exit /b 1
exit /b 0

:pack_dotgui
echo [dotgui] Building .NET Framework 4.8 Release...
dotnet build "%ROOT%\dotgui\dotgui.csproj" -c Release -p:Optimize=true -p:DebugType=none -p:DebugSymbols=false || exit /b 1
copy /y "%ROOT%\dotgui\bin\Release\net48\dotgui.exe" "%APPS%\dotgui\dotgui.exe" >nul || exit /b 1
exit /b 0

:pack_dotwinformgui
echo [dotwinformgui] Publishing self-contained ReadyToRun .NET 11 single-file...
dotnet publish "%ROOT%\dotwinformgui\dotwinformgui.csproj" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=false -p:PublishReadyToRun=true -p:DebugType=none -p:DebugSymbols=false -o "%APPS%\dotwinformgui" || exit /b 1
del /q "%APPS%\dotwinformgui\*.pdb" 2>nul
exit /b 0

:pack_dotwinuigui
echo [dotwinuigui] Publishing self-contained ReadyToRun WinUI 3 + .NET 11...
dotnet publish "%ROOT%\dotwinuigui\dotwinuigui.csproj" -c Release -p:Platform=x64 -r win-x64 --self-contained true -p:PublishReadyToRun=true -p:DebugType=none -p:DebugSymbols=false -o "%APPS%\dotwinuigui" || exit /b 1
del /q "%APPS%\dotwinuigui\*.pdb" 2>nul
exit /b 0

:pack_dotwpfgui
echo [dotwpfgui] Publishing self-contained ReadyToRun .NET 11 WPF...
dotnet publish "%ROOT%\dotwpfgui\dotwpfgui.csproj" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:IncludeAllContentForSelfExtract=false -p:PublishReadyToRun=true -p:DebugType=none -p:DebugSymbols=false -o "%APPS%\dotwpfgui" || exit /b 1
del /q "%APPS%\dotwpfgui\*.pdb" 2>nul
exit /b 0

:pack_electrongui
echo [electrongui] Building unpacked portable Electron dir...
pushd "%ROOT%\electrongui"
if not exist "node_modules" (
    call npm ci
    if errorlevel 1 ( call npm install )
    if errorlevel 1 ( popd & exit /b 1 )
)
call npm run build
if errorlevel 1 ( popd & exit /b 1 )
call npx electron-builder --win dir --x64
if errorlevel 1 ( popd & exit /b 1 )
popd
xcopy /e /i /y /q "%ROOT%\electrongui\release\win-unpacked" "%APPS%\electrongui\" >nul || exit /b 1
exit /b 0

:pack_gogui
echo [gogui] Building stripped Go Release binary...
pushd "%ROOT%\gogui"
go build -trimpath -ldflags "-s -w -H=windowsgui" -o "%APPS%\gogui\gogui.exe" .
if errorlevel 1 ( popd & exit /b 1 )
popd
exit /b 0

:pack_javagui
echo [javagui] Packaging Maven JAR + uncompressed trimmed jlink runtime + CDS...
call mvn -f "%ROOT%\javagui\pom.xml" -q package || exit /b 1
copy /y "%ROOT%\javagui\target\javagui.jar" "%APPS%\javagui\javagui.jar" >nul || exit /b 1
set "JLINK_EXE="
where jlink >nul 2>nul && for /f "delims=" %%i in ('where jlink') do if not defined JLINK_EXE set "JLINK_EXE=%%i"
if not defined JLINK_EXE if defined JAVA_HOME if exist "%JAVA_HOME%\bin\jlink.exe" set "JLINK_EXE=%JAVA_HOME%\bin\jlink.exe"
if not defined JLINK_EXE (
    for /d %%d in ("C:\Program Files\Java\jdk*") do (
        if exist "%%~d\bin\jlink.exe" set "JLINK_EXE=%%~d\bin\jlink.exe"
    )
)
if not defined JLINK_EXE exit /b 1
"%JLINK_EXE%" --add-modules java.base,java.desktop --strip-debug --no-header-files --no-man-pages --output "%APPS%\javagui\runtime" || exit /b 1
"%APPS%\javagui\runtime\bin\java.exe" -Xshare:dump >nul 2>nul
exit /b 0

:pack_pygui
echo [pygui] Packaging isolated portable Python runtime + precompiled stored zip...
python -c "import compileall, pathlib, shutil, sys, zipfile; src_root = pathlib.Path(r'%ROOT%\pygui\src'); dst = pathlib.Path(r'%APPS%\pygui'); py_dir = pathlib.Path(sys.executable).parent; ver = f'{sys.version_info.major}{sys.version_info.minor}'; dlls = dst / 'DLLs'; dlls.mkdir(parents=True, exist_ok=True); [shutil.copy2(py_dir / f, dst / f) for f in ('pythonw.exe', f'python{ver[0]}.dll', f'python{ver}.dll', 'vcruntime140.dll', 'vcruntime140_1.dll') if (py_dir / f).is_file()]; [shutil.copy2(py_dir / 'DLLs' / f, dlls / f) for f in ('_ctypes.pyd', 'libffi-8.dll', '_uuid.pyd') if (py_dir / 'DLLs' / f).is_file()]; shutil.copytree(src_root, dst / 'src', ignore=shutil.ignore_patterns('__pycache__', '*.pyc')); compileall.compile_dir(dst / 'src', quiet=1); lib = py_dir / 'Lib'; tmp_lib = dst / '_lib_tmp'; skip = {'test', 'idlelib', 'tkinter', 'ensurepip', 'site-packages', 'turtledemo', 'pydoc_data', '__pycache__'}; shutil.copytree(lib, tmp_lib, ignore=lambda d, names: [n for n in names if n in skip]); compileall.compile_dir(tmp_lib, legacy=True, quiet=1); zf = zipfile.ZipFile(dst / f'python{ver}.zip', 'w', zipfile.ZIP_STORED); [zf.write(p, p.relative_to(tmp_lib).as_posix()) for p in tmp_lib.rglob('*') if p.is_file() and (p.suffix == '.pyc' or not p.with_suffix('.pyc').is_file())]; zf.close(); shutil.rmtree(tmp_lib); (dst / f'python{ver}._pth').write_text(f'python{ver}.zip\nDLLs\nsrc\n', encoding='ascii')" || exit /b 1
exit /b 0

:pack_qtgui
echo [qtgui] Building Qt 6 Release + deployed runtime + qt.conf...
pushd "%ROOT%\qtgui"
if exist "CMakePresets.json" if /i "%QT_PREFIX%"=="D:/Programs/Qt/6.12.1/llvm-mingw_64" (
    cmake --preset llvm-mingw-release
    if errorlevel 1 ( popd & exit /b 1 )
    cmake --build --preset llvm-mingw-release
    if errorlevel 1 ( popd & exit /b 1 )
) else (
    cmake -S . -B build\release -G Ninja -DCMAKE_BUILD_TYPE=Release -DCMAKE_PREFIX_PATH="%QT_PREFIX%" -DCMAKE_CXX_COMPILER="%QT_CXX%" -DCMAKE_MAKE_PROGRAM="%QT_NINJA%"
    if errorlevel 1 ( popd & exit /b 1 )
    cmake --build build\release
    if errorlevel 1 ( popd & exit /b 1 )
)
popd
copy /y "%ROOT%\qtgui\build\release\qtgui.exe" "%APPS%\qtgui\qtgui.exe" >nul || exit /b 1
copy /y "%ROOT%\qtgui\build\release\*.dll" "%APPS%\qtgui\" >nul || exit /b 1
for %%d in (generic iconengines imageformats networkinformation platforms styles tls) do (
    if exist "%ROOT%\qtgui\build\release\%%d" (
        xcopy /e /i /y /q "%ROOT%\qtgui\build\release\%%d" "%APPS%\qtgui\%%d\" >nul || exit /b 1
    )
)
(
    echo [Paths]
    echo Prefix = .
    echo Plugins = .
) > "%APPS%\qtgui\qt.conf"
exit /b 0

:pack_rustgui
echo [rustgui] Building Rust Release ^(static CRT, stripped symbols^)...
cargo build --release --manifest-path "%ROOT%\rustgui\Cargo.toml" || exit /b 1
copy /y "%ROOT%\rustgui\target\release\rustgui.exe" "%APPS%\rustgui\rustgui.exe" >nul || exit /b 1
exit /b 0

:pack_taurigui
echo [taurigui] Building Tauri 2.0 Release...
pushd "%ROOT%\taurigui"
if not exist "node_modules" (
    call npm ci
    if errorlevel 1 ( call npm install )
    if errorlevel 1 ( popd & exit /b 1 )
)
call npm run tauri build
if errorlevel 1 ( popd & exit /b 1 )
popd
copy /y "%ROOT%\taurigui\src-tauri\target\release\taurigui.exe" "%APPS%\taurigui\taurigui.exe" >nul || exit /b 1
exit /b 0

:cleanup_ok
del /q "%STATE_FILE%" "%ENV_CMD%" 2>nul
exit /b 0

:cleanup_fail
del /q "%STATE_FILE%" "%ENV_CMD%" 2>nul
exit /b 1
