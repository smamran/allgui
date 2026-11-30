"""Frameless, per-pixel transparent DeskPad-style desktop popup window."""

from .config import PopupConfig, PopupLayout, PopupTheme, argb, hex_argb, lerp_argb, premultiply_rgba
from .geometry import (
    PointF,
    RectF,
    body_rect,
    card_rect,
    close_rect,
    content_rect,
    header_rect,
    hit_test_close,
    hit_test_content_area,
    hit_test_header_drag,
    hit_test_pill,
    hit_test_rounded_rect,
    pill_rect,
)
from .renderer import (
    ContentPainter,
    PopupContentDelegate,
    PopupRenderer,
    PopupRenderState,
    render_cute_icon_surface,
    write_ico_file,
)
from .window import LayeredPopupWindow, run_popup

__all__ = [
    "ContentPainter",
    "LayeredPopupWindow",
    "PointF",
    "PopupConfig",
    "PopupContentDelegate",
    "PopupLayout",
    "PopupRenderState",
    "PopupRenderer",
    "PopupTheme",
    "RectF",
    "argb",
    "body_rect",
    "card_rect",
    "close_rect",
    "content_rect",
    "header_rect",
    "hex_argb",
    "hit_test_close",
    "hit_test_content_area",
    "hit_test_header_drag",
    "hit_test_pill",
    "hit_test_rounded_rect",
    "lerp_argb",
    "pill_rect",
    "premultiply_rgba",
    "render_cute_icon_surface",
    "run_popup",
    "write_ico_file",
]
