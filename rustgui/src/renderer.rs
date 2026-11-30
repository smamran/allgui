//! CPU anti-aliased 2D rendering using `tiny-skia` into a premultiplied RGBA `Pixmap`.

use tiny_skia::{
    Color, FillRule, GradientStop, LineCap, LineJoin, LinearGradient, Mask, Paint, Path,
    PathBuilder, Pixmap, Point as SkPoint, RadialGradient, SpreadMode, Stroke, Transform,
};

use crate::geometry::{
    active_pill_rect, ring_centers_x, Rect, UiState, BODY_RECT, CARD_CORNER_RADIUS, CARD_RECT,
    CLOSE_BUTTON_CENTER, CLOSE_BUTTON_RADIUS, CLOSE_BUTTON_RECT, CONTENT_RECT, GROMMET_RADIUS,
    GROMMET_RIM_RADIUS, HEADER_RECT, PILL_RADIUS, RING_PENETRATE, RING_PROTRUDE_TOP, RING_WIDTH,
};
use crate::text::{TextRenderer, PILL_FONT_SIZE_PX};

/// Cubic Bezier approximation constant for a 90-degree circular arc.
const KAPPA: f32 = 0.552_284_75;

/// Modular hook to render custom content inside the middle dark body (`x=56, y=140, w=380, h=385`).
/// Left clean and empty by default so calendar grids, dates, or interactive cells can be plugged in later.
pub fn paint_content(
    _pixmap: &mut Pixmap,
    _content_rect: Rect,
    _state: &UiState,
    _transform: Transform,
) {
    // Intentionally empty by default; ready for custom content rendering.
}

/// Renders the entire popup window into `pixmap` (premultiplied RGBA) at `scale_factor`.
pub fn render_popup(
    pixmap: &mut Pixmap,
    state: &UiState,
    text: &TextRenderer,
    scale_factor: f32,
) {
    pixmap.fill(Color::TRANSPARENT);

    let transform = Transform::from_scale(scale_factor, scale_factor);

    // 1. Card Outer Drop Shadow
    draw_card_shadow(pixmap, transform);

    // 2. Main Dark Body + Modular Content Hook
    draw_main_body(pixmap, state, transform);

    // 3. Top Red Gradient Header
    draw_red_header(pixmap, transform);

    // 4. Four Metallic Binding Rings & Grommets
    draw_binding_rings(pixmap, transform);

    // 5. Subtle Top-Right Close ("X") Button
    draw_close_button(pixmap, state, transform);

    // 6. Bottom Overlapping Yellow Pill Button
    draw_pill_button(pixmap, state, text, transform, scale_factor);
}

fn draw_card_shadow(pixmap: &mut Pixmap, transform: Transform) {
    let mut paint = Paint::default();
    paint.anti_alias = true;

    for i in (1..=18).rev() {
        let ratio = i as f32 / 18.0;
        let spread = 24.0 * ratio;
        let offset_y = 10.0;
        let alpha = ((1.0 - ratio).powi(2) * 26.0).round() as u8;
        if alpha == 0 {
            continue;
        }

        let shadow_rect = CARD_RECT.expand_edges(
            -0.85 * spread,
            -0.45 * spread + offset_y,
            0.85 * spread,
            spread + offset_y,
        );
        let radius = CARD_CORNER_RADIUS + 0.45 * spread;

        if let Some(path) = build_rounded_rect_path(shadow_rect, radius) {
            paint.set_color_rgba8(0, 0, 0, alpha);
            pixmap.fill_path(&path, &paint, FillRule::Winding, transform, None);
        }
    }
}

