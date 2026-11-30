//! Exact layout geometry, hit-testing functions, and interactive UI state.

/// Transparent outer padding around the inner card.
pub const PAD_LEFT: f32 = 36.0;
pub const PAD_TOP: f32 = 46.0;
pub const PAD_RIGHT: f32 = 36.0;
pub const PAD_BOTTOM: f32 = 56.0;

/// Total window width in logical pixels (includes left/right transparent padding).
pub const WINDOW_WIDTH: u32 = (PAD_LEFT + 420.0 + PAD_RIGHT) as u32;
/// Total window height in logical pixels (includes top/bottom transparent padding).
pub const WINDOW_HEIGHT: u32 = (PAD_TOP + 520.0 + PAD_BOTTOM) as u32;

/// Corner radius of the main card (top header corners and bottom body corners).
pub const CARD_CORNER_RADIUS: f32 = 22.0;

/// Main card rectangle inside the transparent window: `(36, 46, 420, 520)`.
pub const CARD_RECT: Rect = Rect::new(PAD_LEFT, PAD_TOP, 420.0, 520.0);

/// Top red gradient header band: `(36, 46, 420, 78)`.
pub const HEADER_RECT: Rect = Rect::new(CARD_RECT.x, CARD_RECT.y, CARD_RECT.w, 78.0);

/// Main dark body below the header seam: `(36, 124, 420, 442)`.
pub const BODY_RECT: Rect = Rect::new(
    CARD_RECT.x,
    HEADER_RECT.bottom(),
    CARD_RECT.w,
    CARD_RECT.bottom() - HEADER_RECT.bottom(),
);

/// Clean, modular inner content area: `(56, 140, 380, 385)`.
pub const CONTENT_RECT: Rect = Rect::new(56.0, 140.0, 380.0, 385.0);

/// Top-right close (`"X"`) button bounding box: `28 x 28` at `14px` inset from header top-right.
pub const CLOSE_BUTTON_RECT: Rect = Rect::new(
    HEADER_RECT.right() - 14.0 - 28.0,
    HEADER_RECT.y + 14.0,
    28.0,
    28.0,
);

/// Close button circle center and radius (`x = 428, y = 74, r = 14`).
pub const CLOSE_BUTTON_CENTER: Point = Point::new(
    CLOSE_BUTTON_RECT.x + CLOSE_BUTTON_RECT.w * 0.5,
    CLOSE_BUTTON_RECT.y + CLOSE_BUTTON_RECT.h * 0.5,
);
pub const CLOSE_BUTTON_RADIUS: f32 = 14.0;

/// Bottom overlapping yellow pill button dimensions and resting position (`188 x 46`, `r = 23`).
pub const PILL_WIDTH: f32 = 188.0;
pub const PILL_HEIGHT: f32 = 46.0;
pub const PILL_RADIUS: f32 = 23.0;
pub const PILL_PRESS_OFFSET_Y: f32 = 1.5;
pub const PILL_RECT: Rect = Rect::new(
    CARD_RECT.center_x() - PILL_WIDTH * 0.5,
    CARD_RECT.bottom() - PILL_HEIGHT * 0.5,
    PILL_WIDTH,
    PILL_HEIGHT,
);

/// Metallic binding ring dimensions.
pub const RING_COUNT: usize = 4;
pub const RING_INSET_X: f32 = 70.0;
pub const RING_WIDTH: f32 = 13.0;
pub const RING_PROTRUDE_TOP: f32 = 26.0;
pub const RING_PENETRATE: f32 = 19.0;
pub const GROMMET_RADIUS: f32 = 10.5;
pub const GROMMET_RIM_RADIUS: f32 = 12.0;

/// Hover transition duration in seconds (~140ms).
pub const PILL_HOVER_ANIM_SECS: f32 = 0.14;

/// A 2D point in logical window coordinates.
#[derive(Debug, Clone, Copy, PartialEq)]
pub struct Point {
    pub x: f32,
    pub y: f32,
}

impl Point {
    #[inline]
    pub const fn new(x: f32, y: f32) -> Self {
        Self { x, y }
    }
}

/// An axis-aligned rectangle in logical window coordinates.
#[derive(Debug, Clone, Copy, PartialEq)]
pub struct Rect {
    pub x: f32,
    pub y: f32,
    pub w: f32,
    pub h: f32,
}

impl Rect {
    #[inline]
    pub const fn new(x: f32, y: f32, w: f32, h: f32) -> Self {
        Self { x, y, w, h }
    }

    #[inline]
    pub const fn right(&self) -> f32 {
        self.x + self.w
    }

    #[inline]
    pub const fn bottom(&self) -> f32 {
        self.y + self.h
    }

    #[inline]
    pub const fn center_x(&self) -> f32 {
        self.x + self.w * 0.5
    }

