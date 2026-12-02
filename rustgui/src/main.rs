#![cfg_attr(not(debug_assertions), windows_subsystem = "windows")]

mod calendar;
mod geometry;
mod icon;
mod presenter;
mod renderer;
mod text;

use std::sync::Arc;
use std::time::{Duration, Instant};

use tiny_skia::Pixmap;
use winit::application::ApplicationHandler;
use winit::dpi::{LogicalSize, PhysicalPosition};
use winit::event::{ElementState, MouseButton, WindowEvent};
use winit::event_loop::{ActiveEventLoop, ControlFlow, EventLoop};
use winit::keyboard::{Key, NamedKey};
#[cfg(target_os = "windows")]
use winit::platform::windows::WindowAttributesExtWindows;
use winit::window::{CursorIcon, Window, WindowAttributes, WindowId};

use crate::geometry::{
    hit_test_close_button, hit_test_header_drag, hit_test_next_month_button,
    hit_test_pill_button, hit_test_prev_month_button, Point, UiState, WINDOW_HEIGHT, WINDOW_WIDTH,
};
use crate::presenter::Presenter;
use crate::renderer::{render_popup_cached, RenderCache};
use crate::text::TextRenderer;

#[cfg(target_os = "windows")]
#[link(name = "winmm")]
extern "system" {
    fn timeBeginPeriod(uPeriod: u32) -> u32;
    fn timeEndPeriod(uPeriod: u32) -> u32;
}

/// Frame interval (~120 Hz) used during the ~140ms pill hover transition.
const HOVER_ANIM_INTERVAL: Duration = Duration::from_millis(8);
/// Frame interval (~60 fps) used during the ~1.8s golden glitter burst.
const GLITTER_ANIM_INTERVAL: Duration = Duration::from_millis(16);

struct App {
    window: Option<Arc<Window>>,
    presenter: Option<Presenter>,
    pixmap: Option<Pixmap>,
    render_cache: RenderCache,
    text_renderer: TextRenderer,
    ui_state: UiState,
    scale_factor: f64,
    manual_drag_anchor: Option<Point>,
    last_frame_time: Instant,
    next_anim_frame: Option<Instant>,
    high_res_timer_active: bool,
}

impl App {
    fn new() -> Self {
        Self {
            window: None,
            presenter: None,
            pixmap: None,
            render_cache: RenderCache::default(),
            text_renderer: TextRenderer::new(),
            ui_state: UiState::default(),
            scale_factor: 1.0,
            manual_drag_anchor: None,
            last_frame_time: Instant::now(),
            next_anim_frame: None,
            high_res_timer_active: false,
        }
    }

    fn set_high_res_timer(&mut self, active: bool) {
        if self.high_res_timer_active == active {
            return;
        }
        #[cfg(target_os = "windows")]
        unsafe {
            if active {
                if timeBeginPeriod(1) == 0 {
                    self.high_res_timer_active = true;
                }
            } else {
                timeEndPeriod(1);
                self.high_res_timer_active = false;
            }
        }
        #[cfg(not(target_os = "windows"))]
        {
            self.high_res_timer_active = active;
        }
    }

    fn request_redraw(&self) {
        if let Some(window) = &self.window {
            window.request_redraw();
        }
    }

    fn update_cursor_icon(&self) {
        if let Some(window) = &self.window {
            let icon = if self.ui_state.is_pointer_hovered() {
                CursorIcon::Pointer
            } else {
                CursorIcon::Default
            };
            window.set_cursor(icon);
        }
    }

    fn ensure_pixmap(&mut self, width: u32, height: u32) {
        let needs_alloc = match &self.pixmap {
            Some(pm) => pm.width() != width || pm.height() != height,
            None => true,
        };
        if needs_alloc && width > 0 && height > 0 {
            self.pixmap = Pixmap::new(width, height);
        }
    }

    fn redraw(&mut self) {
        let now = Instant::now();
        let dt = now
            .saturating_duration_since(self.last_frame_time)
            .as_secs_f32()
            .min(0.1);
        self.last_frame_time = now;

        self.ui_state.advance_animation(dt);

        let Some(window) = self.window.as_ref() else {
            return;
        };
        let phys = window.inner_size();
        self.ensure_pixmap(phys.width, phys.height);

        if let (Some(pixmap), Some(presenter)) = (self.pixmap.as_mut(), self.presenter.as_mut()) {
            render_popup_cached(
                pixmap,
                &self.ui_state,
                &self.text_renderer,
                self.scale_factor as f32,
                &mut self.render_cache,
            );
            if let Err(err) = presenter.present(pixmap) {
                eprintln!("Present error: {err}");
            }
        }

        if self.ui_state.is_animating() {
            self.set_high_res_timer(true);
            let interval = if self.ui_state.glitter_active && !self.ui_state.pill_hovered {
                GLITTER_ANIM_INTERVAL
            } else {
                HOVER_ANIM_INTERVAL
            };
            self.next_anim_frame = Some(now + interval);
        } else {
            self.set_high_res_timer(false);
            self.next_anim_frame = None;
        }
    }

