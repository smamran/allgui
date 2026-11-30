"""Generate the cute DeskPad app icon (.ico and .png) using native GDI+."""

from __future__ import annotations

import os
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "src")
if SRC not in sys.path:
    sys.path.insert(0, SRC)

from appcutepy.renderer import render_cute_icon_surface, write_ico_file  # noqa: E402
from appcutepy.win32 import GdiplusSession, enable_dpi_awareness  # noqa: E402


def main() -> int:
    enable_dpi_awareness()
    assets_dir = os.path.join(ROOT, "assets")
    os.makedirs(assets_dir, exist_ok=True)

    ico_path = os.path.join(assets_dir, "app_icon.ico")
    png_path = os.path.join(assets_dir, "app_icon.png")

    with GdiplusSession():
        write_ico_file(ico_path)
        surf = render_cute_icon_surface(256)
        try:
            surf.save_png(png_path)
        finally:
            surf.dispose()

    print(f"Generated {ico_path}")
    print(f"Generated {png_path}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
