//! Anti-aliased text rendering into `tiny_skia::Pixmap` using `fontdue`.

use std::cell::RefCell;
use std::collections::HashMap;
use std::path::Path;
use std::rc::Rc;

use fontdue::layout::{CoordinateSystem, Layout, LayoutSettings, TextStyle};
use fontdue::{Font, FontSettings};
use tiny_skia::{Color, Pixmap};

use crate::geometry::Rect;

/// 11pt at 96 DPI (`11.0 * 96.0 / 72.0 = 14.6667 px`).
pub const PILL_FONT_SIZE_PX: f32 = 14.67;

/// Font weight selection for UI text rendering.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Hash)]
pub enum FontWeight {
    SemiBold,
    Bold,
}

/// Horizontal alignment within the target rectangle.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum TextAlign {
    Center,
    Right,
}

#[derive(Debug, Clone, PartialEq, Eq, Hash)]
struct TextLayoutKey {
    weight: FontWeight,
    px_size_bits: u32,
    text: String,
}

struct CachedGlyphBitmap {
    x: f32,
    y: f32,
    width: usize,
    height: usize,
    bitmap: Vec<u8>,
}

struct CachedTextLayout {
    min_x: f32,
    max_x: f32,
    ascent: f32,
    cap_h: f32,
    glyphs: Vec<CachedGlyphBitmap>,
}

/// Loads SemiBold and Bold UI fonts from the host OS font directories.
pub struct TextRenderer {
    semibold: Option<Font>,
    bold: Option<Font>,
    cache: RefCell<HashMap<TextLayoutKey, Rc<CachedTextLayout>>>,
}

impl TextRenderer {
    /// Attempts to load SemiBold and Bold sans-serif system fonts (Segoe UI on Windows).
    pub fn new() -> Self {
        let semibold = load_first_font(&[
            r"C:\Windows\Fonts\seguisb.ttf",
            r"C:\Windows\Fonts\segoeuib.ttf",
            r"C:\Windows\Fonts\arialbd.ttf",
            r"C:\Windows\Fonts\segoeui.ttf",
            "/System/Library/Fonts/SFNS.ttf",
            "/System/Library/Fonts/HelveticaNeue.ttc",
            "/usr/share/fonts/truetype/noto/NotoSans-SemiBold.ttf",
            "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf",
            "/usr/share/fonts/truetype/liberation/LiberationSans-Bold.ttf",
        ]);
        let bold = load_first_font(&[
            r"C:\Windows\Fonts\segoeuib.ttf",
            r"C:\Windows\Fonts\arialbd.ttf",
            r"C:\Windows\Fonts\seguisb.ttf",
            "/System/Library/Fonts/SFNS.ttf",
            "/System/Library/Fonts/HelveticaNeue.ttc",
            "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf",
            "/usr/share/fonts/truetype/liberation/LiberationSans-Bold.ttf",
        ]);
        Self {
            semibold,
            bold,
            cache: RefCell::new(HashMap::with_capacity(128)),
        }
    }

    fn font_for(&self, weight: FontWeight) -> Option<&Font> {
        match weight {
            FontWeight::SemiBold => self.semibold.as_ref().or(self.bold.as_ref()),
            FontWeight::Bold => self.bold.as_ref().or(self.semibold.as_ref()),
        }
    }

    fn get_or_build_layout(
        &self,
        weight: FontWeight,
        px_size: f32,
        text: &str,
    ) -> Option<Rc<CachedTextLayout>> {
        let key = TextLayoutKey {
            weight,
            px_size_bits: px_size.to_bits(),
            text: text.to_owned(),
        };
        if let Some(hit) = self.cache.borrow().get(&key) {
            return Some(Rc::clone(hit));
        }

        let font = self.font_for(weight)?;
        let fonts = [font];

        let mut layout = Layout::new(CoordinateSystem::PositiveYDown);
        layout.reset(&LayoutSettings {
            x: 0.0,
            y: 0.0,
            ..LayoutSettings::default()
        });
        layout.append(&fonts, &TextStyle::new(text, px_size, 0));

        let raw_glyphs = layout.glyphs();
        if raw_glyphs.is_empty() {
            return None;
        }

        let mut min_x = f32::INFINITY;
        let mut max_x = f32::NEG_INFINITY;
        let mut cached_glyphs = Vec::with_capacity(raw_glyphs.len());
        for g in raw_glyphs {
            if g.width > 0 && g.height > 0 {
                min_x = min_x.min(g.x);
                max_x = max_x.max(g.x + g.width as f32);
                let (metrics, bitmap) = font.rasterize_config(g.key);
                cached_glyphs.push(CachedGlyphBitmap {
                    x: g.x,
                    y: g.y,
                    width: metrics.width,
                    height: metrics.height,
                    bitmap,
                });
            }
        }
        if !min_x.is_finite() || !max_x.is_finite() {
            return None;
        }

        let line_metrics = font.horizontal_line_metrics(px_size);
        let cap_metrics = font.metrics('T', px_size);
        let ascent = line_metrics.map(|m| m.ascent).unwrap_or(px_size * 0.8);
        let cap_h = if cap_metrics.height > 0 {
            cap_metrics.height as f32
        } else {
            px_size * 0.7
        };

        let built = Rc::new(CachedTextLayout {
            min_x,
            max_x,
            ascent,
            cap_h,
            glyphs: cached_glyphs,
        });

        let mut map = self.cache.borrow_mut();
        if map.len() >= 512 {
            map.clear();
        }
        map.insert(key, Rc::clone(&built));
        Some(built)
    }

