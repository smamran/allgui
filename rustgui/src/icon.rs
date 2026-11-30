//! Procedural high-DPI app icon rendering matching the popup card's visual identity.

use tiny_skia::{
    Color, FillRule, GradientStop, LineCap, LineJoin, LinearGradient, Mask, Paint, Path,
    PathBuilder, Pixmap, Point, RadialGradient, SpreadMode, Stroke, Transform,
};
use winit::window::Icon;

const KAPPA: f32 = 0.552_284_75;

/// Renders the app icon into a `size x size` premultiplied RGBA `Pixmap`.
/// Designed on a `256 x 256` virtual canvas and anti-aliased cleanly at any resolution.
pub fn render_icon_pixmap(size: u32) -> Option<Pixmap> {
    let mut pixmap = Pixmap::new(size, size)?;
    pixmap.fill(Color::TRANSPARENT);

    let scale = size as f32 / 256.0;
    let transform = Transform::from_scale(scale, scale);

    // Card bounds inside 256x256 canvas, leaving room for top rings and bottom pill + shadow.
    let card_x = 28.0;
    let card_y = 38.0;
    let card_w = 200.0;
    let card_h = 188.0;
    let card_r = 28.0;
    let header_h = 52.0;

    // 1. Soft multi-layer drop shadow behind card
    let mut shadow_paint = Paint::default();
    shadow_paint.anti_alias = true;
    for i in (1..=10).rev() {
        let ratio = i as f32 / 10.0;
        let spread = 14.0 * ratio;
        let offset_y = 7.0;
        let alpha = ((1.0 - ratio).powi(2) * 34.0).round() as u8;
        if alpha == 0 {
            continue;
        }
        if let Some(p) = build_rounded_rect(
            card_x - 0.75 * spread,
            card_y - 0.35 * spread + offset_y,
            card_w + 1.5 * spread,
            card_h + 1.35 * spread,
            card_r + 0.45 * spread,
        ) {
            shadow_paint.set_color_rgba8(0, 0, 0, alpha);
            pixmap.fill_path(&p, &shadow_paint, FillRule::Winding, transform, None);
        }
    }

    // 2. Main dark body (square top at header seam, rounded bottom)
    let body_y = card_y + header_h;
    let body_h = card_h - header_h;
    if let Some(body_path) = build_bottom_rounded_rect(card_x, body_y, card_w, body_h, card_r) {
        if let Some(grad) = LinearGradient::new(
            Point::from_xy(card_x, body_y),
            Point::from_xy(card_x, card_y + card_h),
            vec![
                GradientStop::new(0.0, Color::from_rgba8(0x18, 0x1A, 0x20, 255)),
                GradientStop::new(1.0, Color::from_rgba8(0x0B, 0x0C, 0x10, 255)),
            ],
            SpreadMode::Pad,
            Transform::identity(),
        ) {
            let paint = Paint {
                shader: grad,
                anti_alias: true,
                ..Paint::default()
            };
            pixmap.fill_path(&body_path, &paint, FillRule::Winding, transform, None);
        }
    }

    // Subtle inner border along left, bottom, right of dark body
    {
        let inset = 1.5;
        let r = card_r - inset;
        let left = card_x + inset;
        let right = card_x + card_w - inset;
        let bottom = card_y + card_h - inset;
        let k = KAPPA * r;

        let mut pb = PathBuilder::new();
        pb.move_to(left, body_y);
        pb.line_to(left, bottom - r);
        pb.cubic_to(left, bottom - r + k, left + r - k, bottom, left + r, bottom);
        pb.line_to(right - r, bottom);
        pb.cubic_to(right - r + k, bottom, right, bottom - r + k, right, bottom - r);
        pb.line_to(right, body_y);

        if let Some(path) = pb.finish() {
            let mut paint = Paint::default();
            paint.anti_alias = true;
            paint.set_color_rgba8(255, 255, 255, 28);
            let stroke = Stroke {
                width: 2.0,
                line_join: LineJoin::Round,
                ..Stroke::default()
            };
            pixmap.stroke_path(&path, &paint, &stroke, transform, None);
        }
    }

    // 3. Minimalist 3x2 calendar tile motif inside dark body (with one glowing golden tile)
    {
        let cols = 3;
        let rows = 2;
        let gap = 12.0;
        let tile_w = 40.0;
        let tile_h = 30.0;
        let grid_w = cols as f32 * tile_w + (cols - 1) as f32 * gap;
        let start_x = card_x + (card_w - grid_w) * 0.5;
        let start_y = body_y + 22.0;

        for row in 0..rows {
            for col in 0..cols {
                let tx = start_x + col as f32 * (tile_w + gap);
                let ty = start_y + row as f32 * (tile_h + gap);
                let is_today = row == 0 && col == 1;

                if let Some(tile_path) = build_rounded_rect(tx, ty, tile_w, tile_h, 8.0) {
                    if is_today {
                        if let Some(grad) = LinearGradient::new(
                            Point::from_xy(tx, ty),
                            Point::from_xy(tx, ty + tile_h),
                            vec![
                                GradientStop::new(0.0, Color::from_rgba8(0xFF, 0xE2, 0x4D, 255)),
                                GradientStop::new(1.0, Color::from_rgba8(0xF5, 0x9A, 0x00, 255)),
                            ],
                            SpreadMode::Pad,
                            Transform::identity(),
                        ) {
                            let paint = Paint {
                                shader: grad,
                                anti_alias: true,
                                ..Paint::default()
                            };
                            pixmap.fill_path(&tile_path, &paint, FillRule::Winding, transform, None);
                        }
                    } else {
                        let mut paint = Paint::default();
                        paint.anti_alias = true;
                        paint.set_color_rgba8(255, 255, 255, 22);
                        pixmap.fill_path(&tile_path, &paint, FillRule::Winding, transform, None);

                        let mut stroke_paint = Paint::default();
                        stroke_paint.anti_alias = true;
                        stroke_paint.set_color_rgba8(255, 255, 255, 18);
                        let stroke = Stroke {
                            width: 1.5,
                            ..Stroke::default()
                        };
                        pixmap.stroke_path(&tile_path, &stroke_paint, &stroke, transform, None);
                    }
                }
            }
        }
    }

    // 4. Red gradient header (rounded top corners, square bottom)
    if let Some(header_path) = build_top_rounded_rect(card_x, card_y, card_w, header_h, card_r) {
        if let Some(grad) = LinearGradient::new(
            Point::from_xy(card_x, card_y),
            Point::from_xy(card_x, card_y + header_h),
            vec![
                GradientStop::new(0.00, Color::from_rgba8(0xEC, 0x40, 0x3C, 255)),
                GradientStop::new(0.55, Color::from_rgba8(0xC9, 0x23, 0x20, 255)),
                GradientStop::new(1.00, Color::from_rgba8(0x96, 0x13, 0x11, 255)),
            ],
            SpreadMode::Pad,
            Transform::identity(),
        ) {
            let paint = Paint {
                shader: grad,
                anti_alias: true,
                ..Paint::default()
            };
            pixmap.fill_path(&header_path, &paint, FillRule::Winding, transform, None);
        }
    }

    // Glossy inner highlight along header top curve
    {
        let inset = 2.0;
        let r = card_r - inset;
        let left = card_x + inset;
        let right = card_x + card_w - inset;
        let top = card_y + inset;
        let k = KAPPA * r;

        let mut pb = PathBuilder::new();
        pb.move_to(left, top + r);
        pb.cubic_to(left, top + r - k, left + r - k, top, left + r, top);
        pb.line_to(right - r, top);
        pb.cubic_to(right - r + k, top, right, top + r - k, right, top + r);
        if let Some(path) = pb.finish() {
            let mut paint = Paint::default();
            paint.anti_alias = true;
            paint.set_color_rgba8(255, 255, 255, 75);
            let stroke = Stroke {
                width: 2.6,
                line_cap: LineCap::Round,
                ..Stroke::default()
            };
            pixmap.stroke_path(&path, &paint, &stroke, transform, None);
        }
    }

    // Bottom header divider seam
    {
        let mut pb = PathBuilder::new();
        pb.move_to(card_x, body_y - 1.0);
        pb.line_to(card_x + card_w, body_y - 1.0);
        if let Some(path) = pb.finish() {
            let mut paint = Paint::default();
            paint.anti_alias = true;
            paint.set_color_rgba8(0, 0, 0, 175);
            let stroke = Stroke {
                width: 2.5,
                ..Stroke::default()
            };
            pixmap.stroke_path(&path, &paint, &stroke, transform, None);
        }
    }

    // 5. Two bold metallic binding rings & grommets (scaled cleanly for small icon readability)
    let ring_xs = [card_x + 56.0, card_x + card_w - 56.0];
    let ring_w = 20.0;
    let ring_top = 14.0;
    let grommet_y = card_y + 20.0;
    let ring_bottom = grommet_y + 3.0;
    let ring_h = ring_bottom - ring_top;
    let ring_r = ring_w * 0.5;

    for cx in ring_xs {
        // Cast shadow onto header
        if let Some(sp) = build_rounded_rect(cx - 12.0, card_y + 1.5, 25.0, 32.0, 12.5) {
            let mut paint = Paint::default();
            paint.anti_alias = true;
            paint.set_color_rgba8(0, 0, 0, 65);
            pixmap.fill_path(&sp, &paint, FillRule::Winding, transform, None);
        }

        // Grommet rim
        if let Some(rim) = PathBuilder::from_circle(cx, grommet_y, 16.5) {
            if let Some(grad) = LinearGradient::new(
                Point::from_xy(cx, grommet_y - 16.5),
                Point::from_xy(cx, grommet_y + 16.5),
                vec![
                    GradientStop::new(0.0, Color::from_rgba8(0, 0, 0, 125)),
                    GradientStop::new(1.0, Color::from_rgba8(255, 145, 145, 48)),
                ],
                SpreadMode::Pad,
                Transform::identity(),
            ) {
                let paint = Paint {
                    shader: grad,
                    anti_alias: true,
                    ..Paint::default()
                };
                pixmap.fill_path(&rim, &paint, FillRule::Winding, transform, None);
            }
        }

        // Dark grommet hole
        if let Some(hole) = PathBuilder::from_circle(cx, grommet_y, 14.0) {
            let hc = Point::from_xy(cx, grommet_y + 2.0);
            if let Some(grad) = RadialGradient::new(
                hc,
                hc,
                14.0,
                vec![
                    GradientStop::new(0.00, Color::from_rgba8(0x07, 0x02, 0x03, 255)),
                    GradientStop::new(0.75, Color::from_rgba8(0x10, 0x05, 0x06, 255)),
                    GradientStop::new(1.00, Color::from_rgba8(0x2B, 0x07, 0x08, 255)),
                ],
                SpreadMode::Pad,
                Transform::identity(),
            ) {
                let paint = Paint {
                    shader: grad,
                    anti_alias: true,
                    ..Paint::default()
                };
                pixmap.fill_path(&hole, &paint, FillRule::Winding, transform, None);
            }
        }

        // Metallic ring capsule
        let ring_left = cx - ring_w * 0.5;
        let Some(capsule) = build_rounded_rect(ring_left, ring_top, ring_w, ring_h, ring_r) else {
            continue;
        };

        if let Some(cyl) = LinearGradient::new(
            Point::from_xy(ring_left, ring_top),
            Point::from_xy(ring_left + ring_w, ring_top),
            vec![
                GradientStop::new(0.00, Color::from_rgba8(0x57, 0x5D, 0x66, 255)),
                GradientStop::new(0.18, Color::from_rgba8(0xBD, 0xC5, 0xCE, 255)),
                GradientStop::new(0.36, Color::from_rgba8(0xF6, 0xF9, 0xFC, 255)),
                GradientStop::new(0.56, Color::from_rgba8(0x9A, 0xA2, 0xAC, 255)),
                GradientStop::new(0.82, Color::from_rgba8(0x67, 0x6E, 0x78, 255)),
                GradientStop::new(1.00, Color::from_rgba8(0x3B, 0x40, 0x48, 255)),
            ],
            SpreadMode::Pad,
            Transform::identity(),
        ) {
            let paint = Paint {
                shader: cyl,
                anti_alias: true,
                ..Paint::default()
            };
            pixmap.fill_path(&capsule, &paint, FillRule::Winding, transform, None);
        }

        if let Some(depth) = LinearGradient::new(
            Point::from_xy(cx, ring_top),
            Point::from_xy(cx, ring_bottom),
            vec![
                GradientStop::new(0.00, Color::from_rgba8(255, 255, 255, 70)),
                GradientStop::new(0.25, Color::from_rgba8(255, 255, 255, 12)),
                GradientStop::new(0.75, Color::from_rgba8(0, 0, 0, 12)),
                GradientStop::new(1.00, Color::from_rgba8(0, 0, 0, 130)),
            ],
            SpreadMode::Pad,
            Transform::identity(),
        ) {
            let paint = Paint {
                shader: depth,
                anti_alias: true,
                ..Paint::default()
            };
            pixmap.fill_path(&capsule, &paint, FillRule::Winding, transform, None);
        }

        // Specular highlight clipped to ring capsule
        let spec_x = ring_left + ring_w * 0.34;
        let mut spec_pb = PathBuilder::new();
        spec_pb.move_to(spec_x, ring_top + 5.0);
        spec_pb.line_to(spec_x, ring_bottom - 5.5);
        if let Some(spec_path) = spec_pb.finish() {
            let mut mask = Mask::new(pixmap.width(), pixmap.height());
            if let Some(ref mut m) = mask {
                m.fill_path(&capsule, FillRule::Winding, true, transform);
            }
            if let Some(sg) = LinearGradient::new(
                Point::from_xy(spec_x, ring_top + 5.0),
                Point::from_xy(spec_x, ring_bottom - 5.5),
                vec![
                    GradientStop::new(0.0, Color::from_rgba8(255, 255, 255, 210)),
                    GradientStop::new(0.5, Color::from_rgba8(255, 255, 255, 135)),
                    GradientStop::new(1.0, Color::from_rgba8(255, 255, 255, 20)),
                ],
                SpreadMode::Pad,
                Transform::identity(),
            ) {
                let paint = Paint {
                    shader: sg,
                    anti_alias: true,
                    ..Paint::default()
                };
                let stroke = Stroke {
                    width: 2.2,
                    line_cap: LineCap::Round,
                    ..Stroke::default()
                };
                pixmap.stroke_path(&spec_path, &paint, &stroke, transform, mask.as_ref());
            }
        }

        let mut contour = Paint::default();
        contour.anti_alias = true;
        contour.set_color_rgba8(18, 20, 24, 165);
        let stroke = Stroke {
            width: 1.6,
            ..Stroke::default()
        };
        pixmap.stroke_path(&capsule, &contour, &stroke, transform, None);
    }

    // 6. Signature overlapping bottom golden pill button
    let pill_w = 104.0;
    let pill_h = 28.0;
    let pill_x = card_x + (card_w - pill_w) * 0.5;
    let pill_y = card_y + card_h - pill_h * 0.5;
    let pill_r = pill_h * 0.5;

    for i in (1..=6).rev() {
        let ratio = i as f32 / 6.0;
        let spread = 8.0 * ratio;
        let alpha = ((1.0 - ratio).powi(2) * 34.0).round() as u8;
        if let Some(sp) = build_rounded_rect(
            pill_x - 0.7 * spread,
            pill_y - 0.3 * spread + 4.5,
            pill_w + 1.4 * spread,
            pill_h + 1.2 * spread + 4.5,
            pill_r + 0.45 * spread,
        ) {
            let mut p = Paint::default();
            p.anti_alias = true;
            p.set_color_rgba8(0, 0, 0, alpha);
            pixmap.fill_path(&sp, &p, FillRule::Winding, transform, None);
        }
    }

    if let Some(pill) = build_rounded_rect(pill_x, pill_y, pill_w, pill_h, pill_r) {
        if let Some(grad) = LinearGradient::new(
            Point::from_xy(pill_x, pill_y),
            Point::from_xy(pill_x, pill_y + pill_h),
            vec![
                GradientStop::new(0.00, Color::from_rgba8(0xFF, 0xE2, 0x4D, 255)),
                GradientStop::new(0.48, Color::from_rgba8(0xFF, 0xC2, 0x0E, 255)),
                GradientStop::new(1.00, Color::from_rgba8(0xF5, 0x9A, 0x00, 255)),
            ],
            SpreadMode::Pad,
            Transform::identity(),
        ) {
            let paint = Paint {
                shader: grad,
                anti_alias: true,
                ..Paint::default()
            };
            pixmap.fill_path(&pill, &paint, FillRule::Winding, transform, None);
        }

        if let Some(rim) = build_rounded_rect(
            pill_x + 1.5,
            pill_y + 1.5,
            pill_w - 3.0,
            pill_h - 3.0,
            pill_r - 1.5,
        ) {
            if let Some(rg) = LinearGradient::new(
                Point::from_xy(pill_x, pill_y + 1.5),
                Point::from_xy(pill_x, pill_y + pill_h - 1.5),
                vec![
                    GradientStop::new(0.00, Color::from_rgba8(255, 255, 255, 160)),
                    GradientStop::new(0.45, Color::from_rgba8(255, 255, 255, 0)),
                    GradientStop::new(1.00, Color::from_rgba8(255, 255, 255, 0)),
                ],
                SpreadMode::Pad,
                Transform::identity(),
            ) {
                let paint = Paint {
                    shader: rg,
                    anti_alias: true,
                    ..Paint::default()
                };
                let stroke = Stroke {
                    width: 2.0,
                    ..Stroke::default()
                };
                pixmap.stroke_path(&rim, &paint, &stroke, transform, None);
            }
        }

        let mut border = Paint::default();
        border.anti_alias = true;
        border.set_color_rgba8(130, 78, 0, 125);
        let stroke = Stroke {
            width: 1.5,
            ..Stroke::default()
        };
        pixmap.stroke_path(&pill, &border, &stroke, transform, None);
    }

    Some(pixmap)
}

