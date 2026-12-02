"""Anti-aliased GDI+ premultiplied ARGB renderer for the popup and cute app icon."""

from __future__ import annotations

import ctypes
import datetime
import math
import os
import pkgutil
import struct
from dataclasses import dataclass, field
from typing import Callable, Protocol

from .calendar_model import (
    DAY_LABELS,
    MONTH_NAMES,
    WEEKDAY_NAMES,
    GlitterParticle,
    cached_month_grid,
    find_day_cell,
    glitter_envelope,
    local_today,
)
from .config import PopupConfig, PopupLayout, PopupTheme, argb, hex_argb, lerp_argb
from .geometry import (
    RectF,
    body_rect,
    card_rect,
    close_rect,
    content_rect,
    day_pill_rect,
    header_rect,
    month_label_rect,
    next_month_rect,
    pill_rect,
    prev_month_rect,
    watermark_rect,
    weekday_cell_rect,
    year_label_rect,
)
from .win32 import (
    REAL,
    GdipCanvas,
    GdipLoadedImage,
    MatrixOrderPrepend,
    PremultipliedDIBSurface,
    StringAlignmentCenter,
    StringAlignmentFar,
    check_gp,
    current_gdiplus_session_gen,
    gdiplus,
    is_gdiplus_active,
)


def _with_alpha(color: int, alpha: int) -> int:
    """Return color with its alpha channel replaced by alpha clamped to [0, 255]."""
    a = max(0, min(255, alpha))
    return (a << 24) | (color & 0x00FFFFFF)


def load_logo_png_bytes() -> bytes | None:
    """Load the bundled pygui.png logo bytes from package resources or assets/."""
    try:
        data = pkgutil.get_data("pygui", "assets/pygui.png")
        if data:
            return data
    except OSError:
        pass

    fallback_path = os.path.join(
        os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))),
        "assets",
        "pygui.png",
    )
    if os.path.isfile(fallback_path):
        with open(fallback_path, "rb") as f:
            return f.read()
    return None


