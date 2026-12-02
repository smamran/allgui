//! CPU anti-aliased 2D rendering using `tiny-skia` into a premultiplied RGBA `Pixmap`.

use std::sync::OnceLock;

use tiny_skia::{
    BlendMode, Color, FillRule, FilterQuality, GradientStop, LineCap, LineJoin, LinearGradient,
    Mask, Paint, Path, PathBuilder, Pixmap, PixmapPaint, Point as SkPoint, RadialGradient,
    SpreadMode, Stroke, Transform,
};

use crate::calendar::{month_name_upper, LocalDate, WEEKDAY_LABELS};
use crate::geometry::{
    active_pill_rect, day_pill_rect, ring_centers_x, weekday_col_rect, Rect, UiState, BODY_RECT,
    CALENDAR_COLS, CALENDAR_ROWS, CARD_CORNER_RADIUS, CARD_RECT, CLOSE_BUTTON_CENTER,
    CLOSE_BUTTON_RADIUS, CLOSE_BUTTON_RECT, CONTENT_RECT, DAY_PILL_RADIUS, GLITTER_DURATION_SECS,
    GRID_DIVIDER_Y, GROMMET_RADIUS, GROMMET_RIM_RADIUS, HEADER_RECT, MONTH_LABEL_RECT,
    NAV_BUTTON_CORNER_RADIUS, NEXT_MONTH_RECT, PILL_RADIUS, PREV_MONTH_RECT, RING_PENETRATE,
    RING_PROTRUDE_TOP, RING_WIDTH, WATERMARK_RECT, YEAR_LABEL_RECT,
};
use crate::text::{FontWeight, TextAlign, TextRenderer, PILL_FONT_SIZE_PX};

/// Cubic Bezier approximation constant for a 90-degree circular arc.
const KAPPA: f32 = 0.552_284_75;

/// Embedded project logo PNG bytes for standalone watermark rendering.
const LOGO_PNG_BYTES: &[u8] = include_bytes!("../assets/rustgui.png");

/// Watermark opacity (~12%, within the 10%-14% target range).
const WATERMARK_OPACITY: f32 = 0.12;

const DAY_LABELS: [&str; 32] = [
    "", "1", "2", "3", "4", "5", "6", "7", "8", "9", "10",
    "11", "12", "13", "14", "15", "16", "17", "18", "19", "20",
    "21", "22", "23", "24", "25", "26", "27", "28", "29", "30", "31",
];

fn unit_star_path() -> Option<&'static Path> {
    static STAR: OnceLock<Option<Path>> = OnceLock::new();
    STAR.get_or_init(|| build_four_point_star_path(0.0, 0.0, 1.0, 0.24))
        .as_ref()
}

fn decoded_logo_pixmap() -> Option<&'static Pixmap> {
    static LOGO_CACHE: OnceLock<Option<Pixmap>> = OnceLock::new();
    LOGO_CACHE
        .get_or_init(|| Pixmap::decode_png(LOGO_PNG_BYTES).ok())
        .as_ref()
}

#[derive(Default)]
struct PillShadowSprite {
    x: i32,
    y: i32,
    pixmap: Option<Pixmap>,
}

#[derive(Default)]
struct ShimmerScratch {
    pixmap: Option<Pixmap>,
    mask: Option<Mask>,
    w: u32,
    h: u32,
}

/// Reusable offscreen pixel caches keyed by window dimensions and DPI scale.
#[derive(Default)]
pub struct RenderCache {
    width: u32,
    height: u32,
    scale_bits: u32,
    base_pixmap: Option<Pixmap>,
    body_clip: Option<Mask>,
    pill_shadow_normal: PillShadowSprite,
    pill_shadow_pressed: PillShadowSprite,
    glitter_glow_sprite: Option<Pixmap>,
    shimmer: ShimmerScratch,
}

impl RenderCache {
    fn ensure(&mut self, width: u32, height: u32, text: &TextRenderer, scale_factor: f32) {
        let bits = scale_factor.to_bits();
        if self.width == width
            && self.height == height
            && self.scale_bits == bits
            && self.base_pixmap.is_some()
        {
            return;
        }
        self.width = width;
        self.height = height;
        self.scale_bits = bits;

        let transform = Transform::from_scale(scale_factor, scale_factor);
        let body_path = build_bottom_rounded_rect_path(BODY_RECT, CARD_CORNER_RADIUS);
        let body_clip = body_path.as_ref().and_then(|bp| {
            let mut mask = Mask::new(width, height)?;
            mask.fill_path(bp, FillRule::Winding, true, transform);
            Some(mask)
        });

        let mut base = Pixmap::new(width, height);
        if let Some(ref mut bp) = base {
            bp.fill(Color::TRANSPARENT);
            draw_card_shadow(bp, transform);
            draw_body_chrome_only(bp, transform);
            draw_watermark(bp, scale_factor, body_clip.as_ref());
            draw_weekday_header_and_divider(bp, text, transform, scale_factor);
            draw_red_header(bp, transform);
            draw_binding_rings(bp, transform);
        }

        self.base_pixmap = base;
        self.body_clip = body_clip;
        self.pill_shadow_normal = build_pill_shadow_sprite(false, scale_factor);
        self.pill_shadow_pressed = build_pill_shadow_sprite(true, scale_factor);
        self.glitter_glow_sprite = build_glitter_glow_sprite();
        self.shimmer = ShimmerScratch::default();
    }
}