/// Converts a premultiplied `Pixmap` into a `winit::window::Icon` (straight RGBA).
pub fn build_window_icon(size: u32) -> Option<Icon> {
    let pixmap = render_icon_pixmap(size)?;
    let mut straight = Vec::with_capacity(pixmap.data().len());

    for px in pixmap.data().chunks_exact(4) {
        let a = px[3];
        if a == 0 {
            straight.extend_from_slice(&[0, 0, 0, 0]);
        } else if a == 255 {
            straight.extend_from_slice(px);
        } else {
            let af = a as f32 / 255.0;
            let r = (px[0] as f32 / af).round().clamp(0.0, 255.0) as u8;
            let g = (px[1] as f32 / af).round().clamp(0.0, 255.0) as u8;
            let b = (px[2] as f32 / af).round().clamp(0.0, 255.0) as u8;
            straight.extend_from_slice(&[r, g, b, a]);
        }
    }

    Icon::from_rgba(straight, size, size).ok()
}

/// Encodes a multi-resolution PNG-compressed `.ico` file (`16`, `32`, `48`, `256`).
#[cfg(test)]
pub fn encode_multi_size_ico(sizes: &[u32]) -> Option<Vec<u8>> {
    let mut pngs: Vec<(u32, Vec<u8>)> = Vec::with_capacity(sizes.len());
    for &sz in sizes {
        let pm = render_icon_pixmap(sz)?;
        let bytes = pm.encode_png().ok()?;
        pngs.push((sz, bytes));
    }

    let count = pngs.len() as u16;
    let mut out = Vec::new();
    // ICONDIR header
    out.extend_from_slice(&0u16.to_le_bytes()); // reserved
    out.extend_from_slice(&1u16.to_le_bytes()); // type = ICO
    out.extend_from_slice(&count.to_le_bytes());

    let mut offset = 6u32 + (pngs.len() as u32) * 16;
    for (sz, bytes) in &pngs {
        let dim = if *sz >= 256 { 0u8 } else { *sz as u8 };
        out.push(dim); // width
        out.push(dim); // height
        out.push(0); // color count
        out.push(0); // reserved
        out.extend_from_slice(&1u16.to_le_bytes()); // planes
        out.extend_from_slice(&32u16.to_le_bytes()); // bit count
        out.extend_from_slice(&(bytes.len() as u32).to_le_bytes());
        out.extend_from_slice(&offset.to_le_bytes());
        offset += bytes.len() as u32;
    }

    for (_, bytes) in pngs {
        out.extend_from_slice(&bytes);
    }
    Some(out)
}

