# allgui

A cross-language desktop GUI showcase implementing the **exact same frameless, per-pixel transparent popup card** across **13** languages, runtimes, and rendering stacks on Windows—plus a **unified pure-Rust launcher** (`launcher/`) to build, run, measure, and tile them side by side.

Each implementation renders a `492 × 622` px transparent surface containing a `420 × 520` px dark rounded card (`#131418` → `#0B0C0F`), soft multi-layer drop shadows, a glossy crimson header (`#C92320`) with 4 metallic binding rings, a circular close (`×`) button, and an animated amber `Today` pill button (`#FFC107`).

## Preview

### Unified Launcher (`allgui.exe`)

![allgui Launcher](launcher/assets/allgui.png)

### Frameless Transparent Popup Card

![Frameless transparent popup GUI](launcher/assets/gui.png)

## Implementations (13 Stacks)

| Language | Directory | Language & Runtime | Framework & Rendering Stack | Build / Run Commands |
| :---: | :--- | :--- | :--- | :--- |
| <img src="launcher/assets/logo/cgui.png" width="28" height="28" alt="cgui" /> | [`cgui/`](cgui/) | C (C17) | Win32 (`UpdateLayeredWindow`) + GDI+ Flat C API (`CMake`) | `cd cgui && cmake -S . -B build && cmake --build build --config Release && .\build\Release\cgui.exe` |
| <img src="launcher/assets/logo/cppgui.png" width="28" height="28" alt="cppgui" /> | [`cppgui/`](cppgui/) | C++17 | Win32 (`UpdateLayeredWindow`) + GDI+ (`CMake`) | `cd cppgui && cmake -S . -B build && cmake --build build --config Release && .\build\Release\cppgui.exe` |
| <img src="launcher/assets/logo/dotgui.png" width="28" height="28" alt="dotgui" /> | [`dotgui/`](dotgui/) | C# (.NET Framework 4.8) | WinForms + Win32 P/Invoke (`UpdateLayeredWindow`) + GDI+ | `cd dotgui && dotnet build dotgui.csproj -c Release && .\bin\Release\net48\dotgui.exe` |
| <img src="launcher/assets/logo/dotwinformgui.png" width="28" height="28" alt="dotwinformgui" /> | [`dotwinformgui/`](dotwinformgui/) | C# (.NET 11) | WinForms + `[LibraryImport]` Win32 (`UpdateLayeredWindow`) + GDI+ | `cd dotwinformgui && dotnet build -c Release && .\bin\Release\net11.0-windows\dotwinformgui.exe` |
| <img src="launcher/assets/logo/dotwinuigui.png" width="28" height="28" alt="dotwinuigui" /> | [`dotwinuigui/`](dotwinuigui/) | C# (.NET 11, `x64`) | WinUI 3 (`Microsoft.WindowsAppSDK`) + `Windows.UI.Composition` | `cd dotwinuigui && dotnet build -c Release -p:Platform=x64 && .\bin\x64\Release\net11.0-windows10.0.19041.0\dotwinuigui.exe` |
| <img src="launcher/assets/logo/dotwpfgui.png" width="28" height="28" alt="dotwpfgui" /> | [`dotwpfgui/`](dotwpfgui/) | C# (.NET 11) | WPF (`AllowsTransparency` + `FrameworkElement.OnRender`) | `cd dotwpfgui && dotnet build -c Release && .\bin\Release\net11.0-windows\dotwpfgui.exe` |
| <img src="launcher/assets/logo/electrongui.png" width="28" height="28" alt="electrongui" /> | [`electrongui/`](electrongui/) | TypeScript | Electron 35 + DPI-aware HTML5 `<canvas>` | `cd electrongui && npm install && npm run dist && .\release\win-unpacked\electrongui.exe` |
| <img src="launcher/assets/logo/gogui.png" width="28" height="28" alt="gogui" /> | [`gogui/`](gogui/) | Go 1.26 | Win32 (`UpdateLayeredWindow`) + custom SDF CPU 2D renderer (`gfx`) | `cd gogui && go build -ldflags "-H=windowsgui" -o gogui.exe . && .\gogui.exe` |
| <img src="launcher/assets/logo/javagui.png" width="28" height="28" alt="javagui" /> | [`javagui/`](javagui/) | Java 25+ | Swing (`PERPIXEL_TRANSLUCENT`) + Java 2D (`Graphics2D`, Maven) | `cd javagui && mvn package && java -jar target/javagui.jar` |
| <img src="launcher/assets/logo/pygui.png" width="28" height="28" alt="pygui" /> | [`pygui/`](pygui/) | Python 3.11+ (stdlib) | `ctypes` Win32 (`UpdateLayeredWindow`) + GDI+ | `cd pygui && set PYTHONPATH=src&& python -m pygui` |
| <img src="launcher/assets/logo/qtgui.png" width="28" height="28" alt="qtgui" /> | [`qtgui/`](qtgui/) | C++17 | Qt 6 Widgets (`FramelessWindowHint` + `WA_TranslucentBackground`, CMake) | `cd qtgui && cmake --preset llvm-mingw-release && cmake --build --preset llvm-mingw-release && .\build\release\qtgui.exe` |
| <img src="launcher/assets/logo/rustgui.png" width="28" height="28" alt="rustgui" /> | [`rustgui/`](rustgui/) | Rust (2021) | `winit` + `tiny-skia` + `fontdue` + `windows-sys` | `cd rustgui && cargo build --release && .\target\release\rustgui.exe` |
| <img src="launcher/assets/logo/taurigui.png" width="28" height="28" alt="taurigui" /> | [`taurigui/`](taurigui/) | TypeScript + Rust | Tauri 2.0 + Vite (`transparent` frameless WebView) | `cd taurigui && npm install && npm run tauri build && .\src-tauri\target\release\taurigui.exe` |