fn draw_main_body(pixmap: &mut Pixmap, state: &UiState, transform: Transform) {
    // Square top corners (y = 124), rounded bottom corners (radius = 22.0).
    if let Some(body_path) = build_bottom_rounded_rect_path(BODY_RECT, CARD_CORNER_RADIUS) {
        let gradient = LinearGradient::new(
            SkPoint::from_xy(BODY_RECT.x, BODY_RECT.y),
            SkPoint::from_xy(BODY_RECT.x, BODY_RECT.bottom()),
            vec![
                GradientStop::new(0.0, Color::from_rgba8(0x13, 0x14, 0x18, 255)),
                GradientStop::new(1.0, Color::from_rgba8(0x0B, 0x0C, 0x0F, 255)),
            ],
            SpreadMode::Pad,
            Transform::identity(),
        );
        if let Some(shader) = gradient {
            let paint = Paint {
                shader,
                anti_alias: true,
                ..Paint::default()
            };
            pixmap.fill_path(&body_path, &paint, FillRule::Winding, transform, None);
        }
    }

    // 1px subtle top seam highlight at y = 124.5 with RGBA(255, 255, 255, 14).
    let mut seam_pb = PathBuilder::new();
    seam_pb.move_to(BODY_RECT.x + 0.6, BODY_RECT.y + 0.5);
    seam_pb.line_to(BODY_RECT.right() - 0.6, BODY_RECT.y + 0.5);
    if let Some(seam_path) = seam_pb.finish() {
        let mut paint = Paint::default();
        paint.anti_alias = true;
        paint.set_color_rgba8(255, 255, 255, 14);
        let stroke = Stroke {
            width: 1.0,
            ..Stroke::default()
        };
        pixmap.stroke_path(&seam_path, &paint, &stroke, transform, None);
    }

    // 1px subtle inner border along left, bottom rounded arc, and right edges (0.6px inset).
    let inset = 0.6;
    let r = (CARD_CORNER_RADIUS - inset).max(0.0);
    let left = BODY_RECT.x + inset;
    let right = BODY_RECT.right() - inset;
    let top = BODY_RECT.y;
    let bottom = BODY_RECT.bottom() - inset;
    let k = KAPPA * r;

    let mut border_pb = PathBuilder::new();
    border_pb.move_to(left, top);
    border_pb.line_to(left, bottom - r);
    border_pb.cubic_to(left, bottom - r + k, left + r - k, bottom, left + r, bottom);
    border_pb.line_to(right - r, bottom);
    border_pb.cubic_to(
        right - r + k,
        bottom,
        right,
        bottom - r + k,
        right,
        bottom - r,
    );
    border_pb.line_to(right, top);

    if let Some(border_path) = border_pb.finish() {
        let mut paint = Paint::default();
        paint.anti_alias = true;
        paint.set_color_rgba8(255, 255, 255, 20);
        let stroke = Stroke {
            width: 1.0,
            line_cap: LineCap::Butt,
            line_join: LineJoin::Round,
            ..Stroke::default()
        };
        pixmap.stroke_path(&border_path, &paint, &stroke, transform, None);
    }

    // Clean modular middle content area hook.
    paint_content(pixmap, CONTENT_RECT, state, transform);
}

