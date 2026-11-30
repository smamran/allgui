"""Anti-aliased GDI+ premultiplied ARGB renderer for the popup and cute app icon."""

from __future__ import annotations

import ctypes
import struct
from dataclasses import dataclass
from typing import Callable, Protocol

from .config import PopupConfig, PopupLayout, PopupTheme, argb, hex_argb, lerp_argb
from .geometry import (
    RectF,
    body_rect,
    card_rect,
    close_rect,
    content_rect,
    header_rect,
    pill_rect,
)
from .win32 import GdipCanvas, PremultipliedDIBSurface, gdiplus


@dataclass(slots=True)
class PopupRenderState:
    """Interactive visual state passed to the renderer on every paint."""

    close_hovered: bool = False
    close_pressed: bool = False
    pill_hovered: bool = False
    pill_pressed: bool = False
    pill_hover_t: float = 0.0  # Animated [0.0, 1.0] transition for pill hover


class PopupContentDelegate(Protocol):
    """Modular extension hook for painting and hit-testing the inner content area."""

    def paint_content(self, canvas: GdipCanvas, rect: RectF, state: PopupRenderState) -> None:
        """Paint custom content inside (56, 140, 380, 385)."""
        ...

    def hit_test_content(self, x: float, y: float, rect: RectF) -> bool:
        """Return True if (x, y) hits an interactive item inside the content area."""
        ...


ContentPainter = Callable[[GdipCanvas, RectF, PopupRenderState], None]