    #[inline]
    pub const fn center_y(&self) -> f32 {
        self.y + self.h * 0.5
    }

    #[inline]
    pub const fn offset(&self, dx: f32, dy: f32) -> Self {
        Self::new(self.x + dx, self.y + dy, self.w, self.h)
    }

    #[inline]
    pub const fn expand_edges(&self, left: f32, top: f32, right: f32, bottom: f32) -> Self {
        Self::new(
            self.x + left,
            self.y + top,
            self.w - left + right,
            self.h - top + bottom,
        )
    }
}

/// Returns the X centers of the 4 evenly spaced binding rings in window coordinates.
pub fn ring_centers_x() -> [f32; RING_COUNT] {
    let first = CARD_RECT.x + RING_INSET_X;
    let last = CARD_RECT.right() - RING_INSET_X;
    let step = (last - first) / (RING_COUNT as f32 - 1.0);
    [
        first,
        first + step,
        first + step * 2.0,
        last,
    ]
}

/// Interactive state tracked by the popup window.
#[derive(Debug, Clone)]
pub struct UiState {
    pub pill_label: String,
    pub cursor_pos: Option<Point>,
    pub close_hovered: bool,
    pub close_pressed: bool,
    pub pill_hovered: bool,
    pub pill_pressed: bool,
    /// Smooth hover interpolation in `[0.0, 1.0]` (~140ms transition).
    pub pill_hover_t: f32,
}

impl Default for UiState {
    fn default() -> Self {
        Self {
            pill_label: "Today".to_string(),
            cursor_pos: None,
            close_hovered: false,
            close_pressed: false,
            pill_hovered: false,
            pill_pressed: false,
            pill_hover_t: 0.0,
        }
    }
}

impl UiState {
    /// Updates hover states for the current cursor position.
    /// Returns `true` if a visual state changed and a redraw is needed.
    pub fn update_hover(&mut self, pos: Option<Point>) -> bool {
        self.cursor_pos = pos;
        let new_close_hovered = pos.is_some_and(hit_test_close_button);
        let new_pill_hovered = pos.is_some_and(|p| hit_test_pill_button(p, self.pill_pressed));

        let changed =
            self.close_hovered != new_close_hovered || self.pill_hovered != new_pill_hovered;
        self.close_hovered = new_close_hovered;
        self.pill_hovered = new_pill_hovered;
        changed
    }

    /// Advances the pill hover animation by `dt_secs`.
    /// Returns `true` if `pill_hover_t` changed (animation still in progress).
    pub fn advance_animation(&mut self, dt_secs: f32) -> bool {
        let target = if self.pill_hovered && !self.pill_pressed {
            1.0
        } else {
            0.0
        };
        let prev = self.pill_hover_t;
        if (prev - target).abs() <= f32::EPSILON {
            self.pill_hover_t = target;
            return false;
        }

        let step = (dt_secs / PILL_HOVER_ANIM_SECS).clamp(0.0, 1.0);
        if target > prev {
            self.pill_hover_t = (prev + step).min(target);
        } else {
            self.pill_hover_t = (prev - step).max(target);
        }
        (self.pill_hover_t - prev).abs() > 1e-5
    }

    /// Returns `true` while the hover transition is actively animating.
    pub fn is_animating(&self) -> bool {
        let target = if self.pill_hovered && !self.pill_pressed {
            1.0
        } else {
            0.0
        };
        (self.pill_hover_t - target).abs() > 1e-4
    }
}

/// Exact circle hit-test.
#[inline]
pub fn hit_test_circle(center: Point, radius: f32, pt: Point) -> bool {
    let dx = pt.x - center.x;
    let dy = pt.y - center.y;
    dx * dx + dy * dy <= radius * radius
}

/// Exact rounded-rectangle (and stadium/pill) hit-test.
/// Excludes shadow padding outside the rounded corner arcs.
pub fn hit_test_rounded_rect(rect: Rect, radius: f32, pt: Point) -> bool {
    if pt.x < rect.x || pt.x > rect.right() || pt.y < rect.y || pt.y > rect.bottom() {
        return false;
    }
    let r = radius.min(rect.w * 0.5).min(rect.h * 0.5).max(0.0);
    let half_w = rect.w * 0.5;
    let half_h = rect.h * 0.5;
    let dx = (pt.x - rect.center_x()).abs() - (half_w - r);
    let dy = (pt.y - rect.center_y()).abs() - (half_h - r);
    dx.max(0.0).hypot(dy.max(0.0)) <= r
}

