"""Configuration, exact layout metrics, and color palettes for the popup window."""

from __future__ import annotations

from dataclasses import dataclass, field


def argb(a: int, r: int, g: int, b: int) -> int:
    """Pack 8-bit A, R, G, B channels into a 32-bit GDI+ ARGB integer."""
    return ((a & 0xFF) << 24) | ((r & 0xFF) << 16) | ((g & 0xFF) << 8) | (b & 0xFF)


def hex_argb(hex_color: str, alpha: int = 255) -> int:
    """Convert '#RRGGBB' (or '#AARRGGBB') into a 32-bit GDI+ ARGB integer."""
    s = hex_color.lstrip("#")
    if len(s) == 6:
        r, g, b = int(s[0:2], 16), int(s[2:4], 16), int(s[4:6], 16)
        return argb(alpha, r, g, b)
    if len(s) == 8:
        a, r, g, b = int(s[0:2], 16), int(s[2:4], 16), int(s[4:6], 16), int(s[6:8], 16)
        return argb(a, r, g, b)
    raise ValueError(f"Invalid hex color: {hex_color!r}")


def rgba_tuple(color: int) -> tuple[int, int, int, int]:
    """Unpack a 32-bit ARGB integer into (r, g, b, a)."""
    return (
        (color >> 16) & 0xFF,
        (color >> 8) & 0xFF,
        color & 0xFF,
        (color >> 24) & 0xFF,
    )


def lerp_argb(c1: int, c2: int, t: float) -> int:
    """Linearly interpolate between two 32-bit ARGB colors with t in [0.0, 1.0]."""
    t = max(0.0, min(1.0, t))
    r1, g1, b1, a1 = rgba_tuple(c1)
    r2, g2, b2, a2 = rgba_tuple(c2)
    return argb(
        round(a1 + (a2 - a1) * t),
        round(r1 + (r2 - r1) * t),
        round(g1 + (g2 - g1) * t),
        round(b1 + (b2 - b1) * t),
    )


def premultiply_rgba(r: int, g: int, b: int, a: int) -> tuple[int, int, int, int]:
    """Convert straight RGBA into premultiplied RGBA (R', G', B', A)."""
    return (
        (r * a) // 255,
        (g * a) // 255,
        (b * a) // 255,
        a,
    )


@dataclass(frozen=True, slots=True)
class PopupLayout:
    """Exact pixel geometry for the 492x622 layered popup window."""

    window_width: int = 492
    window_height: int = 622

    pad_left: float = 36.0
    pad_top: float = 46.0
    pad_right: float = 36.0
    pad_bottom: float = 56.0

    card_width: float = 420.0
    card_height: float = 520.0
    card_corner_radius: float = 22.0

    header_height: float = 78.0

    content_x: float = 56.0
    content_y: float = 140.0
    content_width: float = 380.0
    content_height: float = 385.0

    ring_inset_x: float = 70.0
    ring_count: int = 4
    ring_width: float = 13.0
    ring_protrude_top: float = 26.0
    ring_penetrate: float = 19.0
    ring_bottom_extra: float = 2.5
    grommet_radius: float = 10.5
    grommet_rim_radius: float = 12.0

    close_size: float = 28.0
    close_margin: float = 14.0
    close_icon_inset: float = 9.0
    close_stroke_width: float = 1.85

    pill_width: float = 188.0
    pill_height: float = 46.0
    pill_radius: float = 23.0
    pill_press_offset_y: float = 1.5

    # Header calendar controls (cleanly below binding rings y<=77 and clear of close x>=414)
    nav_btn_size: float = 28.0
    nav_btn_y: float = 85.0
    prev_btn_x: float = 50.0
    month_label_x: float = 80.0
    month_label_y: float = 84.0
    month_label_width: float = 134.0
    month_label_height: float = 30.0
    next_btn_x: float = 216.0
    year_label_x: float = 318.0
    year_label_y: float = 82.0
    year_label_width: float = 84.0
    year_label_height: float = 34.0

    # Faded logo watermark centered inside dark card body
    watermark_center_x: float = 246.0
    watermark_center_y: float = 335.0
    watermark_size: float = 180.0

    # Calendar weekday row & 6x7 day grid inside content_rect (56, 140, 380, 385)
    weekday_row_y: float = 142.0
    weekday_row_height: float = 26.0
    grid_divider_y: float = 172.5
    grid_top_y: float = 178.0
    grid_row_height: float = 56.0
    day_pill_width: float = 42.0
    day_pill_height: float = 40.0
    day_pill_radius: float = 12.0

    @property
    def card_left(self) -> float:
        return self.pad_left

    @property
    def card_top(self) -> float:
        return self.pad_top

    @property
    def card_right(self) -> float:
        return self.pad_left + self.card_width

    @property
    def card_bottom(self) -> float:
        return self.pad_top + self.card_height

    @property
    def card_center_x(self) -> float:
        return self.pad_left + self.card_width * 0.5

    @property
    def header_bottom(self) -> float:
        return self.card_top + self.header_height

    @property
    def body_height(self) -> float:
        return self.card_height - self.header_height

    @property
    def close_left(self) -> float:
        return self.card_right - self.close_margin - self.close_size

    @property
    def close_top(self) -> float:
        return self.card_top + self.close_margin

    @property
    def pill_left(self) -> float:
        return self.card_center_x - self.pill_width * 0.5

    @property
    def pill_top(self) -> float:
        return self.card_bottom - self.pill_height * 0.5

    @property
    def ring_centers_x(self) -> tuple[float, ...]:
        start = self.card_left + self.ring_inset_x
        end = self.card_right - self.ring_inset_x
        step = (end - start) / (self.ring_count - 1)
        return tuple(start + i * step for i in range(self.ring_count))


