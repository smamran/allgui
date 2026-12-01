"""Automated unit, pixel-level premultiplied ARGB, and Win32 interaction tests."""

from __future__ import annotations

import ctypes
import datetime
import os
import struct
import sys
import unittest
from ctypes import wintypes

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "src")
if SRC not in sys.path:
    sys.path.insert(0, SRC)

from pygui import (  # noqa: E402
    LayeredPopupWindow,
    PopupConfig,
    PopupLayout,
    PopupRenderer,
    PopupRenderState,
    RectF,
    argb,
    build_month_grid,
    card_rect,
    close_rect,
    content_rect,
    day_pill_rect,
    find_day_cell,
    generate_glitter_particles,
    glitter_envelope,
    header_rect,
    hit_test_close,
    hit_test_day_cell,
    hit_test_header_drag,
    hit_test_next_month,
    hit_test_pill,
    hit_test_prev_month,
    load_logo_png_bytes,
    next_month_rect,
    pill_rect,
    premultiply_rgba,
    prev_month_rect,
    step_month,
    watermark_rect,
    year_label_rect,
)
from pygui.win32 import (  # noqa: E402
    VK_DOWN,
    VK_ESCAPE,
    VK_HOME,
    VK_LEFT,
    VK_RIGHT,
    VK_SPACE,
    VK_UP,
    WM_DPICHANGED,
    WM_KEYDOWN,
    WM_LBUTTONDOWN,
    WM_LBUTTONUP,
    WM_MOUSEMOVE,
    GdipLoadedImage,
    GdiplusSession,
    PremultipliedDIBSurface,
    get_monitor_work_area,
    get_window_dpi,
    user32,
)


def make_lparam(x: int, y: int) -> int:
    return ((y & 0xFFFF) << 16) | (x & 0xFFFF)


def make_scaled_lparam(x: float, y: float, scale: float) -> int:
    return make_lparam(round(x * scale), round(y * scale))


