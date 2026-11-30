<p align="center">
  <img src="resources/icons/qtgui.png" alt="qtgui app icon" width="128" height="128" />
</p>

<h1 align="center">qtgui</h1>

<p align="center">
  A frameless, translucent desktop popup shell built with CMake and Qt 6 Widgets.
</p>

---

## Overview

**qtgui** provides a polished, bound-calendar-inspired desktop popup window ready to host your custom widgets or calendar views. It handles all custom window chrome, layered translucency, drop shadows, dragging, and animated controls while leaving the middle dark canvas clean and extensible.

### Key Features

- **Frameless & Translucent Window** — Uses `Qt::FramelessWindowHint` and `Qt::WA_TranslucentBackground` with generous outer padding so protruding rings, drop shadows, and overlapping controls are never clipped.
- **Crimson Header & Metallic Binding Rings** — Custom-painted red gradient header featuring 4 silver-chrome binding rings with recessed grommets, click-and-drag window movement, and a subtle top-right vector close (`×`) button.
- **Clean Extensible Content Canvas** — Provides `contentContainer()`, `contentLayout()`, and `setContentWidget()` inside the dark rounded card body so you can drop in any Qt widget or layout.
- **Overlapping Amber Pill Action Button** — Bottom-centered yellow/amber pill button (`PillActionButton`) straddling the card's bottom edge with soft drop shadow and smooth animated hover/press states (`actionClicked()` signal).
- **Keyboard & Resource Support** — Pressing `Esc` closes the popup, and the application bundles a crisp multi-resolution vector-derived icon (`qtgui.svg`, `qtgui.png`, `qtgui.ico`) embedded via both Qt resources (`resources.qrc`) and Windows executable resources (`qtgui.rc`).

---

## Project Structure

```text
qtgui/
├── CMakeLists.txt                  # Build configuration, Qt6 Widgets setup, windeployqt, and CTest target
├── CMakePresets.json               # Release & Debug presets for Qt 6.12.1 + LLVM-MinGW + Ninja
├── README.md
├── resources/
│   ├── qtgui.rc                    # Windows resource script embedding the .ico executable icon
│   ├── resources.qrc               # Qt resource collection exposing :/icons/qtgui.png
│   └── icons/
│       ├── qtgui.svg               # Master vector artwork
│       ├── qtgui.png               # 256×256 PNG icon
│       └── qtgui.ico               # Multi-resolution Windows icon (16px–256px)
├── src/
│   ├── main.cpp                    # Entry point initializing qtgui, icon, and screen centering
│   └── ui/
│       ├── CalendarShellTheme.h    # Centralized colors, dimensions, ring geometry, and padding constants
│       ├── CalendarShellWindow.h/.cpp  # Frameless outer card shell, drop shadow, and content canvas
│       ├── CalendarHeader.h/.cpp   # Red gradient header, 4 metallic rings, and drag handling
│       ├── CloseButton.h/.cpp      # Vector "X" close button with hover feedback
│       └── PillActionButton.h/.cpp # Animated overlapping bottom yellow/amber pill button
└── tests/
    └── ShellVerification.cpp       # Offscreen automated checks for geometry, alpha rendering, and icon loading
```

---

## Prerequisites

- **CMake** 3.21 or newer
- **C++17** compatible compiler (presets target LLVM-MinGW `clang++`)
- **Qt 6** (`Qt6::Widgets`)
- **Ninja** (used by the included CMake presets)

> **Note:** `CMakePresets.json` references Qt 6.12.1 (`D:/Programs/Qt/6.12.1/llvm-mingw_64`) and LLVM-MinGW (`D:/Programs/Qt/Tools/llvm-mingw2217_64/bin/clang++.exe`). If your Qt or toolchain paths differ, either adjust `CMakePresets.json` or configure CMake manually with `-DCMAKE_PREFIX_PATH`.

---

## Building & Running

### Using CMake Presets (Windows / LLVM-MinGW)

```powershell
# Configure and build Release
cmake --preset llvm-mingw-release
cmake --build --preset llvm-mingw-release

# Run the application
.\build\release\qtgui.exe
```

For a Debug build:

```powershell
cmake --preset llvm-mingw-debug
cmake --build --preset llvm-mingw-debug
.\build\debug\qtgui.exe
```

On Windows, a post-build step automatically invokes `windeployqt` (when found) so the required Qt runtime DLLs and plugins are deployed beside `qtgui.exe`.

### Standard CMake (Any Toolchain / Platform)

```bash
cmake -B build -DCMAKE_BUILD_TYPE=Release -DCMAKE_PREFIX_PATH=/path/to/qt6
cmake --build build
```

---

## Running Verification Tests

`qtgui` includes an offscreen verification suite (`ShellVerification`) registered with CTest. It checks embedded icon loading, frameless/translucent flags, ring & pill padding clearances, child positioning, and offscreen RGBA pixel rendering:

```powershell
ctest --test-dir build\release --output-on-failure
```

You can also pass an output image path to `ShellVerification` to export a checkerboard-composited preview PNG of the rendered shell:

```powershell
.\build\release\ShellVerification.exe preview.png
```

---

## Embedding Your Own Content

Use `CalendarShellWindow` directly in `src/main.cpp` (or your own widget entry point) to populate the dark middle canvas and customize the bottom pill button:

```cpp
CalendarShellWindow window;
window.setActionButtonText(QStringLiteral("Today"));
window.setCardSize(QSize(440, 540));

// Option 1: Replace the canvas with a single custom widget
window.setContentWidget(myCalendarWidget);

// Option 2: Add multiple widgets to the vertical canvas layout
window.contentLayout()->addWidget(monthHeader);
window.contentLayout()->addWidget(calendarGrid, 1);

QObject::connect(&window, &CalendarShellWindow::actionClicked, []() {
    // Handle bottom pill button click
});
```

All colors, corner radii, ring dimensions, and outer shadow margins can be tuned centrally in [`src/ui/CalendarShellTheme.h`](src/ui/CalendarShellTheme.h).