fn build_pill_shadow_sprite(pressed: bool, scale_factor: f32) -> PillShadowSprite {
    let pill_rect = active_pill_rect(pressed);
    let (layers, max_spread, offset_y, base_alpha) = if pressed {
        (8usize, 7.0f32, 3.0f32, 24.0f32)
    } else {
        (13usize, 13.0f32, 7.0f32, 28.0f32)
    };
    let min_lx = pill_rect.x - 0.75 * max_spread - 2.0;
    let min_ly = (pill_rect.y - 2.0).min(pill_rect.y - 0.35 * max_spread + offset_y - 2.0);
    let max_lx = pill_rect.right() + 0.75 * max_spread + 2.0;
    let max_ly = pill_rect.bottom() + max_spread + offset_y + 2.0;

    let px0 = (min_lx * scale_factor).floor() as i32;
    let py0 = (min_ly * scale_factor).floor() as i32;
    let px1 = (max_lx * scale_factor).ceil() as i32;
    let py1 = (max_ly * scale_factor).ceil() as i32;
    let w = (px1 - px0).max(1) as u32;
    let h = (py1 - py0).max(1) as u32;

    let Some(mut pm) = Pixmap::new(w, h) else {
        return PillShadowSprite::default();
    };
    pm.fill(Color::TRANSPARENT);
    let local_tx =
        Transform::from_scale(scale_factor, scale_factor).post_translate(-(px0 as f32), -(py0 as f32));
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
            pm.fill_path(&path, &shadow_paint, FillRule::Winding, local_tx, None);
        }
    }
    PillShadowSprite {
        x: px0,
        y: py0,
        pixmap: Some(pm),
    }
}

fn build_glitter_glow_sprite() -> Option<Pixmap> {
    let size = 128u32;
    let half = size as f32 * 0.5;
    let mut pm = Pixmap::new(size, size)?;
    pm.fill(Color::TRANSPARENT);
    let circle = PathBuilder::from_circle(half, half, half - 2.0)?;
    let center = SkPoint::from_xy(half, half);
    if let Some(shader) = RadialGradient::new(
        center,
        center,
        half - 2.0,
        vec![
            GradientStop::new(0.00, Color::from_rgba8(0xFF, 0xF8, 0xDC, 115)),
            GradientStop::new(0.38, Color::from_rgba8(0xFF, 0xE2, 0x4D, 72)),
            GradientStop::new(0.72, Color::from_rgba8(0xFF, 0xC1, 0x07, 26)),
            GradientStop::new(1.00, Color::from_rgba8(0xFF, 0xC1, 0x07, 0)),
        ],
        SpreadMode::Pad,
        Transform::identity(),
    ) {
        let paint = Paint {
            shader,
            anti_alias: true,
            ..Paint::default()
        };
        pm.fill_path(&circle, &paint, FillRule::Winding, Transform::identity(), None);
    }
    Some(pm)
}

