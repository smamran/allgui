"""Pure-Python monthly calendar grid math and golden glitter particle model."""

from __future__ import annotations

import calendar
import datetime
from functools import lru_cache
import math
import random
from dataclasses import dataclass

from .config import hex_argb

DAY_LABELS: tuple[str, ...] = ("", *(str(d) for d in range(1, 32)))

MONTH_NAMES: tuple[str, ...] = (
    "JANUARY",
    "FEBRUARY",
    "MARCH",
    "APRIL",
    "MAY",
    "JUNE",
    "JULY",
    "AUGUST",
    "SEPTEMBER",
    "OCTOBER",
    "NOVEMBER",
    "DECEMBER",
)

WEEKDAY_NAMES: tuple[str, ...] = ("SUN", "MON", "TUE", "WED", "THU", "FRI", "SAT")

GLITTER_PALETTE: tuple[int, ...] = (
    hex_argb("#FFF8DC"),
    hex_argb("#FFE24D"),
    hex_argb("#FFC107"),
)


@dataclass(frozen=True, slots=True)
class CalendarCell:
    """Single cell in the 6x7 monthly calendar grid."""

    row: int
    col: int
    day: int | None


@dataclass(frozen=True, slots=True)
class GlitterParticle:
    """Sparkle star particle radiating from today's cell during the Today burst."""

    angle: float
    r0: float
    speed: float
    vy: float
    size: float
    freq: float
    phase: float
    rot_speed: float
    color: int


def local_today() -> datetime.date:
    """Return the system's current local calendar date."""
    return datetime.date.today()


def step_month(year: int, month: int, delta: int) -> tuple[int, int]:
    """Advance (year, month) by delta months, wrapping cleanly across years."""
    total = year * 12 + (month - 1) + delta
    total = max(12, min(9999 * 12 + 11, total))
    new_year, zero_month = divmod(total, 12)
    return new_year, zero_month + 1


def step_year(year: int, month: int, delta: int) -> tuple[int, int]:
    """Advance (year, month) by delta years while preserving the displayed month."""
    new_year = max(1, min(9999, year + delta))
    return new_year, month


def clamp_selected_date(
    selected: datetime.date | None,
    old_year: int,
    old_month: int,
    new_year: int,
    new_month: int,
) -> datetime.date | None:
    """Move selected date into (new_year, new_month), clamping day to month length."""
    if selected is None or selected.year != old_year or selected.month != old_month:
        return selected
    _, days_in_target = first_sunday_col_and_days(new_year, new_month)
    return datetime.date(new_year, new_month, min(selected.day, days_in_target))


def first_sunday_col_and_days(year: int, month: int) -> tuple[int, int]:
    """Return (first_col_sunday0, days_in_month) for (year, month)."""
    weekday_mon0, days_in_month = calendar.monthrange(year, month)
    first_col = (weekday_mon0 + 1) % 7
    return first_col, days_in_month


@lru_cache(maxsize=64)
def cached_month_grid(year: int, month: int) -> tuple[CalendarCell, ...]:
    """Cached tuple of 42 CalendarCell entries (6 rows x 7 cols) aligned under SUN..SAT."""
    first_col, days_in_month = first_sunday_col_and_days(year, month)
    cells: list[CalendarCell] = []
    for idx in range(42):
        row, col = divmod(idx, 7)
        day_num = idx - first_col + 1
        day = day_num if 1 <= day_num <= days_in_month else None
        cells.append(CalendarCell(row=row, col=col, day=day))
    return tuple(cells)


def build_month_grid(year: int, month: int) -> list[CalendarCell]:
    """Return 42 CalendarCell entries (6 rows x 7 cols) aligned under SUN..SAT."""
    return list(cached_month_grid(year, month))


def find_day_cell(year: int, month: int, day: int) -> tuple[int, int] | None:
    """Return (row, col) for day inside (year, month), or None if out of range."""
    first_col, days_in_month = first_sunday_col_and_days(year, month)
    if not (1 <= day <= days_in_month):
        return None
    idx = first_col + day - 1
    return divmod(idx, 7)


def generate_glitter_particles(burst_id: int, count: int = 18) -> tuple[GlitterParticle, ...]:
    """Generate a deterministic set of 4-point sparkle particles for a Today burst."""
    rng = random.Random(burst_id * 7919 + 137)
    particles: list[GlitterParticle] = []
    for i in range(count):
        base_angle = (2.0 * math.pi * i) / float(count)
        angle = base_angle + rng.uniform(-0.18, 0.18)
        particles.append(
            GlitterParticle(
                angle=angle,
                r0=rng.uniform(4.0, 16.0),
                speed=rng.uniform(12.0, 26.0),
                vy=rng.uniform(-11.0, -2.0),
                size=rng.uniform(3.4, 7.2),
                freq=rng.uniform(11.0, 20.0),
                phase=rng.uniform(0.0, 2.0 * math.pi),
                rot_speed=rng.uniform(-1.8, 1.8),
                color=GLITTER_PALETTE[i % len(GLITTER_PALETTE)],
            )
        )
    return tuple(particles)


def glitter_envelope(elapsed_s: float, duration_s: float) -> float:
    """Smooth fade-in / fade-out intensity in [0.0, 1.0] reaching 0 at duration_s."""
    if duration_s <= 0.0 or elapsed_s < 0.0 or elapsed_s >= duration_s:
        return 0.0
    p = elapsed_s / duration_s
    fade_in = min(1.0, p / 0.07)
    fade_out = (1.0 - p) ** 1.6
    return fade_in * fade_out
