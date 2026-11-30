# AppCutePy — DeskPad Layered Desktop Popup

A frameless, per-pixel transparent desktop popup window for Windows built with **pure Python 3.11+ standard library** (`ctypes` + Win32 `UpdateLayeredWindow` + 32-bit premultiplied ARGB DIB sections + native GDI+ anti-aliased rendering). Zero third-party runtime dependencies.

## Features
- **Frameless Per-Pixel Alpha (`492 x 622` px):** Wraps the `420 x 520` card (`cardRect = (36, 46, 420, 520)`) with transparent outer padding (`alpha == 0` click-through) so protruding rings, soft concentric drop shadows, and the overlapping yellow pill button are never clipped.
- **Anti-Aliased GDI+ Graphics:** 18-layer card drop shadow, dark body gradient (`#131418` -> `#0B0C0F`) with inner rim highlight, glossy red top header (`#E53935` -> `#C92320` -> `#9B1513`), 4 cylindrical metallic binding rings with recessed grommets, crisp vector `"X"` close button, and overlapping yellow pill button (`"Today"`) with smooth ~140ms hover transition.
- **Native Pointer & Keyboard Handling:**
  - Drag smoothly anywhere in the red header band (excluding `"X"`) via `SetCapture` / `ReleaseCapture` + `SetWindowPos`.
  - Exact geometric hit-testing (`hit_test_pill`, `hit_test_close`, `hit_test_header_drag`) so hover and press only trigger inside visible shapes.
  - Close cleanly via `"X"` or `Escape`.
- **Modular Content Hook:** Pass `paint_content_fn` or a `PopupContentDelegate` to populate `(56, 140, 380, 385)` with custom calendar grids, dates, or widgets.
- **Cute App Icon & Standalone Release Build:** Includes a multi-resolution `.ico` (`assets/app_icon.ico`) and a native Windows GUI executable (`dist/DeskPadPopup/DeskPadPopup.exe`) with zero console window.

## Running from Source

### Using `python`
```powershell
$env:PYTHONPATH = "src"
python -m appcutepy
```
Or install in editable mode and launch:
```powershell
pip install -e .
python -m appcutepy --label "Today"
```
Use `pythonw` to launch without a console window:
```powershell
pythonw -m appcutepy
```

### Using `uv`
```powershell
uv run --python 3.15 python -m appcutepy
```
(When running directly from the repo without editable install, set `PYTHONPATH=src` or run `uv run appcutepy` after `uv pip install -e .`.)

### CLI Options
- `--label TEXT` — Customize the bottom yellow pill text (default: `"Today"`).
- `--title TEXT` — Customize the window title (default: `"DeskPad Popup"`).
- `--topmost` — Keep the popup above other windows (`WS_EX_TOPMOST`).

## Custom Content Hook Example
```python
from appcutepy import PopupConfig, PopupRenderState, RectF, argb, run_popup
from appcutepy.win32 import GdipCanvas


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


run_popup(PopupConfig(pill_label="Today"), paint_content_fn=paint_calendar)
```

## Regenerating the Cute App Icon & Building the Release
Generate `assets/app_icon.ico` and `assets/app_icon.png`:
```powershell
python scripts/generate_icon.py
```

Build the standalone Windows release (`dist/DeskPadPopup/DeskPadPopup.exe`, `dist/DeskPadPopup.pyzw`, and `dist/DeskPadPopup-win64.zip`; requires Visual Studio Build Tools / Windows SDK):
```powershell
python scripts/build_release.py
```

## Running Tests
```powershell
python -m unittest discover -s tests -v
```