fn draw_red_header(pixmap: &mut Pixmap, transform: Transform) {
    // Rounded top corners (radius = 22.0), square bottom corners (y = 124).
    if let Some(header_path) = build_top_rounded_rect_path(HEADER_RECT, CARD_CORNER_RADIUS) {
        let gradient = LinearGradient::new(
            SkPoint::from_xy(HEADER_RECT.x, HEADER_RECT.y),
            SkPoint::from_xy(HEADER_RECT.x, HEADER_RECT.bottom()),
            vec![
                GradientStop::new(0.00, Color::from_rgba8(0xE5, 0x39, 0x35, 255)),
                GradientStop::new(0.55, Color::from_rgba8(0xC9, 0x23, 0x20, 255)),
                GradientStop::new(1.00, Color::from_rgba8(0x9B, 0x15, 0x13, 255)),
            ],
            SpreadMode::Pad,
            Transform::identity(),
        );
        if let Some(shader) = gradient {
            let paint = Paint {
                shader,
                anti_alias: true,
                ..Paint::default()
            };
            pixmap.fill_path(&header_path, &paint, FillRule::Winding, transform, None);
        }
    }

    // Glossy inner highlight along the top rounded curve (0.75px inset, 1.3px stroke).
    let inset = 0.75;
    let r = (CARD_CORNER_RADIUS - inset).max(0.0);
    let left = HEADER_RECT.x + inset;
    let right = HEADER_RECT.right() - inset;
    let top = HEADER_RECT.y + inset;
    let k = KAPPA * r;

    let mut gloss_pb = PathBuilder::new();
    gloss_pb.move_to(left, top + r);
    gloss_pb.cubic_to(left, top + r - k, left + r - k, top, left + r, top);
    gloss_pb.line_to(right - r, top);
    gloss_pb.cubic_to(right - r + k, top, right, top + r - k, right, top + r);

    if let Some(gloss_path) = gloss_pb.finish() {
        let mut paint = Paint::default();
        paint.anti_alias = true;
        paint.set_color_rgba8(255, 255, 255, 62);
        let stroke = Stroke {
            width: 1.3,
            line_cap: LineCap::Round,
            line_join: LineJoin::Round,
            ..Stroke::default()
        };
        pixmap.stroke_path(&gloss_path, &paint, &stroke, transform, None);
    }

    // Bottom divider seam at y = 123.5 (1.2px stroke) in RGBA(0, 0, 0, 165).
    let mut seam_pb = PathBuilder::new();
    seam_pb.move_to(HEADER_RECT.x, HEADER_RECT.bottom() - 0.5);
    seam_pb.line_to(HEADER_RECT.right(), HEADER_RECT.bottom() - 0.5);
    if let Some(seam_path) = seam_pb.finish() {
        let mut paint = Paint::default();
        paint.anti_alias = true;
        paint.set_color_rgba8(0, 0, 0, 165);
        let stroke = Stroke {
            width: 1.2,
            ..Stroke::default()
        };
        pixmap.stroke_path(&seam_path, &paint, &stroke, transform, None);
    }
}

