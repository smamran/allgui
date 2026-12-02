"""Frameless per-pixel transparent layered popup window and event loop."""

from __future__ import annotations

import ctypes
import datetime
import time
import uuid
from ctypes import wintypes
from typing import Callable

from .calendar_model import (
    clamp_selected_date,
    first_sunday_col_and_days,
    generate_glitter_particles,
    local_today,
    step_month,
    step_year,
)
from .config import PopupConfig
from .geometry import (
    content_rect,
    hit_test_close,
    hit_test_day_cell,
    hit_test_header_drag,
    hit_test_next_month,
    hit_test_pill,
    hit_test_prev_month,
)
from .renderer import (
    ContentPainter,
    PopupContentDelegate,
    PopupRenderer,
    PopupRenderState,
    render_cute_icon_surface,
)
from .win32 import (
    AC_SRC_ALPHA,
    AC_SRC_OVER,
    BLENDFUNCTION,
    CS_HREDRAW,
    CS_VREDRAW,
    HTCLIENT,
    ICON_BIG,
    ICON_SMALL,
    IDC_ARROW,
    IDC_HAND,
    LPARAM,
    LRESULT,
    PM_NOREMOVE,
    PM_REMOVE,
    SW_SHOWNORMAL,
    SWP_NOACTIVATE,
    SWP_NOMOVE,
    SWP_NOSIZE,
    SWP_NOZORDER,
    TME_LEAVE,
    TRACKMOUSEEVENT,
    ULW_ALPHA,
    VK_DOWN,
    VK_ESCAPE,
    VK_HOME,
    VK_LEFT,
    VK_RIGHT,
    VK_SPACE,
    VK_UP,
    WM_CAPTURECHANGED,
    WM_DESTROY,
    WM_DPICHANGED,
    WM_ERASEBKGND,
    WM_KEYDOWN,
    WM_LBUTTONDOWN,
    WM_LBUTTONUP,
    WM_MOUSELEAVE,
    WM_MOUSEMOVE,
    WM_NCDESTROY,
    WM_SETCURSOR,
    WM_SETICON,
    WM_SYSKEYDOWN,
    WM_TIMER,
    WNDCLASSEXW,
    WNDPROC,
    WPARAM,
    WS_EX_APPWINDOW,
    WS_EX_LAYERED,
    WS_EX_TOPMOST,
    WS_POPUP,
    GdiplusSession,
    PremultipliedDIBSurface,
    enable_dpi_awareness,
    get_monitor_work_area,
    get_system_dpi,
    get_window_dpi,
    kernel32,
    signed_hiword,
    signed_loword,
    user32,
    winmm,
)

TIMER_HOVER_ANIM = 1
TIMER_GLITTER_ANIM = 2
_HWND_REGISTRY: dict[int, "LayeredPopupWindow"] = {}


def _set_cursor(cursor_id: int) -> None:
    hcursor = user32.LoadCursorW(None, ctypes.c_void_p(cursor_id))
    if hcursor:
        user32.SetCursor(hcursor)