class PopupRenderer:
    """Renders the layered popup surface in exact back-to-front visual order."""

    def __init__(
        self,
        config: PopupConfig,
        content_delegate: PopupContentDelegate | None = None,
        paint_content_fn: ContentPainter | None = None,
    ) -> None:
        self.config = config
        self.content_delegate = content_delegate
        self.paint_content_fn = paint_content_fn

    def render(self, surface: PremultipliedDIBSurface, state: PopupRenderState) -> None:
        """Clear surface to alpha=0 and paint all anti-aliased layers."""
        surface.clear(0x00000000)
        canvas = GdipCanvas(surface.gp_graphics)
        layout = self.config.layout
        theme = self.config.theme

        self._draw_card_drop_shadow(canvas, layout)
        self._draw_dark_body(canvas, layout, theme)
        self._draw_content_hook(canvas, layout, state)
        self._draw_red_header(canvas, layout, theme)
        self._draw_binding_rings(canvas, layout, theme)
        self._draw_close_button(canvas, layout, theme, state)
        self._draw_bottom_pill(canvas, layout, theme, state)

    def _draw_card_drop_shadow(self, canvas: GdipCanvas, layout: PopupLayout) -> None:
        base = card_rect(layout)
        layers = 18
        max_spread = 24.0
        offset_y = 10.0

        for i in range(layers, 0, -1):
            ratio = i / float(layers)
            alpha = round(((1.0 - ratio) ** 2) * 26.0)
            if alpha <= 0:
                continue
            spread = max_spread * ratio
            r = base.adjusted(-0.85 * spread, -0.45 * spread + offset_y, 0.85 * spread, spread + offset_y)
            radius = layout.card_corner_radius + 0.45 * spread
            canvas.fill_rounded_rect_solid(
                r.x,
                r.y,
                r.width,
                r.height,
                radius,
                radius,
                radius,
                radius,
                argb(alpha, 0, 0, 0),
            )

    def _draw_dark_body(self, canvas: GdipCanvas, layout: PopupLayout, theme: PopupTheme) -> None:
        rect = body_rect(layout)
        r = layout.card_corner_radius

        canvas.fill_rounded_rect_linear(
            rect.x,
            rect.y,
            rect.width,
            rect.height,
            0.0,
            0.0,
            r,
            r,
            rect.x,
            rect.top,
            rect.x,
            rect.bottom,
            ((0.0, theme.body_top), (1.0, theme.body_bottom)),
        )

        # 1px subtle top seam highlight at y = 124.5
        inset = 0.6
        canvas.draw_line(
            rect.left + inset,
            rect.top + 0.5,
            rect.right - inset,
            rect.top + 0.5,
            theme.body_top_seam,
            width=1.0,
        )

        # 1px subtle inner border along left, bottom rounded arc, and right edges (0.6px inset)
        bx = rect.left + inset
        br = rect.right - inset
        bb = rect.bottom - inset
        rad = r - inset
        path = ctypes.c_void_p()
        try:
            gdiplus.GdipCreatePath(1, ctypes.byref(path))
            gdiplus.GdipStartPathFigure(path)
            gdiplus.GdipAddPathLine(path, bx, rect.top, bx, bb - rad)
            gdiplus.GdipAddPathArc(path, bx, bb - rad * 2.0, rad * 2.0, rad * 2.0, 180.0, -90.0)
            gdiplus.GdipAddPathLine(path, bx + rad, bb, br - rad, bb)
            gdiplus.GdipAddPathArc(path, br - rad * 2.0, bb - rad * 2.0, rad * 2.0, rad * 2.0, 90.0, -90.0)
            gdiplus.GdipAddPathLine(path, br, bb - rad, br, rect.top)
            canvas.stroke_path(path, theme.body_inner_border, width=1.0)
        finally:
            if path:
                gdiplus.GdipDeletePath(path)

    def _draw_content_hook(self, canvas: GdipCanvas, layout: PopupLayout, state: PopupRenderState) -> None:
        rect = content_rect(layout)
        if self.content_delegate is not None:
            self.content_delegate.paint_content(canvas, rect, state)
        elif self.paint_content_fn is not None:
            self.paint_content_fn(canvas, rect, state)

    def _draw_red_header(self, canvas: GdipCanvas, layout: PopupLayout, theme: PopupTheme) -> None:
        rect = header_rect(layout)
        r = layout.card_corner_radius

        canvas.fill_rounded_rect_linear(
            rect.x,
            rect.y,
            rect.width,
            rect.height,
            r,
            r,
            0.0,
            0.0,
            rect.x,
            rect.top,
            rect.x,
            rect.bottom,
            theme.header_stops,
        )

        # Glossy inner highlight along the top rounded curve (0.75px inset, 1.3px stroke)
        inset = 0.75
        rad = r - inset
        gx_left = rect.left + inset
        gx_right = rect.right - inset
        gy_top = rect.top + inset
        path = ctypes.c_void_p()
        try:
            gdiplus.GdipCreatePath(1, ctypes.byref(path))
            gdiplus.GdipStartPathFigure(path)
            gdiplus.GdipAddPathArc(path, gx_left, gy_top, rad * 2.0, rad * 2.0, 180.0, 90.0)
            gdiplus.GdipAddPathLine(path, gx_left + rad, gy_top, gx_right - rad, gy_top)
            gdiplus.GdipAddPathArc(path, gx_right - rad * 2.0, gy_top, rad * 2.0, rad * 2.0, 270.0, 90.0)
            canvas.stroke_path(path, theme.header_gloss, width=1.3, round_cap=True)
        finally:
            if path:
                gdiplus.GdipDeletePath(path)

        # Bottom divider seam at y = 123.5 (1.2px stroke)
        canvas.draw_line(
            rect.left,
            rect.bottom - 0.5,
            rect.right,
            rect.bottom - 0.5,
            theme.header_bottom_seam,
            width=1.2,
        )

    def _draw_binding_rings(self, canvas: GdipCanvas, layout: PopupLayout, theme: PopupTheme) -> None:
        ring_top = layout.card_top - layout.ring_protrude_top
        grommet_y = layout.card_top + layout.ring_penetrate
        ring_bottom = grommet_y + layout.ring_bottom_extra
        ring_w = layout.ring_width
        ring_h = ring_bottom - ring_top
        ring_radius = ring_w * 0.5

        for cx in layout.ring_centers_x:
            # 1. Cast shadow onto header
            canvas.fill_rounded_rect_solid(
                cx - 8.5,
                layout.card_top + 1.0,
                18.0,
                24.0,
                9.0,
                9.0,
                9.0,
                9.0,
                theme.ring_shadow,
            )

            # 2. Grommet outer recessed rim
            rim_r = layout.grommet_rim_radius
            canvas.fill_ellipse_linear(
                cx,
                grommet_y,
                rim_r,
                rim_r,
                cx,
                grommet_y - rim_r,
                cx,
                grommet_y + rim_r,
                ((0.0, theme.grommet_rim_top), (1.0, theme.grommet_rim_bottom)),
            )

            # 3. Dark hole interior (radial gradient, center shifted y + 1.5)
            hole_r = layout.grommet_radius
            canvas.fill_ellipse_radial(
                cx,
                grommet_y,
                hole_r,
                hole_r,
                cx,
                grommet_y + 1.5,
                theme.hole_stops,
            )

            # 4. Vertical metallic ring capsule
            ring_left = cx - ring_w * 0.5
            canvas.fill_rounded_rect_linear(
                ring_left,
                ring_top,
                ring_w,
                ring_h,
                ring_radius,
                ring_radius,
                ring_radius,
                ring_radius,
                ring_left,
                ring_top,
                ring_left + ring_w,
                ring_top,
                theme.ring_cyl_stops,
            )

            # Vertical depth overlay
            canvas.fill_rounded_rect_linear(
                ring_left,
                ring_top,
                ring_w,
                ring_h,
                ring_radius,
                ring_radius,
                ring_radius,
                ring_radius,
                ring_left,
                ring_top,
                ring_left,
                ring_bottom,
                theme.ring_depth_stops,
            )

            # Specular highlight line clipped inside capsule
            clip_path = canvas.rounded_rect_path(
                ring_left,
                ring_top,
                ring_w,
                ring_h,
                ring_radius,
                ring_radius,
                ring_radius,
                ring_radius,
            )
            try:
                canvas.set_clip_path(clip_path)
                spec_x = ring_left + ring_w * 0.34
                canvas.draw_line_linear(
                    spec_x,
                    ring_top + 3.5,
                    spec_x,
                    ring_bottom - 4.0,
                    theme.ring_specular_stops,
                    width=1.4,
                    round_cap=True,
                )
                canvas.reset_clip()
            finally:
                gdiplus.GdipDeletePath(clip_path)

            # Outer contour
            canvas.stroke_rounded_rect(
                ring_left,
                ring_top,
                ring_w,
                ring_h,
                ring_radius,
                ring_radius,
                ring_radius,
                ring_radius,
                theme.ring_outline,
                width=0.9,
            )

    def _draw_close_button(
        self,
        canvas: GdipCanvas,
        layout: PopupLayout,
        theme: PopupTheme,
        state: PopupRenderState,
    ) -> None:
        rect = close_rect(layout)
        r = rect.width * 0.5

        if state.close_pressed:
            canvas.fill_ellipse_solid(rect.center_x, rect.center_y, r, r, theme.close_pressed_fill)
            x_color = theme.close_x_pressed
            y_shift = 0.5
        elif state.close_hovered:
            canvas.fill_ellipse_solid(rect.center_x, rect.center_y, r, r, theme.close_hover_fill)
            canvas.stroke_ellipse(rect.center_x, rect.center_y, r - 0.5, r - 0.5, theme.close_hover_border, width=1.0)
            x_color = theme.close_x_hover
            y_shift = 0.0
        else:
            x_color = theme.close_x_normal
            y_shift = 0.0

        inset = layout.close_icon_inset
        x1 = rect.left + inset
        x2 = rect.right - inset
        y1 = rect.top + inset + y_shift
        y2 = rect.bottom - inset + y_shift
        canvas.draw_line(x1, y1, x2, y2, x_color, width=layout.close_stroke_width, round_cap=True)
        canvas.draw_line(x2, y1, x1, y2, x_color, width=layout.close_stroke_width, round_cap=True)

    def _draw_bottom_pill(
        self,
        canvas: GdipCanvas,
        layout: PopupLayout,
        theme: PopupTheme,
        state: PopupRenderState,
    ) -> None:
        rect = pill_rect(layout, pressed=state.pill_pressed)
        r = layout.pill_radius

        # Multi-layer drop shadow underneath
        if state.pill_pressed:
            layers, max_spread, offset_y, base_alpha = 8, 7.0, 3.0, 24.0
        else:
            layers, max_spread, offset_y, base_alpha = 13, 13.0, 7.0, 28.0

        for i in range(layers, 0, -1):
            ratio = i / float(layers)
            alpha = round(((1.0 - ratio) ** 2) * base_alpha)
            if alpha <= 0:
                continue
            spread = max_spread * ratio
            sr = rect.adjusted(-0.75 * spread, -0.35 * spread + offset_y, 0.75 * spread, spread + offset_y)
            s_rad = min(sr.height * 0.5, r + 0.35 * spread)
            canvas.fill_rounded_rect_solid(
                sr.x,
                sr.y,
                sr.width,
                sr.height,
                s_rad,
                s_rad,
                s_rad,
                s_rad,
                argb(alpha, 0, 0, 0),
            )

        # Vertical fill gradient
        if state.pill_pressed:
            fill_stops = theme.pill_pressed_stops
        else:
            t = max(0.0, min(1.0, state.pill_hover_t))
            fill_stops = tuple(
                (pos, lerp_argb(c_norm, c_hov, t))
                for (pos, c_norm), (_, c_hov) in zip(theme.pill_normal_stops, theme.pill_hover_stops)
            )

        canvas.fill_rounded_rect_linear(
            rect.x,
            rect.y,
            rect.width,
            rect.height,
            r,
            r,
            r,
            r,
            rect.x,
            rect.top,
            rect.x,
            rect.bottom,
            fill_stops,
        )

        # Top inner specular rim (1px inset, 1.4px stroke): 0.0 -> 0.45 vertical alpha fade
        rim_alpha = 80 if state.pill_pressed else 145
        rim_rect = rect.adjusted(1.0, 1.0, -1.0, -1.0)
        rim_r = max(1.0, r - 1.0)
        canvas.stroke_rounded_rect_linear(
            rim_rect.x,
            rim_rect.y,
            rim_rect.width,
            rim_rect.height,
            rim_r,
            rim_r,
            rim_r,
            rim_r,
            rim_rect.x,
            rim_rect.top,
            rim_rect.x,
            rim_rect.bottom,
            (
                (0.00, argb(rim_alpha, 255, 255, 255)),
                (0.45, argb(0, 255, 255, 255)),
                (1.00, argb(0, 255, 255, 255)),
            ),
            width=1.4,
        )

        # Outer border
        canvas.stroke_rounded_rect(
            rect.x,
            rect.y,
            rect.width,
            rect.height,
            r,
            r,
            r,
            r,
            theme.pill_border,
            width=1.0,
        )

        # Centered label text (11pt ~= 14.67px SemiBold)
        font_px = self.config.pill_font_size_pt * (96.0 / 72.0)
        canvas.draw_centered_text(
            self.config.pill_label,
            rect.x,
            rect.y - 0.5,
            rect.width,
            rect.height,
            self.config.pill_font_family,
            self.config.pill_font_fallback,
            font_px,
            theme.pill_text_color,
            bold=False,
        )