fn draw_binding_rings(pixmap: &mut Pixmap, transform: Transform) {
    let ring_top = CARD_RECT.y - RING_PROTRUDE_TOP; // 20.0
    let grommet_y = CARD_RECT.y + RING_PENETRATE; // 65.0
    let ring_bottom = grommet_y + 2.5; // 67.5
    let ring_height = ring_bottom - ring_top; // 47.5
    let ring_radius = RING_WIDTH * 0.5; // 6.5

    for cx in ring_centers_x() {
        // 1. Cast shadow onto header: rounded capsule (cx - 8.5, cardRect.top + 1.0, 18.0, 24.0)
        let shadow_rect = Rect::new(cx - 8.5, CARD_RECT.y + 1.0, 18.0, 24.0);
        if let Some(shadow_path) = build_rounded_rect_path(shadow_rect, 9.0) {
            let mut paint = Paint::default();
            paint.anti_alias = true;
            paint.set_color_rgba8(0, 0, 0, 55);
            pixmap.fill_path(&shadow_path, &paint, FillRule::Winding, transform, None);
        }

        // 2. Grommet outer recessed rim: circle at (cx, grommetY) radius 12.0
        if let Some(rim_path) = PathBuilder::from_circle(cx, grommet_y, GROMMET_RIM_RADIUS) {
            let rim_grad = LinearGradient::new(
                SkPoint::from_xy(cx, grommet_y - GROMMET_RIM_RADIUS),
                SkPoint::from_xy(cx, grommet_y + GROMMET_RIM_RADIUS),
                vec![
                    GradientStop::new(0.0, Color::from_rgba8(0, 0, 0, 110)),
                    GradientStop::new(1.0, Color::from_rgba8(255, 140, 140, 42)),
                ],
                SpreadMode::Pad,
                Transform::identity(),
            );
            if let Some(shader) = rim_grad {
                let paint = Paint {
                    shader,
                    anti_alias: true,
                    ..Paint::default()
                };
                pixmap.fill_path(&rim_path, &paint, FillRule::Winding, transform, None);
            }
        }

        // 3. Dark hole interior: circle at (cx, grommetY) radius 10.5, radial center shifted y + 1.5
        if let Some(hole_path) = PathBuilder::from_circle(cx, grommet_y, GROMMET_RADIUS) {
            let hole_center = SkPoint::from_xy(cx, grommet_y + 1.5);
            let hole_grad = RadialGradient::new(
                hole_center,
                hole_center,
                GROMMET_RADIUS,
                vec![
                    GradientStop::new(0.00, Color::from_rgba8(0x07, 0x02, 0x03, 255)),
                    GradientStop::new(0.75, Color::from_rgba8(0x10, 0x05, 0x06, 255)),
                    GradientStop::new(1.00, Color::from_rgba8(0x29, 0x07, 0x08, 255)),
                ],
                SpreadMode::Pad,
                Transform::identity(),
            );
            if let Some(shader) = hole_grad {
                let paint = Paint {
                    shader,
                    anti_alias: true,
                    ..Paint::default()
                };
                pixmap.fill_path(&hole_path, &paint, FillRule::Winding, transform, None);
            }
        }

        // 4. Vertical metallic ring capsule (cx - 6.5, ringTop, 13.0, ringBottom - ringTop)
        let ring_left = cx - RING_WIDTH * 0.5;
        let capsule_rect = Rect::new(ring_left, ring_top, RING_WIDTH, ring_height);
        let Some(capsule_path) = build_rounded_rect_path(capsule_rect, ring_radius) else {
            continue;
        };

        // 4a. Horizontal cylindrical gradient
        if let Some(cyl_grad) = LinearGradient::new(
            SkPoint::from_xy(ring_left, ring_top),
            SkPoint::from_xy(ring_left + RING_WIDTH, ring_top),
            vec![
                GradientStop::new(0.00, Color::from_rgba8(0x57, 0x5D, 0x66, 255)),
                GradientStop::new(0.18, Color::from_rgba8(0xBD, 0xC5, 0xCE, 255)),
                GradientStop::new(0.36, Color::from_rgba8(0xF4, 0xF7, 0xFA, 255)),
                GradientStop::new(0.56, Color::from_rgba8(0x9A, 0xA2, 0xAC, 255)),
                GradientStop::new(0.82, Color::from_rgba8(0x67, 0x6E, 0x78, 255)),
                GradientStop::new(1.00, Color::from_rgba8(0x3B, 0x40, 0x48, 255)),
            ],
            SpreadMode::Pad,
            Transform::identity(),
        ) {
            let paint = Paint {
                shader: cyl_grad,
                anti_alias: true,
                ..Paint::default()
            };
            pixmap.fill_path(&capsule_path, &paint, FillRule::Winding, transform, None);
        }

        // 4b. Vertical depth overlay
        if let Some(depth_grad) = LinearGradient::new(
            SkPoint::from_xy(cx, ring_top),
            SkPoint::from_xy(cx, ring_bottom),
            vec![
                GradientStop::new(0.00, Color::from_rgba8(255, 255, 255, 65)),
                GradientStop::new(0.22, Color::from_rgba8(255, 255, 255, 10)),
                GradientStop::new(0.72, Color::from_rgba8(0, 0, 0, 10)),
                GradientStop::new(1.00, Color::from_rgba8(0, 0, 0, 125)),
            ],
            SpreadMode::Pad,
            Transform::identity(),
        ) {
            let paint = Paint {
                shader: depth_grad,
                anti_alias: true,
                ..Paint::default()
            };
            pixmap.fill_path(&capsule_path, &paint, FillRule::Winding, transform, None);
        }

        // 4c. Specular highlight line clipped inside capsule
        let spec_x = ring_left + RING_WIDTH * 0.34;
        let spec_y0 = ring_top + 3.5;
        let spec_y1 = ring_bottom - 4.0;
        let mut spec_pb = PathBuilder::new();
        spec_pb.move_to(spec_x, spec_y0);
        spec_pb.line_to(spec_x, spec_y1);
        if let Some(spec_path) = spec_pb.finish() {
            let mut clip_mask = Mask::new(pixmap.width(), pixmap.height());
            if let Some(ref mut mask) = clip_mask {
                mask.fill_path(&capsule_path, FillRule::Winding, true, transform);
            }
            if let Some(spec_grad) = LinearGradient::new(
                SkPoint::from_xy(spec_x, spec_y0),
                SkPoint::from_xy(spec_x, spec_y1),
                vec![
                    GradientStop::new(0.0, Color::from_rgba8(255, 255, 255, 200)),
                    GradientStop::new(0.5, Color::from_rgba8(255, 255, 255, 130)),
                    GradientStop::new(1.0, Color::from_rgba8(255, 255, 255, 20)),
                ],
                SpreadMode::Pad,
                Transform::identity(),
            ) {
                let paint = Paint {
                    shader: spec_grad,
                    anti_alias: true,
                    ..Paint::default()
                };
                let stroke = Stroke {
                    width: 1.4,
                    line_cap: LineCap::Round,
                    ..Stroke::default()
                };
                pixmap.stroke_path(&spec_path, &paint, &stroke, transform, clip_mask.as_ref());
            }
        }

        // 4d. Outer contour: 0.9px stroke RGBA(18, 20, 24, 150)
        let mut contour_paint = Paint::default();
        contour_paint.anti_alias = true;
        contour_paint.set_color_rgba8(18, 20, 24, 150);
        let contour_stroke = Stroke {
            width: 0.9,
            ..Stroke::default()
        };
        pixmap.stroke_path(
            &capsule_path,
            &contour_paint,
            &contour_stroke,
            transform,
            None,
        );
    }
}

