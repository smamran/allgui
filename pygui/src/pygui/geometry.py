"""Exact geometric primitives and shape hit-testing helpers."""

from __future__ import annotations

from dataclasses import dataclass

from .config import PopupLayout


@dataclass(frozen=True, slots=True)
class PointF:
    """2D floating-point coordinate."""

    x: float
    y: float


@dataclass(frozen=True, slots=True)
class RectF:
    """2D floating-point rectangle (x, y, width, height)."""

    x: float
    y: float
    width: float
    height: float

    @property
    def left(self) -> float:
        return self.x

    @property
    def top(self) -> float:
        return self.y

    @property
    def right(self) -> float:
        return self.x + self.width

    @property
    def bottom(self) -> float:
        return self.y + self.height

    @property
    def center_x(self) -> float:
        return self.x + self.width * 0.5

    @property
    def center_y(self) -> float:
        return self.y + self.height * 0.5

    def adjusted(self, dx1: float, dy1: float, dx2: float, dy2: float) -> RectF:
        """Return a new RectF with edges shifted by (dx1, dy1, dx2, dy2)."""
        new_left = self.x + dx1
        new_top = self.y + dy1
        new_right = self.right + dx2
        new_bottom = self.bottom + dy2
        return RectF(new_left, new_top, max(0.0, new_right - new_left), max(0.0, new_bottom - new_top))

    def translated(self, dx: float, dy: float) -> RectF:
        """Return a copy shifted by (dx, dy)."""
        return RectF(self.x + dx, self.y + dy, self.width, self.height)

    def contains(self, px: float, py: float) -> bool:
        """Return True if (px, py) lies inside the axis-aligned rectangle."""
        return self.x <= px <= self.right and self.y <= py <= self.bottom


def card_rect(layout: PopupLayout) -> RectF:
    """Return the inner card RectF (36, 46, 420, 520)."""
    return RectF(layout.card_left, layout.card_top, layout.card_width, layout.card_height)


def header_rect(layout: PopupLayout) -> RectF:
    """Return the top red header band RectF (36, 46, 420, 78)."""
    return RectF(layout.card_left, layout.card_top, layout.card_width, layout.header_height)


def body_rect(layout: PopupLayout) -> RectF:
    """Return the main dark body RectF (36, 124, 420, 442)."""
    return RectF(layout.card_left, layout.header_bottom, layout.card_width, layout.body_height)


def content_rect(layout: PopupLayout) -> RectF:
    """Return the modular inner content RectF (56, 140, 380, 385)."""
    return RectF(layout.content_x, layout.content_y, layout.content_width, layout.content_height)


def close_rect(layout: PopupLayout) -> RectF:
    """Return the top-right close button RectF (414, 60, 28, 28)."""
    return RectF(layout.close_left, layout.close_top, layout.close_size, layout.close_size)


def pill_rect(layout: PopupLayout, pressed: bool = False) -> RectF:
    """Return the bottom pill button RectF, shifted down when pressed."""
    dy = layout.pill_press_offset_y if pressed else 0.0
    return RectF(layout.pill_left, layout.pill_top + dy, layout.pill_width, layout.pill_height)


def hit_test_rounded_rect(
    px: float,
    py: float,
    rect: RectF,
    r_tl: float = 0.0,
    r_tr: float = 0.0,
    r_br: float = 0.0,
    r_bl: float = 0.0,
) -> bool:
    """Exact geometric hit-test for a rectangle with per-corner radii."""
    if not rect.contains(px, py):
        return False

    if r_tl > 0.0 and px < rect.left + r_tl and py < rect.top + r_tl:
        dx = px - (rect.left + r_tl)
        dy = py - (rect.top + r_tl)
        return (dx * dx + dy * dy) <= (r_tl * r_tl)

    if r_tr > 0.0 and px > rect.right - r_tr and py < rect.top + r_tr:
        dx = px - (rect.right - r_tr)
        dy = py - (rect.top + r_tr)
        return (dx * dx + dy * dy) <= (r_tr * r_tr)

    if r_br > 0.0 and px > rect.right - r_br and py > rect.bottom - r_br:
        dx = px - (rect.right - r_br)
        dy = py - (rect.bottom - r_br)
        return (dx * dx + dy * dy) <= (r_br * r_br)

    if r_bl > 0.0 and px < rect.left + r_bl and py > rect.bottom - r_bl:
        dx = px - (rect.left + r_bl)
        dy = py - (rect.bottom - r_bl)
        return (dx * dx + dy * dy) <= (r_bl * r_bl)

    return True


def hit_test_pill(px: float, py: float, layout: PopupLayout, pressed: bool = False) -> bool:
    """Exact stadium/capsule hit-test for the bottom overlapping yellow pill."""
    rect = pill_rect(layout, pressed=pressed)
    r = layout.pill_radius
    if not rect.contains(px, py):
        return False
    clamped_x = max(rect.left + r, min(px, rect.right - r))
    dx = px - clamped_x
    dy = py - rect.center_y
    return (dx * dx + dy * dy) <= (r * r)


def hit_test_close(px: float, py: float, layout: PopupLayout) -> bool:
    """Exact circular hit-test for the 28x28 top-right close button."""
    rect = close_rect(layout)
    r = rect.width * 0.5
    dx = px - rect.center_x
    dy = py - rect.center_y
    return (dx * dx + dy * dy) <= (r * r)


def hit_test_header_drag(px: float, py: float, layout: PopupLayout) -> bool:
    """Return True if (px, py) lies inside the red header band excluding the close button."""
    if hit_test_close(px, py, layout):
        return False
    h_rect = header_rect(layout)
    r = layout.card_corner_radius
    return hit_test_rounded_rect(px, py, h_rect, r_tl=r, r_tr=r, r_br=0.0, r_bl=0.0)


def hit_test_content_area(px: float, py: float, layout: PopupLayout) -> bool:
    """Return True if (px, py) lies inside the modular content hook area."""
    return content_rect(layout).contains(px, py)
