#![cfg_attr(not(debug_assertions), windows_subsystem = "windows")]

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
    hit_test_close_button, hit_test_content, hit_test_header_drag, hit_test_pill_button, Point,
    UiState, WINDOW_HEIGHT, WINDOW_WIDTH,
};
use crate::presenter::Presenter;
use crate::renderer::render_popup;
use crate::text::TextRenderer;

/// Frame interval (~120 Hz cap) used only during the ~140ms hover animation.
const ANIM_FRAME_INTERVAL: Duration = Duration::from_millis(8);

struct App {
    window: Option<Arc<Window>>,
    presenter: Option<Presenter>,
    pixmap: Option<Pixmap>,
    text_renderer: TextRenderer,
    ui_state: UiState,
    scale_factor: f64,
    manual_drag_anchor: Option<Point>,
    last_frame_time: Instant,
    next_anim_frame: Option<Instant>,
}

impl App {
    fn new() -> Self {
        Self {
            window: None,
            presenter: None,
            pixmap: None,
            text_renderer: TextRenderer::new(),
            ui_state: UiState::default(),
            scale_factor: 1.0,
            manual_drag_anchor: None,
            last_frame_time: Instant::now(),
            next_anim_frame: None,
        }
    }

    fn request_redraw(&self) {
        if let Some(window) = &self.window {
            window.request_redraw();
        }
    }

    fn update_cursor_icon(&self) {
        if let Some(window) = &self.window {
            let icon = if self.ui_state.close_hovered || self.ui_state.pill_hovered {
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
            render_popup(
                pixmap,
                &self.ui_state,
                &self.text_renderer,
                self.scale_factor as f32,
            );
            if let Err(err) = presenter.present(pixmap) {
                eprintln!("Present error: {err}");
            }
        }

        if self.ui_state.is_animating() {
            self.next_anim_frame = Some(now + ANIM_FRAME_INTERVAL);
        } else {
            self.next_anim_frame = None;
        }
    }

    /// Hook invoked when the bottom pill button is clicked.
    fn on_pill_clicked(&mut self) {
        // Ready to hook into calendar navigation (e.g., jump to today).
    }

    /// Hook invoked when the middle content area (`CONTENT_RECT`) is clicked.
    fn on_content_clicked(&mut self, _pt: Point) {
        // Ready for custom interactive cells in `paint_content` / `hit_test_content`.
    }
}

impl ApplicationHandler for App {
    fn resumed(&mut self, event_loop: &ActiveEventLoop) {
        if self.window.is_some() {
            return;
        }

        let mut attrs = WindowAttributes::default()
            .with_title("Popup Card")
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
                if event.state == ElementState::Pressed
                    && matches!(event.logical_key, Key::Named(NamedKey::Escape))
                {
                    event_loop.exit();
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
                } else if hit_test_pill_button(pt, self.ui_state.pill_pressed) {
                    self.ui_state.pill_pressed = true;
                    self.ui_state.pill_hover_t = 0.0;
                    self.request_redraw();
                } else if hit_test_header_drag(pt) {
                    // Never start a drag from the close button (already excluded above).
                    if let Some(window) = &self.window {
                        if window.drag_window().is_err() {
                            self.manual_drag_anchor = Some(pt);
                        }
                    }
                } else if hit_test_content(pt) {
                    self.on_content_clicked(pt);
                }
            }

            WindowEvent::MouseInput {
                state: ElementState::Released,
                button: MouseButton::Left,
                ..
            } => {
                self.manual_drag_anchor = None;

                let was_close_pressed = self.ui_state.close_pressed;
                let was_pill_pressed = self.ui_state.pill_pressed;
                self.ui_state.close_pressed = false;
                self.ui_state.pill_pressed = false;

                if let Some(pt) = self.ui_state.cursor_pos {
                    self.ui_state.update_hover(Some(pt));
                    self.update_cursor_icon();

                    if was_close_pressed && hit_test_close_button(pt) {
                        event_loop.exit();
                        return;
                    }
                    if was_pill_pressed && hit_test_pill_button(pt, false) {
                        self.on_pill_clicked();
                    }
                }

                if was_close_pressed || was_pill_pressed {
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

fn main() {
    let event_loop = EventLoop::new().expect("failed to create event loop");
    let mut app = App::new();
    event_loop.run_app(&mut app).expect("event loop failed");
}