    /// Draws `text` centered inside `rect` using the SemiBold UI font.
    pub fn draw_centered_text(
        &self,
        pixmap: &mut Pixmap,
        rect: Rect,
        text: &str,
        font_size_logical: f32,
        color: Color,
        scale_factor: f32,
    ) {
        self.draw_text(
            pixmap,
            rect,
            text,
            font_size_logical,
            FontWeight::SemiBold,
            TextAlign::Center,
            color,
            scale_factor,
        );
    }

    /// Draws `text` inside `rect` with explicit `FontWeight` and `TextAlign`.
    #[allow(clippy::too_many_arguments)]
    pub fn draw_text(
        &self,
        pixmap: &mut Pixmap,
        rect: Rect,
        text: &str,
        font_size_logical: f32,
        weight: FontWeight,
        align: TextAlign,
        color: Color,
        scale_factor: f32,
    ) {
        if text.is_empty() {
            return;
        }

        let px_size = font_size_logical * scale_factor;
        let Some(cached) = self.get_or_build_layout(weight, px_size, text) else {
            return;
        };

        let offset_x = match align {
            TextAlign::Center => rect.center_x() * scale_factor - (cached.min_x + cached.max_x) * 0.5,
            TextAlign::Right => rect.right() * scale_factor - cached.max_x,
        };
        let target_baseline_y = rect.center_y() * scale_factor + cached.cap_h * 0.5;
        let offset_y = target_baseline_y - cached.ascent;

        let tr = (color.red() * 255.0).round() as u32;
        let tg = (color.green() * 255.0).round() as u32;
        let tb = (color.blue() * 255.0).round() as u32;
        let ta_u32 = (color.alpha() * 255.0).round() as u32;
        if ta_u32 == 0 {
            return;
        }

        let pix_w = pixmap.width() as i32;
        let pix_h = pixmap.height() as i32;
        let data = pixmap.data_mut();

        for g in &cached.glyphs {
            let gx = (g.x + offset_x).round() as i32;
            let gy = (g.y + offset_y).round() as i32;
            let row_start = (-gy).max(0) as usize;
            let row_end = (pix_h - gy).clamp(0, g.height as i32) as usize;
            let col_start = (-gx).max(0) as usize;
            let col_end = (pix_w - gx).clamp(0, g.width as i32) as usize;
            if row_start >= row_end || col_start >= col_end {
                continue;
            }

            for row in row_start..row_end {
                let py = (gy + row as i32) as usize;
                let src_row = &g.bitmap[row * g.width..row * g.width + g.width];
                let dst_row = py * (pix_w as usize);
                for col in col_start..col_end {
                    let cov = src_row[col] as u32;
                    if cov == 0 {
                        continue;
                    }
                    let sa = if ta_u32 == 255 {
                        cov
                    } else {
                        (cov * ta_u32 + 127) / 255
                    };
                    if sa == 0 {
                        continue;
                    }
                    let idx = (dst_row + (gx + col as i32) as usize) * 4;
                    if sa == 255 {
                        data[idx] = tr as u8;
                        data[idx + 1] = tg as u8;
                        data[idx + 2] = tb as u8;
                        data[idx + 3] = 255;
                    } else {
                        let inv = 255 - sa;
                        data[idx] = ((sa * tr + inv * data[idx] as u32 + 127) / 255) as u8;
                        data[idx + 1] = ((sa * tg + inv * data[idx + 1] as u32 + 127) / 255) as u8;
                        data[idx + 2] = ((sa * tb + inv * data[idx + 2] as u32 + 127) / 255) as u8;
                        data[idx + 3] = ((sa * 255 + inv * data[idx + 3] as u32 + 127) / 255) as u8;
                    }
                }
            }
        }
    }

    /// Measures the logical ink width of `text` at `font_size_logical`.
    #[cfg(test)]
    pub fn measure_ink_width(&self, text: &str, font_size_logical: f32, weight: FontWeight) -> f32 {
        let Some(font) = self.font_for(weight) else {
            return 0.0;
        };
        let fonts = [font];
        let mut layout = Layout::new(CoordinateSystem::PositiveYDown);
        layout.reset(&LayoutSettings::default());
        layout.append(&fonts, &TextStyle::new(text, font_size_logical, 0));
        let mut min_x = f32::INFINITY;
        let mut max_x = f32::NEG_INFINITY;
        for g in layout.glyphs() {
            if g.width > 0 && g.height > 0 {
                min_x = min_x.min(g.x);
                max_x = max_x.max(g.x + g.width as f32);
            }
        }
        if min_x.is_finite() && max_x.is_finite() {
            max_x - min_x
        } else {
            0.0
        }
    }
}

fn load_first_font(candidates: &[&str]) -> Option<Font> {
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