/// Renders the popup using reusable offscreen caches for static chrome, pill shadows, and glow sprites.
pub fn render_popup_cached(
    pixmap: &mut Pixmap,
    state: &UiState,
    text: &TextRenderer,
    scale_factor: f32,
    cache: &mut RenderCache,
) {
    cache.ensure(pixmap.width(), pixmap.height(), text, scale_factor);
    let Some(base) = cache.base_pixmap.as_ref() else {
        render_popup(pixmap, state, text, scale_factor);
        return;
    };
    pixmap.data_mut().copy_from_slice(base.data());

    let transform = Transform::from_scale(scale_factor, scale_factor);
    let body_clip = cache.body_clip.as_ref();
    let glow_sprite = cache.glitter_glow_sprite.as_ref();

    paint_days_and_glitter(
        pixmap,
        state,
        text,
        transform,
        scale_factor,
        body_clip,
        glow_sprite,
        Some(&mut cache.shimmer),
    );
    draw_header_controls(pixmap, state, text, transform, scale_factor);
    draw_close_button(pixmap, state, transform);

    let shadow_sprite = if state.pill_pressed {
        &cache.pill_shadow_pressed
    } else {
        &cache.pill_shadow_normal
    };
    draw_pill_button_inner(pixmap, state, text, transform, scale_factor, Some(shadow_sprite));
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

    // 2. Main Dark Body + Watermark + Calendar Grid
    draw_main_body(pixmap, state, text, transform, scale_factor);

    // 3. Top Red Gradient Header
    draw_red_header(pixmap, transform);

    // 4. Four Metallic Binding Rings & Grommets
    draw_binding_rings(pixmap, transform);

    // 5. Header Month Navigation & Year + Top-Right Close ("X") Button
    draw_header_controls(pixmap, state, text, transform, scale_factor);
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

fn draw_body_chrome_only(pixmap: &mut Pixmap, transform: Transform) -> Option<Path> {
    // Square top corners (y = 124), rounded bottom corners (radius = 22.0).
    let body_path = build_bottom_rounded_rect_path(BODY_RECT, CARD_CORNER_RADIUS);
    if let Some(ref path) = body_path {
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
            pixmap.fill_path(path, &paint, FillRule::Winding, transform, None);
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

    body_path
}

fn draw_main_body(
    pixmap: &mut Pixmap,
    state: &UiState,
    text: &TextRenderer,
    transform: Transform,
    scale_factor: f32,
) {
    let body_path = draw_body_chrome_only(pixmap, transform);

    // Faded project logo watermark behind calendar content.
    let body_clip = body_path.as_ref().and_then(|bp| {
        let mut mask = Mask::new(pixmap.width(), pixmap.height())?;
        mask.fill_path(bp, FillRule::Winding, true, transform);
        Some(mask)
    });
    draw_watermark(pixmap, scale_factor, body_clip.as_ref());

    // Calendar grid & Today glitter inside CONTENT_RECT.
    paint_content(
        pixmap,
        CONTENT_RECT,
        state,
        text,
        transform,
        scale_factor,
        body_clip.as_ref(),
    );
}

fn draw_watermark(pixmap: &mut Pixmap, scale_factor: f32, clip: Option<&Mask>) {
    let Some(logo) = decoded_logo_pixmap() else {
        return;
    };
    let sx = (WATERMARK_RECT.w * scale_factor) / logo.width() as f32;
    let sy = (WATERMARK_RECT.h * scale_factor) / logo.height() as f32;
    let tx = WATERMARK_RECT.x * scale_factor;
    let ty = WATERMARK_RECT.y * scale_factor;
    let img_transform = Transform::from_row(sx, 0.0, 0.0, sy, tx, ty);

    let paint = PixmapPaint {
        opacity: WATERMARK_OPACITY,
        blend_mode: BlendMode::SourceOver,
        quality: FilterQuality::Bilinear,
    };
    pixmap.draw_pixmap(0, 0, logo.as_ref(), &paint, img_transform, clip);
}

fn draw_weekday_header_and_divider(
    pixmap: &mut Pixmap,
    text: &TextRenderer,
    transform: Transform,
    scale_factor: f32,
) {
    // 1. Weekday header row (SUN..SAT)
    for (col, label) in WEEKDAY_LABELS.iter().enumerate() {
        let col_rect = weekday_col_rect(col);
        let color = if col == 0 {
            Color::from_rgba8(0xF8, 0x71, 0x71, 255)
        } else {
            Color::from_rgba8(0x98, 0xA0, 0xB3, 255)
        };
        text.draw_text(
            pixmap,
            col_rect,
            label,
            11.5,
            FontWeight::Bold,
            TextAlign::Center,
            color,
            scale_factor,
        );
    }

    // Subtle divider under weekday header
    let mut div_pb = PathBuilder::new();
    div_pb.move_to(CONTENT_RECT.x + 8.0, GRID_DIVIDER_Y);
    div_pb.line_to(CONTENT_RECT.right() - 8.0, GRID_DIVIDER_Y);
    if let Some(div_path) = div_pb.finish() {
        let mut paint = Paint::default();
        paint.anti_alias = true;
        paint.set_color_rgba8(255, 255, 255, 18);
        let stroke = Stroke {
            width: 1.0,
            ..Stroke::default()
        };
        pixmap.stroke_path(&div_path, &paint, &stroke, transform, None);
    }
}

/// Renders the weekday header, 6x7 monthly calendar grid, selection/today focus, and golden glitter.
pub fn paint_content(
    pixmap: &mut Pixmap,
    _content_rect: Rect,
    state: &UiState,
    text: &TextRenderer,
    transform: Transform,
    scale_factor: f32,
    body_clip: Option<&Mask>,
) {
    draw_weekday_header_and_divider(pixmap, text, transform, scale_factor);
    paint_days_and_glitter(
        pixmap,
        state,
        text,
        transform,
        scale_factor,
        body_clip,
        None,
        None,
    );
}

#[allow(clippy::too_many_arguments)]
fn paint_days_and_glitter(
    pixmap: &mut Pixmap,
    state: &UiState,
    text: &TextRenderer,
    transform: Transform,
    scale_factor: f32,
    body_clip: Option<&Mask>,
    glow_sprite: Option<&Pixmap>,
    mut shimmer_scratch: Option<&mut ShimmerScratch>,
) {
    // 2. Day Grid (6 rows x 7 cols)
    let grid = state.month_grid();
    let viewing_today_month =
        state.displayed_year == state.today.year && state.displayed_month == state.today.month;
    let glitter_fade = glitter_envelope(state);
    let mut today_pill_center: Option<SkPoint> = None;

    for row in 0..CALENDAR_ROWS {
        for col in 0..CALENDAR_COLS {
            let Some(day) = grid[row * CALENDAR_COLS + col] else {
                continue;
            };
            let pill_rect = day_pill_rect(row, col);
            let is_today = viewing_today_month && day == state.today.day;
            let is_selected = state.selected_date
                == Some(LocalDate::new(
                    state.displayed_year,
                    state.displayed_month,
                    day,
                ));
            let is_hovered = state.hovered_day == Some(day);
            let is_sunday = col == 0;

            if is_today {
                today_pill_center = Some(SkPoint::from_xy(pill_rect.center_x(), pill_rect.center_y()));
            }

            // Soft pulsing amber glow behind today's cell during glitter burst.
            if is_today && glitter_fade > 0.0 {
                draw_today_glitter_glow(
                    pixmap,
                    pill_rect,
                    state.glitter_elapsed,
                    glitter_fade,
                    transform,
                    scale_factor,
                    body_clip,
                    glow_sprite,
                );
            }

            // Cell highlight / focus ring
            draw_day_cell_chrome(
                pixmap,
                pill_rect,
                is_today,
                is_selected,
                is_hovered,
                transform,
            );

            // Subtle golden shimmer sweep clipped inside today's pill during burst.
            if is_today && glitter_fade > 0.0 {
                draw_today_shimmer_sweep(
                    pixmap,
                    pill_rect,
                    state.glitter_elapsed,
                    glitter_fade,
                    transform,
                    scale_factor,
                    shimmer_scratch.as_deref_mut(),
                );
            }

            // Day number text
            let text_color = if is_today && is_selected {
                Color::from_rgba8(0xFF, 0xF8, 0xDC, 255)
            } else if is_today {
                Color::from_rgba8(0xFF, 0xE2, 0x4D, 255)
            } else if is_sunday {
                Color::from_rgba8(0xF8, 0x71, 0x71, 255)
            } else {
                Color::from_rgba8(0xF1, 0xF4, 0xF9, 255)
            };
            let weight = if is_today || is_selected {
                FontWeight::Bold
            } else {
                FontWeight::SemiBold
            };
            let label = DAY_LABELS[day as usize];
            text.draw_text(
                pixmap,
                pill_rect,
                label,
                15.5,
                weight,
                TextAlign::Center,
                text_color,
                scale_factor,
            );
        }
    }

    // 3. Twinkling 4-point star sparkles above today's cell, clipped to body.
    if glitter_fade > 0.0 {
        if let Some(center) = today_pill_center {
            draw_glitter_sparkles(
                pixmap,
                center,
                state.glitter_elapsed,
                glitter_fade,
                transform,
                body_clip,
            );
        }
    }
}

fn draw_day_cell_chrome(
    pixmap: &mut Pixmap,
    pill_rect: Rect,
    is_today: bool,
    is_selected: bool,
    is_hovered: bool,
    transform: Transform,
) {
    let Some(pill_path) = build_rounded_rect_path(pill_rect, DAY_PILL_RADIUS) else {
        return;
    };

    if is_today && is_selected {
        let mut fill = Paint::default();
        fill.anti_alias = true;
        fill.set_color_rgba8(0xFF, 0xC1, 0x07, if is_hovered { 66 } else { 52 });
        pixmap.fill_path(&pill_path, &fill, FillRule::Winding, transform, None);

        let mut border = Paint::default();
        border.anti_alias = true;
        border.set_color_rgba8(0xFF, 0xC1, 0x07, 255);
        let stroke = Stroke {
            width: 2.0,
            ..Stroke::default()
        };
        pixmap.stroke_path(&pill_path, &border, &stroke, transform, None);

        let inner = pill_rect.expand_edges(1.5, 1.5, -1.5, -1.5);
        if let Some(inner_path) = build_rounded_rect_path(inner, DAY_PILL_RADIUS - 1.5) {
            let mut rim = Paint::default();
            rim.anti_alias = true;
            rim.set_color_rgba8(0xFF, 0xF8, 0xDC, 70);
            let rim_stroke = Stroke {
                width: 1.0,
                ..Stroke::default()
            };
            pixmap.stroke_path(&inner_path, &rim, &rim_stroke, transform, None);
        }
    } else if is_today {
        let mut fill = Paint::default();
        fill.anti_alias = true;
        fill.set_color_rgba8(0xFF, 0xC1, 0x07, if is_hovered { 38 } else { 24 });
        pixmap.fill_path(&pill_path, &fill, FillRule::Winding, transform, None);

        let mut border = Paint::default();
        border.anti_alias = true;
        border.set_color_rgba8(0xFF, 0xC1, 0x07, 215);
        let stroke = Stroke {
            width: 1.5,
            ..Stroke::default()
        };
        pixmap.stroke_path(&pill_path, &border, &stroke, transform, None);
    } else if is_selected {
        let mut fill = Paint::default();
        fill.anti_alias = true;
        fill.set_color_rgba8(255, 255, 255, if is_hovered { 36 } else { 26 });
        pixmap.fill_path(&pill_path, &fill, FillRule::Winding, transform, None);

        let mut border = Paint::default();
        border.anti_alias = true;
        border.set_color_rgba8(255, 255, 255, 145);
        let stroke = Stroke {
            width: 1.5,
            ..Stroke::default()
        };
        pixmap.stroke_path(&pill_path, &border, &stroke, transform, None);
    } else if is_hovered {
        let mut fill = Paint::default();
        fill.anti_alias = true;
        fill.set_color_rgba8(255, 255, 255, 16);
        pixmap.fill_path(&pill_path, &fill, FillRule::Winding, transform, None);

        let mut border = Paint::default();
        border.anti_alias = true;
        border.set_color_rgba8(255, 255, 255, 34);
        let stroke = Stroke {
            width: 1.0,
            ..Stroke::default()
        };
        pixmap.stroke_path(&pill_path, &border, &stroke, transform, None);
    }
}

/// Smooth `[0.0, 1.0]` envelope for the ~1.8s glitter burst (fast attack, smooth fade-out to 0).
fn glitter_envelope(state: &UiState) -> f32 {
    if !state.glitter_active {
        return 0.0;
    }
    let norm = (state.glitter_elapsed / GLITTER_DURATION_SECS).clamp(0.0, 1.0);
    if norm >= 1.0 {
        return 0.0;
    }
    let attack = (norm / 0.07).min(1.0);
    let decay = (1.0 - ((norm - 0.07).max(0.0) / 0.93)).powf(1.55);
    (attack * decay).clamp(0.0, 1.0)
}

#[allow(clippy::too_many_arguments)]
fn draw_today_glitter_glow(
    pixmap: &mut Pixmap,
    pill_rect: Rect,
    elapsed: f32,
    fade: f32,
    transform: Transform,
    scale_factor: f32,
    body_clip: Option<&Mask>,
    glow_sprite: Option<&Pixmap>,
) {
    let cx = pill_rect.center_x();
    let cy = pill_rect.center_y();
    let pulse = 0.86 + 0.14 * (elapsed * 9.5).sin();
    let norm = (elapsed / GLITTER_DURATION_SECS).clamp(0.0, 1.0);
    let radius = 34.0 + 14.0 * norm;
    let intensity = (fade * pulse).clamp(0.0, 1.0);
    if intensity <= 0.002 {
        return;
    }

    if let Some(sprite) = glow_sprite {
        let half_w = sprite.width() as f32 * 0.5;
        let s = (radius / 62.0) * scale_factor;
        let img_tx = Transform::from_row(
            s,
            0.0,
            0.0,
            s,
            (cx * scale_factor) - half_w * s,
            (cy * scale_factor) - half_w * s,
        );
        let paint = PixmapPaint {
            opacity: intensity,
            blend_mode: BlendMode::SourceOver,
            quality: FilterQuality::Bilinear,
        };
        pixmap.draw_pixmap(0, 0, sprite.as_ref(), &paint, img_tx, body_clip);
        return;
    }

    let Some(glow_circle) = PathBuilder::from_circle(cx, cy, radius) else {
        return;
    };
    let center = SkPoint::from_xy(cx, cy);
    let a_core = (115.0 * intensity).round().clamp(0.0, 255.0) as u8;
    let a_mid = (75.0 * intensity).round().clamp(0.0, 255.0) as u8;
    let a_outer = (28.0 * intensity).round().clamp(0.0, 255.0) as u8;

    if let Some(shader) = RadialGradient::new(
        center,
        center,
        radius,
        vec![
            GradientStop::new(0.00, Color::from_rgba8(0xFF, 0xF8, 0xDC, a_core)),
            GradientStop::new(0.38, Color::from_rgba8(0xFF, 0xE2, 0x4D, a_mid)),
            GradientStop::new(0.72, Color::from_rgba8(0xFF, 0xC1, 0x07, a_outer)),
            GradientStop::new(1.00, Color::from_rgba8(0xFF, 0xC1, 0x07, 0)),
        ],
        SpreadMode::Pad,
        Transform::identity(),
    ) {
        let paint = Paint {
            shader,
            anti_alias: true,
            ..Paint::default()
        };
        pixmap.fill_path(&glow_circle, &paint, FillRule::Winding, transform, body_clip);
    }
}

fn draw_today_shimmer_sweep(
    pixmap: &mut Pixmap,
    pill_rect: Rect,
    elapsed: f32,
    fade: f32,
    transform: Transform,
    scale_factor: f32,
    shimmer_scratch: Option<&mut ShimmerScratch>,
) {
    // Shimmer travels smoothly across the pill during the first 0.9s.
    let sweep_t = (elapsed / 0.90).clamp(0.0, 1.0);
    if sweep_t >= 1.0 {
        return;
    }
    let band_cx = pill_rect.x - 16.0 + (pill_rect.w + 32.0) * sweep_t;
    let band_half = 14.0;
    let alpha = (140.0 * fade * (1.0 - sweep_t)).round().clamp(0.0, 255.0) as u8;
    if alpha == 0 {
        return;
    }

    if let Some(scratch) = shimmer_scratch {
        let px0 = (pill_rect.x * scale_factor).floor() as i32;
        let py0 = (pill_rect.y * scale_factor).floor() as i32;
        let px1 = (pill_rect.right() * scale_factor).ceil() as i32;
        let py1 = (pill_rect.bottom() * scale_factor).ceil() as i32;
        let lw = (px1 - px0).max(1) as u32;
        let lh = (py1 - py0).max(1) as u32;
        let local_tx = Transform::from_scale(scale_factor, scale_factor)
            .post_translate(-(px0 as f32), -(py0 as f32));

        if scratch.w != lw
            || scratch.h != lh
            || scratch.pixmap.is_none()
            || scratch.mask.is_none()
        {
            scratch.pixmap = Pixmap::new(lw, lh);
            scratch.mask = build_rounded_rect_path(pill_rect, DAY_PILL_RADIUS).and_then(|pp| {
                let mut m = Mask::new(lw, lh)?;
                m.fill_path(&pp, FillRule::Winding, true, local_tx);
                Some(m)
            });
            scratch.w = lw;
            scratch.h = lh;
        }

        if let (Some(ref mut spm), Some(ref lmask)) =
            (scratch.pixmap.as_mut(), scratch.mask.as_ref())
        {
            spm.fill(Color::TRANSPARENT);
            if let (Some(pill_path), Some(shader)) = (
                build_rounded_rect_path(pill_rect, DAY_PILL_RADIUS),
                LinearGradient::new(
                    SkPoint::from_xy(band_cx - band_half, pill_rect.y),
                    SkPoint::from_xy(band_cx + band_half, pill_rect.bottom()),
                    vec![
                        GradientStop::new(0.00, Color::from_rgba8(0xFF, 0xE2, 0x4D, 0)),
                        GradientStop::new(0.50, Color::from_rgba8(0xFF, 0xF8, 0xDC, alpha)),
                        GradientStop::new(1.00, Color::from_rgba8(0xFF, 0xC1, 0x07, 0)),
                    ],
                    SpreadMode::Pad,
                    Transform::identity(),
                ),
            ) {
                let paint = Paint {
                    shader,
                    anti_alias: true,
                    ..Paint::default()
                };
                spm.fill_path(&pill_path, &paint, FillRule::Winding, local_tx, Some(lmask));
                let paint_blit = PixmapPaint::default();
                pixmap.draw_pixmap(px0, py0, spm.as_ref(), &paint_blit, Transform::identity(), None);
            }
            return;
        }
    }

    let Some(pill_path) = build_rounded_rect_path(pill_rect, DAY_PILL_RADIUS) else {
        return;
    };
    let mut clip = Mask::new(pixmap.width(), pixmap.height());
    if let Some(ref mut mask) = clip {
        mask.fill_path(&pill_path, FillRule::Winding, true, transform);
    }

    if let Some(shader) = LinearGradient::new(
        SkPoint::from_xy(band_cx - band_half, pill_rect.y),
        SkPoint::from_xy(band_cx + band_half, pill_rect.bottom()),
        vec![
            GradientStop::new(0.00, Color::from_rgba8(0xFF, 0xE2, 0x4D, 0)),
            GradientStop::new(0.50, Color::from_rgba8(0xFF, 0xF8, 0xDC, alpha)),
            GradientStop::new(1.00, Color::from_rgba8(0xFF, 0xC1, 0x07, 0)),
        ],
        SpreadMode::Pad,
        Transform::identity(),
    ) {
        let paint = Paint {
            shader,
            anti_alias: true,
            ..Paint::default()
        };
        pixmap.fill_path(&pill_path, &paint, FillRule::Winding, transform, clip.as_ref());
    }
}

fn draw_glitter_sparkles(
    pixmap: &mut Pixmap,
    center: SkPoint,
    elapsed: f32,
    fade: f32,
    transform: Transform,
    body_clip: Option<&Mask>,
) {
    struct SparkleSpec {
        angle_rad: f32,
        base_r: f32,
        drift_r: f32,
        rise_y: f32,
        max_size: f32,
        twinkle_hz: f32,
        phase: f32,
        color_kind: u8,
    }

    // 16 balanced 4-point star sparkles orbiting/radiating around today's cell.
    const SPARKLES: [SparkleSpec; 16] = [
        SparkleSpec { angle_rad: 0.25, base_r: 20.0, drift_r: 14.0, rise_y: 6.0, max_size: 6.4, twinkle_hz: 11.0, phase: 0.0, color_kind: 0 },
        SparkleSpec { angle_rad: 0.85, base_r: 24.0, drift_r: 16.0, rise_y: 8.0, max_size: 5.0, twinkle_hz: 13.5, phase: 1.1, color_kind: 1 },
        SparkleSpec { angle_rad: 1.45, base_r: 18.0, drift_r: 13.0, rise_y: 5.0, max_size: 7.2, twinkle_hz: 9.5, phase: 2.3, color_kind: 2 },
        SparkleSpec { angle_rad: 2.05, base_r: 26.0, drift_r: 15.0, rise_y: 7.0, max_size: 4.5, twinkle_hz: 14.0, phase: 0.7, color_kind: 0 },
        SparkleSpec { angle_rad: 2.60, base_r: 21.0, drift_r: 14.0, rise_y: 9.0, max_size: 6.2, twinkle_hz: 10.5, phase: 3.1, color_kind: 1 },
        SparkleSpec { angle_rad: 3.20, base_r: 25.0, drift_r: 12.0, rise_y: 6.0, max_size: 5.4, twinkle_hz: 12.0, phase: 1.9, color_kind: 2 },
        SparkleSpec { angle_rad: 3.85, base_r: 19.0, drift_r: 16.0, rise_y: 10.0, max_size: 6.8, twinkle_hz: 9.8, phase: 4.2, color_kind: 0 },
        SparkleSpec { angle_rad: 4.40, base_r: 23.0, drift_r: 14.0, rise_y: 8.0, max_size: 4.8, twinkle_hz: 13.0, phase: 2.7, color_kind: 1 },
        SparkleSpec { angle_rad: 5.05, base_r: 20.0, drift_r: 15.0, rise_y: 7.0, max_size: 6.0, twinkle_hz: 11.4, phase: 5.1, color_kind: 2 },
        SparkleSpec { angle_rad: 5.70, base_r: 24.0, drift_r: 13.0, rise_y: 9.0, max_size: 5.2, twinkle_hz: 12.6, phase: 0.4, color_kind: 0 },
        SparkleSpec { angle_rad: 0.55, base_r: 12.0, drift_r: 18.0, rise_y: 4.0, max_size: 3.8, twinkle_hz: 15.0, phase: 3.7, color_kind: 1 },
        SparkleSpec { angle_rad: 1.75, base_r: 14.0, drift_r: 19.0, rise_y: 6.0, max_size: 4.0, twinkle_hz: 14.5, phase: 1.5, color_kind: 0 },
        SparkleSpec { angle_rad: 2.95, base_r: 13.0, drift_r: 17.0, rise_y: 5.0, max_size: 3.6, twinkle_hz: 16.0, phase: 4.8, color_kind: 2 },
        SparkleSpec { angle_rad: 4.10, base_r: 15.0, drift_r: 18.0, rise_y: 8.0, max_size: 4.2, twinkle_hz: 13.8, phase: 2.0, color_kind: 1 },
        SparkleSpec { angle_rad: 5.35, base_r: 14.0, drift_r: 17.0, rise_y: 7.0, max_size: 3.9, twinkle_hz: 15.5, phase: 5.6, color_kind: 0 },
        SparkleSpec { angle_rad: 6.00, base_r: 28.0, drift_r: 12.0, rise_y: 10.0, max_size: 5.6, twinkle_hz: 10.2, phase: 2.9, color_kind: 2 },
    ];

    let norm = (elapsed / GLITTER_DURATION_SECS).clamp(0.0, 1.0);
    // Ease-out radial expansion so particles burst outward briskly then settle as they fade.
    let ease_out = 1.0 - (1.0 - norm).powi(3);

    for sp in &SPARKLES {
        let twinkle = 0.42 + 0.58 * (0.5 + 0.5 * (elapsed * sp.twinkle_hz + sp.phase).sin());
        let alpha_f = (fade * twinkle).clamp(0.0, 1.0);
        let alpha = (alpha_f * 245.0).round() as u8;
        if alpha < 4 {
            continue;
        }

        let r = sp.base_r + sp.drift_r * ease_out;
        let px = center.x + sp.angle_rad.cos() * r;
        let py = center.y + sp.angle_rad.sin() * (r * 0.88) - sp.rise_y * ease_out;
        let outer_r = sp.max_size * (0.55 + 0.45 * twinkle);

        let (cr, cg, cb) = match sp.color_kind {
            0 => (0xFF, 0xF8, 0xDC), // #FFF8DC
            1 => (0xFF, 0xE2, 0x4D), // #FFE24D
            _ => (0xFF, 0xC1, 0x07), // #FFC107
        };

        if let Some(star_path) = unit_star_path() {
            let mut paint = Paint::default();
            paint.anti_alias = true;
            paint.set_color_rgba8(cr, cg, cb, alpha);
            let star_tx = transform.pre_translate(px, py).pre_scale(outer_r, outer_r);
            pixmap.fill_path(star_path, &paint, FillRule::Winding, star_tx, body_clip);
        } else if let Some(star_path) = build_four_point_star_path(px, py, outer_r, outer_r * 0.24) {
            let mut paint = Paint::default();
            paint.anti_alias = true;
            paint.set_color_rgba8(cr, cg, cb, alpha);
            pixmap.fill_path(&star_path, &paint, FillRule::Winding, transform, body_clip);
        }

        if outer_r >= 4.5 {
            if let Some(core) = PathBuilder::from_circle(px, py, outer_r * 0.22) {
                let mut core_paint = Paint::default();
                core_paint.anti_alias = true;
                core_paint.set_color_rgba8(0xFF, 0xF8, 0xDC, alpha);
                pixmap.fill_path(&core, &core_paint, FillRule::Winding, transform, body_clip);
            }
        }
    }
}

fn build_four_point_star_path(cx: f32, cy: f32, outer_r: f32, inner_r: f32) -> Option<Path> {
    let diag = inner_r * std::f32::consts::FRAC_1_SQRT_2;
    let mut pb = PathBuilder::new();
    pb.move_to(cx, cy - outer_r);
    pb.line_to(cx + diag, cy - diag);
    pb.line_to(cx + outer_r, cy);
    pb.line_to(cx + diag, cy + diag);
    pb.line_to(cx, cy + outer_r);
    pb.line_to(cx - diag, cy + diag);
    pb.line_to(cx - outer_r, cy);
    pb.line_to(cx - diag, cy - diag);
    pb.close();
    pb.finish()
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

fn draw_header_controls(
    pixmap: &mut Pixmap,
    state: &UiState,
    text: &TextRenderer,
    transform: Transform,
    scale_factor: f32,
) {
    // Left side: < [MONTH] >
    draw_nav_chevron_button(
        pixmap,
        PREV_MONTH_RECT,
        true,
        state.prev_hovered,
        state.prev_pressed,
        transform,
    );

    let month_name = month_name_upper(state.displayed_month);
    text.draw_text(
        pixmap,
        MONTH_LABEL_RECT.offset(0.0, 1.0),
        month_name,
        17.5,
        FontWeight::Bold,
        TextAlign::Center,
        Color::from_rgba8(0, 0, 0, 72),
        scale_factor,
    );
    text.draw_text(
        pixmap,
        MONTH_LABEL_RECT,
        month_name,
        17.5,
        FontWeight::Bold,
        TextAlign::Center,
        Color::WHITE,
        scale_factor,
    );

    draw_nav_chevron_button(
        pixmap,
        NEXT_MONTH_RECT,
        false,
        state.next_hovered,
        state.next_pressed,
        transform,
    );

    // Right side (left of close button, right edge <= 404): Large bold 4-digit year.
    let year_text = format!("{:04}", state.displayed_year);
    text.draw_text(
        pixmap,
        YEAR_LABEL_RECT.offset(0.0, 1.0),
        &year_text,
        21.0,
        FontWeight::Bold,
        TextAlign::Right,
        Color::from_rgba8(0, 0, 0, 72),
        scale_factor,
    );
    text.draw_text(
        pixmap,
        YEAR_LABEL_RECT,
        &year_text,
        21.0,
        FontWeight::Bold,
        TextAlign::Right,
        Color::WHITE,
        scale_factor,
    );
}

fn draw_nav_chevron_button(
    pixmap: &mut Pixmap,
    rect: Rect,
    is_prev: bool,
    hovered: bool,
    pressed: bool,
    transform: Transform,
) {
    if pressed {
        if let Some(bg) = build_rounded_rect_path(rect, NAV_BUTTON_CORNER_RADIUS) {
            let mut paint = Paint::default();
            paint.anti_alias = true;
            paint.set_color_rgba8(0, 0, 0, 95);
            pixmap.fill_path(&bg, &paint, FillRule::Winding, transform, None);
        }
    } else if hovered {
        if let Some(bg) = build_rounded_rect_path(rect, NAV_BUTTON_CORNER_RADIUS) {
            let mut paint = Paint::default();
            paint.anti_alias = true;
            paint.set_color_rgba8(0, 0, 0, 50);
            pixmap.fill_path(&bg, &paint, FillRule::Winding, transform, None);
        }
        let border_rect = rect.expand_edges(0.5, 0.5, -0.5, -0.5);
        if let Some(border) = build_rounded_rect_path(border_rect, NAV_BUTTON_CORNER_RADIUS - 0.5) {
            let mut paint = Paint::default();
            paint.anti_alias = true;
            paint.set_color_rgba8(255, 255, 255, 42);
            let stroke = Stroke {
                width: 1.0,
                ..Stroke::default()
            };
            pixmap.stroke_path(&border, &paint, &stroke, transform, None);
        }
    }

    let cx = rect.center_x();
    let cy = rect.center_y() + if pressed { 0.5 } else { 0.0 };
    let mut pb = PathBuilder::new();
    if is_prev {
        pb.move_to(cx + 2.6, cy - 5.2);
        pb.line_to(cx - 2.8, cy);
        pb.line_to(cx + 2.6, cy + 5.2);
    } else {
        pb.move_to(cx - 2.6, cy - 5.2);
        pb.line_to(cx + 2.8, cy);
        pb.line_to(cx - 2.6, cy + 5.2);
    }

    if let Some(path) = pb.finish() {
        let alpha = if pressed {
            255
        } else if hovered {
            245
        } else {
            215
        };
        let mut paint = Paint::default();
        paint.anti_alias = true;
        paint.set_color_rgba8(255, 255, 255, alpha);
        let stroke = Stroke {
            width: 2.0,
            line_cap: LineCap::Round,
            line_join: LineJoin::Round,
            ..Stroke::default()
        };
        pixmap.stroke_path(&path, &paint, &stroke, transform, None);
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
    draw_pill_button_inner(pixmap, state, text, transform, scale_factor, None);
}

fn draw_pill_button_inner(
    pixmap: &mut Pixmap,
    state: &UiState,
    text: &TextRenderer,
    transform: Transform,
    scale_factor: f32,
    cached_shadow: Option<&PillShadowSprite>,
) {
    let pill_rect = active_pill_rect(state.pill_pressed);

    // 1. Multi-layer drop shadow underneath
    if let Some(sprite) = cached_shadow.and_then(|s| s.pixmap.as_ref().map(|pm| (s.x, s.y, pm))) {
        let paint = PixmapPaint::default();
        pixmap.draw_pixmap(sprite.0, sprite.1, sprite.2.as_ref(), &paint, Transform::identity(), None);
    } else {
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
    fn embedded_logo_decodes_cleanly() {
        let logo = decoded_logo_pixmap().expect("embedded rustgui.png must decode");
        assert!(logo.width() >= 64 && logo.height() >= 64);
    }

    #[test]
    fn longest_month_fits_header_slot() {
        let text = TextRenderer::new();
        let w = text.measure_ink_width("SEPTEMBER", 17.5, FontWeight::Bold);
        assert!(
            w <= MONTH_LABEL_RECT.w,
            "SEPTEMBER width {w} must fit in MONTH_LABEL_RECT.w ({})",
            MONTH_LABEL_RECT.w
        );
    }

    #[test]
    fn renders_expected_layers_and_transparent_padding() {
        let mut pixmap = Pixmap::new(WINDOW_WIDTH, WINDOW_HEIGHT).expect("pixmap");
        let mut state = UiState::with_today(LocalDate::new(2026, 12, 1));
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

        // Red header band at (270, 99) has strong red channel and full opacity.
        let header_px = pixel_at(&pixmap, 270, 99);
        assert_eq!(header_px[3], 255);
        assert!(header_px[0] > 150 && header_px[1] < 50 && header_px[2] < 50);

        // Dark body margin at (42, 300) is opaque dark charcoal.
        let body_px = pixel_at(&pixmap, 42, 300);
        assert_eq!(body_px[3], 255);
        assert!(body_px[0] < 30 && body_px[1] < 30 && body_px[2] < 35);

        // Overlapping yellow pill button at (180, 566) is warm yellow and opaque.
        let pill_px = pixel_at(&pixmap, 180, 566);
        assert_eq!(pill_px[3], 255);
        assert!(pill_px[0] > 230 && pill_px[1] > 160 && pill_px[2] < 40);

        // Render mid-glitter frame cleanly without disturbing transparent outer bounds.
        state.jump_to_date_with_glitter(LocalDate::new(2026, 12, 1));
        state.advance_animation(0.25);
        render_popup(&mut pixmap, &state, &text, 1.0);
        assert_eq!(pixel_at(&pixmap, 0, 0)[3], 0);

        if let Ok(path) = std::env::var("RUSTGUI_PREVIEW_PNG") {
            pixmap.save_png(path).expect("save preview png");
        }
    }

    #[test]
    fn cached_render_matches_layers_across_glitter_frames() {
        let mut uncached = Pixmap::new(WINDOW_WIDTH, WINDOW_HEIGHT).expect("pixmap");
        let mut cached = Pixmap::new(WINDOW_WIDTH, WINDOW_HEIGHT).expect("pixmap");
        let mut state = UiState::with_today(LocalDate::new(2026, 12, 1));
        state.jump_to_date_with_glitter(LocalDate::new(2026, 12, 1));
        state.advance_animation(0.25);

        let text = TextRenderer::new();
        let mut cache = RenderCache::default();
        render_popup(&mut uncached, &state, &text, 1.0);
        render_popup_cached(&mut cached, &state, &text, 1.0, &mut cache);

        assert_eq!(pixel_at(&cached, 0, 0)[3], 0);
        assert_eq!(pixel_at(&cached, 106, 28)[3], 255);
        assert_eq!(pixel_at(&cached, 270, 99), pixel_at(&uncached, 270, 99));
        assert_eq!(pixel_at(&cached, 42, 300), pixel_at(&uncached, 42, 300));
        assert_eq!(pixel_at(&cached, 180, 566), pixel_at(&uncached, 180, 566));
    }
}