fn draw_close_button(pixmap: &mut Pixmap, state: &UiState, transform: Transform) {
    let cx = CLOSE_BUTTON_CENTER.x;
    let cy = CLOSE_BUTTON_CENTER.y;

    if state.close_pressed {
        if let Some(circle) = PathBuilder::from_circle(cx, cy, CLOSE_BUTTON_RADIUS) {
            let mut paint = Paint::default();
            paint.anti_alias = true;
            paint.set_color_rgba8(0, 0, 0, 95);
            pixmap.fill_path(&circle, &paint, FillRule::Winding, transform, None);
        }
    } else if state.close_hovered {
        if let Some(circle) = PathBuilder::from_circle(cx, cy, CLOSE_BUTTON_RADIUS) {
            let mut fill_paint = Paint::default();
            fill_paint.anti_alias = true;
            fill_paint.set_color_rgba8(0, 0, 0, 55);
            pixmap.fill_path(&circle, &fill_paint, FillRule::Winding, transform, None);
        }
        if let Some(border_circle) = PathBuilder::from_circle(cx, cy, CLOSE_BUTTON_RADIUS - 0.5) {
            let mut border_paint = Paint::default();
            border_paint.anti_alias = true;
            border_paint.set_color_rgba8(255, 255, 255, 45);
            let stroke = Stroke {
                width: 1.0,
                ..Stroke::default()
            };
            pixmap.stroke_path(&border_circle, &border_paint, &stroke, transform, None);
        }
    }

    // Vector "X" (9px inset from 28x28 rect, 1.85px round-cap stroke).
    let y_shift = if state.close_pressed { 0.5 } else { 0.0 };
    let x0 = CLOSE_BUTTON_RECT.x + 9.0;
    let y0 = CLOSE_BUTTON_RECT.y + 9.0 + y_shift;
    let x1 = CLOSE_BUTTON_RECT.right() - 9.0;
    let y1 = CLOSE_BUTTON_RECT.bottom() - 9.0 + y_shift;

    let mut x_pb = PathBuilder::new();
    x_pb.move_to(x0, y0);
    x_pb.line_to(x1, y1);
    x_pb.move_to(x1, y0);
    x_pb.line_to(x0, y1);

    if let Some(x_path) = x_pb.finish() {
        let alpha = if state.close_pressed {
            245
        } else if state.close_hovered {
            235
        } else {
            170
        };
        let mut paint = Paint::default();
        paint.anti_alias = true;
        paint.set_color_rgba8(255, 255, 255, alpha);
        let stroke = Stroke {
            width: 1.85,
            line_cap: LineCap::Round,
            line_join: LineJoin::Round,
            ..Stroke::default()
        };
        pixmap.stroke_path(&x_path, &paint, &stroke, transform, None);
    }
}