/// Exact hit-test for a rectangle with rounded top corners and square bottom corners.
pub fn hit_test_top_rounded_rect(rect: Rect, radius: f32, pt: Point) -> bool {
    if pt.x < rect.x || pt.x > rect.right() || pt.y < rect.y || pt.y > rect.bottom() {
        return false;
    }
    let r = radius.min(rect.w * 0.5).min(rect.h).max(0.0);
    if pt.y >= rect.y + r {
        return true;
    }
    if pt.x < rect.x + r {
        return hit_test_circle(Point::new(rect.x + r, rect.y + r), r, pt);
    }
    if pt.x > rect.right() - r {
        return hit_test_circle(Point::new(rect.right() - r, rect.y + r), r, pt);
    }
    true
}

/// Hit-test for the circular top-right `"X"` close button (`x=414..442, y=60..88`).
#[inline]
pub fn hit_test_close_button(pt: Point) -> bool {
    hit_test_circle(CLOSE_BUTTON_CENTER, CLOSE_BUTTON_RADIUS, pt)
}

/// Hit-test for the draggable red header band (excluding the close button).
#[inline]
pub fn hit_test_header_drag(pt: Point) -> bool {
    hit_test_top_rounded_rect(HEADER_RECT, CARD_CORNER_RADIUS, pt) && !hit_test_close_button(pt)
}

/// Returns the active pill button rectangle, accounting for pressed Y-shift.
#[inline]
pub fn active_pill_rect(pressed: bool) -> Rect {
    if pressed {
        PILL_RECT.offset(0.0, PILL_PRESS_OFFSET_Y)
    } else {
        PILL_RECT
    }
}

/// Exact stadium hit-test for the bottom yellow pill button.
#[inline]
pub fn hit_test_pill_button(pt: Point, pressed: bool) -> bool {
    hit_test_rounded_rect(active_pill_rect(pressed), PILL_RADIUS, pt)
}

/// Modular hit-test hook for custom interactive elements in the middle content area.
#[inline]
pub fn hit_test_content(pt: Point) -> bool {
    pt.x >= CONTENT_RECT.x
        && pt.x <= CONTENT_RECT.right()
        && pt.y >= CONTENT_RECT.y
        && pt.y <= CONTENT_RECT.bottom()
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn verify_exact_card_dimensions() {
        assert_eq!(CARD_RECT, Rect::new(36.0, 46.0, 420.0, 520.0));
        assert_eq!(CARD_RECT.right(), 456.0);
        assert_eq!(CARD_RECT.bottom(), 566.0);
        assert_eq!(CARD_RECT.center_x(), 246.0);

        assert_eq!(HEADER_RECT, Rect::new(36.0, 46.0, 420.0, 78.0));
        assert_eq!(BODY_RECT, Rect::new(36.0, 124.0, 420.0, 442.0));
        assert_eq!(CLOSE_BUTTON_RECT, Rect::new(414.0, 60.0, 28.0, 28.0));
        assert_eq!(PILL_RECT, Rect::new(152.0, 543.0, 188.0, 46.0));
        assert_eq!(CONTENT_RECT, Rect::new(56.0, 140.0, 380.0, 385.0));
    }

    #[test]
    fn verify_ring_positions() {
        let centers = ring_centers_x();
        let rel: Vec<f32> = centers.iter().map(|c| c - CARD_RECT.x).collect();
        assert!((rel[0] - 70.0).abs() < 1e-4);
        assert!((rel[1] - 163.33333).abs() < 1e-4);
        assert!((rel[2] - 256.66667).abs() < 1e-4);
        assert!((rel[3] - 350.0).abs() < 1e-4);
    }

    #[test]
    fn verify_pill_hit_test_excludes_corners_and_shadow() {
        // Center is inside
        assert!(hit_test_pill_button(Point::new(246.0, 566.0), false));
        // Bounding-box corner (outside stadium arc) is excluded
        assert!(!hit_test_pill_button(Point::new(153.0, 544.0), false));
        // Shadow area below pill is excluded
        assert!(!hit_test_pill_button(Point::new(246.0, 594.0), false));
        // Left semicircle tip (152 + 23 - 22 = 153, y = 566) is inside
        assert!(hit_test_pill_button(Point::new(153.0, 566.0), false));
    }

    #[test]
    fn verify_close_and_header_hit_test() {
        // Close button center is close, NOT header drag
        assert!(hit_test_close_button(CLOSE_BUTTON_CENTER));
        assert!(!hit_test_header_drag(CLOSE_BUTTON_CENTER));

        // Bounding-box corner of close button is outside the circular shape
        assert!(!hit_test_close_button(Point::new(414.5, 60.5)));

        // Middle of red header is draggable
        assert!(hit_test_header_drag(Point::new(246.0, 85.0)));
        // Rounded top-left corner outside arc is not in header
        assert!(!hit_test_header_drag(Point::new(37.0, 47.0)));
    }
}