fn build_rounded_rect(x: f32, y: f32, w: f32, h: f32, radius: f32) -> Option<Path> {
    let r = radius.min(w * 0.5).min(h * 0.5).max(0.0);
    let k = KAPPA * r;
    let right = x + w;
    let bottom = y + h;

    let mut pb = PathBuilder::new();
    pb.move_to(x + r, y);
    pb.line_to(right - r, y);
    pb.cubic_to(right - r + k, y, right, y + r - k, right, y + r);
    pb.line_to(right, bottom - r);
    pb.cubic_to(right, bottom - r + k, right - r + k, bottom, right - r, bottom);
    pb.line_to(x + r, bottom);
    pb.cubic_to(x + r - k, bottom, x, bottom - r + k, x, bottom - r);
    pb.line_to(x, y + r);
    pb.cubic_to(x, y + r - k, x + r - k, y, x + r, y);
    pb.close();
    pb.finish()
}

fn build_top_rounded_rect(x: f32, y: f32, w: f32, h: f32, radius: f32) -> Option<Path> {
    let r = radius.min(w * 0.5).min(h).max(0.0);
    let k = KAPPA * r;
    let right = x + w;
    let bottom = y + h;

    let mut pb = PathBuilder::new();
    pb.move_to(x + r, y);
    pb.line_to(right - r, y);
    pb.cubic_to(right - r + k, y, right, y + r - k, right, y + r);
    pb.line_to(right, bottom);
    pb.line_to(x, bottom);
    pb.line_to(x, y + r);
    pb.cubic_to(x, y + r - k, x + r - k, y, x + r, y);
    pb.close();
    pb.finish()
}