fn draw_pill_button(
    pixmap: &mut Pixmap,
    state: &UiState,
    text: &TextRenderer,
    transform: Transform,
    scale_factor: f32,
) {
    let pill_rect = active_pill_rect(state.pill_pressed);

    // 1. Multi-layer drop shadow underneath
    let (layers, max_spread, offset_y, base_alpha) = if state.pill_pressed {
        (8usize, 7.0f32, 3.0f32, 24.0f32)
    } else {
        (13usize, 13.0f32, 7.0f32, 28.0f32)
    };

    let mut shadow_paint = Paint::default();
    shadow_paint.anti_alias = true;

    for i in (1..=layers).rev() {
        let ratio = i as f32 / layers as f32;
        let spread = max_spread * ratio;
        let alpha = ((1.0 - ratio).powi(2) * base_alpha).round() as u8;
        if alpha == 0 {
            continue;
        }
        let s_rect = pill_rect.expand_edges(
            -0.75 * spread,
            -0.35 * spread + offset_y,
            0.75 * spread,
            spread + offset_y,
        );
        let radius = PILL_RADIUS + 0.45 * spread;
        if let Some(path) = build_rounded_rect_path(s_rect, radius) {
            shadow_paint.set_color_rgba8(0, 0, 0, alpha);
            pixmap.fill_path(&path, &shadow_paint, FillRule::Winding, transform, None);
        }
    }

    let Some(pill_path) = build_rounded_rect_path(pill_rect, PILL_RADIUS) else {
        return;
    };

    // 2. Vertical fill gradient (interpolated smoothly on hover)
    let (top_c, mid_c, bot_c) = if state.pill_pressed {
        (
            Color::from_rgba8(0xF2, 0xAF, 0x00, 255),
            Color::from_rgba8(0xE2, 0x93, 0x00, 255),
            Color::from_rgba8(0xCC, 0x7A, 0x00, 255),
        )
    } else {
        let t = state.pill_hover_t;
        (
            lerp_color((0xFF, 0xE2, 0x4D), (0xFF, 0xEC, 0x75), t),
            lerp_color((0xFF, 0xC2, 0x0E), (0xFF, 0xD0, 0x2E), t),
            lerp_color((0xF5, 0x9A, 0x00), (0xFF, 0xAA, 0x00), t),
        )
    };

    if let Some(fill_grad) = LinearGradient::new(
        SkPoint::from_xy(pill_rect.x, pill_rect.y),
        SkPoint::from_xy(pill_rect.x, pill_rect.bottom()),
        vec![
            GradientStop::new(0.00, top_c),
            GradientStop::new(0.48, mid_c),
            GradientStop::new(1.00, bot_c),
        ],
        SpreadMode::Pad,
        Transform::identity(),
    ) {
        let paint = Paint {
            shader: fill_grad,
            anti_alias: true,
            ..Paint::default()
        };
        pixmap.fill_path(&pill_path, &paint, FillRule::Winding, transform, None);
    }

    // 3. Top inner specular rim (1px inset, 1.4px stroke): 0.0 -> 0.45 fade
    let rim_rect = pill_rect.expand_edges(1.0, 1.0, -1.0, -1.0);
    if let Some(rim_path) = build_rounded_rect_path(rim_rect, PILL_RADIUS - 1.0) {
        let top_alpha = if state.pill_pressed { 80 } else { 145 };
        if let Some(rim_grad) = LinearGradient::new(
            SkPoint::from_xy(rim_rect.x, rim_rect.y),
            SkPoint::from_xy(rim_rect.x, rim_rect.bottom()),
            vec![
                GradientStop::new(0.00, Color::from_rgba8(255, 255, 255, top_alpha)),
                GradientStop::new(0.45, Color::from_rgba8(255, 255, 255, 0)),
                GradientStop::new(1.00, Color::from_rgba8(255, 255, 255, 0)),
            ],
            SpreadMode::Pad,
            Transform::identity(),
        ) {
            let paint = Paint {
                shader: rim_grad,
                anti_alias: true,
                ..Paint::default()
            };
            let stroke = Stroke {
                width: 1.4,
                ..Stroke::default()
            };
            pixmap.stroke_path(&rim_path, &paint, &stroke, transform, None);
        }
    }

    // 4. Outer border: 1.0px RGBA(130, 78, 0, 110)
    let border_rect = pill_rect.expand_edges(0.5, 0.5, -0.5, -0.5);
    if let Some(border_path) = build_rounded_rect_path(border_rect, PILL_RADIUS - 0.5) {
        let mut paint = Paint::default();
        paint.anti_alias = true;
        paint.set_color_rgba8(130, 78, 0, 110);
        let stroke = Stroke {
            width: 1.0,
            ..Stroke::default()
        };
        pixmap.stroke_path(&border_path, &paint, &stroke, transform, None);
    }

    // 5. Centered label text: 11pt (~14.67px) SemiBold, #1F1500
    text.draw_centered_text(
        pixmap,
        pill_rect,
        &state.pill_label,
        PILL_FONT_SIZE_PX,
        Color::from_rgba8(0x1F, 0x15, 0x00, 255),
        scale_factor,
    );
}