@dataclass(slots=True)
class PopupRenderState:
    """Interactive visual state passed to the renderer on every paint."""

    close_hovered: bool = False
    close_pressed: bool = False
    pill_hovered: bool = False
    pill_pressed: bool = False
    pill_hover_t: float = 0.0  # Animated [0.0, 1.0] transition for pill hover

    # Header navigation buttons
    prev_hovered: bool = False
    prev_pressed: bool = False
    next_hovered: bool = False
    next_pressed: bool = False

    # Calendar state
    display_year: int = field(default_factory=lambda: local_today().year)
    display_month: int = field(default_factory=lambda: local_today().month)
    today_date: datetime.date = field(default_factory=local_today)
    selected_date: datetime.date | None = field(default_factory=local_today)
    hovered_day: int | None = None

    # Today glitter animation state
    glitter_active: bool = False
    glitter_elapsed_s: float = 0.0
    glitter_duration_s: float = 1.8
    glitter_particles: tuple[GlitterParticle, ...] = ()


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
    """Renders the layered popup surface in exact back-to-front visual order with layer caching."""

    def __init__(
        self,
        config: PopupConfig,
        content_delegate: PopupContentDelegate | None = None,
        paint_content_fn: ContentPainter | None = None,
    ) -> None:
        self.config = config
        self.content_delegate = content_delegate
        self.paint_content_fn = paint_content_fn
        self._logo_image: GdipLoadedImage | None = None
        self._logo_loaded: bool = False

        # Offscreen layer caches (invalidated automatically on DPI, session, or state changes).
        self._base_cache: PremultipliedDIBSurface | None = None
        self._base_key: tuple[object, ...] | None = None
        self._base_version: int = 0

        self._back_cache: PremultipliedDIBSurface | None = None
        self._back_key: tuple[object, ...] | None = None

        self._top_chrome_cache: PremultipliedDIBSurface | None = None
        self._top_chrome_key: tuple[object, ...] | None = None

        self._pill_shadow_cache: PremultipliedDIBSurface | None = None
        self._pill_shadow_key: tuple[object, ...] | None = None
        self._pill_shadow_version: int = 0

        self._pill_cache: PremultipliedDIBSurface | None = None
        self._pill_key: tuple[object, ...] | None = None
        self._pill_origin: tuple[int, int] = (0, 0)

        self._glitter_glow_cache: PremultipliedDIBSurface | None = None
        self._glitter_glow_key: tuple[object, ...] | None = None

    @property
    def uses_custom_content(self) -> bool:
        return self.content_delegate is not None or self.paint_content_fn is not None

    @staticmethod
    def _dispose_surface(surface: PremultipliedDIBSurface | None) -> None:
        if surface is not None:
            surface.dispose()

    def dispose(self) -> None:
        """Release cached GDI+ and offscreen DIB resources."""
        self._dispose_surface(self._base_cache)
        self._base_cache = None
        self._base_key = None

        self._dispose_surface(self._back_cache)
        self._back_cache = None
        self._back_key = None

        self._dispose_surface(self._top_chrome_cache)
        self._top_chrome_cache = None
        self._top_chrome_key = None

        self._dispose_surface(self._pill_shadow_cache)
        self._pill_shadow_cache = None
        self._pill_shadow_key = None

        self._dispose_surface(self._pill_cache)
        self._pill_cache = None
        self._pill_key = None

        self._dispose_surface(self._glitter_glow_cache)
        self._glitter_glow_cache = None
        self._glitter_glow_key = None

        if self._logo_image is not None:
            self._logo_image.dispose()
            self._logo_image = None
        self._logo_loaded = False

    def _ensure_logo_image(self) -> GdipLoadedImage | None:
        session_gen = current_gdiplus_session_gen()
        if self._logo_image is not None and (not is_gdiplus_active() or self._logo_image.session_gen != session_gen):
            self._logo_image.dispose()
            self._logo_image = None
            self._logo_loaded = False
        if not self._logo_loaded:
            self._logo_loaded = True
            data = load_logo_png_bytes()
            if data:
                self._logo_image = GdipLoadedImage.from_bytes(data)
        return self._logo_image

    @staticmethod
    def _reuse_or_create_surface(
        current: PremultipliedDIBSurface | None,
        width: int,
        height: int,
        session_gen: int,
    ) -> PremultipliedDIBSurface:
        if (
            current is not None
            and current.width == width
            and current.height == height
            and current.session_gen == session_gen
            and is_gdiplus_active()
        ):
            return current
        if current is not None:
            current.dispose()
        return PremultipliedDIBSurface.create(width, height)

    @staticmethod
    def _apply_world_transform(
        gp_graphics: ctypes.c_void_p,
        scale: float,
        offset_x: int = 0,
        offset_y: int = 0,
    ) -> bool:
        transformed = False
        if offset_x != 0 or offset_y != 0:
            check_gp(
                gdiplus.GdipTranslateWorldTransform(
                    gp_graphics,
                    REAL(-offset_x),
                    REAL(-offset_y),
                    MatrixOrderPrepend,
                ),
                "GdipTranslateWorldTransform",
            )
            transformed = True
        if abs(scale - 1.0) > 1e-6:
            check_gp(
                gdiplus.GdipScaleWorldTransform(
                    gp_graphics,
                    REAL(scale),
                    REAL(scale),
                    MatrixOrderPrepend,
                ),
                "GdipScaleWorldTransform",
            )
            transformed = True
        return transformed

    def _ensure_base_cache(
        self,
        phys_w: int,
        phys_h: int,
        scale: float,
        session_gen: int,
    ) -> PremultipliedDIBSurface:
        layout = self.config.layout
        theme = self.config.theme
        key = (
            phys_w,
            phys_h,
            scale,
            self.uses_custom_content,
            self.config.watermark_alpha,
            id(layout),
            id(theme),
            session_gen,
        )
        if self._base_cache is not None and self._base_key == key and self._base_cache.session_gen == session_gen:
            return self._base_cache

        cache = self._reuse_or_create_surface(self._base_cache, phys_w, phys_h, session_gen)
        self._base_cache = cache
        cache.clear(0x00000000)
        canvas = GdipCanvas(cache.gp_graphics)
        transformed = self._apply_world_transform(cache.gp_graphics, scale)
        try:
            self._draw_card_drop_shadow(canvas, layout)
            self._draw_dark_body(canvas, layout, theme)
            if not self.uses_custom_content:
                self._draw_watermark_logo(canvas, layout)
                self._draw_weekday_header_and_divider(canvas, layout, theme)
        finally:
            if transformed:
                gdiplus.GdipResetWorldTransform(cache.gp_graphics)
        cache.flush()
        self._base_key = key
        self._base_version += 1
        return cache

    def _ensure_back_cache(
        self,
        phys_w: int,
        phys_h: int,
        scale: float,
        state: PopupRenderState,
        session_gen: int,
    ) -> PremultipliedDIBSurface:
        base = self._ensure_base_cache(phys_w, phys_h, scale, session_gen)
        key = (
            self._base_version,
            state.display_year,
            state.display_month,
            state.today_date,
            state.selected_date,
            state.hovered_day,
            state.glitter_active,
        )
        if self._back_cache is not None and self._back_key == key and self._back_cache.session_gen == session_gen:
            return self._back_cache

        cache = self._reuse_or_create_surface(self._back_cache, phys_w, phys_h, session_gen)
        self._back_cache = cache
        cache.copy_from(base)
        canvas = GdipCanvas(cache.gp_graphics)
        transformed = self._apply_world_transform(cache.gp_graphics, scale)
        try:
            self._draw_calendar_days(canvas, self.config.layout, self.config.theme, state)
        finally:
            if transformed:
                gdiplus.GdipResetWorldTransform(cache.gp_graphics)
        cache.flush()
        self._back_key = key
        return cache

    def _ensure_top_chrome_cache(
        self,
        phys_w: int,
        phys_h: int,
        scale: float,
        state: PopupRenderState,
        session_gen: int,
    ) -> PremultipliedDIBSurface:
        layout = self.config.layout
        theme = self.config.theme
        top_logical_bottom = max(
            layout.header_bottom,
            layout.card_top + layout.ring_penetrate + layout.grommet_rim_radius,
            layout.month_label_y + layout.month_label_height,
            layout.year_label_y + layout.year_label_height,
            layout.close_top + layout.close_size,
        ) + 4.0
        top_phys_h = max(1, min(phys_h, math.ceil(top_logical_bottom * scale)))

        use_cal = not self.uses_custom_content
        key = (
            phys_w,
            top_phys_h,
            scale,
            use_cal,
            state.display_year if use_cal else 0,
            state.display_month if use_cal else 0,
            state.prev_hovered,
            state.prev_pressed,
            state.next_hovered,
            state.next_pressed,
            state.close_hovered,
            state.close_pressed,
            id(layout),
            id(theme),
            session_gen,
        )
        if (
            self._top_chrome_cache is not None
            and self._top_chrome_key == key
            and self._top_chrome_cache.session_gen == session_gen
        ):
            return self._top_chrome_cache

        cache = self._reuse_or_create_surface(self._top_chrome_cache, phys_w, top_phys_h, session_gen)
        self._top_chrome_cache = cache
        cache.clear(0x00000000)
        canvas = GdipCanvas(cache.gp_graphics)
        transformed = self._apply_world_transform(cache.gp_graphics, scale)
        try:
            self._draw_red_header(canvas, layout, theme)
            self._draw_binding_rings(canvas, layout, theme)
            if use_cal:
                self._draw_header_calendar_bar(canvas, layout, theme, state)
            self._draw_close_button(canvas, layout, theme, state)
        finally:
            if transformed:
                gdiplus.GdipResetWorldTransform(cache.gp_graphics)
        cache.flush()
        self._top_chrome_key = key
        return cache

    def _ensure_pill_cache(
        self,
        phys_w: int,
        phys_h: int,
        scale: float,
        state: PopupRenderState,
        session_gen: int,
    ) -> tuple[PremultipliedDIBSurface, int, int]:
        layout = self.config.layout
        theme = self.config.theme

        lx1 = max(0.0, layout.pill_left - 14.0)
        ly1 = max(0.0, layout.pill_top - 4.0)
        lx2 = min(float(layout.window_width), layout.pill_left + layout.pill_width + 14.0)
        ly2 = min(float(layout.window_height), layout.pill_top + layout.pill_height + layout.pill_press_offset_y + 24.0)

        px1 = max(0, min(phys_w - 1, math.floor(lx1 * scale)))
        py1 = max(0, min(phys_h - 1, math.floor(ly1 * scale)))
        px2 = min(phys_w, max(px1 + 1, math.ceil(lx2 * scale)))
        py2 = min(phys_h, max(py1 + 1, math.ceil(ly2 * scale)))
        pw = px2 - px1
        ph = py2 - py1

        shadow_key = (px1, py1, pw, ph, scale, state.pill_pressed, id(layout), session_gen)
        if (
            self._pill_shadow_cache is None
            or self._pill_shadow_key != shadow_key
            or self._pill_shadow_cache.session_gen != session_gen
        ):
            scache = self._reuse_or_create_surface(self._pill_shadow_cache, pw, ph, session_gen)
            self._pill_shadow_cache = scache
            scache.clear(0x00000000)
            scanvas = GdipCanvas(scache.gp_graphics)
            transformed = self._apply_world_transform(scache.gp_graphics, scale, px1, py1)
            try:
                self._draw_bottom_pill_shadow(scanvas, layout, state)
            finally:
                if transformed:
                    gdiplus.GdipResetWorldTransform(scache.gp_graphics)
            scache.flush()
            self._pill_shadow_key = shadow_key
            self._pill_shadow_version += 1

        hover_q = round(max(0.0, min(1.0, state.pill_hover_t)), 4)
        pill_key = (
            self._pill_shadow_version,
            state.pill_pressed,
            hover_q,
            self.config.pill_label,
            self.config.pill_font_family,
            self.config.pill_font_fallback,
            self.config.pill_font_size_pt,
            id(theme),
        )
        if (
            self._pill_cache is not None
            and self._pill_key == pill_key
            and self._pill_cache.session_gen == session_gen
        ):
            return self._pill_cache, self._pill_origin[0], self._pill_origin[1]

        pcache = self._reuse_or_create_surface(self._pill_cache, pw, ph, session_gen)
        self._pill_cache = pcache
        pcache.copy_from(self._pill_shadow_cache)
        pcanvas = GdipCanvas(pcache.gp_graphics)
        transformed = self._apply_world_transform(pcache.gp_graphics, scale, px1, py1)
        try:
            self._draw_bottom_pill_body(pcanvas, layout, theme, state)
        finally:
            if transformed:
                gdiplus.GdipResetWorldTransform(pcache.gp_graphics)
        pcache.flush()
        self._pill_key = pill_key
        self._pill_origin = (px1, py1)
        return pcache, px1, py1

    def render(self, surface: PremultipliedDIBSurface, state: PopupRenderState, scale: float = 1.0) -> None:
        """Clear surface to alpha=0 and paint all anti-aliased layers at the given DPI scale."""
        if scale <= 0.0:
            raise ValueError(f"scale must be positive, got {scale!r}")

        phys_w = surface.width
        phys_h = surface.height
        session_gen = current_gdiplus_session_gen()
        layout = self.config.layout
        theme = self.config.theme

        if self.uses_custom_content:
            base = self._ensure_base_cache(phys_w, phys_h, scale, session_gen)
            surface.copy_from(base)
            canvas = GdipCanvas(surface.gp_graphics)
            transformed = self._apply_world_transform(surface.gp_graphics, scale)
            try:
                self._draw_content_hook(canvas, layout, state)
            finally:
                if transformed:
                    gdiplus.GdipResetWorldTransform(surface.gp_graphics)
            surface.flush()
        else:
            back = self._ensure_back_cache(phys_w, phys_h, scale, state, session_gen)
            surface.copy_from(back)
            if state.glitter_active:
                canvas = GdipCanvas(surface.gp_graphics)
                transformed = self._apply_world_transform(surface.gp_graphics, scale)
                try:
                    self._draw_glitter_overlay(canvas, layout, theme, state, scale, session_gen)
                finally:
                    if transformed:
                        gdiplus.GdipResetWorldTransform(surface.gp_graphics)
                surface.flush()

        top_chrome = self._ensure_top_chrome_cache(phys_w, phys_h, scale, state, session_gen)
        top_chrome.composite_over(surface, 0, 0)

        pill_cache, pill_x, pill_y = self._ensure_pill_cache(phys_w, phys_h, scale, state, session_gen)
        pill_cache.composite_over(surface, pill_x, pill_y)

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

    def _draw_watermark_logo(self, canvas: GdipCanvas, layout: PopupLayout) -> None:
        logo = self._ensure_logo_image()
        if logo is None:
            return
        wrect = watermark_rect(layout)
        canvas.draw_image_alpha(logo, wrect.x, wrect.y, wrect.width, wrect.height, alpha=self.config.watermark_alpha)

    def _draw_weekday_header_and_divider(
        self,
        canvas: GdipCanvas,
        layout: PopupLayout,
        theme: PopupTheme,
    ) -> None:
        # Weekday header row (SUN..SAT)
        for col, label in enumerate(WEEKDAY_NAMES):
            wrect = weekday_cell_rect(col, layout)
            color = theme.weekday_sun_color if col == 0 else theme.weekday_color
            canvas.draw_text(
                label,
                wrect.x,
                wrect.y,
                wrect.width,
                wrect.height,
                "Segoe UI",
                "Arial",
                11.5,
                color,
                bold=True,
                align=StringAlignmentCenter,
            )

        # Subtle separator line between weekday header and day cells
        canvas.draw_line(
            layout.content_x + 8.0,
            layout.grid_divider_y,
            layout.content_x + layout.content_width - 8.0,
            layout.grid_divider_y,
            theme.grid_divider_color,
            width=1.0,
        )

    def _draw_calendar_grid(
        self,
        canvas: GdipCanvas,
        layout: PopupLayout,
        theme: PopupTheme,
        state: PopupRenderState,
    ) -> None:
        self._draw_weekday_header_and_divider(canvas, layout, theme)
        self._draw_calendar_days(canvas, layout, theme, state)

    def _draw_calendar_days(
        self,
        canvas: GdipCanvas,
        layout: PopupLayout,
        theme: PopupTheme,
        state: PopupRenderState,
    ) -> None:
        # 6x7 Day grid
        is_current_month = (
            state.display_year == state.today_date.year and state.display_month == state.today_date.month
        )
        r = layout.day_pill_radius
        sel = state.selected_date
        sel_in_view = (
            sel is not None
            and sel.year == state.display_year
            and sel.month == state.display_month
        )
        sel_day = sel.day if sel_in_view and sel is not None else -1
        today_day = state.today_date.day if is_current_month else -1

        for cell in cached_month_grid(state.display_year, state.display_month):
            if cell.day is None:
                continue

            pill = day_pill_rect(cell.row, cell.col, layout)
            is_today = cell.day == today_day
            is_selected = cell.day == sel_day
            is_hovered = state.hovered_day == cell.day

            if is_today and is_selected:
                ring = theme.glitter_gold if state.glitter_active else theme.today_ring_color
                canvas.fill_rounded_rect_solid(
                    pill.x, pill.y, pill.width, pill.height, r, r, r, r, theme.today_focus_fill
                )
                canvas.stroke_rounded_rect(pill.x, pill.y, pill.width, pill.height, r, r, r, r, ring, width=1.8)
            elif is_today:
                canvas.fill_rounded_rect_solid(
                    pill.x, pill.y, pill.width, pill.height, r, r, r, r, theme.today_fill_color
                )
                canvas.stroke_rounded_rect(
                    pill.x, pill.y, pill.width, pill.height, r, r, r, r, theme.today_ring_color, width=1.5
                )
            elif is_selected:
                canvas.fill_rounded_rect_solid(
                    pill.x, pill.y, pill.width, pill.height, r, r, r, r, theme.day_selected_fill
                )
                canvas.stroke_rounded_rect(
                    pill.x, pill.y, pill.width, pill.height, r, r, r, r, theme.day_selected_border, width=1.4
                )
            elif is_hovered:
                canvas.fill_rounded_rect_solid(
                    pill.x, pill.y, pill.width, pill.height, r, r, r, r, theme.day_hover_fill
                )
                canvas.stroke_rounded_rect(
                    pill.x, pill.y, pill.width, pill.height, r, r, r, r, theme.day_hover_border, width=1.0
                )

            if is_today:
                text_color = theme.today_focus_text_color if is_selected else theme.today_text_color
                is_bold = True
            elif cell.col == 0:
                text_color = theme.day_sunday_color
                is_bold = is_selected
            else:
                text_color = theme.day_regular_color
                is_bold = is_selected

            canvas.draw_text(
                DAY_LABELS[cell.day],
                pill.x,
                pill.y - 0.5,
                pill.width,
                pill.height,
                "Segoe UI",
                "Arial",
                15.5,
                text_color,
                bold=is_bold,
                align=StringAlignmentCenter,
            )

    def _ensure_glitter_glow_cache(
        self,
        scale: float,
        theme: PopupTheme,
        session_gen: int,
    ) -> PremultipliedDIBSurface:
        sprite_size = max(32, math.ceil(128 * scale))
        key = (sprite_size, scale, theme.glitter_cream, theme.glitter_gold, theme.glitter_amber, session_gen)
        if (
            self._glitter_glow_cache is not None
            and self._glitter_glow_key == key
            and self._glitter_glow_cache.session_gen == session_gen
        ):
            return self._glitter_glow_cache

        cache = self._reuse_or_create_surface(self._glitter_glow_cache, sprite_size, sprite_size, session_gen)
        self._glitter_glow_cache = cache
        cache.clear(0x00000000)
        gcanvas = GdipCanvas(cache.gp_graphics)
        transformed = self._apply_world_transform(cache.gp_graphics, scale)
        try:
            gcanvas.fill_ellipse_radial(
                64.0,
                64.0,
                62.0,
                62.0,
                64.0,
                64.0,
                (
                    (0.00, _with_alpha(theme.glitter_cream, 105)),
                    (0.35, _with_alpha(theme.glitter_gold, 60)),
                    (0.72, _with_alpha(theme.glitter_amber, 18)),
                    (1.00, _with_alpha(theme.glitter_amber, 0)),
                ),
            )
        finally:
            if transformed:
                gdiplus.GdipResetWorldTransform(cache.gp_graphics)
        cache.flush()
        self._glitter_glow_key = key
        return cache

    def _draw_glitter_overlay(
        self,
        canvas: GdipCanvas,
        layout: PopupLayout,
        theme: PopupTheme,
        state: PopupRenderState,
        scale: float = 1.0,
        session_gen: int = 0,
    ) -> None:
        if not state.glitter_active:
            return
        env = glitter_envelope(state.glitter_elapsed_s, state.glitter_duration_s)
        if env <= 0.0:
            return
        if state.display_year != state.today_date.year or state.display_month != state.today_date.month:
            return

        pos = find_day_cell(state.today_date.year, state.today_date.month, state.today_date.day)
        if pos is None:
            return

        row, col = pos
        pill = day_pill_rect(row, col, layout)
        cx, cy = pill.center_x, pill.center_y
        p = state.glitter_elapsed_s / state.glitter_duration_s

        b_rect = body_rect(layout)
        card_r = layout.card_corner_radius
        body_clip = canvas.rounded_rect_path(
            b_rect.x, b_rect.y, b_rect.width, b_rect.height, 0.0, 0.0, card_r, card_r
        )
        try:
            canvas.set_clip_path(body_clip)

            # 1. Soft pulsing amber radial burst glow centered on today's cell (pre-baked sprite)
            pulse = 0.72 + 0.28 * math.sin(state.glitter_elapsed_s * 9.0)
            glow_r = 44.0 + 10.0 * math.sin(p * math.pi * 0.5)
            glow_alpha = max(0.0, min(1.0, env * pulse))
            if glow_alpha > 0.005:
                glow_sprite = self._ensure_glitter_glow_cache(scale, theme, session_gen or current_gdiplus_session_gen())
                half_draw = glow_r * (64.0 / 62.0)
                canvas.draw_surface_alpha(
                    glow_sprite,
                    cx - half_draw,
                    cy - half_draw,
                    half_draw * 2.0,
                    half_draw * 2.0,
                    glow_alpha,
                )

            # 2. Subtle golden shimmer sweep clipped inside today's pill
            sweep_p = min(1.0, p / 0.72)
            if sweep_p < 1.0:
                sweep_x = pill.left - 24.0 + (pill.width + 48.0) * sweep_p
                shimmer_a = round(140 * env * (1.0 - 0.35 * sweep_p))
                pill_clip = canvas.rounded_rect_path(
                    pill.x,
                    pill.y,
                    pill.width,
                    pill.height,
                    layout.day_pill_radius,
                    layout.day_pill_radius,
                    layout.day_pill_radius,
                    layout.day_pill_radius,
                )
                try:
                    canvas.set_clip_path(pill_clip)
                    canvas.fill_rounded_rect_linear(
                        pill.x,
                        pill.y,
                        pill.width,
                        pill.height,
                        layout.day_pill_radius,
                        layout.day_pill_radius,
                        layout.day_pill_radius,
                        layout.day_pill_radius,
                        sweep_x - 16.0,
                        pill.top,
                        sweep_x + 16.0,
                        pill.bottom,
                        (
                            (0.00, _with_alpha(theme.glitter_gold, 0)),
                            (0.50, _with_alpha(theme.glitter_cream, shimmer_a)),
                            (1.00, _with_alpha(theme.glitter_gold, 0)),
                        ),
                    )
                    canvas.set_clip_path(body_clip)
                finally:
                    gdiplus.GdipDeletePath(pill_clip)

            # 3. Pulsing outer focus halo ring around today's pill
            halo_a = round(215 * env * (0.65 + 0.35 * math.sin(state.glitter_elapsed_s * 12.0)))
            halo_r = layout.day_pill_radius + 1.5
            canvas.stroke_rounded_rect(
                pill.x - 1.5,
                pill.y - 1.5,
                pill.width + 3.0,
                pill.height + 3.0,
                halo_r,
                halo_r,
                halo_r,
                halo_r,
                _with_alpha(theme.glitter_cream, halo_a),
                width=1.6,
            )

            # Re-draw crisp today numeral above glow/shimmer before placing star sparkles
            canvas.draw_text(
                DAY_LABELS[state.today_date.day],
                pill.x,
                pill.y - 0.5,
                pill.width,
                pill.height,
                "Segoe UI",
                "Arial",
                15.5,
                theme.today_focus_text_color,
                bold=True,
                align=StringAlignmentCenter,
            )

            # 4. Twinkling 4-point star sparkles (glow dots first in base space, then cached unit stars)
            star_draws: list[tuple[float, float, float, float, int]] = []
            for pt in state.glitter_particles:
                dist = pt.r0 + pt.speed * state.glitter_elapsed_s
                sx = cx + math.cos(pt.angle) * dist
                sy = cy + math.sin(pt.angle) * dist + pt.vy * state.glitter_elapsed_s
                twinkle = 0.25 + 0.75 * (0.5 + 0.5 * math.sin(state.glitter_elapsed_s * pt.freq + pt.phase))
                alpha = round(255 * env * twinkle)
                if alpha <= 2:
                    continue
                outer_r = pt.size * (0.7 + 0.35 * twinkle)
                rot = pt.rot_speed * state.glitter_elapsed_s
                canvas.fill_ellipse_solid(
                    sx,
                    sy,
                    outer_r * 0.45,
                    outer_r * 0.45,
                    _with_alpha(theme.glitter_gold, round(alpha * 0.28)),
                )
                star_draws.append((sx, sy, outer_r, rot, _with_alpha(pt.color, alpha)))

            if star_draws:
                for sx, sy, outer_r, rot, col in star_draws:
                    canvas.fill_unit_star_4pt(sx, sy, outer_r, 0.24, rot, col, base_scale=scale)
                gdiplus.GdipResetWorldTransform(canvas.g)
                self._apply_world_transform(canvas.g, scale)

            canvas.reset_clip()
        finally:
            gdiplus.GdipDeletePath(body_clip)

    def _draw_nav_button(
        self,
        canvas: GdipCanvas,
        rect: RectF,
        direction: int,
        hovered: bool,
        pressed: bool,
        theme: PopupTheme,
    ) -> None:
        r = rect.width * 0.5
        if pressed:
            canvas.fill_ellipse_solid(rect.center_x, rect.center_y, r, r, theme.nav_pressed_fill)
            arrow_color = theme.nav_arrow_pressed
            y_shift = 0.5
        elif hovered:
            canvas.fill_ellipse_solid(rect.center_x, rect.center_y, r, r, theme.nav_hover_fill)
            canvas.stroke_ellipse(rect.center_x, rect.center_y, r - 0.5, r - 0.5, theme.nav_hover_border, width=1.0)
            arrow_color = theme.nav_arrow_hover
            y_shift = 0.0
        else:
            arrow_color = theme.nav_arrow_normal
            y_shift = 0.0

        cx = rect.center_x
        cy = rect.center_y + y_shift
        dx = 2.8 * direction  # direction == -1 for '<', +1 for '>'
        pts = (
            (cx - dx, cy - 5.2),
            (cx + dx, cy),
            (cx - dx, cy + 5.2),
        )
        canvas.draw_polyline(pts, arrow_color, width=2.0, round_cap=True)

    def _draw_header_calendar_bar(
        self,
        canvas: GdipCanvas,
        layout: PopupLayout,
        theme: PopupTheme,
        state: PopupRenderState,
    ) -> None:
        # Left side: < MONTH >
        self._draw_nav_button(
            canvas,
            prev_month_rect(layout),
            direction=-1,
            hovered=state.prev_hovered,
            pressed=state.prev_pressed,
            theme=theme,
        )
        self._draw_nav_button(
            canvas,
            next_month_rect(layout),
            direction=1,
            hovered=state.next_hovered,
            pressed=state.next_pressed,
            theme=theme,
        )

        m_rect = month_label_rect(layout)
        month_text = MONTH_NAMES[state.display_month - 1]
        canvas.draw_text(
            month_text,
            m_rect.x,
            m_rect.y + 1.0,
            m_rect.width,
            m_rect.height,
            "Segoe UI",
            "Arial",
            16.5,
            theme.header_text_shadow,
            bold=True,
            align=StringAlignmentCenter,
        )
        canvas.draw_text(
            month_text,
            m_rect.x,
            m_rect.y,
            m_rect.width,
            m_rect.height,
            "Segoe UI",
            "Arial",
            16.5,
            theme.header_text_color,
            bold=True,
            align=StringAlignmentCenter,
        )

        # Right side (to the left of close button): bold 4-digit year
        y_rect = year_label_rect(layout)
        year_text = f"{state.display_year:04d}"
        canvas.draw_text(
            year_text,
            y_rect.x,
            y_rect.y + 1.0,
            y_rect.width,
            y_rect.height,
            "Segoe UI",
            "Arial",
            21.0,
            theme.header_text_shadow,
            bold=True,
            align=StringAlignmentFar,
        )
        canvas.draw_text(
            year_text,
            y_rect.x,
            y_rect.y,
            y_rect.width,
            y_rect.height,
            "Segoe UI",
            "Arial",
            21.0,
            theme.header_text_color,
            bold=True,
            align=StringAlignmentFar,
        )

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

    def _draw_bottom_pill_shadow(
        self,
        canvas: GdipCanvas,
        layout: PopupLayout,
        state: PopupRenderState,
    ) -> None:
        rect = pill_rect(layout, pressed=state.pill_pressed)
        r = layout.pill_radius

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

    def _draw_bottom_pill_body(
        self,
        canvas: GdipCanvas,
        layout: PopupLayout,
        theme: PopupTheme,
        state: PopupRenderState,
    ) -> None:
        rect = pill_rect(layout, pressed=state.pill_pressed)
        r = layout.pill_radius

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

    def _draw_bottom_pill(
        self,
        canvas: GdipCanvas,
        layout: PopupLayout,
        theme: PopupTheme,
        state: PopupRenderState,
    ) -> None:
        self._draw_bottom_pill_shadow(canvas, layout, state)
        self._draw_bottom_pill_body(canvas, layout, theme, state)


# ---------------------------------------------------------------------------
# Cute App Icon Renderer (matches the PyGUI popup aesthetic)
# ---------------------------------------------------------------------------
def render_cute_icon_surface(size: int = 256) -> PremultipliedDIBSurface:
    """Render a cute miniature PyGUI mascot icon onto a premultiplied ARGB surface."""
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