class GeometryAndConfigTests(unittest.TestCase):
    def test_exact_layout_dimensions(self) -> None:
        layout = PopupLayout()
        self.assertEqual((layout.window_width, layout.window_height), (492, 622))
        c = card_rect(layout)
        self.assertEqual((c.x, c.y, c.width, c.height), (36.0, 46.0, 420.0, 520.0))
        self.assertEqual((c.right, c.bottom, c.center_x), (456.0, 566.0, 246.0))

        h = header_rect(layout)
        self.assertEqual((h.x, h.y, h.width, h.height), (36.0, 46.0, 420.0, 78.0))

        cl = close_rect(layout)
        self.assertEqual((cl.x, cl.y, cl.width, cl.height), (414.0, 60.0, 28.0, 28.0))

        p = pill_rect(layout, pressed=False)
        self.assertEqual((p.x, p.y, p.width, p.height), (152.0, 543.0, 188.0, 46.0))
        p_pressed = pill_rect(layout, pressed=True)
        self.assertEqual(p_pressed.y, 544.5)

        cnt = content_rect(layout)
        self.assertEqual((cnt.x, cnt.y, cnt.width, cnt.height), (56.0, 140.0, 380.0, 385.0))

        expected_cx = (106.0, 199.33333333333334, 292.6666666666667, 386.0)
        for got, exp in zip(layout.ring_centers_x, expected_cx):
            self.assertAlmostEqual(got, exp, places=6)

    def test_premultiply_helper(self) -> None:
        self.assertEqual(premultiply_rgba(255, 128, 64, 0), (0, 0, 0, 0))
        self.assertEqual(premultiply_rgba(255, 128, 64, 255), (255, 128, 64, 255))
        self.assertEqual(premultiply_rgba(200, 100, 50, 128), (100, 50, 25, 128))

    def test_exact_shape_hit_testing(self) -> None:
        layout = PopupLayout()

        # Close button: center (428, 74), radius 14
        self.assertTrue(hit_test_close(428.0, 74.0, layout))
        self.assertTrue(hit_test_close(428.0, 60.5, layout))
        # Top-left corner of 28x28 rect (414.5, 60.5) is outside radius 14 circle
        self.assertFalse(hit_test_close(414.5, 60.5, layout))

        # Pill button: (152, 543, 188, 46), radius 23
        self.assertTrue(hit_test_pill(246.0, 566.0, layout))
        self.assertTrue(hit_test_pill(153.0, 566.0, layout))
        self.assertTrue(hit_test_pill(339.0, 566.0, layout))
        # Bounding-box corner outside capsule curve must NOT trigger hover
        self.assertFalse(hit_test_pill(152.5, 543.5, layout))
        self.assertFalse(hit_test_pill(339.5, 588.5, layout))
        # Shadow padding below pill must NOT trigger hover
        self.assertFalse(hit_test_pill(246.0, 594.0, layout))

        # Header drag: inside red band, excluding '<', '>', close button & rounded top corners
        self.assertTrue(hit_test_header_drag(246.0, 80.0, layout))
        self.assertFalse(hit_test_header_drag(428.0, 74.0, layout))
        self.assertFalse(hit_test_header_drag(prev_month_rect(layout).center_x, prev_month_rect(layout).center_y, layout))
        self.assertFalse(hit_test_header_drag(next_month_rect(layout).center_x, next_month_rect(layout).center_y, layout))
        self.assertFalse(hit_test_header_drag(36.5, 46.5, layout))
        self.assertFalse(hit_test_header_drag(246.0, 125.0, layout))

    def test_calendar_header_and_watermark_geometry(self) -> None:
        layout = PopupLayout()
        grommet_bottom = layout.card_top + layout.ring_penetrate + layout.grommet_rim_radius
        p_rect = prev_month_rect(layout)
        n_rect = next_month_rect(layout)
        y_rect = year_label_rect(layout)
        cl_rect = close_rect(layout)

        # Cleanly below binding rings/grommets and clear of close button
        self.assertGreater(p_rect.top, grommet_bottom)
        self.assertGreater(n_rect.top, grommet_bottom)
        self.assertGreater(y_rect.top, grommet_bottom)
        self.assertLessEqual(y_rect.right, 404.0)
        self.assertLess(y_rect.right, cl_rect.left)

        self.assertTrue(hit_test_prev_month(p_rect.center_x, p_rect.center_y, layout))
        self.assertFalse(hit_test_prev_month(p_rect.left + 0.5, p_rect.top + 0.5, layout))
        self.assertTrue(hit_test_next_month(n_rect.center_x, n_rect.center_y, layout))
        self.assertFalse(hit_test_next_month(n_rect.right - 0.5, n_rect.bottom - 0.5, layout))

        w_rect = watermark_rect(layout)
        self.assertAlmostEqual(w_rect.center_x, 246.0)
        self.assertAlmostEqual(w_rect.center_y, 335.0)
        self.assertEqual((w_rect.width, w_rect.height), (180.0, 180.0))

        self.assertEqual(hit_test_day_cell(60.0, 180.0, layout), (0, 0))
        self.assertIsNone(hit_test_day_cell(246.0, 520.0, layout))


class CalendarModelTests(unittest.TestCase):
    def test_step_month_wraps_across_years(self) -> None:
        self.assertEqual(step_month(2026, 1, -1), (2025, 12))
        self.assertEqual(step_month(2026, 12, 1), (2027, 1))
        self.assertEqual(step_month(2026, 6, 12), (2027, 6))
        self.assertEqual(step_month(2026, 3, -14), (2025, 1))

    def test_build_month_grid_and_leap_year(self) -> None:
        # 2024-02 is a leap year starting on Thursday (col 4) with 29 days
        grid_leap = build_month_grid(2024, 2)
        self.assertEqual(len(grid_leap), 42)
        days_leap = [c.day for c in grid_leap if c.day is not None]
        self.assertEqual(days_leap, list(range(1, 30)))
        self.assertEqual(find_day_cell(2024, 2, 1), (0, 4))
        self.assertEqual(find_day_cell(2024, 2, 29), (4, 4))

        # 2025-02 has 28 days
        days_nonleap = [c.day for c in build_month_grid(2025, 2) if c.day is not None]
        self.assertEqual(days_nonleap, list(range(1, 29)))

        # 2026-12 starts on Tuesday (col 2)
        self.assertEqual(find_day_cell(2026, 12, 1), (0, 2))

    def test_glitter_envelope_and_particles(self) -> None:
        self.assertEqual(glitter_envelope(-0.1, 1.8), 0.0)
        self.assertGreater(glitter_envelope(0.2, 1.8), 0.5)
        self.assertLess(glitter_envelope(1.6, 1.8), glitter_envelope(0.2, 1.8))
        self.assertEqual(glitter_envelope(1.8, 1.8), 0.0)

        particles = generate_glitter_particles(1)
        self.assertGreaterEqual(len(particles), 12)