## Unified Launcher (`launcher/`)

A lightweight, pure-Rust desktop launcher (`eframe`/`egui` + `windows-sys`) lives in [`launcher/`](launcher/) and orchestrates all **13** implementations from [`launcher/apps.json`](launcher/apps.json). See [`launcher/README.md`](launcher/README.md) for full architecture and CLI details.

### Building the Launcher & Creating the Root Shortcut

Prerequisites: Rust toolchain (`rustc` + `cargo`) on Windows 10/11 (with Windows SDK `rc.exe` to embed the `.exe` icon).

```powershell
# Build release binary (launcher/target/release/allgui.exe) and create ./allgui Launcher.lnk
powershell -NoProfile -ExecutionPolicy Bypass -File .\launcher\scripts\build-release.ps1
```

Or run the Cargo build and shortcut generator separately:

```powershell
cd launcher
cargo test
cargo build --release
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\create-root-shortcut.ps1
```

Once built, double-click **`allgui Launcher.lnk`** in the repository root (ignored by `.gitignore`) or run `.\launcher\target\release\allgui.exe`.

### Building a Portable Release (`build-portable-release.bat`)

Run `build-portable-release.bat` in the repository root to check installed SDKs, generate `build.html`, and build a self-contained `allgui-release/` folder (`allgui.exe` + `apps/apps.json` + `apps/<id>/`):

- Supports `--check` (SDK check + `build.html` only), `--remaining` (incremental build of missing/new apps), `--rebuild-all` (clean rebuild), and `--yes` (non-interactive).
- Only GUIs whose SDKs are present and that build successfully are included in `allgui-release\apps\apps.json`.
- To add a new GUI stack (e.g., `flutter`, `react-native`): add its folder, append an entry in `launcher/apps.json`, and either add a `:pack_<id>` subroutine in `build-portable-release.bat` or place a `pack-portable.bat` / `pack-portable.ps1` hook in the app's directory.

### Launcher Capabilities

- **Auto-Detection & Inspection**: Resolves the `allgui` repository root automatically (with a **Browse Root...** override), verifies binary/JAR availability (`Built` / `Missing` / `Ready`), and reports file sizes on disk.
- **One-Click Build & Launch**: Build individual apps, **Build All Missing**, **Rebuild All**, or **Build & Run** unbuilt apps with live ANSI-clean `stdout`/`stderr` log streaming.
- **Clean Process Tree Termination**: Binds spawned processes to Windows Job Objects (`JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE`) so **Stop**, **Stop All**, or closing the launcher cleanly terminates multi-process apps (Electron, WebView2/Tauri, .NET).
- **Side-by-Side Tiling & Live Metrics**: **Tile Windows** arranges all running `492 × 622` popups across the primary monitor work area while displaying live process-tree memory (`WorkingSetSize`) and first-window startup latency.
- **Keyboard Shortcuts**: Navigate the GUI list with `Up` / `Down`, press `R` or `Enter` (or double-click a row) to run/build-and-run the selected app, `B` to build/rebuild it, `Ctrl+F` to focus the filter search box, `Esc` to clear/unfocus, and `?` or `F1` (or the header `?` button) to open the keyboard shortcuts help popup.

## Repository Layout

- **Root `.gitignore`** handles cross-project OS artifacts (`Thumbs.db`, `Desktop.ini`, `.DS_Store`), editor/IDE caches, crash dumps, and generated root shortcuts (`*.lnk`).
- **Per-project `.gitignore` files** inside the implementation directories exclude stack-specific build outputs (`build/`, `bin/`, `obj/`, `target/`, `out/`, `dist/`, `node_modules/`, `__pycache__/`, compiled binaries) while preserving source code, manifests, resource scripts, icons, and lockfiles.
- **`launcher/`** houses the standalone Rust dashboard app, icon assets, build/shortcut scripts, and declarative `apps.json` manifest.
- Refer to individual project `README.md` files for additional build targets, test commands, and customization hooks.
