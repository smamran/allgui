"""CLI entry point for launching the DeskPad popup window."""

from __future__ import annotations

import argparse
import sys

from .config import PopupConfig
from .window import run_popup


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(
        prog="appcutepy",
        description="Frameless per-pixel transparent DeskPad desktop popup window.",
    )
    parser.add_argument("--label", default="Today", help="Bottom yellow pill label (default: Today)")
    parser.add_argument("--title", default="DeskPad Popup", help="Window title (default: DeskPad Popup)")
    parser.add_argument("--topmost", action="store_true", help="Keep window above other windows")
    args = parser.parse_args(argv)

    config = PopupConfig(
        title=args.title,
        pill_label=args.label,
        topmost=args.topmost,
    )
    return run_popup(config=config)


if __name__ == "__main__":
    sys.exit(main())
