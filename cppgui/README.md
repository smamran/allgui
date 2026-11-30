# cppgui

A lightweight, frameless, per-pixel alpha-layered Windows desktop popup written in modern C++17 using the Win32 API and GDI+.

`cppgui` renders directly into a 32-bit premultiplied ARGB DIB section (`PixelFormat32bppPARGB`) and presents smooth anti-aliased geometry, multi-layered drop shadows, metallic binder rings, and animated controls via `UpdateLayeredWindow` (`ULW_ALPHA`).

## Features

- **Per-Pixel Alpha Compositing**: True transparent window edges and soft multi-layer drop shadows without DWM frame artifacts (`WS_EX_LAYERED` + `WS_POPUP`).
- **Vector-Crafted Skinned Card**:
  - **Window Canvas**: `492 × 622` px transparent surface hosting a `420 × 520` px rounded card (`22` px corner radius).
  - **Crimson Header Band**: `78` px vertical gradient (`#E53935` → `#C92320` → `#9B1513`) with a subtle top specular highlight and bottom divider seam.
  - **Metallic Binder Rings**: 4 cylindrical rings with recessed grommets, cast shadows, vertical depth shading, and clipped specular highlights.
  - **Dark Body Surface**: Gradient fill (`#131418` → `#0B0C0F`) with `1` px subtle top seam and inner contour border.
  - **Floating Pill Action Button**: `188 × 46` px capsule button (`Today` by default) featuring a smooth `~140` ms ease-out cubic hover animation, pressed offset (`1.5` px), and multi-layer shadow.
- **Interactive Controls**:
  - Drag the red header band to reposition the window.
  - Click the top-right `×` circular close button or press `Esc` to close.
  - Hover and click the bottom pill button to trigger `PopupConfig::onPillClick`.
- **Extensible Content Area**: Override `PopupWindow::PaintContent`, `PopupWindow::HitTestContent`, and `PopupWindow::OnContentClick` to render custom interactive content inside the `380 × 385` px body content region.

## Project Structure

```text
cppgui/
├── CMakeLists.txt           # CMake build configuration (builds cppgui.exe)
├── README.md                # Project documentation
├── res/
│   ├── cppgui.ico           # Application icon embedded via resource script
│   ├── cppgui.rc            # Win32 resource script referencing IDI_CPPGUI_ICON
│   ├── cppgui.svg           # Source SVG icon asset
│   └── resource.h           # Resource ID definitions (IDI_CPPGUI_ICON)
└── src/
    ├── Geometry.hpp         # LayoutMetrics, GDI+ path builders, color lerp, and hit-testing helpers
    ├── LayeredSurface.hpp   # Premultiplied 32-bit ARGB DIB section wrapper declaration
    ├── LayeredSurface.cpp   # DIB allocation, GDI+ back-buffer creation, and UpdateLayeredWindow presentation
    ├── PopupWindow.hpp      # PopupConfig and PopupWindow class declaration
    ├── PopupWindow.cpp      # Win32 message loop handling, input tracking, animation timer, and GDI+ painting
    └── main.cpp             # wWinMain entry point, GDI+ lifetime scope, and window initialization
```

## Prerequisites

- **OS**: Windows 10 / Windows 11
- **Build System**: CMake `3.20` or newer
- **Compiler**:
  - Microsoft Visual C++ (MSVC with C++17 support), **or**
  - MinGW-w64 (`g++` with C++17 and `-municode` support)
- **System Libraries** (included with Windows SDK / MinGW): `user32`, `gdi32`, `gdiplus`

## Building and Running

### Visual Studio / MSVC (Multi-Config Generator)

```powershell
cmake -S . -B build
cmake --build build --config Release
.\build\Release\cppgui.exe
```

To build a Debug configuration:

```powershell
cmake --build build --config Debug
.\build\Debug\cppgui.exe
```

### MinGW / Ninja (Single-Config Generator)

```powershell
cmake -S . -B build -G Ninja -DCMAKE_BUILD_TYPE=Release
cmake --build build
.\build\cppgui.exe
```

## Window Controls

| Input | Target Region | Behavior |
| :--- | :--- | :--- |
| Left-click + drag | Red header band (excluding close button) | Moves the popup window across the desktop |
| Hover / Left-click | Top-right `×` button | Highlights button and closes the window on release |
| Hover / Left-click | Bottom yellow pill button | Animates hover state (`~140` ms), depresses on press, invokes `onPillClick` |
| `Esc` key | Anywhere while focused | Closes the popup window |

## Architecture & Customization

All public types live in the `cppgui` namespace.

### Core Classes

- **`cppgui::LayeredSurface`** (`src/LayeredSurface.hpp`): Owns an `HDC` and top-down 32-bit `BI_RGB` DIB section (`width * height * 4` bytes). `CreateBackBufferBitmap()` zeroes pixel memory to `(0, 0, 0, 0)` and returns a `Gdiplus::Bitmap` backed directly by the DIB pixels (`PixelFormat32bppPARGB`). `Present()` calls `GdiFlush()` and `UpdateLayeredWindow(..., ULW_ALPHA)`.
- **`cppgui::PopupWindow`** (`src/PopupWindow.hpp`): Registers the `CppGuiLayeredPopupClass` window class, creates the `WS_EX_LAYERED | WS_POPUP` window, manages mouse tracking (`TME_LEAVE`), capture, drag state, hover timer animation, and full GDI+ rendering.
- **`cppgui::LayoutMetrics`** (`src/Geometry.hpp`): Centralizes exact coordinates and dimensions, including `ContentRect()` (`x = 56`, `y = 140`, `w = 380`, `h = 385`).

### Quick Configuration (`PopupConfig`)

Configure the popup appearance and callbacks in `src/main.cpp`:

```cpp
cppgui::PopupConfig config;
config.windowTitle = L"cppgui";
config.pillLabel = L"Today";
config.onPillClick = []() {
    // Handle pill button click
};
config.onClose = []() {
    // Handle window close
};

cppgui::PopupWindow popup(std::move(config));
```

### Extending the Content Region

Subclass `cppgui::PopupWindow` and override the protected virtual hooks:

```cpp
class CustomPopup : public cppgui::PopupWindow {
public:
    using PopupWindow::PopupWindow;

protected:
    void PaintContent(Gdiplus::Graphics& graphics, Gdiplus::RectF contentRect) override {
        // Draw custom graphics inside (56, 140, 380, 385)
    }

    int HitTestContent(Gdiplus::Point pt) const override {
        // Return a non-negative item ID when pt hits an interactive element, or -1
        return -1;
    }

    void OnContentClick(Gdiplus::Point pt, int itemId) override {
        // Handle clicks on items identified by HitTestContent()
    }
};
```