class RendererPixelTests(unittest.TestCase):
    def test_premultiplied_argb_surface_and_visual_bounds(self) -> None:
        config = PopupConfig()
        renderer = PopupRenderer(config)
        with GdiplusSession():
            surface = PremultipliedDIBSurface.create(492, 622)
            try:
                renderer.render(surface, PopupRenderState())
                buf = surface.read_bgra_bytes()
                self.assertEqual(len(buf), 492 * 622 * 4)

                # Every pixel must obey premultiplied ARGB invariant: B,G,R <= A
                for idx in range(0, len(buf), 4):
                    b, g, r, a = buf[idx], buf[idx + 1], buf[idx + 2], buf[idx + 3]
                    self.assertLessEqual(b, a)
                    self.assertLessEqual(g, a)
                    self.assertLessEqual(r, a)

                # Outer transparent padding corners must be completely alpha == 0
                for cx, cy in ((0, 0), (491, 0), (0, 621), (491, 621), (50, 25)):
                    self.assertEqual(surface.pixel_bgra(cx, cy), (0, 0, 0, 0))

                # Top protruding ring pixel must be opaque above cardRect.top (y=46)
                _, _, _, ring_a = surface.pixel_bgra(106, 30)
                self.assertEqual(ring_a, 255)

                # Red header pixel
                b, g, r, a = surface.pixel_bgra(246, 80)
                self.assertEqual(a, 255)
                self.assertGreater(r, 150)
                self.assertLess(g, 80)

                # Dark body clean pixel outside watermark & grid
                b, g, r, a = surface.pixel_bgra(246, 526)
                self.assertEqual(a, 255)
                self.assertLess(r, 30)
                self.assertLess(g, 30)
                self.assertLess(b, 35)

                # Watermark logo pixel inside dark body (low-alpha blend over dark background, between rows)
                wb, wg, wr, wa = surface.pixel_bgra(246, 348)
                self.assertEqual(wa, 255)
                self.assertGreater(max(wb, wg, wr), 20)
                self.assertLess(max(wb, wg, wr), 95)

                # Overlapping bottom yellow pill protruding below y=566
                b, g, r, a = surface.pixel_bgra(246, 580)
                self.assertEqual(a, 255)
                self.assertGreater(r, 200)
                self.assertGreater(g, 130)
                self.assertLess(b, 40)

                # Hover/pressed animation render check + glitter frame check
                renderer.render(
                    surface,
                    PopupRenderState(
                        close_hovered=True,
                        pill_hovered=True,
                        pill_hover_t=0.65,
                        prev_hovered=True,
                        hovered_day=10,
                    ),
                )
                renderer.render(
                    surface,
                    PopupRenderState(
                        close_pressed=True,
                        pill_pressed=True,
                        next_pressed=True,
                        display_year=2026,
                        display_month=12,
                        today_date=datetime.date(2026, 12, 1),
                        selected_date=datetime.date(2026, 12, 1),
                        glitter_active=True,
                        glitter_elapsed_s=0.35,
                        glitter_duration_s=1.8,
                        glitter_particles=generate_glitter_particles(1),
                    ),
                )
            finally:
                renderer.dispose()
                surface.dispose()

    def test_paint_content_hook_is_invoked(self) -> None:
        called: list[RectF] = []

        def custom_painter(canvas, rect: RectF, state: PopupRenderState) -> None:
            called.append(rect)
            canvas.fill_rounded_rect_solid(rect.x + 10, rect.y + 10, 40, 40, 8, 8, 8, 8, argb(255, 64, 180, 255))

        renderer = PopupRenderer(PopupConfig(), paint_content_fn=custom_painter)
        with GdiplusSession():
            surface = PremultipliedDIBSurface.create(492, 622)
            try:
                renderer.render(surface, PopupRenderState())
                self.assertEqual(len(called), 1)
                self.assertEqual((called[0].x, called[0].y, called[0].width, called[0].height), (56.0, 140.0, 380.0, 385.0))
                b, g, r, a = surface.pixel_bgra(80, 170)
                self.assertEqual((b, g, r, a), (255, 180, 64, 255))
            finally:
                surface.dispose()

    def test_dpi_scaled_rendering_615x778(self) -> None:
        config = PopupConfig()
        renderer = PopupRenderer(config)
        scale = 120.0 / 96.0
        phys_w = round(config.layout.window_width * scale)
        phys_h = round(config.layout.window_height * scale)
        self.assertEqual((phys_w, phys_h), (615, 778))

        with GdiplusSession():
            surface = PremultipliedDIBSurface.create(phys_w, phys_h)
            try:
                renderer.render(
                    surface,
                    PopupRenderState(
                        display_year=2026,
                        display_month=12,
                        today_date=datetime.date(2026, 12, 1),
                        selected_date=datetime.date(2026, 12, 1),
                        glitter_active=True,
                        glitter_elapsed_s=0.35,
                        glitter_duration_s=1.8,
                        glitter_particles=generate_glitter_particles(1),
                    ),
                    scale=scale,
                )
                buf = surface.read_bgra_bytes()
                self.assertEqual(len(buf), phys_w * phys_h * 4)

                # Premultiplied ARGB invariant holds at scaled physical resolution
                for idx in range(0, len(buf), 4):
                    b, g, r, a = buf[idx], buf[idx + 1], buf[idx + 2], buf[idx + 3]
                    self.assertLessEqual(b, a)
                    self.assertLessEqual(g, a)
                    self.assertLessEqual(r, a)

                # Outer transparent corners
                for cx, cy in ((0, 0), (phys_w - 1, 0), (0, phys_h - 1), (phys_w - 1, phys_h - 1)):
                    self.assertEqual(surface.pixel_bgra(cx, cy), (0, 0, 0, 0))

                # Top protruding binding ring scaled (106, 30) -> (132, 38)
                _, _, _, ring_a = surface.pixel_bgra(round(106 * scale), round(30 * scale))
                self.assertEqual(ring_a, 255)

                # Red header scaled (246, 80) -> (308, 100)
                _, g, r, a = surface.pixel_bgra(round(246 * scale), round(80 * scale))
                self.assertEqual(a, 255)
                self.assertGreater(r, 150)
                self.assertLess(g, 80)

                # Watermark inside dark body scaled (246, 348) -> (308, 435)
                wb, wg, wr, wa = surface.pixel_bgra(round(246 * scale), round(348 * scale))
                self.assertEqual(wa, 255)
                self.assertGreater(max(wb, wg, wr), 20)
                self.assertLess(max(wb, wg, wr), 95)

                # Bottom yellow pill scaled (246, 580) -> (308, 725)
                b, g, r, a = surface.pixel_bgra(round(246 * scale), round(580 * scale))
                self.assertEqual(a, 255)
                self.assertGreater(r, 200)
                self.assertGreater(g, 130)
                self.assertLess(b, 40)
            finally:
                renderer.dispose()
                surface.dispose()


