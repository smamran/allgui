# RustGUI (`rustgui`)

A lightweight, frameless, per-pixel transparent desktop popup window built in pure Rust using `winit`, `tiny-skia`, and `fontdue`—with native Win32 `UpdateLayeredWindow` compositing on Windows and a `softbuffer` fallback on other platforms.

## Features

- **Per-Pixel Alpha Layered Window (`src/presenter.rs`)**:
  - On Windows, configures `WS_EX_LAYERED`, converts the premultiplied RGBA `tiny_skia::Pixmap` to a 32-bit top-down premultiplied BGRA DIB section, and composites via `UpdateLayeredWindow` (`ULW_ALPHA`, `AC_SRC_ALPHA`) so `alpha == 0` outer padding passes clicks through.
  - On non-Windows platforms, presents frames through `softbuffer`.
- **Anti-Aliased CPU 2D Rendering (`src/renderer.rs`)**:
  - Multi-layer card and pill drop shadows.
  - Dark gradient card body with subtle inner edge border and seam highlight.
  - Glossy red gradient top header with specular top-edge highlight and divider seam.
  - Four metallic binding rings with cast shadows, recessed grommets, cylindrical shading, and specular highlights.
  - Top-right circular `"X"` close button with hover/press states and `Esc` key dismissal.
  - Overlapping bottom yellow pill button (`"Today"` by default) with a ~140 ms smooth hover transition (~120 Hz animation cap) and pressed Y-offset.
- **Interactive Window Chrome & DPI Support (`src/main.rs`, `src/geometry.rs`)**:
  - Centers on the primary monitor on startup and responds to `ScaleFactorChanged` events.
  - Drag anywhere on the red header band (excluding the close button) to move the window (`window.drag_window()` with manual outer-position fallback).
  - Pointer cursor (`CursorIcon::Pointer`) over interactive controls.
  - Suppresses the console window in release builds on Windows (`windows_subsystem = "windows"`).
- **Procedural Icon & Windows Resource Embedding (`src/icon.rs`, `build.rs`)**:
  - Procedurally renders the runtime window icon (`64` px) and Windows taskbar icon (`256` px) with `tiny-skia`.
  - Automatically compiles `assets/rustgui.rc` (embedding `assets/rustgui.ico`) into `rustgui.exe` on Windows when the Windows SDK `rc.exe` is available.
- **Modular Content & Action Hooks**:
  - Customize middle-body rendering in `renderer::paint_content` inside `CONTENT_RECT` (`(56, 140, 380, 385)`).
  - Handle interactions via `geometry::hit_test_content`, `App::on_content_clicked`, and `App::on_pill_clicked`.

## Project Structure

```text
rustgui/
├── assets/
│   ├── rustgui.ico       # Multi-resolution Windows application icon
│   └── rustgui.rc        # Windows resource script referencing rustgui.ico
├── src/
│   ├── main.rs           # winit ApplicationHandler, event loop, drag, and click hooks
│   ├── geometry.rs       # Layout constants, hit-testing functions, and UiState
│   ├── renderer.rs       # tiny-skia layered popup renderer and paint_content hook
│   ├── presenter.rs      # Win32 UpdateLayeredWindow / softbuffer pixel presenter
│   ├── text.rs           # fontdue system font loader and optically centered text renderer
│   └── icon.rs           # Procedural icon renderer and multi-size .ico encoder
├── build.rs              # Windows SDK rc.exe icon resource compiler for rustgui.exe
├── Cargo.toml            # Crate manifest (package and binary name: rustgui)
├── Cargo.lock            # Locked dependency versions
└── README.md             # Project documentation
```

## Requirements

- **Rust**: Rust toolchain with Cargo (edition `2021`).
- **OS**: Windows 10/11 recommended (uses `windows-sys` Win32 layered window APIs and system fonts such as `seguisb.ttf`). Other platforms use `softbuffer` and system sans-serif fonts.
- **Optional (Windows Icon Embedding)**: Windows SDK (`rc.exe`) on `PATH` or under `C:\Program Files (x86)\Windows Kits\10\bin` to embed `assets/rustgui.ico` into `rustgui.exe` during build.

## Building & Running

Run directly in debug mode with Cargo:

```powershell
cargo run
```

Build the optimized Windows GUI executable (`target\release\rustgui.exe`, without a console window):

```powershell
cargo build --release
```

Run the compiled release binary:

```powershell
.\target\release\rustgui.exe
```

### Controls

- **Move window**: Click and drag anywhere on the red top header band (outside the close button).
- **Close window**: Click the top-right `X` button or press `Esc`.

## Testing & Verification

Run the unit test suite (`geometry`, `icon`, and `renderer` tests):

```powershell
cargo test
```

### Regenerating Icons & Rendering Previews

The unit tests include optional environment-variable hooks for regenerating the `.ico` asset or saving PNG previews:

```powershell
$env:RUSTGUI_WRITE_ICO = "assets\rustgui.ico"
$env:RUSTGUI_ICON_PREVIEW_PNG = "target\icon_preview.png"
$env:RUSTGUI_PREVIEW_PNG = "target\popup_preview.png"
cargo test
```

## Customizing the Popup

- **Window title & pill click action (`src/main.rs`)**:
  - Update `.with_title("rustgui")` in `App::resumed`.
  - Implement `App::on_pill_clicked` and `App::on_content_clicked`.
- **Default pill label (`src/geometry.rs`)**:
  - Change `UiState::default().pill_label` (defaults to `"Today"`).
- **Custom body content (`src/renderer.rs`, `src/geometry.rs`)**:
  - Draw custom graphics inside `CONTENT_RECT` in `renderer::paint_content`.
  - Extend `geometry::hit_test_content` for custom clickable regions inside `(56, 140, 380, 385)`.

### Layout Reference (`src/geometry.rs`)

| Region / Constant | Bounds `(x, y, w, h)` (logical px) | Notes |
| --- | --- | --- |
| Window (`WINDOW_WIDTH × WINDOW_HEIGHT`) | `492 × 622` | Includes outer transparent shadow padding (`36, 46, 36, 56`) |
| `CARD_RECT` | `(36, 46, 420, 520)` | Main card with `CARD_CORNER_RADIUS = 22.0` |
| `HEADER_RECT` | `(36, 46, 420, 78)` | Draggable red header band |
| `BODY_RECT` | `(36, 124, 420, 442)` | Dark card body |
| `CONTENT_RECT` | `(56, 140, 380, 385)` | Modular inner content area passed to `paint_content` |
| `CLOSE_BUTTON_RECT` | `(414, 60, 28, 28)` | Circular hit-test centered at `(428, 74)`, radius `14.0` |
| `PILL_RECT` | `(152, 543, 188, 46)` | Stadium pill button (`PILL_RADIUS = 23.0`, pressed Y offset `+1.5`) |
| Binding rings (`ring_centers_x`) | `4` rings (`w = 13.0`) | Inset `70.0` px from card edges; protrudes `26.0` px above card |