# ---------------------------------------------------------------------------
# Cute App Icon Renderer (matches the DeskPad popup aesthetic)
# ---------------------------------------------------------------------------
def render_cute_icon_surface(size: int = 256) -> PremultipliedDIBSurface:
    """Render a cute miniature DeskPad mascot icon onto a premultiplied ARGB surface."""
    surface = PremultipliedDIBSurface.create(size, size)
    surface.clear(0x00000000)
    canvas = GdipCanvas(surface.gp_graphics)
    s = size / 256.0

    # Soft drop shadow behind card
    for i in range(6, 0, -1):
        ratio = i / 6.0
        spread = 10.0 * ratio * s
        alpha = round(((1.0 - ratio) ** 2) * 38.0)
        if alpha > 0:
            canvas.fill_rounded_rect_solid(
                24 * s - spread * 0.6,
                38 * s + 6 * s - spread * 0.3,
                208 * s + spread * 1.2,
                196 * s + spread * 1.3,
                40 * s + spread * 0.4,
                40 * s + spread * 0.4,
                40 * s + spread * 0.4,
                40 * s + spread * 0.4,
                argb(alpha, 0, 0, 0),
            )

    # Dark rounded body
    card_x, card_y, card_w, card_h = 26 * s, 40 * s, 204 * s, 190 * s
    rad = 36 * s
    canvas.fill_rounded_rect_linear(
        card_x,
        card_y,
        card_w,
        card_h,
        rad,
        rad,
        rad,
        rad,
        card_x,
        card_y,
        card_x,
        card_y + card_h,
        ((0.0, hex_argb("#171920")), (1.0, hex_argb("#0A0B0E"))),
    )

    # Subtle body rim
    canvas.stroke_rounded_rect(
        card_x + 1.5 * s,
        card_y + 1.5 * s,
        card_w - 3 * s,
        card_h - 3 * s,
        rad - 1.5 * s,
        rad - 1.5 * s,
        rad - 1.5 * s,
        rad - 1.5 * s,
        argb(28, 255, 255, 255),
        width=max(1.0, 2.0 * s),
    )

    # Red glossy header
    header_h = 66 * s
    canvas.fill_rounded_rect_linear(
        card_x,
        card_y,
        card_w,
        header_h,
        rad,
        rad,
        0.0,
        0.0,
        card_x,
        card_y,
        card_x,
        card_y + header_h,
        (
            (0.00, hex_argb("#EE433F")),
            (0.55, hex_argb("#C92320")),
            (1.00, hex_argb("#981412")),
        ),
    )

    # Header top gloss & bottom divider
    canvas.draw_line(
        card_x + 2 * s,
        card_y + header_h,
        card_x + card_w - 2 * s,
        card_y + header_h,
        argb(170, 0, 0, 0),
        width=max(1.0, 3.0 * s),
    )

    # Two chunky silver binding rings
    for cx in (82 * s, 174 * s):
        grommet_y = 66 * s
        # Shadow
        canvas.fill_rounded_rect_solid(
            cx - 14 * s,
            card_y + 2 * s,
            28 * s,
            34 * s,
            13 * s,
            13 * s,
            13 * s,
            13 * s,
            argb(70, 0, 0, 0),
        )
        # Hole
        canvas.fill_ellipse_solid(cx, grommet_y, 16 * s, 16 * s, hex_argb("#140406"))
        # Ring capsule
        rw, rtop, rbot = 22 * s, 14 * s, 69 * s
        rx = cx - rw * 0.5
        rr = rw * 0.5
        canvas.fill_rounded_rect_linear(
            rx,
            rtop,
            rw,
            rbot - rtop,
            rr,
            rr,
            rr,
            rr,
            rx,
            rtop,
            rx + rw,
            rtop,
            (
                (0.00, hex_argb("#575D66")),
                (0.20, hex_argb("#C7CFD8")),
                (0.38, hex_argb("#F7FAFC")),
                (0.60, hex_argb("#9AA2AC")),
                (1.00, hex_argb("#3E434B")),
            ),
        )
        canvas.stroke_rounded_rect(
            rx,
            rtop,
            rw,
            rbot - rtop,
            rr,
            rr,
            rr,
            rr,
            argb(160, 18, 20, 24),
            width=max(0.8, 2.0 * s),
        )

    # Cute kawaii face inside dark body
    eye_y = 148 * s
    for ex in (92 * s, 164 * s):
        canvas.fill_ellipse_solid(ex, eye_y, 11 * s, 12.5 * s, hex_argb("#FFF7DB"))
        if size >= 32:
            canvas.fill_ellipse_solid(ex - 3.2 * s, eye_y - 3.8 * s, 3.8 * s, 3.8 * s, hex_argb("#FFFFFF"))

    # Rosy cheeks
    if size >= 24:
        for cx_cheek in (70 * s, 186 * s):
            canvas.fill_ellipse_solid(cx_cheek, 165 * s, 11 * s, 6.5 * s, argb(115, 255, 102, 120))

    # Cute gentle smile arc
    smile_path = ctypes.c_void_p()
    try:
        gdiplus.GdipCreatePath(1, ctypes.byref(smile_path))
        gdiplus.GdipStartPathFigure(smile_path)
        gdiplus.GdipAddPathArc(smile_path, 112 * s, 148 * s, 32 * s, 22 * s, 15.0, 150.0)
        canvas.stroke_path(smile_path, hex_argb("#FFF2C2"), width=max(1.2, 5.0 * s), round_cap=True)
    finally:
        if smile_path:
            gdiplus.GdipDeletePath(smile_path)

    # Overlapping bottom golden yellow pill
    px, py, pw, ph = 64 * s, 198 * s, 128 * s, 44 * s
    pr = ph * 0.5
    canvas.fill_rounded_rect_solid(
        px,
        py + 4 * s,
        pw,
        ph,
        pr,
        pr,
        pr,
        pr,
        argb(70, 0, 0, 0),
    )
    canvas.fill_rounded_rect_linear(
        px,
        py,
        pw,
        ph,
        pr,
        pr,
        pr,
        pr,
        px,
        py,
        px,
        py + ph,
        (
            (0.00, hex_argb("#FFE55C")),
            (0.50, hex_argb("#FFC20E")),
            (1.00, hex_argb("#F29200")),
        ),
    )
    canvas.stroke_rounded_rect(
        px,
        py,
        pw,
        ph,
        pr,
        pr,
        pr,
        pr,
        argb(140, 130, 78, 0),
        width=max(0.8, 2.2 * s),
    )

    return surface