@dataclass(frozen=True, slots=True)
class PopupTheme:
    """Color stops and stroke tokens matching the visual specification."""

    # Body
    body_top: int = hex_argb("#131418")
    body_bottom: int = hex_argb("#0B0C0F")
    body_top_seam: int = argb(14, 255, 255, 255)
    body_inner_border: int = argb(20, 255, 255, 255)

    # Header
    header_stops: tuple[tuple[float, int], ...] = (
        (0.00, hex_argb("#E53935")),
        (0.55, hex_argb("#C92320")),
        (1.00, hex_argb("#9B1513")),
    )
    header_gloss: int = argb(62, 255, 255, 255)
    header_bottom_seam: int = argb(165, 0, 0, 0)

    # Rings & grommets
    ring_shadow: int = argb(55, 0, 0, 0)
    grommet_rim_top: int = argb(110, 0, 0, 0)
    grommet_rim_bottom: int = argb(42, 255, 140, 140)
    hole_stops: tuple[tuple[float, int], ...] = (
        (0.00, hex_argb("#070203")),
        (0.75, hex_argb("#100506")),
        (1.00, hex_argb("#290708")),
    )
    ring_cyl_stops: tuple[tuple[float, int], ...] = (
        (0.00, hex_argb("#575D66")),
        (0.18, hex_argb("#BDC5CE")),
        (0.36, hex_argb("#F4F7FA")),
        (0.56, hex_argb("#9AA2AC")),
        (0.82, hex_argb("#676E78")),
        (1.00, hex_argb("#3B4048")),
    )
    ring_depth_stops: tuple[tuple[float, int], ...] = (
        (0.00, argb(65, 255, 255, 255)),
        (0.22, argb(10, 255, 255, 255)),
        (0.72, argb(10, 0, 0, 0)),
        (1.00, argb(125, 0, 0, 0)),
    )
    ring_specular_stops: tuple[tuple[float, int], ...] = (
        (0.00, argb(200, 255, 255, 255)),
        (0.50, argb(130, 255, 255, 255)),
        (1.00, argb(20, 255, 255, 255)),
    )
    ring_outline: int = argb(150, 18, 20, 24)

    # Close button
    close_hover_fill: int = argb(55, 0, 0, 0)
    close_hover_border: int = argb(45, 255, 255, 255)
    close_pressed_fill: int = argb(95, 0, 0, 0)
    close_x_normal: int = argb(170, 255, 255, 255)
    close_x_hover: int = argb(235, 255, 255, 255)
    close_x_pressed: int = argb(245, 255, 255, 255)

    # Bottom yellow pill
    pill_normal_stops: tuple[tuple[float, int], ...] = (
        (0.00, hex_argb("#FFE24D")),
        (0.48, hex_argb("#FFC20E")),
        (1.00, hex_argb("#F59A00")),
    )
    pill_hover_stops: tuple[tuple[float, int], ...] = (
        (0.00, hex_argb("#FFEC75")),
        (0.48, hex_argb("#FFD02E")),
        (1.00, hex_argb("#FFAA00")),
    )
    pill_pressed_stops: tuple[tuple[float, int], ...] = (
        (0.00, hex_argb("#F2AF00")),
        (0.48, hex_argb("#E29300")),
        (1.00, hex_argb("#CC7A00")),
    )
    pill_border: int = argb(110, 130, 78, 0)
    pill_text_color: int = hex_argb("#1F1500")

    # Header calendar bar
    header_text_color: int = argb(252, 255, 255, 255)
    header_text_shadow: int = argb(85, 65, 0, 0)
    nav_hover_fill: int = argb(52, 0, 0, 0)
    nav_hover_border: int = argb(44, 255, 255, 255)
    nav_pressed_fill: int = argb(92, 0, 0, 0)
    nav_arrow_normal: int = argb(215, 255, 255, 255)
    nav_arrow_hover: int = argb(255, 255, 255, 255)
    nav_arrow_pressed: int = argb(255, 255, 240, 240)

    # Calendar grid
    weekday_sun_color: int = hex_argb("#F87171")
    weekday_color: int = hex_argb("#98A0B3")
    grid_divider_color: int = argb(18, 255, 255, 255)
    day_sunday_color: int = hex_argb("#F87171")
    day_regular_color: int = hex_argb("#F1F4F9")
    day_hover_fill: int = argb(24, 255, 255, 255)
    day_hover_border: int = argb(42, 255, 255, 255)
    day_selected_fill: int = argb(34, 255, 255, 255)
    day_selected_border: int = argb(160, 241, 244, 249)
    today_ring_color: int = hex_argb("#FFC107")
    today_fill_color: int = argb(34, 255, 193, 7)
    today_focus_fill: int = argb(58, 255, 193, 7)
    today_text_color: int = hex_argb("#FFE24D")
    today_focus_text_color: int = hex_argb("#FFF8DC")
    glitter_cream: int = hex_argb("#FFF8DC")
    glitter_gold: int = hex_argb("#FFE24D")
    glitter_amber: int = hex_argb("#FFC107")


@dataclass(slots=True)
class PopupConfig:
    """User-facing configuration for the popup window."""

    title: str = "PyGUI"
    pill_label: str = "Today"
    pill_font_family: str = "Segoe UI Semibold"
    pill_font_fallback: str = "Segoe UI"
    pill_font_size_pt: float = 11.0
    hover_anim_ms: float = 140.0
    glitter_duration_ms: float = 1800.0
    watermark_alpha: float = 0.12
    topmost: bool = False
    layout: PopupLayout = field(default_factory=PopupLayout)
    theme: PopupTheme = field(default_factory=PopupTheme)