class WindowInteractionTests(unittest.TestCase):
    def test_escape_closes_window(self) -> None:
        closed = False

        def on_close(_win: LayeredPopupWindow) -> None:
            nonlocal closed
            closed = True

        win = LayeredPopupWindow(on_close=on_close, quit_on_destroy=False)
        win.create(x=100, y=100, show=False)
        self.assertTrue(win.is_open)
        user32.SendMessageW(win.hwnd, WM_KEYDOWN, VK_ESCAPE, 0)
        self.assertTrue(closed)
        self.assertFalse(win.is_open)

    def test_close_button_click_closes_and_does_not_drag(self) -> None:
        closed = False

        def on_close(_win: LayeredPopupWindow) -> None:
            nonlocal closed
            closed = True

        win = LayeredPopupWindow(on_close=on_close, quit_on_destroy=False)
        win.create(x=120, y=120, show=False)
        hwnd = win.hwnd
        self.assertIsNotNone(hwnd)

        # Press and release inside close button (428, 74)
        user32.SendMessageW(hwnd, WM_LBUTTONDOWN, 1, make_scaled_lparam(428, 74, win.scale))
        self.assertFalse(win._dragging)
        self.assertTrue(win.state.close_pressed)
        user32.SendMessageW(hwnd, WM_LBUTTONUP, 0, make_scaled_lparam(428, 74, win.scale))
        self.assertTrue(closed)
        self.assertFalse(win.is_open)

    def test_pill_click_callback_and_hover_tracking(self) -> None:
        clicks = 0

        def on_pill(_win: LayeredPopupWindow) -> None:
            nonlocal clicks
            clicks += 1

        win = LayeredPopupWindow(on_pill_click=on_pill, quit_on_destroy=False)
        win.create(x=100, y=100, show=False)
        try:
            hwnd = win.hwnd
            # Move into outer shadow padding near pill -> should NOT hover
            user32.SendMessageW(hwnd, WM_MOUSEMOVE, 0, make_scaled_lparam(152, 543, win.scale))
            self.assertFalse(win.state.pill_hovered)

            # Move inside pill -> should hover
            user32.SendMessageW(hwnd, WM_MOUSEMOVE, 0, make_scaled_lparam(246, 566, win.scale))
            self.assertTrue(win.state.pill_hovered)

            # Click pill
            user32.SendMessageW(hwnd, WM_LBUTTONDOWN, 1, make_scaled_lparam(246, 566, win.scale))
            self.assertTrue(win.state.pill_pressed)
            user32.SendMessageW(hwnd, WM_LBUTTONUP, 0, make_scaled_lparam(246, 566, win.scale))
            self.assertFalse(win.state.pill_pressed)
            self.assertEqual(clicks, 1)
        finally:
            win.close()

    def test_header_drag_updates_window_position(self) -> None:
        win = LayeredPopupWindow(quit_on_destroy=False)
        win.create(x=150, y=150, show=False)
        try:
            hwnd = win.hwnd
            pt = wintypes.POINT()
            user32.GetCursorPos(ctypes.byref(pt))

            # Start drag in red header (200, 80)
            user32.SendMessageW(hwnd, WM_LBUTTONDOWN, 1, make_scaled_lparam(200, 80, win.scale))
            self.assertTrue(win._dragging)
            # Simulate cursor delta by adjusting drag start baseline and sending WM_MOUSEMOVE
            win._drag_start_cursor = (pt.x - 45, pt.y - 30)
            user32.SendMessageW(hwnd, WM_MOUSEMOVE, 1, make_scaled_lparam(245, 110, win.scale))
            user32.SendMessageW(hwnd, WM_LBUTTONUP, 0, make_scaled_lparam(245, 110, win.scale))
            self.assertFalse(win._dragging)

            rect = wintypes.RECT()
            user32.GetWindowRect(hwnd, ctypes.byref(rect))
            self.assertEqual((rect.left, rect.top), (195, 180))
        finally:
            win.close()

    def test_calendar_month_navigation_day_click_and_today_glitter(self) -> None:
        fixed_today = datetime.date(2026, 12, 1)
        win = LayeredPopupWindow(quit_on_destroy=False, today_provider=lambda: fixed_today)
        win.create(x=100, y=100, show=False)
        try:
            hwnd = win.hwnd
            layout = win.config.layout
            self.assertEqual((win.state.display_year, win.state.display_month), (2026, 12))
            self.assertEqual(win.state.selected_date, fixed_today)

            # Hovering '<' makes cursor interactive
            p_rect = prev_month_rect(layout)
            n_rect = next_month_rect(layout)
            user32.SendMessageW(hwnd, WM_MOUSEMOVE, 0, make_scaled_lparam(p_rect.center_x, p_rect.center_y, win.scale))
            self.assertTrue(win.state.prev_hovered)
            self.assertTrue(win._hit_test_interactive(p_rect.center_x, p_rect.center_y))

            # Click '>' to wrap Dec 2026 -> Jan 2027 (must not start window drag)
            user32.SendMessageW(hwnd, WM_LBUTTONDOWN, 1, make_scaled_lparam(n_rect.center_x, n_rect.center_y, win.scale))
            self.assertFalse(win._dragging)
            self.assertTrue(win.state.next_pressed)
            user32.SendMessageW(hwnd, WM_LBUTTONUP, 0, make_scaled_lparam(n_rect.center_x, n_rect.center_y, win.scale))
            self.assertEqual((win.state.display_year, win.state.display_month), (2027, 1))

            # Click '<' twice to wrap Jan 2027 -> Nov 2026
            for _ in range(2):
                user32.SendMessageW(hwnd, WM_LBUTTONDOWN, 1, make_scaled_lparam(p_rect.center_x, p_rect.center_y, win.scale))
                user32.SendMessageW(hwnd, WM_LBUTTONUP, 0, make_scaled_lparam(p_rect.center_x, p_rect.center_y, win.scale))
            self.assertEqual((win.state.display_year, win.state.display_month), (2026, 11))

            # Hover & click Nov 15, 2026
            cell_15 = find_day_cell(2026, 11, 15)
            self.assertIsNotNone(cell_15)
            pill_15 = day_pill_rect(cell_15[0], cell_15[1], layout)
            user32.SendMessageW(hwnd, WM_MOUSEMOVE, 0, make_scaled_lparam(pill_15.center_x, pill_15.center_y, win.scale))
            self.assertEqual(win.state.hovered_day, 15)
            self.assertTrue(win._hit_test_interactive(pill_15.center_x, pill_15.center_y))
            user32.SendMessageW(hwnd, WM_LBUTTONDOWN, 1, make_scaled_lparam(pill_15.center_x, pill_15.center_y, win.scale))
            user32.SendMessageW(hwnd, WM_LBUTTONUP, 0, make_scaled_lparam(pill_15.center_x, pill_15.center_y, win.scale))
            self.assertEqual(win.state.selected_date, datetime.date(2026, 11, 15))

            # Click Today pill -> jumps back to Dec 2026, focuses Dec 1, triggers glitter
            user32.SendMessageW(hwnd, WM_LBUTTONDOWN, 1, make_scaled_lparam(246, 566, win.scale))
            user32.SendMessageW(hwnd, WM_LBUTTONUP, 0, make_scaled_lparam(246, 566, win.scale))
            self.assertEqual((win.state.display_year, win.state.display_month), (2026, 12))
            self.assertEqual(win.state.selected_date, fixed_today)
            self.assertTrue(win.state.glitter_active)
            self.assertTrue(win._glitter_timer_active)
            first_burst_id = win._glitter_burst_id

            # Advance glitter mid-flight and to completion (>= 1.8s)
            win.advance_glitter(0.5)
            self.assertTrue(win.state.glitter_active)
            win.advance_glitter(1.85)
            self.assertFalse(win.state.glitter_active)
            self.assertFalse(win._glitter_timer_active)
            self.assertEqual(glitter_envelope(win.state.glitter_elapsed_s, win.state.glitter_duration_s), 0.0)

            # Clicking Today again retriggers glitter burst
            user32.SendMessageW(hwnd, WM_LBUTTONDOWN, 1, make_scaled_lparam(246, 566, win.scale))
            user32.SendMessageW(hwnd, WM_LBUTTONUP, 0, make_scaled_lparam(246, 566, win.scale))
            self.assertTrue(win.state.glitter_active)
            self.assertTrue(win._glitter_timer_active)
            self.assertGreater(win._glitter_burst_id, first_burst_id)
        finally:
            win.close()

    def test_keyboard_space_home_and_arrow_navigation(self) -> None:
        today_value = datetime.date(2024, 1, 31)
        pill_clicks = 0

        def on_pill(_win: LayeredPopupWindow) -> None:
            nonlocal pill_clicks
            pill_clicks += 1

        win = LayeredPopupWindow(
            on_pill_click=on_pill,
            quit_on_destroy=False,
            today_provider=lambda: today_value,
        )
        win.create(x=100, y=100, show=False)
        try:
            hwnd = win.hwnd
            self.assertEqual((win.state.display_year, win.state.display_month), (2024, 1))
            self.assertEqual(win.state.selected_date, datetime.date(2024, 1, 31))

            # ArrowRight: Jan 31, 2024 -> Feb 29, 2024 (leap year clamp)
            user32.SendMessageW(hwnd, WM_KEYDOWN, VK_RIGHT, 0)
            self.assertEqual((win.state.display_year, win.state.display_month), (2024, 2))
            self.assertEqual(win.state.selected_date, datetime.date(2024, 2, 29))

            # ArrowUp: Feb 29, 2024 -> Feb 28, 2025 (preserves month & clamps to 28)
            user32.SendMessageW(hwnd, WM_KEYDOWN, VK_UP, 0)
            self.assertEqual((win.state.display_year, win.state.display_month), (2025, 2))
            self.assertEqual(win.state.selected_date, datetime.date(2025, 2, 28))

            # ArrowDown: Feb 2025 -> Feb 2024 (preserves month)
            user32.SendMessageW(hwnd, WM_KEYDOWN, VK_DOWN, 0)
            self.assertEqual((win.state.display_year, win.state.display_month), (2024, 2))
            self.assertEqual(win.state.selected_date, datetime.date(2024, 2, 28))

            # ArrowLeft twice: Feb 2024 -> Jan 2024 -> Dec 2023 (year wrap)
            user32.SendMessageW(hwnd, WM_KEYDOWN, VK_LEFT, 0)
            user32.SendMessageW(hwnd, WM_KEYDOWN, VK_LEFT, 0)
            self.assertEqual((win.state.display_year, win.state.display_month), (2023, 12))
            self.assertEqual(win.state.selected_date, datetime.date(2023, 12, 28))

            # Space: refreshes today, jumps to today's month/year, focuses today, triggers glitter
            today_value = datetime.date(2026, 7, 15)
            user32.SendMessageW(hwnd, WM_KEYDOWN, VK_SPACE, 0)
            self.assertEqual((win.state.display_year, win.state.display_month), (2026, 7))
            self.assertEqual(win.state.selected_date, datetime.date(2026, 7, 15))
            self.assertTrue(win.state.glitter_active)
            self.assertEqual(pill_clicks, 1)
            burst_id = win._glitter_burst_id

            # Repeat Space (bit 30 set in lParam) must NOT restart glitter or fire on_pill_click
            user32.SendMessageW(hwnd, WM_KEYDOWN, VK_SPACE, 1 << 30)
            self.assertEqual(win._glitter_burst_id, burst_id)
            self.assertEqual(pill_clicks, 1)

            # ArrowUp from July 2026 -> July 2027, then Home -> back to Today + glitter
            user32.SendMessageW(hwnd, WM_KEYDOWN, VK_UP, 0)
            self.assertEqual((win.state.display_year, win.state.display_month), (2027, 7))
            self.assertFalse(win.state.glitter_active)

            user32.SendMessageW(hwnd, WM_KEYDOWN, VK_HOME, 1 << 30)  # repeat ignored
            self.assertEqual((win.state.display_year, win.state.display_month), (2027, 7))
            self.assertEqual(pill_clicks, 1)

            user32.SendMessageW(hwnd, WM_KEYDOWN, VK_HOME, 0)
            self.assertEqual((win.state.display_year, win.state.display_month), (2026, 7))
            self.assertEqual(win.state.selected_date, datetime.date(2026, 7, 15))
            self.assertTrue(win.state.glitter_active)
            self.assertEqual(pill_clicks, 2)
            self.assertGreater(win._glitter_burst_id, burst_id)
        finally:
            win.close()

    def test_hover_and_glitter_timers_coalesce_single_render(self) -> None:
        from pygui.win32 import WM_TIMER
        from pygui.window import TIMER_HOVER_ANIM

        win = LayeredPopupWindow(quit_on_destroy=False)
        win.create(x=100, y=100, show=False)
        try:
            render_calls = 0
            orig_render = win.render_and_present

            def counted_render() -> None:
                nonlocal render_calls
                render_calls += 1
                orig_render()

            win.render_and_present = counted_render  # type: ignore[method-assign]

            win.state.pill_hovered = True
            win.state.pill_hover_t = 0.0
            win._start_hover_anim()
            win.jump_to_today()
            self.assertTrue(win._hover_timer_active)
            self.assertTrue(win._glitter_timer_active)

            render_calls = 0
            user32.SendMessageW(win.hwnd, WM_TIMER, TIMER_HOVER_ANIM, 0)
            self.assertEqual(render_calls, 1)
        finally:
            win.close()

    def test_renderer_cache_invalidation_and_session_safe_dispose(self) -> None:
        renderer = PopupRenderer(PopupConfig())
        with GdiplusSession():
            surface = PremultipliedDIBSurface.create(492, 622)
            try:
                state = PopupRenderState(
                    display_year=2026,
                    display_month=12,
                    today_date=datetime.date(2026, 12, 1),
                    selected_date=datetime.date(2026, 12, 1),
                )
                renderer.render(surface, state, scale=1.0)
                base_surf = renderer._base_cache
                back_surf = renderer._back_cache
                self.assertIsNotNone(base_surf)
                self.assertIsNotNone(back_surf)

                # Glitter animation reuses both base and back caches without rebuilding them
                state.glitter_active = True
                state.glitter_particles = generate_glitter_particles(1)
                state.glitter_elapsed_s = 0.2
                renderer.render(surface, state, scale=1.0)
                back_ver = renderer._base_version
                state.glitter_elapsed_s = 0.5
                renderer.render(surface, state, scale=1.0)
                self.assertIs(renderer._base_cache, base_surf)
                self.assertEqual(renderer._base_version, back_ver)

                # Pill hover animation reuses shadow cache across hover_t steps
                shadow_ver = renderer._pill_shadow_version
                state.pill_hovered = True
                state.pill_hover_t = 0.25
                renderer.render(surface, state, scale=1.0)
                state.pill_hover_t = 0.75
                renderer.render(surface, state, scale=1.0)
                self.assertEqual(renderer._pill_shadow_version, shadow_ver)
            finally:
                surface.dispose()

        # Disposing renderer after GdiplusSession has closed must not fail
        renderer.dispose()

    def test_dpi_sizing_centering_and_wm_dpichanged(self) -> None:
        win = LayeredPopupWindow(quit_on_destroy=False)
        win.create(show=False)
        try:
            hwnd = win.hwnd
            self.assertIsNotNone(hwnd)
            expected_dpi = get_window_dpi(hwnd)
            expected_scale = expected_dpi / 96.0
            expected_w = round(492 * expected_scale)
            expected_h = round(622 * expected_scale)

            self.assertEqual(win.dpi, expected_dpi)
            self.assertAlmostEqual(win.scale, expected_scale)
            self.assertEqual(win.physical_size, (expected_w, expected_h))

            rect = wintypes.RECT()
            user32.GetWindowRect(hwnd, ctypes.byref(rect))
            self.assertEqual((rect.right - rect.left, rect.bottom - rect.top), (expected_w, expected_h))

            work_left, work_top, work_right, work_bottom = get_monitor_work_area(hwnd)
            expected_x = work_left + ((work_right - work_left) - expected_w) // 2
            expected_y = work_top + ((work_bottom - work_top) - expected_h) // 2
            self.assertEqual((rect.left, rect.top), (expected_x, expected_y))

            # Simulate moving to a 150% (144 DPI) monitor
            suggested_144 = wintypes.RECT(120, 140, 120 + 738, 140 + 933)
            user32.SendMessageW(hwnd, WM_DPICHANGED, (144 << 16) | 144, ctypes.addressof(suggested_144))
            self.assertEqual(win.dpi, 144)
            self.assertAlmostEqual(win.scale, 1.5)
            self.assertEqual(win.physical_size, (738, 933))
            self.assertEqual((win._surface.width, win._surface.height), (738, 933))
            user32.GetWindowRect(hwnd, ctypes.byref(rect))
            self.assertEqual((rect.left, rect.top, rect.right - rect.left, rect.bottom - rect.top), (120, 140, 738, 933))

            # Hit-testing at 144 DPI scales physical coordinates into logical 492x622
            user32.SendMessageW(hwnd, WM_MOUSEMOVE, 0, make_scaled_lparam(246, 566, 1.5))
            self.assertTrue(win.state.pill_hovered)

            # Simulate moving back to a 100% (96 DPI) monitor
            suggested_96 = wintypes.RECT(80, 90, 80 + 492, 90 + 622)
            user32.SendMessageW(hwnd, WM_DPICHANGED, (96 << 16) | 96, ctypes.addressof(suggested_96))
            self.assertEqual(win.dpi, 96)
            self.assertAlmostEqual(win.scale, 1.0)
            self.assertEqual(win.physical_size, (492, 622))
            self.assertEqual((win._surface.width, win._surface.height), (492, 622))
            user32.GetWindowRect(hwnd, ctypes.byref(rect))
            self.assertEqual((rect.left, rect.top, rect.right - rect.left, rect.bottom - rect.top), (80, 90, 492, 622))
        finally:
            win.close()


class AssetsTests(unittest.TestCase):
    def test_app_icon_ico_valid_if_present(self) -> None:
        ico_path = os.path.join(ROOT, "assets", "app_icon.ico")
        self.assertTrue(os.path.isfile(ico_path))
        with open(ico_path, "rb") as f:
            data = f.read()
        reserved, icon_type, count = struct.unpack_from("<HHH", data, 0)
        self.assertEqual((reserved, icon_type, count), (0, 1, 7))

    def test_logo_png_bundled_and_decodes(self) -> None:
        root_logo = os.path.join(ROOT, "assets", "pygui.png")
        pkg_logo = os.path.join(SRC, "pygui", "assets", "pygui.png")
        self.assertTrue(os.path.isfile(root_logo))
        self.assertTrue(os.path.isfile(pkg_logo))
        bundled = load_logo_png_bytes()
        self.assertIsNotNone(bundled)
        with open(root_logo, "rb") as f:
            self.assertEqual(bundled, f.read())

        with GdiplusSession():
            img = GdipLoadedImage.from_bytes(bundled)
            try:
                self.assertEqual((img.width, img.height), (128, 128))
            finally:
                img.dispose()


if __name__ == "__main__":
    unittest.main()
