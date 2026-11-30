//! Anti-aliased text rendering into `tiny_skia::Pixmap` using `fontdue`.

use std::path::Path;

use fontdue::layout::{CoordinateSystem, Layout, LayoutSettings, TextStyle};
use fontdue::{Font, FontSettings};
use tiny_skia::{Color, Pixmap};

use crate::geometry::Rect;

/// 11pt at 96 DPI (`11.0 * 96.0 / 72.0 = 14.6667 px`).
pub const PILL_FONT_SIZE_PX: f32 = 14.67;

/// Loads a SemiBold UI font from the host OS font directories.
pub struct TextRenderer {
    font: Option<Font>,
}

impl TextRenderer {
    /// Attempts to load a SemiBold sans-serif system font (Segoe UI Semibold on Windows).
    pub fn new() -> Self {
        let font = load_system_semibold_font();
        Self { font }
    }

    /// Draws `text` centered inside `rect` (in logical coordinates, scaled by `scale_factor`).
    pub fn draw_centered_text(
        &self,
        pixmap: &mut Pixmap,
        rect: Rect,
        text: &str,
        font_size_logical: f32,
        color: Color,
        scale_factor: f32,
    ) {
        let Some(font) = &self.font else {
            return;
        };
        if text.is_empty() {
            return;
        }

        let px_size = font_size_logical * scale_factor;
        let fonts = [font];

        let mut layout = Layout::new(CoordinateSystem::PositiveYDown);
        layout.reset(&LayoutSettings {
            x: 0.0,
            y: 0.0,
            ..LayoutSettings::default()
        });
        layout.append(&fonts, &TextStyle::new(text, px_size, 0));

        let glyphs = layout.glyphs();
        if glyphs.is_empty() {
            return;
        }

        // Measure horizontal ink span from laid-out glyphs.
        let mut min_x = f32::INFINITY;
        let mut max_x = f32::NEG_INFINITY;
        for g in glyphs {
            if g.width > 0 && g.height > 0 {
                min_x = min_x.min(g.x);
                max_x = max_x.max(g.x + g.width as f32);
            }
        }
        if !min_x.is_finite() || !max_x.is_finite() {
            return;
        }

        // Optically center vertically using cap height (measured from 'H' or 'T')
        // so letters with descenders like 'y' in "Today" don't push the label upward.
        let line_metrics = font.horizontal_line_metrics(px_size);
        let cap_metrics = font.metrics('T', px_size);
        let ascent = line_metrics.map(|m| m.ascent).unwrap_or(px_size * 0.8);
        let cap_h = if cap_metrics.height > 0 {
            cap_metrics.height as f32
        } else {
            px_size * 0.7
        };

        // In fontdue PositiveYDown layout starting at y=0, baseline sits at `ascent`.
        let rect_cx = rect.center_x() * scale_factor;
        let rect_cy = rect.center_y() * scale_factor;
        let offset_x = rect_cx - (min_x + max_x) * 0.5;
        let target_baseline_y = rect_cy + cap_h * 0.5;
        let offset_y = target_baseline_y - ascent;

        let tr = color.red() * 255.0;
        let tg = color.green() * 255.0;
        let tb = color.blue() * 255.0;
        let ta = color.alpha();

        let pix_w = pixmap.width() as i32;
        let pix_h = pixmap.height() as i32;
        let data = pixmap.data_mut();

        for g in glyphs {
            if g.width == 0 || g.height == 0 {
                continue;
            }
            let (metrics, bitmap) = font.rasterize_config(g.key);
            let gx = (g.x + offset_x).round() as i32;
            let gy = (g.y + offset_y).round() as i32;

            for row in 0..metrics.height {
                let py = gy + row as i32;
                if py < 0 || py >= pix_h {
                    continue;
                }
                for col in 0..metrics.width {
                    let px = gx + col as i32;
                    if px < 0 || px >= pix_w {
                        continue;
                    }
                    let cov = bitmap[row * metrics.width + col];
                    if cov == 0 {
                        continue;
                    }

                    let sa = (cov as f32 / 255.0) * ta;
                    let inv_sa = 1.0 - sa;
                    let idx = ((py * pix_w + px) * 4) as usize;

                    // Blend over premultiplied RGBA destination buffer.
                    let dr = data[idx] as f32;
                    let dg = data[idx + 1] as f32;
                    let db = data[idx + 2] as f32;
                    let da = data[idx + 3] as f32;

                    data[idx] = (sa * tr + inv_sa * dr).round().clamp(0.0, 255.0) as u8;
                    data[idx + 1] = (sa * tg + inv_sa * dg).round().clamp(0.0, 255.0) as u8;
                    data[idx + 2] = (sa * tb + inv_sa * db).round().clamp(0.0, 255.0) as u8;
                    data[idx + 3] = (sa * 255.0 + inv_sa * da).round().clamp(0.0, 255.0) as u8;
                }
            }
        }
    }
}

fn load_system_semibold_font() -> Option<Font> {
    let candidates = [
        // Windows
        r"C:\Windows\Fonts\seguisb.ttf",
        r"C:\Windows\Fonts\segoeuib.ttf",
        r"C:\Windows\Fonts\arialbd.ttf",
        r"C:\Windows\Fonts\segoeui.ttf",
        // macOS
        "/System/Library/Fonts/SFNS.ttf",
        "/System/Library/Fonts/HelveticaNeue.ttc",
        // Linux
        "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf",
        "/usr/share/fonts/truetype/liberation/LiberationSans-Bold.ttf",
        "/usr/share/fonts/truetype/noto/NotoSans-SemiBold.ttf",
    ];

    for path in candidates {
        if Path::new(path).exists() {
            if let Ok(bytes) = std::fs::read(path) {
                if let Ok(font) = Font::from_bytes(bytes, FontSettings::default()) {
                    return Some(font);
                }
            }
        }
    }
    None
}