fn build_bottom_rounded_rect(x: f32, y: f32, w: f32, h: f32, radius: f32) -> Option<Path> {
    let r = radius.min(w * 0.5).min(h).max(0.0);
    let k = KAPPA * r;
    let right = x + w;
    let bottom = y + h;

    let mut pb = PathBuilder::new();
    pb.move_to(x, y);
    pb.line_to(right, y);
    pb.line_to(right, bottom - r);
    pb.cubic_to(right, bottom - r + k, right - r + k, bottom, right - r, bottom);
    pb.line_to(x + r, bottom);
    pb.cubic_to(x + r - k, bottom, x, bottom - r + k, x, bottom - r);
    pb.line_to(x, y);
    pb.close();
    pb.finish()
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn generates_icon_and_valid_ico_header() {
        let pm = render_icon_pixmap(256).expect("256px icon");
        assert_eq!(pm.width(), 256);
        assert_eq!(pm.height(), 256);

        let ico = encode_multi_size_ico(&[16, 32, 48, 256]).expect("encode ico");
        // Verify ICO magic header: reserved=0, type=1, count=4
        assert_eq!(&ico[0..6], &[0, 0, 1, 0, 4, 0]);

        if let Ok(path) = std::env::var("APPRUSTCUTE_ICON_PREVIEW_PNG") {
            pm.save_png(path).expect("save icon preview");
        }
        if let Ok(path) = std::env::var("APPRUSTCUTE_WRITE_ICO") {
            if let Some(parent) = std::path::Path::new(&path).parent() {
                std::fs::create_dir_all(parent).ok();
            }
            std::fs::write(path, &ico).expect("write app.ico");
        }
    }
}
