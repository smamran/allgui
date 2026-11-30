# allgui

A collection of 11 parallel desktop GUI implementations of the same frameless, per-pixel transparent popup window (`492 × 622` outer canvas wrapping a `420 × 520` bound-card shell with soft drop shadows, glossy crimson header, metallic binding rings, close button, and an overlapping amber `Today` pill button) across different languages, runtimes, and rendering stacks.

## Preview

![Frameless transparent popup GUI](gui.png)

## Implementations

| Directory | Language & Runtime | Framework & Rendering Stack | Build / Run Commands |
| :--- | :--- | :--- | :--- |
| [`cgui/`](cgui/) | C (C17) | Win32 (`UpdateLayeredWindow`) + GDI+ Flat C API (`CMake`) | `cd cgui && cmake -B build && cmake --build build --config Release && .\build\Release\appccute.exe` |
| [`cppgui/`](cppgui/) | C++17 | Win32 (`UpdateLayeredWindow`) + GDI+ (`CMake`) | `cd cppgui && cmake -B build && cmake --build build --config Release && .\build\Release\CuteCalendarPopup.exe` |
| [`dot48gui/`](dot48gui/) | C# (.NET Framework 4.8) | WinForms + Win32 P/Invoke (`UpdateLayeredWindow`) + GDI+ | `cd dot48gui && dotnet build -c Release && dotnet run -c Release` |
| [`dotwinuigui/`](dotwinuigui/) | C# (.NET 11, `x64`) | WinUI 3 (`Microsoft.WindowsAppSDK`) + `Windows.UI.Composition` | `cd dotwinuigui && dotnet build -c Release -p:Platform=x64 && dotnet run -c Release -p:Platform=x64` |
| [`dotwpfgui/`](dotwpfgui/) | C# (.NET 11) | WinForms (`appcs11win`) + `[LibraryImport]` Win32 + GDI+ | `cd dotwpfgui && dotnet build -c Release && dotnet run -c Release` |
| [`gogui/`](gogui/) | Go 1.26 | Win32 (`UpdateLayeredWindow`) + custom CPU 2D renderer (`gfx.Canvas`) | `cd gogui && go build -ldflags="-H windowsgui" -o appgocute.exe . && .\appgocute.exe` |
| [`javagui/`](javagui/) | Java 25+ | Swing (`PERPIXEL_TRANSLUCENT`) + Java 2D (`Graphics2D`, Maven) | `cd javagui && mvn package && java -jar target/frameless-popup-1.0.0.jar` |
| [`pygui/`](pygui/) | Python 3.11+ (stdlib) | `ctypes` Win32 (`UpdateLayeredWindow`) + GDI+ | `cd pygui && set PYTHONPATH=src && python -m appcutepy` |
| [`qtgui/`](qtgui/) | C++17 | Qt 6 Widgets (`FramelessWindowHint` + `WA_TranslucentBackground`, CMake) | `cd qtgui && cmake --preset llvm-mingw-release && cmake --build --preset llvm-mingw-release && .\build\release\qtgui.exe` |
| [`rustgui/`](rustgui/) | Rust (2021) | `winit` + `tiny-skia` + `fontdue` + `windows-sys` | `cd rustgui && cargo build --release && cargo run --release` |
| [`taurigui/`](taurigui/) | TypeScript + Rust | Tauri 2.0 + Vite (`transparent` frameless WebView) | `cd taurigui && npm install && npm run tauri dev` |

## Repository Layout

- **Root `.gitignore`** handles cross-project OS artifacts (`Thumbs.db`, `Desktop.ini`, `.DS_Store`), editor/IDE caches, and crash dumps.
- **Per-project `.gitignore` files** inside each of the 11 directories exclude stack-specific build outputs (`build/`, `bin/`, `obj/`, `target/`, `out/`, `dist/`, `node_modules/`, `__pycache__/`, compiled binaries) while preserving source code, manifests, resource scripts, icons, and lockfiles.
- Refer to individual project `README.md` files (where present) for additional build targets, test commands, and customization hooks.
