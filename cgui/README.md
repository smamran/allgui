# cgui

A lightweight, pure C17 Win32 layered-window GUI card popup rendered with the Windows GDI+ Flat C API.

`cgui` renders a frameless, per-pixel alpha-blended (`WS_EX_LAYERED` + `UpdateLayeredWindow`) calendar-style card with multi-layer drop shadows, a glossy red header, four metallic binding rings with recessed grommets, a top-right close button, an animated bottom pill button, and an extensible middle content area.

## Features

- **Pure C17 (no C++ runtime required):** Uses custom C declarations for the GDI+ Flat API (`src/gdip_c.h`) instead of `<gdiplus.h>`.
- **Per-pixel alpha compositing:** Renders into a 32-bit top-down premultiplied ARGB DIB section (`PixelFormat32bppPARGB`) and presents frames with `UpdateLayeredWindow` (`ULW_ALPHA`).
- **Interactive controls & window management:**
  - Drag anywhere on the red header band to move the window.
  - Hover and press states for the top-right close (`×`) button; click or press `Esc` to exit.
  - Smooth ~140 ms hover transition and press state for the overlapping yellow pill button (`"Today"` by default).
  - Pointer cursor (`IDC_HAND`) over interactive zones.
- **Extensible content hooks:** Supports custom rendering, hit-testing, and click handling inside the card's middle content region (`380×385` px) via `PaintContentFn`, `HitTestContentFn`, and `OnPillClickFn`.

## Project Structure

```text
cgui/
├── Assets/
│   └── cgui.ico          # Application icon
├── src/
│   ├── cgui.h            # Geometry constants, hit zones, state struct, and callback typedefs
│   ├── gdip_c.h          # Pure C declarations for the Windows GDI+ Flat C API
│   ├── main.c            # WinMain entry point and GDI+ startup/shutdown
│   ├── render.c          # Offscreen DIB/GDI+ surface, layered rendering, and hit-testing
│   ├── render.h          # RenderSurface and rendering/hit-test declarations
│   ├── resource.h        # Win32 resource IDs (IDI_APPICON)
│   ├── window.c          # Layered Win32 window class, WndProc, drag, hover animation, and message loop
│   └── window.h          # CguiWindow struct and lifecycle declarations
├── cgui.rc               # Windows resource script embedding Assets/cgui.ico
├── CMakeLists.txt        # CMake build configuration (produces cgui.exe)
└── .gitignore
```

## Requirements

- **OS:** Windows (Win32 + GDI+)
- **Build tools:** CMake 3.20+ and a C17-compatible Windows compiler:
  - MSVC (Visual Studio / Build Tools), or
  - MinGW-w64 (GCC / Clang)
- **System libraries:** `user32`, `gdi32`, `gdiplus`

## Building

Configure and build with CMake from the repository root:

```powershell
cmake -S . -B build
cmake --build build --config Release
```

The compiled executable is output to:

```text
build\Release\cgui.exe
```

For single-config generators (e.g., Ninja or MinGW Makefiles), use:

```powershell
cmake -S . -B build -DCMAKE_BUILD_TYPE=Release
cmake --build build
```

## Running

Run the compiled binary directly:

```powershell
.\build\Release\cgui.exe
```

- Drag the red header to reposition the popup.
- Click the top-right `×` button or press `Esc` to close the window.

## Extending the Card Content

`CguiWindow_Create` accepts optional callbacks and a `userData` pointer defined in `src/cgui.h` and `src/window.h`:

```c
bool CguiWindow_Create(
    CguiWindow *win,
    HINSTANCE hInstance,
    int nCmdShow,
    const WCHAR *pillLabel,
    PaintContentFn paintContent,
    HitTestContentFn hitTestContent,
    OnPillClickFn onPillClick,
    void *userData);
```

- `pillLabel`: Custom label for the bottom pill button (defaults to `L"Today"` when `NULL` or empty).
- `paintContent`: Callback invoked during frame rendering with `GpGraphics *` and the content bounding box (`x = 56`, `y = 140`, `w = 380`, `h = 385`).
- `hitTestContent`: Callback invoked for pointer coordinates inside the content area; return a non-negative ID (`>= 0`) for interactive items or `-1` otherwise.
- `onPillClick`: Callback invoked when the bottom pill button is clicked.
- `userData`: Caller-owned context pointer stored on `CguiState`.

## Layout Geometry

| Element | Dimensions / Position (px) |
| --- | --- |
| Window surface | `492 × 622` |
| Card bounds | `x = 36, y = 46, w = 420, h = 520` (`r = 22`) |
| Red header | `h = 78` |
| Dark body | `h = 442` |
| Content region | `x = 56, y = 140, w = 380, h = 385` |
| Binding rings | `4` rings (`w = 13`, inset `70`) |
| Close button | `28 × 28` (`margin = 14`) |
| Pill button | `188 × 46` (`r = 23`), centered on bottom card edge |
