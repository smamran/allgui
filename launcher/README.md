# allgui Launcher (`allgui.exe`)

A lightweight, pure-Rust desktop launcher (`eframe`/`egui` + `windows-sys`) for building, launching, benchmarking, and visually comparing `allgui` desktop GUI implementations side by side.

![allgui Launcher](assets/allgui.png)

## Features

- **Manifest-Driven Registry ([`apps.json`](apps.json))**: Declaratively configures all 13 implementations (`id`, `name`, `language`, `framework`, `cwd`, `binaryPath`, `buildCmd`, `runCmd`, `env`), loaded from disk with compile-time fallback.
- **Automatic Repo Root Resolution**: Detects the `allgui` root automatically from the current working directory (including `allgui Launcher.lnk`), executable ancestor traversal, or an interactive **Browse Root...** folder picker.
- **Build & Process Orchestrator**:
  - Inspects binary/JAR existence (`Built` / `Missing` / `Ready`) and disk size.
  - Runs single builds, **Build All Missing**, or **Rebuild All** with live ANSI-stripped `stdout`/`stderr` log streaming.
  - Offers one-click **Build & Run** when launching an unbuilt implementation.
- **Windows Job Object Lifecycle**: Attaches spawned process trees to a Win32 Job Object (`JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE`) so multi-process runtimes (Electron, WebView2/Tauri, .NET) exit cleanly on **Stop**, **Stop All**, or launcher close.
- **Win32 Window Tiling & Live Metrics**:
  - **Tile Windows** enumerates visible top-level `HWND`s of running child processes (`EnumWindows` + `DWMWA_CLOAKED` filtering) and arranges them across the primary monitor work area (`SetWindowPos` preserving each popup's `492×622` size).
  - Tracks first-window startup latency and live process-tree memory usage (`WorkingSetSize` via `GetProcessMemoryInfo`).

## Keyboard Shortcuts

| Shortcut | Action |
| :--- | :--- |
| `Up` / `Down` | Move selection up or down in the visible GUI list |
| `R` / `Enter` | Run (or Build & Run) the selected GUI app (also via double-click on a row) |
| `B` | Build or Rebuild the selected GUI app |
| `Ctrl + F` | Focus the filter search box |
| `Esc` | Clear or unfocus the search box, or close the shortcuts popup |
| `?` / `F1` | Open or close the **Keyboard Shortcuts** help popup window (also via the header `?` button) |

## Project Structure

```text
launcher/
├── assets/
│   ├── logo/                    # Per-implementation 128x128 stack logos (<id>.png)
│   ├── allgui.png               # Launcher dashboard preview screenshot
│   ├── allgui-launcher.ico      # Multi-resolution Windows icon (16, 32, 48, 256 px)
│   ├── allgui-launcher.png      # 256x256 icon preview
│   ├── allgui-launcher-64.rgba  # Embedded 64x64 runtime window icon
│   ├── allgui-launcher.rc       # Win32 resource script & version info
│   └── gui.png                  # Frameless popup card preview screenshot
├── scripts/
│   ├── build-release.ps1        # Builds release .exe and creates root shortcut
│   ├── create-root-shortcut.ps1 # Generates ../allgui Launcher.lnk
│   ├── generate_icon.ps1        # Regenerates the launcher icon assets
│   └── generate_logos.ps1       # Regenerates the 13 per-stack logos in assets/logo/
├── src/
│   ├── main.rs                  # Entry point, runtime icon loader, & --verify/--verify-run CLI
│   ├── manifest.rs              # Repo root detection, apps.json loader, binary inspector
│   ├── manager.rs               # Async build/run orchestration, ANSI cleaner, log/metric state
│   ├── win32.rs                 # Job Objects, process tree RAM, EnumWindows & SetWindowPos tiler
│   └── ui.rs                    # allgui-themed egui dashboard UI
├── apps.json                    # Declarative registry of all 13 implementations
├── build.rs                     # Compiles assets/allgui-launcher.rc via Windows SDK rc.exe
├── Cargo.toml
└── .gitignore
```

## Requirements

- **OS**: Windows 10 / Windows 11 (`x64`)
- **Toolchain**: Rust (`rustc` + `cargo`, edition `2021`)
- **Optional (for `.exe` icon embedding)**: Windows SDK `rc.exe` (automatically detected by `build.rs`)

## Building & Running

### Build Release + Create Root Shortcut (Recommended)

From the repository root or `launcher/`:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\launcher\scripts\build-release.ps1
```

This compiles `launcher/target/release/allgui.exe` (~5 MB standalone binary) and creates `..\allgui Launcher.lnk` in the repository root with `WorkingDirectory` pointing to the repository root.

### Manual Cargo Commands

```powershell
cd launcher

# Run unit tests
cargo test

# Run in debug mode
cargo run

# Build optimized release executable
cargo build --release

# Create or update the root Windows shortcut
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\create-root-shortcut.ps1
```

### Regenerating the Application Icon

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\launcher\scripts\generate_icon.ps1
```

### CLI Verification Modes

- `.\target\release\allgui.exe --verify`: Prints detected repo/portable root, manifest source, and status/binary size for all manifest apps.
- `.\target\release\allgui.exe --verify-run`: Launches up to 3 sample stacks, verifies RAM/window detection and `Tile Windows`, then runs `Stop All` and asserts `0` running tasks remain.
- `.\target\release\allgui.exe --benchmark`: Measures Run 1 and Run 2 startup latency and RAM across all manifest apps.
