# PyGUI

A frameless, per-pixel transparent desktop popup window for Windows built with **pure Python 3.11+ standard library** (`ctypes` + Win32 `UpdateLayeredWindow` + 32-bit premultiplied ARGB DIB sections + native GDI+ anti-aliased rendering). Zero third-party runtime dependencies.

## Features

- **Frameless Per-Pixel Alpha (`492 x 622` px):** Wraps a `420 x 520` card (`card_rect = (36, 46, 420, 520)`) with transparent outer padding (`alpha == 0`, click-through) so protruding binding rings, soft concentric drop shadows, and the overlapping bottom pill button render cleanly without clipping.
- **Anti-Aliased GDI+ Graphics:**
  - 18-layer soft card drop shadow
  - Dark body linear gradient (`#131418` -> `#0B0C0F`) with subtle inner rim highlight
  - Glossy red top header (`#E53935` -> `#C92320` -> `#9B1513`)
  - 4 metallic cylindrical binding rings with recessed grommets
  - Crisp vector `"X"` close button in the top-right corner
  - Overlapping yellow pill button (`"Today"` by default) with smooth ~140 ms hover transition and press feedback
- **Native Pointer & Keyboard Handling:**
  - Drag smoothly anywhere in the red header band (excluding the close button) via `SetCapture` / `ReleaseCapture` + `SetWindowPos`.
  - Exact geometric hit-testing (`hit_test_pill`, `hit_test_close`, `hit_test_header_drag`) so hover and press only trigger inside visible shapes.
  - Close via the `"X"` button or pressing `Escape`.
- **Modular Content Hook:** Supply a `paint_content_fn` callback or a `PopupContentDelegate` implementation to render and hit-test custom widgets inside `content_rect = (56, 140, 380, 385)`.
- **Native Windows Binary (`pygui.exe`):** Includes a compiled C GUI launcher (`native/launcher.c`) with embedded application icon (`assets/app_icon.ico`), PerMonitorV2 DPI-aware manifest (`native/app.manifest`), version metadata (`native/app.rc`), and zero console window.

---

## Requirements

- **OS:** Windows 10 / Windows 11 (x64)
- **Runtime (from source):** Python 3.11+ (uses only the Python standard library and built-in Windows DLLs: `user32`, `gdi32`, `gdiplus`, `kernel32`)
- **Build tools (only for compiling `pygui.exe`):** Visual Studio Build Tools / MSVC (`cl.exe`, `rc.exe`) and Windows SDK

---

## Quick Start

### 1. Run Standalone Executable (`pygui.exe`)

After building (or extracting `dist/pygui-win64.zip`), launch directly with no Python installation required:

```powershell
.\dist\pygui\pygui.exe
```

You can also pass CLI flags to `pygui.exe`:

```powershell
.\dist\pygui\pygui.exe --label "Today" --title "PyGUI" --topmost
```

### 2. Run from Source

Using `PYTHONPATH` without installing:

```powershell
$env:PYTHONPATH = "src"
python -m pygui
```

Or install in editable mode and launch via the `pygui` GUI script or module:

```powershell
pip install -e .
python -m pygui --label "Today"
```

Launch without a console window using `pythonw`:

```powershell
pythonw -m pygui
```

### 3. Run with `uv`

```powershell
uv run --python 3.15 python -m pygui
```

(When running without an editable install, set `$env:PYTHONPATH = "src"`, or run `uv run pygui` after `uv pip install -e .`.)

### 4. Run Portable Zipapp (`pygui.pyzw`)

```powershell
pythonw .\dist\pygui.pyzw
```

---

## CLI Reference

| Option | Default | Description |
| --- | --- | --- |
| `--label TEXT` | `"Today"` | Text displayed inside the bottom yellow pill button. |
| `--title TEXT` | `"PyGUI"` | Win32 window title (shown in taskbar / Alt+Tab). |
| `--topmost` | `False` | Keeps the popup above other windows (`WS_EX_TOPMOST`). |
| `-h`, `--help` | — | Show CLI help and exit. |

---

## Window Controls & Layout

| Region / Input | Coordinates `(x, y, w, h)` | Behavior |
| --- | --- | --- |
| Full layered surface | `(0, 0, 492, 622)` | Transparent padding around the card (`alpha == 0` is click-through). |
| Card bounds | `(36, 46, 420, 520)` | Rounded card (`corner_radius = 22`). |
| Red header band | `(36, 46, 420, 78)` | Drag anywhere inside (excluding close button) to move the window. |
| Close button (`"X"`) | `(414, 60, 28, 28)` | Circular hit area (`r = 14`); closes the window on click. |
| Content area | `(56, 140, 380, 385)` | Reserved region for custom `paint_content_fn` / `PopupContentDelegate`. |
| Bottom pill button | `(152, 543, 188, 46)` | Capsule hit area (`r = 23`); animates on hover and fires `on_pill_click`. |
| `Escape` key | — | Closes the popup window. |

---

## Python API & Custom Content Hook