    /// Invoked when the bottom `Today` pill button is clicked.
    fn on_pill_clicked(&mut self) {
        self.ui_state.jump_to_today();
        self.update_cursor_icon();
    }
}

impl ApplicationHandler for App {
    fn resumed(&mut self, event_loop: &ActiveEventLoop) {
        if self.window.is_some() {
            return;
        }

        let mut attrs = WindowAttributes::default()
            .with_title("rustgui")
            .with_inner_size(LogicalSize::new(WINDOW_WIDTH as f64, WINDOW_HEIGHT as f64))
            .with_resizable(false)
            .with_decorations(false)
            .with_transparent(true)
            .with_window_icon(icon::build_window_icon(64));

        #[cfg(target_os = "windows")]
        {
            attrs = attrs.with_taskbar_icon(icon::build_window_icon(256));
        }

        // Center on the primary monitor if known.
        if let Some(monitor) = event_loop
            .primary_monitor()
            .or_else(|| event_loop.available_monitors().next())
        {
            let m_pos = monitor.position();
            let m_size = monitor.size();
            let scale = monitor.scale_factor();
            let win_w = (WINDOW_WIDTH as f64 * scale).round() as i32;
            let win_h = (WINDOW_HEIGHT as f64 * scale).round() as i32;
            let x = m_pos.x + (m_size.width as i32 - win_w) / 2;
            let y = m_pos.y + (m_size.height as i32 - win_h) / 2;
            attrs = attrs.with_position(PhysicalPosition::new(x, y));
        }

        let window = Arc::new(
            event_loop
                .create_window(attrs)
                .expect("failed to create transparent frameless window"),
        );
        self.scale_factor = window.scale_factor();

        let presenter = Presenter::new(window.clone()).expect("failed to initialize presenter");
        self.presenter = Some(presenter);
        self.window = Some(window.clone());

        // Render initial frame immediately so layered surface is populated before/on show.
        self.redraw();
        window.focus_window();
        window.request_redraw();
    }