def write_ico_file(output_path: str, sizes: tuple[int, ...] = (16, 24, 32, 48, 64, 128, 256)) -> None:
    """Render and pack a multi-resolution PNG-encoded Windows .ico file."""
    import os
    import tempfile

    png_frames: list[tuple[int, bytes]] = []
    with tempfile.TemporaryDirectory() as tmpdir:
        for sz in sizes:
            surf = render_cute_icon_surface(sz)
            try:
                png_path = os.path.join(tmpdir, f"icon_{sz}.png")
                surf.save_png(png_path)
                with open(png_path, "rb") as f:
                    png_frames.append((sz, f.read()))
            finally:
                surf.dispose()

    # ICONDIR header: reserved=0, type=1 (icon), count=len(frames)
    header = struct.pack("<HHH", 0, 1, len(png_frames))
    offset = 6 + 16 * len(png_frames)
    entries = bytearray()
    payload = bytearray()

    for sz, png_bytes in png_frames:
        w_byte = 0 if sz >= 256 else sz
        h_byte = 0 if sz >= 256 else sz
        entries.extend(
            struct.pack(
                "<BBBBHHII",
                w_byte,
                h_byte,
                0,  # color count
                0,  # reserved
                1,  # planes
                32,  # bpp
                len(png_bytes),
                offset,
            )
        )
        payload.extend(png_bytes)
        offset += len(png_bytes)

    with open(output_path, "wb") as f:
        f.write(header)
        f.write(entries)
        f.write(payload)