### Simple Painter Function

```python
from pygui import PopupConfig, PopupRenderState, RectF, argb, run_popup
from pygui.win32 import GdipCanvas


def paint_calendar(canvas: GdipCanvas, rect: RectF, state: PopupRenderState) -> None:
    canvas.draw_centered_text(
        "November 2026",
        rect.x,
        rect.y,
        rect.width,
        36.0,
        "Segoe UI Semibold",
        "Segoe UI",
        16.0,
        argb(235, 245, 247, 250),
    )


def on_pill_click(win) -> None:
    print("Pill clicked!")


run_popup(
    PopupConfig(title="PyGUI", pill_label="Today"),
    on_pill_click=on_pill_click,
    paint_content_fn=paint_calendar,
)
```

### Interactive Content Delegate

Implement `PopupContentDelegate` for custom drawing and pointer hit-testing inside `content_rect`:

```python
from pygui import LayeredPopupWindow, PopupConfig, PopupRenderState, RectF, argb
from pygui.win32 import GdipCanvas


class CustomContent:
    def paint_content(self, canvas: GdipCanvas, rect: RectF, state: PopupRenderState) -> None:
        canvas.fill_rounded_rect_solid(
            rect.x + 16,
            rect.y + 16,
            rect.width - 32,
            48,
            10,
            10,
            10,
            10,
            argb(40, 255, 255, 255),
        )

    def hit_test_content(self, x: float, y: float, rect: RectF) -> bool:
        return rect.contains(x, y)


window = LayeredPopupWindow(
    config=PopupConfig(title="PyGUI", pill_label="Today"),
    content_delegate=CustomContent(),
)
window.run()
```

### Key Public Exports (`pygui`)

- **Window & Runner:** `LayeredPopupWindow`, `run_popup`
- **Configuration & Theme:** `PopupConfig`, `PopupLayout`, `PopupTheme`, `argb`, `hex_argb`, `lerp_argb`, `premultiply_rgba`
- **Geometry & Hit-Testing:** `PointF`, `RectF`, `card_rect`, `header_rect`, `body_rect`, `content_rect`, `close_rect`, `pill_rect`, `hit_test_rounded_rect`, `hit_test_pill`, `hit_test_close`, `hit_test_header_drag`, `hit_test_content_area`
- **Rendering & Icons:** `PopupRenderer`, `PopupRenderState`, `PopupContentDelegate`, `ContentPainter`, `render_cute_icon_surface`, `write_ico_file`

---

## Project Structure

```text
pygui/
├── assets/
│   ├── app_icon.ico          # Multi-resolution Windows icon (16..256 px)
│   └── app_icon.png          # 256x256 PNG icon preview
├── native/
│   ├── app.manifest          # PerMonitorV2 DPI & Common-Controls v6 manifest
│   ├── app.rc                # Windows PE version info & icon resource script
│   └── launcher.c            # Native wWinMain C launcher hosting embedded Python
├── scripts/
│   ├── build_release.py      # Builds dist/pygui/pygui.exe, pygui.pyzw, and zip archive
│   └── generate_icon.py      # Regenerates assets/app_icon.ico and assets/app_icon.png
├── src/
│   └── pygui/
│       ├── __init__.py       # Public package exports
│       ├── __main__.py       # CLI entry point (`python -m pygui`)
│       ├── config.py         # Layout metrics, color theme tokens, and PopupConfig
│       ├── geometry.py       # RectF/PointF primitives and exact shape hit-testing
│       ├── renderer.py       # Anti-aliased GDI+ layered popup & icon renderer
│       ├── win32.py          # ctypes Win32, DIB section, and GDI+ bindings
│       └── window.py         # LayeredPopupWindow event loop & UpdateLayeredWindow
├── tests/
│   └── test_popup.py         # Unit, pixel-level premultiplied ARGB, and Win32 tests
├── pyproject.toml            # Package metadata (`name = "pygui"`, `pygui` GUI script)
└── README.md
```

---

## Building the Release & Regenerating Icons

### Regenerate App Icons

Generates `assets/app_icon.ico` and `assets/app_icon.png` using GDI+:

```powershell
python scripts/generate_icon.py
```

### Build Standalone Windows Release

Compiles `native/launcher.c` + `native/app.rc` with MSVC/Windows SDK, bundles minimal Python runtime DLLs + compiled stdlib + `pygui` bytecode, and creates the portable `.pyzw` and release `.zip`:

```powershell
python scripts/build_release.py
```

Build outputs in `dist/`:
- `dist/pygui/pygui.exe` — Standalone native Windows GUI executable (with supporting DLLs and `python3xx.zip`)
- `dist/pygui.pyzw` — Portable Python GUI zipapp
- `dist/pygui-win64.zip` — Distributable Windows x64 archive

---

## Running Tests

Run the full test suite (geometry, premultiplied ARGB pixel invariants, content hooks, Win32 window interactions, and icon validation):

```powershell
python -m unittest discover -s tests -v
```