    fn window_event(
        &mut self,
        event_loop: &ActiveEventLoop,
        _window_id: WindowId,
        event: WindowEvent,
    ) {
        match event {
            WindowEvent::CloseRequested => {
                event_loop.exit();
            }

            WindowEvent::ScaleFactorChanged { scale_factor, .. } => {
                self.scale_factor = scale_factor;
                self.request_redraw();
            }

            WindowEvent::Resized(_) => {
                self.request_redraw();
            }

            WindowEvent::KeyboardInput { event, .. } => {
                if event.state == ElementState::Pressed {
                    match &event.logical_key {
                        Key::Named(NamedKey::Escape) => {
                            event_loop.exit();
                        }
                        Key::Named(NamedKey::ArrowLeft) => {
                            self.ui_state.navigate_prev_month();
                            self.update_cursor_icon();
                            self.request_redraw();
                        }
                        Key::Named(NamedKey::ArrowRight) => {
                            self.ui_state.navigate_next_month();
                            self.update_cursor_icon();
                            self.request_redraw();
                        }
                        Key::Named(NamedKey::ArrowUp) => {
                            self.ui_state.navigate_year(1);
                            self.update_cursor_icon();
                            self.request_redraw();
                        }
                        Key::Named(NamedKey::ArrowDown) => {
                            self.ui_state.navigate_year(-1);
                            self.update_cursor_icon();
                            self.request_redraw();
                        }
                        Key::Named(NamedKey::Space) | Key::Named(NamedKey::Home) => {
                            if !event.repeat {
                                self.last_frame_time = Instant::now();
                                self.on_pill_clicked();
                                self.request_redraw();
                            }
                        }
                        Key::Character(s) if s.as_str() == " " => {
                            if !event.repeat {
                                self.last_frame_time = Instant::now();
                                self.on_pill_clicked();
                                self.request_redraw();
                            }
                        }
                        _ => {}
                    }
                }
            }

            WindowEvent::CursorMoved { position, .. } => {
                let logical = position.to_logical::<f64>(self.scale_factor);
                let pt = Point::new(logical.x as f32, logical.y as f32);

                // Fallback manual drag when `window.drag_window()` is unavailable.
                if let Some(anchor) = self.manual_drag_anchor {
                    if let Some(window) = &self.window {
                        if let Ok(outer) = window.outer_position() {
                            let dx = ((pt.x - anchor.x) as f64 * self.scale_factor).round() as i32;
                            let dy = ((pt.y - anchor.y) as f64 * self.scale_factor).round() as i32;
                            if dx != 0 || dy != 0 {
                                window.set_outer_position(PhysicalPosition::new(
                                    outer.x + dx,
                                    outer.y + dy,
                                ));
                            }
                        }
                    }
                    return;
                }

                let prev_anim = self.ui_state.is_animating();
                if self.ui_state.update_hover(Some(pt)) {
                    self.last_frame_time = Instant::now();
                    self.update_cursor_icon();
                    self.request_redraw();
                } else if !prev_anim && self.ui_state.is_animating() {
                    self.request_redraw();
                }
            }

            WindowEvent::CursorLeft { .. } => {
                if self.ui_state.update_hover(None) {
                    self.last_frame_time = Instant::now();
                    self.update_cursor_icon();
                    self.request_redraw();
                }
            }

            WindowEvent::MouseInput {
                state: ElementState::Pressed,
                button: MouseButton::Left,
                ..
            } => {
                let Some(pt) = self.ui_state.cursor_pos else {
                    return;
                };

                if hit_test_close_button(pt) {
                    self.ui_state.close_pressed = true;
                    self.request_redraw();
                } else if hit_test_prev_month_button(pt) {
                    self.ui_state.prev_pressed = true;
                    self.request_redraw();
                } else if hit_test_next_month_button(pt) {
                    self.ui_state.next_pressed = true;
                    self.request_redraw();
                } else if hit_test_pill_button(pt, self.ui_state.pill_pressed) {
                    self.ui_state.pill_pressed = true;
                    self.ui_state.pill_hover_t = 0.0;
                    self.request_redraw();
                } else if hit_test_header_drag(pt) {
                    // Never start a drag from close, `<`, or `>` buttons (already excluded above).
                    if let Some(window) = &self.window {
                        if window.drag_window().is_err() {
                            self.manual_drag_anchor = Some(pt);
                        }
                    }
                } else if let Some(day) = self.ui_state.day_at_point(pt) {
                    self.ui_state.pressed_day = Some(day);
                }
            }

            WindowEvent::MouseInput {
                state: ElementState::Released,
                button: MouseButton::Left,
                ..
            } => {
                self.manual_drag_anchor = None;

                let was_close_pressed = self.ui_state.close_pressed;
                let was_prev_pressed = self.ui_state.prev_pressed;
                let was_next_pressed = self.ui_state.next_pressed;
                let was_pill_pressed = self.ui_state.pill_pressed;
                let was_pressed_day = self.ui_state.pressed_day;

                self.ui_state.close_pressed = false;
                self.ui_state.prev_pressed = false;
                self.ui_state.next_pressed = false;
                self.ui_state.pill_pressed = false;
                self.ui_state.pressed_day = None;

                if let Some(pt) = self.ui_state.cursor_pos {
                    self.ui_state.update_hover(Some(pt));
                    self.update_cursor_icon();

                    if was_close_pressed && hit_test_close_button(pt) {
                        event_loop.exit();
                        return;
                    }
                    if was_prev_pressed && hit_test_prev_month_button(pt) {
                        self.ui_state.navigate_prev_month();
                    } else if was_next_pressed && hit_test_next_month_button(pt) {
                        self.ui_state.navigate_next_month();
                    } else if was_pill_pressed && hit_test_pill_button(pt, false) {
                        self.last_frame_time = Instant::now();
                        self.on_pill_clicked();
                    } else if let Some(day) = was_pressed_day {
                        if self.ui_state.day_at_point(pt) == Some(day) {
                            self.ui_state.select_day(day);
                        }
                    }
                }

                if was_close_pressed
                    || was_prev_pressed
                    || was_next_pressed
                    || was_pill_pressed
                    || was_pressed_day.is_some()
                {
                    self.last_frame_time = Instant::now();
                    self.request_redraw();
                }
            }

            WindowEvent::RedrawRequested => {
                self.redraw();
            }

            _ => {}
        }
    }

    fn about_to_wait(&mut self, event_loop: &ActiveEventLoop) {
        if let Some(next_frame) = self.next_anim_frame {
            let now = Instant::now();
            if now >= next_frame {
                self.request_redraw();
            }
            event_loop.set_control_flow(ControlFlow::WaitUntil(next_frame));
        } else {
            event_loop.set_control_flow(ControlFlow::Wait);
        }
    }
}

impl Drop for App {
    fn drop(&mut self) {
        self.set_high_res_timer(false);
    }
}

fn main() {
    let event_loop = EventLoop::new().expect("failed to create event loop");
    let mut app = App::new();
    event_loop.run_app(&mut app).expect("event loop failed");
}