#[inline]
fn lerp_color(a: (u8, u8, u8), b: (u8, u8, u8), t: f32) -> Color {
    let t = t.clamp(0.0, 1.0);
    let r = (a.0 as f32 + (b.0 as f32 - a.0 as f32) * t).round() as u8;
    let g = (a.1 as f32 + (b.1 as f32 - a.1 as f32) * t).round() as u8;
    let bl = (a.2 as f32 + (b.2 as f32 - a.2 as f32) * t).round() as u8;
    Color::from_rgba8(r, g, bl, 255)
}

/// Builds a full rounded-rectangle path.
fn build_rounded_rect_path(rect: Rect, radius: f32) -> Option<Path> {
    let r = radius.min(rect.w * 0.5).min(rect.h * 0.5).max(0.0);
    let k = KAPPA * r;
    let left = rect.x;
    let top = rect.y;
    let right = rect.right();
    let bottom = rect.bottom();

    let mut pb = PathBuilder::new();
    pb.move_to(left + r, top);
    pb.line_to(right - r, top);
    pb.cubic_to(right - r + k, top, right, top + r - k, right, top + r);
    pb.line_to(right, bottom - r);
    pb.cubic_to(
        right,
        bottom - r + k,
        right - r + k,
        bottom,
        right - r,
        bottom,
    );
    pb.line_to(left + r, bottom);
    pb.cubic_to(left + r - k, bottom, left, bottom - r + k, left, bottom - r);
    pb.line_to(left, top + r);
    pb.cubic_to(left, top + r - k, left + r - k, top, left + r, top);
    pb.close();
    pb.finish()
}

