"""Automated unit, pixel-level premultiplied ARGB, and Win32 interaction tests."""

from __future__ import annotations

import ctypes
import os
import struct
import sys
import unittest
from ctypes import wintypes

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "src")
if SRC not in sys.path:
    sys.path.insert(0, SRC)

from appcutepy import (  # noqa: E402
    LayeredPopupWindow,
    PopupConfig,
    PopupLayout,
    PopupRenderer,
    PopupRenderState,
    RectF,
    argb,
    card_rect,
    close_rect,
    content_rect,
    header_rect,
    hit_test_close,
    hit_test_header_drag,
    hit_test_pill,
    pill_rect,
    premultiply_rgba,
)
from appcutepy.win32 import (  # noqa: E402
    VK_ESCAPE,
    WM_KEYDOWN,
    WM_LBUTTONDOWN,
    WM_LBUTTONUP,
    WM_MOUSEMOVE,
    GdiplusSession,
    PremultipliedDIBSurface,
    user32,
)


def make_lparam(x: int, y: int) -> int:
    return ((y & 0xFFFF) << 16) | (x & 0xFFFF)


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

        # Header drag: inside red band, excluding close button & rounded top corners
        self.assertTrue(hit_test_header_drag(246.0, 80.0, layout))
        self.assertFalse(hit_test_header_drag(428.0, 74.0, layout))
        self.assertFalse(hit_test_header_drag(36.5, 46.5, layout))
        self.assertFalse(hit_test_header_drag(246.0, 125.0, layout))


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

                # Dark body clean middle pixel
                b, g, r, a = surface.pixel_bgra(246, 300)
                self.assertEqual(a, 255)
                self.assertLess(r, 30)
                self.assertLess(g, 30)
                self.assertLess(b, 35)

                # Overlapping bottom yellow pill protruding below y=566
                b, g, r, a = surface.pixel_bgra(246, 580)
                self.assertEqual(a, 255)
                self.assertGreater(r, 200)
                self.assertGreater(g, 130)
                self.assertLess(b, 40)

                # Hover/pressed animation render check
                renderer.render(
                    surface,
                    PopupRenderState(close_hovered=True, pill_hovered=True, pill_hover_t=0.65),
                )
                renderer.render(
                    surface,
                    PopupRenderState(close_pressed=True, pill_pressed=True),
                )
            finally:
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
        user32.SendMessageW(hwnd, WM_LBUTTONDOWN, 1, make_lparam(428, 74))
        self.assertFalse(win._dragging)
        self.assertTrue(win.state.close_pressed)
        user32.SendMessageW(hwnd, WM_LBUTTONUP, 0, make_lparam(428, 74))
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
            user32.SendMessageW(hwnd, WM_MOUSEMOVE, 0, make_lparam(152, 543))
            self.assertFalse(win.state.pill_hovered)

            # Move inside pill -> should hover
            user32.SendMessageW(hwnd, WM_MOUSEMOVE, 0, make_lparam(246, 566))
            self.assertTrue(win.state.pill_hovered)

            # Click pill
            user32.SendMessageW(hwnd, WM_LBUTTONDOWN, 1, make_lparam(246, 566))
            self.assertTrue(win.state.pill_pressed)
            user32.SendMessageW(hwnd, WM_LBUTTONUP, 0, make_lparam(246, 566))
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
            user32.SendMessageW(hwnd, WM_LBUTTONDOWN, 1, make_lparam(200, 80))
            self.assertTrue(win._dragging)
            # Simulate cursor delta by adjusting drag start baseline and sending WM_MOUSEMOVE
            win._drag_start_cursor = (pt.x - 45, pt.y - 30)
            user32.SendMessageW(hwnd, WM_MOUSEMOVE, 1, make_lparam(245, 110))
            user32.SendMessageW(hwnd, WM_LBUTTONUP, 0, make_lparam(245, 110))
            self.assertFalse(win._dragging)

            rect = wintypes.RECT()
            user32.GetWindowRect(hwnd, ctypes.byref(rect))
            self.assertEqual((rect.left, rect.top), (195, 180))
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


if __name__ == "__main__":
    unittest.main()