class LayeredPopupWindow:
    """Frameless 492x622 layered Win32 popup window with per-pixel premultiplied ARGB."""

    def __init__(
        self,
        config: PopupConfig | None = None,
        *,
        on_pill_click: Callable[["LayeredPopupWindow"], None] | None = None,
        on_close: Callable[["LayeredPopupWindow"], None] | None = None,
        content_delegate: PopupContentDelegate | None = None,
        paint_content_fn: ContentPainter | None = None,
        quit_on_destroy: bool = True,
        today_provider: Callable[[], datetime.date] = local_today,
    ) -> None:
        self.config = config or PopupConfig()
        self.on_pill_click = on_pill_click
        self.on_close = on_close
        self.content_delegate = content_delegate
        self.quit_on_destroy = quit_on_destroy
        self._today_provider = today_provider

        today = self._today_provider()
        self.state = PopupRenderState(
            display_year=today.year,
            display_month=today.month,
            today_date=today,
            selected_date=today,
            glitter_duration_s=max(0.2, self.config.glitter_duration_ms / 1000.0),
        )
        self.renderer = PopupRenderer(
            self.config,
            content_delegate=content_delegate,
            paint_content_fn=paint_content_fn,
        )

        self._gdiplus: GdiplusSession | None = None
        self._surface: PremultipliedDIBSurface | None = None
        self._hwnd: wintypes.HWND | None = None
        self._hinstance: wintypes.HINSTANCE | None = None
        self._class_name: str | None = None
        self._wndproc_ref: WNDPROC | None = None
        self._icons: list[wintypes.HICON] = []

        self._tracking_leave = False
        self._dragging = False
        self._drag_start_cursor = (0, 0)
        self._drag_start_win = (0, 0)
        self._pressed_target: str | None = None
        self._pressed_day: int | None = None

        self._hover_timer_active = False
        self._last_anim_time = 0.0
        self._glitter_timer_active = False
        self._anim_timer_running = False
        self._period_active = False
        self._glitter_start_time = 0.0
        self._glitter_burst_id = 0
        self._last_cursor_client: tuple[float, float] = (-1.0, -1.0)

        self._dpi: int = 96
        self._scale: float = 1.0
        self._phys_width: int = self.config.layout.window_width
        self._phys_height: int = self.config.layout.window_height

    @property
    def hwnd(self) -> wintypes.HWND | None:
        return self._hwnd

    @property
    def is_open(self) -> bool:
        return self._hwnd is not None

    @property
    def dpi(self) -> int:
        return self._dpi

    @property
    def scale(self) -> float:
        return self._scale

    @property
    def physical_size(self) -> tuple[int, int]:
        return (self._phys_width, self._phys_height)

    def _update_dpi_metrics(self, dpi: int) -> None:
        layout = self.config.layout
        valid_dpi = int(dpi) if dpi and dpi > 0 else 96
        scale = valid_dpi / 96.0
        self._dpi = valid_dpi
        self._scale = scale
        self._phys_width = round(layout.window_width * scale)
        self._phys_height = round(layout.window_height * scale)

    def _to_logical_point(self, lparam: int) -> tuple[float, float]:
        scale = self._scale if self._scale > 0.0 else 1.0
        return (
            float(signed_loword(lparam)) / scale,
            float(signed_hiword(lparam)) / scale,
        )

    def create(self, x: int | None = None, y: int | None = None, show: bool = True) -> None:
        """Initialize GDI+, create the layered window, render, and optionally show it."""
        if self._hwnd is not None:
            return

        enable_dpi_awareness()
        self._gdiplus = GdiplusSession()

        dpi = get_system_dpi()
        self._update_dpi_metrics(dpi)
        phys_w = self._phys_width
        phys_h = self._phys_height

        auto_center_x = x is None
        auto_center_y = y is None
        if auto_center_x or auto_center_y:
            work_left, work_top, work_right, work_bottom = get_monitor_work_area(None)
            work_w = work_right - work_left
            work_h = work_bottom - work_top
            if auto_center_x:
                x = work_left + (work_w - phys_w) // 2
            if auto_center_y:
                y = work_top + (work_h - phys_h) // 2

        self._hinstance = kernel32.GetModuleHandleW(None)
        self._class_name = f"PyGUIPopup_{uuid.uuid4().hex[:10]}"

        # Keep WNDPROC reference alive for the lifetime of the window.
        self._wndproc_ref = WNDPROC(self._wnd_proc)

        wc = WNDCLASSEXW()
        wc.cbSize = ctypes.sizeof(WNDCLASSEXW)
        wc.style = CS_HREDRAW | CS_VREDRAW
        wc.lpfnWndProc = self._wndproc_ref
        wc.cbClsExtra = 0
        wc.cbWndExtra = 0
        wc.hInstance = self._hinstance
        wc.hIcon = None
        wc.hCursor = user32.LoadCursorW(None, ctypes.c_void_p(IDC_ARROW))
        wc.hbrBackground = None
        wc.lpszMenuName = None
        wc.lpszClassName = self._class_name
        wc.hIconSm = None

        if not user32.RegisterClassExW(ctypes.byref(wc)):
            self._cleanup_resources()
            raise ctypes.WinError(ctypes.get_last_error())

        ex_style = WS_EX_LAYERED | WS_EX_APPWINDOW
        if self.config.topmost:
            ex_style |= WS_EX_TOPMOST

        hwnd = user32.CreateWindowExW(
            ex_style,
            self._class_name,
            self.config.title,
            WS_POPUP,
            x,
            y,
            phys_w,
            phys_h,
            None,
            None,
            self._hinstance,
            None,
        )
        if not hwnd:
            self._cleanup_resources()
            raise ctypes.WinError(ctypes.get_last_error())

        self._hwnd = hwnd
        _HWND_REGISTRY[int(hwnd)] = self

        actual_dpi = get_window_dpi(hwnd)
        if actual_dpi != self._dpi:
            self._update_dpi_metrics(actual_dpi)
            phys_w = self._phys_width
            phys_h = self._phys_height
            if auto_center_x or auto_center_y:
                work_left, work_top, work_right, work_bottom = get_monitor_work_area(hwnd)
                work_w = work_right - work_left
                work_h = work_bottom - work_top
                if auto_center_x:
                    x = work_left + (work_w - phys_w) // 2
                if auto_center_y:
                    y = work_top + (work_h - phys_h) // 2
                user32.SetWindowPos(hwnd, None, x, y, phys_w, phys_h, SWP_NOZORDER | SWP_NOACTIVATE)
            else:
                user32.SetWindowPos(hwnd, None, 0, 0, phys_w, phys_h, SWP_NOMOVE | SWP_NOZORDER | SWP_NOACTIVATE)

        self._surface = PremultipliedDIBSurface.create(phys_w, phys_h)
        self._apply_window_icons(hwnd)
        self.render_and_present()

        if show:
            user32.ShowWindow(hwnd, SW_SHOWNORMAL)
            user32.SetForegroundWindow(hwnd)
            user32.SetFocus(hwnd)

    def _apply_window_icons(self, hwnd: wintypes.HWND) -> None:
        """Create cute 32x32 and 64x64 HICONs via GDI+ and attach them to the window."""
        for size, icon_slot in ((32, ICON_SMALL), (64, ICON_BIG)):
            surf = render_cute_icon_surface(size)
            try:
                hicon = surf.create_hicon()
                if hicon and hicon.value:
                    self._icons.append(hicon)
                    user32.SendMessageW(hwnd, WM_SETICON, icon_slot, int(hicon.value))
            finally:
                surf.dispose()

    def render_and_present(self) -> None:
        """Re-render the premultiplied ARGB surface and push it via UpdateLayeredWindow."""
        if self._surface is None or self._hwnd is None:
            return

        self.renderer.render(self._surface, self.state, scale=self._scale)

        size = wintypes.SIZE(self._phys_width, self._phys_height)
        src_pt = wintypes.POINT(0, 0)
        blend = BLENDFUNCTION(AC_SRC_OVER, 0, 255, AC_SRC_ALPHA)

        screen_dc = user32.GetDC(None)
        try:
            ok = user32.UpdateLayeredWindow(
                self._hwnd,
                screen_dc,
                None,
                ctypes.byref(size),
                self._surface.hdc,
                ctypes.byref(src_pt),
                0,
                ctypes.byref(blend),
                ULW_ALPHA,
            )
            if not ok:
                raise ctypes.WinError(ctypes.get_last_error())
        finally:
            if screen_dc:
                user32.ReleaseDC(None, screen_dc)

    def run(self) -> int:
        """Create (if needed) and run the Win32 message loop until closed."""
        if self._hwnd is None:
            self.create()

        msg = wintypes.MSG()
        while True:
            ret = user32.GetMessageW(ctypes.byref(msg), None, 0, 0)
            if ret == 0:
                return int(msg.wParam)
            if ret == -1:
                raise ctypes.WinError(ctypes.get_last_error())
            user32.TranslateMessage(ctypes.byref(msg))
            user32.DispatchMessageW(ctypes.byref(msg))

    def close(self) -> None:
        """Destroy the window cleanly."""
        if self._hwnd is not None:
            user32.DestroyWindow(self._hwnd)

    def _set_high_res_timer(self, active: bool) -> None:
        if active == self._period_active:
            return
        if active:
            if winmm.timeBeginPeriod(1) == 0:
                self._period_active = True
        else:
            winmm.timeEndPeriod(1)
            self._period_active = False

    def _sync_anim_timer(self) -> None:
        should_run = self._hover_timer_active or self._glitter_timer_active
        if should_run and not self._anim_timer_running and self._hwnd is not None:
            self._set_high_res_timer(True)
            user32.SetTimer(self._hwnd, TIMER_HOVER_ANIM, 15, None)
            self._anim_timer_running = True
        elif not should_run and self._anim_timer_running and self._hwnd is not None:
            user32.KillTimer(self._hwnd, TIMER_HOVER_ANIM)
            self._anim_timer_running = False
            self._set_high_res_timer(False)
        elif not should_run and self._period_active:
            self._set_high_res_timer(False)

    def _start_hover_anim(self) -> None:
        target = 1.0 if self.state.pill_hovered else 0.0
        if abs(self.state.pill_hover_t - target) < 1e-4:
            self.state.pill_hover_t = target
            self._stop_hover_anim()
            return
        if not self._hover_timer_active:
            self._last_anim_time = time.perf_counter()
            self._hover_timer_active = True
            self._sync_anim_timer()

    def _stop_hover_anim(self) -> None:
        if self._hover_timer_active:
            self._hover_timer_active = False
            self._sync_anim_timer()

    def _advance_hover_state(self) -> None:
        now = time.perf_counter()
        dt_ms = max(0.0, (now - self._last_anim_time) * 1000.0)
        self._last_anim_time = now

        duration = max(1.0, self.config.hover_anim_ms)
        step = dt_ms / duration
        target = 1.0 if self.state.pill_hovered else 0.0

        if target > self.state.pill_hover_t:
            self.state.pill_hover_t = min(1.0, self.state.pill_hover_t + step)
        else:
            self.state.pill_hover_t = max(0.0, self.state.pill_hover_t - step)

        if abs(self.state.pill_hover_t - target) < 1e-3:
            self.state.pill_hover_t = target
            self._hover_timer_active = False

    def _step_hover_anim(self) -> None:
        self._advance_hover_state()
        self._sync_anim_timer()
        self.render_and_present()

    def _start_glitter_anim(self) -> None:
        self._glitter_start_time = time.perf_counter()
        if not self._glitter_timer_active:
            self._glitter_timer_active = True
            self._sync_anim_timer()

    def _stop_glitter_anim(self) -> None:
        if self._glitter_timer_active:
            self._glitter_timer_active = False
            self._sync_anim_timer()

    def _advance_glitter_state(self, elapsed_s: float) -> None:
        duration = max(0.2, self.state.glitter_duration_s)
        if elapsed_s >= duration:
            self.state.glitter_elapsed_s = duration
            self.state.glitter_active = False
            self._glitter_timer_active = False
        else:
            self.state.glitter_elapsed_s = max(0.0, elapsed_s)

    def _step_glitter_anim(self) -> None:
        elapsed = max(0.0, time.perf_counter() - self._glitter_start_time)
        self.advance_glitter(elapsed)

    def _step_animations(self) -> None:
        if self._hover_timer_active:
            self._advance_hover_state()
        if self._glitter_timer_active:
            elapsed = max(0.0, time.perf_counter() - self._glitter_start_time)
            self._advance_glitter_state(elapsed)
        self._sync_anim_timer()
        self.render_and_present()

    def advance_glitter(self, elapsed_s: float) -> None:
        """Advance the Today glitter burst to elapsed_s and stop cleanly once faded out."""
        self._advance_glitter_state(elapsed_s)
        self._sync_anim_timer()
        self.render_and_present()

    def _apply_view_navigation(self, new_year: int, new_month: int, *, present: bool = True) -> None:
        old_year = self.state.display_year
        old_month = self.state.display_month
        self.state.display_year = new_year
        self.state.display_month = new_month
        self.state.selected_date = clamp_selected_date(
            self.state.selected_date,
            old_year,
            old_month,
            new_year,
            new_month,
        )
        self.state.hovered_day = self._day_at_point(*self._last_cursor_client)
        if self.state.glitter_active and (
            new_year != self.state.today_date.year or new_month != self.state.today_date.month
        ):
            self.state.glitter_active = False
            self._stop_glitter_anim()
        if present:
            self.render_and_present()

    def _apply_nav_vk(self, vk: int) -> None:
        if vk == VK_LEFT:
            ny, nm = step_month(self.state.display_year, self.state.display_month, -1)
        elif vk == VK_RIGHT:
            ny, nm = step_month(self.state.display_year, self.state.display_month, 1)
        elif vk == VK_UP:
            ny, nm = step_year(self.state.display_year, self.state.display_month, 1)
        elif vk == VK_DOWN:
            ny, nm = step_year(self.state.display_year, self.state.display_month, -1)
        else:
            return
        self._apply_view_navigation(ny, nm, present=False)

    def navigate_month(self, delta: int) -> None:
        """Shift the displayed calendar month by delta, wrapping across years."""
        new_year, new_month = step_month(self.state.display_year, self.state.display_month, delta)
        self._apply_view_navigation(new_year, new_month)

    def navigate_year(self, delta: int) -> None:
        """Shift the displayed calendar year by delta while preserving the displayed month."""
        new_year, new_month = step_year(self.state.display_year, self.state.display_month, delta)
        self._apply_view_navigation(new_year, new_month)

    def _activate_pill(self) -> None:
        if not self.renderer.uses_custom_content:
            self.jump_to_today()
        else:
            self.render_and_present()
        if self.on_pill_click is not None:
            self.on_pill_click(self)

    def jump_to_today(self) -> None:
        """Jump to the current local month/year, focus today, and trigger the golden glitter burst."""
        today = self._today_provider()
        self.state.today_date = today
        self.state.display_year = today.year
        self.state.display_month = today.month
        self.state.selected_date = today
        self._glitter_burst_id += 1
        self.state.glitter_duration_s = max(0.2, self.config.glitter_duration_ms / 1000.0)
        self.state.glitter_elapsed_s = 0.0
        self.state.glitter_particles = generate_glitter_particles(self._glitter_burst_id)
        self.state.glitter_active = True
        self._start_glitter_anim()
        self.render_and_present()

    def _day_at_point(self, x: float, y: float) -> int | None:
        if self.renderer.uses_custom_content or x < 0 or y < 0:
            return None
        rc = hit_test_day_cell(x, y, self.config.layout)
        if rc is None:
            return None
        first_col, days_in_month = first_sunday_col_and_days(self.state.display_year, self.state.display_month)
        day = rc[0] * 7 + rc[1] - first_col + 1
        return day if 1 <= day <= days_in_month else None

    def _hit_test_interactive(self, x: float, y: float) -> bool:
        layout = self.config.layout
        if hit_test_close(x, y, layout):
            return True
        if hit_test_pill(x, y, layout, pressed=self.state.pill_pressed):
            return True
        if not self.renderer.uses_custom_content:
            if hit_test_prev_month(x, y, layout) or hit_test_next_month(x, y, layout):
                return True
            if self._day_at_point(x, y) is not None:
                return True
        if self.content_delegate is not None:
            if self.content_delegate.hit_test_content(x, y, content_rect(layout)):
                return True
        return False

    def _wnd_proc(self, hwnd: wintypes.HWND, msg: int, wparam: WPARAM, lparam: LPARAM) -> LRESULT:
        if msg == WM_ERASEBKGND:
            return 1

        if msg == WM_SETCURSOR:
            if (lparam & 0xFFFF) == HTCLIENT:
                x, y = self._last_cursor_client
                _set_cursor(IDC_HAND if self._hit_test_interactive(x, y) else IDC_ARROW)
                return 1

        if msg == WM_MOUSEMOVE:
            peek = wintypes.MSG()
            while user32.PeekMessageW(ctypes.byref(peek), hwnd, 0, 0, PM_NOREMOVE):
                if peek.message != WM_MOUSEMOVE:
                    break
                if not user32.PeekMessageW(ctypes.byref(peek), hwnd, 0, 0, PM_REMOVE):
                    break
                lparam = peek.lParam

            x, y = self._to_logical_point(lparam)
            self._last_cursor_client = (x, y)

            if not self._tracking_leave:
                tme = TRACKMOUSEEVENT(ctypes.sizeof(TRACKMOUSEEVENT), TME_LEAVE, hwnd, 0)
                if user32.TrackMouseEvent(ctypes.byref(tme)):
                    self._tracking_leave = True

            if self._dragging:
                pt = wintypes.POINT()
                if user32.GetCursorPos(ctypes.byref(pt)):
                    new_x = self._drag_start_win[0] + (pt.x - self._drag_start_cursor[0])
                    new_y = self._drag_start_win[1] + (pt.y - self._drag_start_cursor[1])
                    user32.SetWindowPos(
                        hwnd,
                        None,
                        new_x,
                        new_y,
                        0,
                        0,
                        SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE,
                    )
                return 0

            self._handle_pointer_move(x, y)
            return 0

        if msg == WM_MOUSELEAVE:
            self._tracking_leave = False
            self._last_cursor_client = (-1.0, -1.0)
            if self._pressed_target is None and not self._dragging:
                changed = (
                    self.state.close_hovered
                    or self.state.pill_hovered
                    or self.state.prev_hovered
                    or self.state.next_hovered
                    or self.state.hovered_day is not None
                )
                self.state.close_hovered = False
                self.state.pill_hovered = False
                self.state.prev_hovered = False
                self.state.next_hovered = False
                self.state.hovered_day = None
                self._start_hover_anim()
                if changed:
                    self.render_and_present()
            return 0

        if msg == WM_LBUTTONDOWN:
            x, y = self._to_logical_point(lparam)
            self._handle_lbutton_down(hwnd, x, y)
            return 0

        if msg == WM_LBUTTONUP:
            x, y = self._to_logical_point(lparam)
            self._handle_lbutton_up(x, y)
            return 0

        if msg == WM_DPICHANGED:
            self._handle_dpi_changed(hwnd, wparam, lparam)
            return 0

        if msg == WM_CAPTURECHANGED:
            self._dragging = False
            self._pressed_target = None
            self._pressed_day = None
            changed = (
                self.state.close_pressed
                or self.state.pill_pressed
                or self.state.prev_pressed
                or self.state.next_pressed
            )
            self.state.close_pressed = False
            self.state.pill_pressed = False
            self.state.prev_pressed = False
            self.state.next_pressed = False
            if changed:
                self.render_and_present()
            return 0

        if msg == WM_TIMER:
            if wparam == TIMER_HOVER_ANIM:
                self._step_animations()
                return 0
            if wparam == TIMER_GLITTER_ANIM:
                self._step_glitter_anim()
                return 0

        if msg in (WM_KEYDOWN, WM_SYSKEYDOWN):
            if wparam == VK_ESCAPE:
                self.close()
                return 0

        if msg == WM_KEYDOWN:
            is_repeat = (lparam & (1 << 30)) != 0
            if wparam in (VK_SPACE, VK_HOME):
                if not is_repeat:
                    self._activate_pill()
                return 0
            if not self.renderer.uses_custom_content:
                if wparam in (VK_LEFT, VK_RIGHT, VK_UP, VK_DOWN):
                    self._apply_nav_vk(wparam)
                    peek = wintypes.MSG()
                    while user32.PeekMessageW(ctypes.byref(peek), hwnd, 0, 0, PM_NOREMOVE):
                        if peek.message != WM_KEYDOWN or peek.wParam not in (VK_LEFT, VK_RIGHT, VK_UP, VK_DOWN):
                            break
                        if not user32.PeekMessageW(ctypes.byref(peek), hwnd, 0, 0, PM_REMOVE):
                            break
                        self._apply_nav_vk(peek.wParam)
                    self.render_and_present()
                    return 0

        if msg == WM_DESTROY:
            self._stop_hover_anim()
            self._stop_glitter_anim()
            if self.on_close is not None:
                self.on_close(self)
            self._cleanup_resources()
            if self.quit_on_destroy:
                user32.PostQuitMessage(0)
            return 0

        if msg == WM_NCDESTROY:
            _HWND_REGISTRY.pop(int(hwnd), None)
            self._hwnd = None
            if self._class_name and self._hinstance:
                user32.UnregisterClassW(self._class_name, self._hinstance)
                self._class_name = None
            return 0

        return user32.DefWindowProcW(hwnd, msg, wparam, lparam)

    def _handle_dpi_changed(self, hwnd: wintypes.HWND, wparam: WPARAM, lparam: LPARAM) -> None:
        new_dpi = int(wparam & 0xFFFF)
        if new_dpi <= 0:
            new_dpi = get_window_dpi(hwnd)

        old_rect = wintypes.RECT()
        has_old_rect = bool(user32.GetWindowRect(hwnd, ctypes.byref(old_rect)))

        self._update_dpi_metrics(new_dpi)
        phys_w = self._phys_width
        phys_h = self._phys_height

        if self._surface is None or self._surface.width != phys_w or self._surface.height != phys_h:
            if self._surface is not None:
                self._surface.dispose()
                self._surface = None
            self._surface = PremultipliedDIBSurface.create(phys_w, phys_h)

        if lparam:
            suggested = ctypes.cast(lparam, ctypes.POINTER(wintypes.RECT)).contents
            new_x = int(suggested.left)
            new_y = int(suggested.top)
            if self._dragging and has_old_rect:
                dx = new_x - int(old_rect.left)
                dy = new_y - int(old_rect.top)
                self._drag_start_win = (self._drag_start_win[0] + dx, self._drag_start_win[1] + dy)
            user32.SetWindowPos(
                hwnd,
                None,
                new_x,
                new_y,
                phys_w,
                phys_h,
                SWP_NOZORDER | SWP_NOACTIVATE,
            )
        else:
            user32.SetWindowPos(
                hwnd,
                None,
                0,
                0,
                phys_w,
                phys_h,
                SWP_NOMOVE | SWP_NOZORDER | SWP_NOACTIVATE,
            )

        self.render_and_present()

    def _handle_pointer_move(self, x: float, y: float) -> None:
        layout = self.config.layout
        in_close = hit_test_close(x, y, layout)
        in_pill = hit_test_pill(x, y, layout, pressed=self.state.pill_pressed)
        if self._pressed_target == "pill":
            in_pill = in_pill or hit_test_pill(x, y, layout, pressed=False)

        use_cal = not self.renderer.uses_custom_content
        in_prev = hit_test_prev_month(x, y, layout) if use_cal else False
        in_next = hit_test_next_month(x, y, layout) if use_cal else False
        day_hover = self._day_at_point(x, y) if use_cal else None

        prev = (
            self.state.close_hovered,
            self.state.close_pressed,
            self.state.pill_hovered,
            self.state.pill_pressed,
            self.state.prev_hovered,
            self.state.prev_pressed,
            self.state.next_hovered,
            self.state.next_pressed,
            self.state.hovered_day,
        )

        if self._pressed_target == "close":
            self.state.close_pressed = in_close
            self.state.close_hovered = in_close
        elif self._pressed_target == "pill":
            self.state.pill_pressed = in_pill
            self.state.pill_hovered = in_pill
        elif self._pressed_target == "prev":
            self.state.prev_pressed = in_prev
            self.state.prev_hovered = in_prev
        elif self._pressed_target == "next":
            self.state.next_pressed = in_next
            self.state.next_hovered = in_next
        elif self._pressed_target == "day":
            self.state.hovered_day = day_hover
        else:
            self.state.close_hovered = in_close
            self.state.pill_hovered = in_pill
            self.state.prev_hovered = in_prev
            self.state.next_hovered = in_next
            self.state.hovered_day = day_hover

        curr = (
            self.state.close_hovered,
            self.state.close_pressed,
            self.state.pill_hovered,
            self.state.pill_pressed,
            self.state.prev_hovered,
            self.state.prev_pressed,
            self.state.next_hovered,
            self.state.next_pressed,
            self.state.hovered_day,
        )
        if curr != prev:
            self._start_hover_anim()
            self.render_and_present()

    def _handle_lbutton_down(self, hwnd: wintypes.HWND, x: float, y: float) -> None:
        layout = self.config.layout

        if hit_test_close(x, y, layout):
            self._pressed_target = "close"
            self.state.close_pressed = True
            self.state.close_hovered = True
            user32.SetCapture(hwnd)
            self.render_and_present()
            return

        if hit_test_pill(x, y, layout, pressed=False):
            self._pressed_target = "pill"
            self.state.pill_pressed = True
            self.state.pill_hovered = True
            user32.SetCapture(hwnd)
            self.render_and_present()
            return

        if not self.renderer.uses_custom_content:
            if hit_test_prev_month(x, y, layout):
                self._pressed_target = "prev"
                self.state.prev_pressed = True
                self.state.prev_hovered = True
                user32.SetCapture(hwnd)
                self.render_and_present()
                return

            if hit_test_next_month(x, y, layout):
                self._pressed_target = "next"
                self.state.next_pressed = True
                self.state.next_hovered = True
                user32.SetCapture(hwnd)
                self.render_and_present()
                return

            day = self._day_at_point(x, y)
            if day is not None:
                self._pressed_target = "day"
                self._pressed_day = day
                self.state.hovered_day = day
                user32.SetCapture(hwnd)
                self.render_and_present()
                return

        if hit_test_header_drag(x, y, layout):
            cur = wintypes.POINT()
            rect = wintypes.RECT()
            if user32.GetCursorPos(ctypes.byref(cur)) and user32.GetWindowRect(hwnd, ctypes.byref(rect)):
                self._dragging = True
                self._drag_start_cursor = (cur.x, cur.y)
                self._drag_start_win = (rect.left, rect.top)
                user32.SetCapture(hwnd)
            return

    def _handle_lbutton_up(self, x: float, y: float) -> None:
        if self._dragging:
            self._dragging = False
            user32.ReleaseCapture()
            return

        if self._pressed_target is None:
            return

        target = self._pressed_target
        pressed_day = self._pressed_day
        self._pressed_target = None
        self._pressed_day = None
        user32.ReleaseCapture()

        layout = self.config.layout
        if target == "close":
            was_inside = hit_test_close(x, y, layout)
            self.state.close_pressed = False
            self.state.close_hovered = was_inside
            if was_inside:
                self.close()
                return
            self.render_and_present()
            return

        if target == "prev":
            was_inside = hit_test_prev_month(x, y, layout)
            self.state.prev_pressed = False
            self.state.prev_hovered = was_inside
            if was_inside:
                self.navigate_month(-1)
            else:
                self.render_and_present()
            return

        if target == "next":
            was_inside = hit_test_next_month(x, y, layout)
            self.state.next_pressed = False
            self.state.next_hovered = was_inside
            if was_inside:
                self.navigate_month(1)
            else:
                self.render_and_present()
            return

        if target == "day":
            day = self._day_at_point(x, y)
            self.state.hovered_day = day
            if day is not None and day == pressed_day:
                self.state.selected_date = datetime.date(self.state.display_year, self.state.display_month, day)
            self.render_and_present()
            return

        if target == "pill":
            was_inside = hit_test_pill(x, y, layout, pressed=True) or hit_test_pill(x, y, layout, pressed=False)
            self.state.pill_pressed = False
            self.state.pill_hovered = was_inside
            self._start_hover_anim()
            if was_inside:
                self._activate_pill()
            else:
                self.render_and_present()

    def _cleanup_resources(self) -> None:
        self._set_high_res_timer(False)
        self.renderer.dispose()

        for hicon in self._icons:
            user32.DestroyIcon(hicon)
        self._icons.clear()

        if self._surface is not None:
            self._surface.dispose()
            self._surface = None

        if self._gdiplus is not None:
            self._gdiplus.close()
            self._gdiplus = None


def run_popup(
    config: PopupConfig | None = None,
    *,
    on_pill_click: Callable[[LayeredPopupWindow], None] | None = None,
    on_close: Callable[[LayeredPopupWindow], None] | None = None,
    content_delegate: PopupContentDelegate | None = None,
    paint_content_fn: ContentPainter | None = None,
) -> int:
    """Convenience entry point to create and run the popup window."""
    window = LayeredPopupWindow(
        config=config,
        on_pill_click=on_pill_click,
        on_close=on_close,
        content_delegate=content_delegate,
        paint_content_fn=paint_content_fn,
    )
    return window.run()