/// Builds a rectangle path with rounded top corners and square bottom corners.
fn build_top_rounded_rect_path(rect: Rect, radius: f32) -> Option<Path> {
    let r = radius.min(rect.w * 0.5).min(rect.h).max(0.0);
    let k = KAPPA * r;
    let left = rect.x;
    let top = rect.y;
    let right = rect.right();
    let bottom = rect.bottom();

    let mut pb = PathBuilder::new();
    pb.move_to(left + r, top);
    pb.line_to(right - r, top);
    pb.cubic_to(right - r + k, top, right, top + r - k, right, top + r);
    pb.line_to(right, bottom);
    pb.line_to(left, bottom);
    pb.line_to(left, top + r);
    pb.cubic_to(left, top + r - k, left + r - k, top, left + r, top);
    pb.close();
    pb.finish()
}

/// Builds a rectangle path with square top corners and rounded bottom corners.
fn build_bottom_rounded_rect_path(rect: Rect, radius: f32) -> Option<Path> {
    let r = radius.min(rect.w * 0.5).min(rect.h).max(0.0);
    let k = KAPPA * r;
    let left = rect.x;
    let top = rect.y;
    let right = rect.right();
    let bottom = rect.bottom();

    let mut pb = PathBuilder::new();
    pb.move_to(left, top);
    pb.line_to(right, top);
    pb.line_to(right, bottom - r);
    pb.cubic_to(
        right,
        bottom - r + k,
        right - r + k,
        bottom,
        right - r,
        bottom,
    );
    pb.line_to(left + r, bottom);
    pb.cubic_to(left + r - k, bottom, left, bottom - r + k, left, bottom - r);
    pb.line_to(left, top);
    pb.close();
    pb.finish()
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::geometry::{WINDOW_HEIGHT, WINDOW_WIDTH};

    fn pixel_at(pixmap: &Pixmap, x: u32, y: u32) -> [u8; 4] {
        let idx = ((y * pixmap.width() + x) * 4) as usize;
        let d = pixmap.data();
        [d[idx], d[idx + 1], d[idx + 2], d[idx + 3]]
    }

    #[test]
    fn renders_expected_layers_and_transparent_padding() {
        let mut pixmap = Pixmap::new(WINDOW_WIDTH, WINDOW_HEIGHT).expect("pixmap");
        let state = UiState::default();
        let text = TextRenderer::new();

        render_popup(&mut pixmap, &state, &text, 1.0);

        // Outer corners must remain completely transparent (alpha == 0).
        assert_eq!(pixel_at(&pixmap, 0, 0)[3], 0);
        assert_eq!(pixel_at(&pixmap, WINDOW_WIDTH - 1, 0)[3], 0);
        assert_eq!(pixel_at(&pixmap, 0, WINDOW_HEIGHT - 1)[3], 0);
        assert_eq!(pixel_at(&pixmap, WINDOW_WIDTH - 1, WINDOW_HEIGHT - 1)[3], 0);
        assert_eq!(pixel_at(&pixmap, 246, WINDOW_HEIGHT - 1)[3], 0);

        // Top metallic ring protrudes above card top (y = 20..46) and is opaque.
        let ring_px = pixel_at(&pixmap, 106, 28);
        assert_eq!(ring_px[3], 255);

        // Red header band at (246, 80) has strong red channel and full opacity.
        let header_px = pixel_at(&pixmap, 246, 80);
        assert_eq!(header_px[3], 255);
        assert!(header_px[0] > 180 && header_px[1] < 60 && header_px[2] < 60);

        // Dark body at (246, 300) is opaque dark charcoal.
        let body_px = pixel_at(&pixmap, 246, 300);
        assert_eq!(body_px[3], 255);
        assert!(body_px[0] < 30 && body_px[1] < 30 && body_px[2] < 35);

        // Overlapping yellow pill button at (180, 566) is warm yellow and opaque.
        let pill_px = pixel_at(&pixmap, 180, 566);
        assert_eq!(pill_px[3], 255);
        assert!(pill_px[0] > 230 && pill_px[1] > 160 && pill_px[2] < 40);

        if let Ok(path) = std::env::var("APPRUSTCUTE_PREVIEW_PNG") {
            pixmap.save_png(path).expect("save preview png");
        }
    }
}

