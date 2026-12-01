//! Exact layout geometry, hit-testing functions, and interactive UI state.

use crate::calendar::{build_month_grid, days_in_month, next_month, prev_month, step_year, LocalDate};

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

/// Header lower-band navigation & label bounds (cleanly below grommets at y <= 77, clear of close button at x >= 414).
pub const PREV_MONTH_RECT: Rect = Rect::new(52.0, 86.0, 26.0, 26.0);
pub const MONTH_LABEL_RECT: Rect = Rect::new(82.0, 82.0, 134.0, 34.0);
pub const NEXT_MONTH_RECT: Rect = Rect::new(220.0, 86.0, 26.0, 26.0);
pub const YEAR_LABEL_RECT: Rect = Rect::new(320.0, 82.0, 84.0, 34.0);
pub const NAV_BUTTON_CORNER_RADIUS: f32 = 8.0;

/// Centered faded project logo watermark bounds inside the dark card body (`180 x 180` around `(246, 335)`).
pub const WATERMARK_RECT: Rect = Rect::new(246.0 - 90.0, 335.0 - 90.0, 180.0, 180.0);

/// Calendar grid geometry inside `CONTENT_RECT` (`x = 56..436`, leaving clear space above `Today` pill at `y = 543`).
pub const CALENDAR_COLS: usize = 7;
pub const CALENDAR_ROWS: usize = 6;
pub const WEEKDAY_ROW_RECT: Rect = Rect::new(CONTENT_RECT.x, 140.0, CONTENT_RECT.w, 28.0);
pub const GRID_DIVIDER_Y: f32 = 173.0;
pub const DAY_GRID_RECT: Rect = Rect::new(CONTENT_RECT.x, 179.0, CONTENT_RECT.w, 336.0);
pub const DAY_PILL_WIDTH: f32 = 44.0;
pub const DAY_PILL_HEIGHT: f32 = 40.0;
pub const DAY_PILL_RADIUS: f32 = 12.0;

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

/// Golden glitter burst fade-out duration in seconds (~1.8s).
pub const GLITTER_DURATION_SECS: f32 = 1.8;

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
    [first, first + step, first + step * 2.0, last]
}

/// Returns the weekday header column rectangle for `col` (`0..7`).
#[inline]
pub fn weekday_col_rect(col: usize) -> Rect {
    let col_w = WEEKDAY_ROW_RECT.w / CALENDAR_COLS as f32;
    Rect::new(
        WEEKDAY_ROW_RECT.x + col as f32 * col_w,
        WEEKDAY_ROW_RECT.y,
        col_w,
        WEEKDAY_ROW_RECT.h,
    )
}

/// Returns the full day cell bounding rectangle for `(row, col)` (`row` in `0..6`, `col` in `0..7`).
#[inline]
pub fn day_cell_rect(row: usize, col: usize) -> Rect {
    let col_w = DAY_GRID_RECT.w / CALENDAR_COLS as f32;
    let row_h = DAY_GRID_RECT.h / CALENDAR_ROWS as f32;
    Rect::new(
        DAY_GRID_RECT.x + col as f32 * col_w,
        DAY_GRID_RECT.y + row as f32 * row_h,
        col_w,
        row_h,
    )
}

/// Returns the centered rounded pill rectangle for day cell `(row, col)`.
#[inline]
pub fn day_pill_rect(row: usize, col: usize) -> Rect {
    let cell = day_cell_rect(row, col);
    Rect::new(
        cell.center_x() - DAY_PILL_WIDTH * 0.5,
        cell.center_y() - DAY_PILL_HEIGHT * 0.5,
        DAY_PILL_WIDTH,
        DAY_PILL_HEIGHT,
    )
}

/// Interactive state tracked by the popup window.
#[derive(Debug, Clone)]
pub struct UiState {
    pub pill_label: String,
    pub cursor_pos: Option<Point>,
    pub close_hovered: bool,
    pub close_pressed: bool,
    pub prev_hovered: bool,
    pub prev_pressed: bool,
    pub next_hovered: bool,
    pub next_pressed: bool,
    pub pill_hovered: bool,
    pub pill_pressed: bool,
    /// Smooth hover interpolation in `[0.0, 1.0]` (~140ms transition).
    pub pill_hover_t: f32,
    /// Host system local date on startup (refreshed on `Today` click).
    pub today: LocalDate,
    /// Currently displayed month and year.
    pub displayed_year: i32,
    pub displayed_month: u32,
    /// Currently focused/selected date cell (defaults to `today` on startup).
    pub selected_date: Option<LocalDate>,
    /// Day number (`1..=31`) currently hovered in the displayed month.
    pub hovered_day: Option<u32>,
    /// Day number pressed during a mouse click on the day grid.
    pub pressed_day: Option<u32>,
    /// Golden glitter burst state centered on today's cell.
    pub glitter_active: bool,
    pub glitter_elapsed: f32,
}

impl Default for UiState {
    fn default() -> Self {
        Self::with_today(LocalDate::today())
    }
}

impl UiState {
    /// Creates a `UiState` initialized to `today`.
    pub fn with_today(today: LocalDate) -> Self {
        Self {
            pill_label: "Today".to_string(),
            cursor_pos: None,
            close_hovered: false,
            close_pressed: false,
            prev_hovered: false,
            prev_pressed: false,
            next_hovered: false,
            next_pressed: false,
            pill_hovered: false,
            pill_pressed: false,
            pill_hover_t: 0.0,
            today,
            displayed_year: today.year,
            displayed_month: today.month,
            selected_date: Some(today),
            hovered_day: None,
            pressed_day: None,
            glitter_active: false,
            glitter_elapsed: 0.0,
        }
    }

    /// Returns the 42-cell grid for the currently displayed month.
    pub fn month_grid(&self) -> [Option<u32>; 42] {
        build_month_grid(self.displayed_year, self.displayed_month)
    }

    /// Returns the day number (`1..=31`) at `pt` in the currently displayed month, if any.
    pub fn day_at_point(&self, pt: Point) -> Option<u32> {
        let (row, col) = hit_test_day_cell(pt)?;
        let grid = self.month_grid();
        grid[row * CALENDAR_COLS + col]
    }

    fn apply_view_change(&mut self, new_year: i32, new_month: u32) {
        let old_year = self.displayed_year;
        let old_month = self.displayed_month;
        self.displayed_year = new_year;
        self.displayed_month = new_month;
        if let Some(sel) = self.selected_date {
            if sel.year == old_year && sel.month == old_month {
                let max_day = days_in_month(new_year, new_month);
                self.selected_date = Some(LocalDate::new(
                    new_year,
                    new_month,
                    sel.day.min(max_day),
                ));
            }
        }
        self.glitter_active = false;
        self.glitter_elapsed = 0.0;
        self.hovered_day = self.cursor_pos.and_then(|p| self.day_at_point(p));
    }

    /// Navigates to the previous month (wrapping across years) and clears any active glitter.
    pub fn navigate_prev_month(&mut self) {
        let (y, m) = prev_month(self.displayed_year, self.displayed_month);
        self.apply_view_change(y, m);
    }

    /// Navigates to the next month (wrapping across years) and clears any active glitter.
    pub fn navigate_next_month(&mut self) {
        let (y, m) = next_month(self.displayed_year, self.displayed_month);
        self.apply_view_change(y, m);
    }

    /// Navigates forward (`+1`) or backward (`-1`) by one year while preserving the displayed month.
    pub fn navigate_year(&mut self, delta: i32) {
        let (y, m) = step_year(self.displayed_year, self.displayed_month, delta);
        self.apply_view_change(y, m);
    }

    /// Jumps back to the system's current local month/year, focuses today's cell,
    /// and (re)triggers the 1.8s golden glitter burst.
    pub fn jump_to_today(&mut self) {
        self.today = LocalDate::today();
        self.jump_to_date_with_glitter(self.today);
    }

    /// Deterministic variant of `jump_to_today` for testing.
    pub fn jump_to_date_with_glitter(&mut self, date: LocalDate) {
        self.today = date;
        self.displayed_year = date.year;
        self.displayed_month = date.month;
        self.selected_date = Some(date);
        self.glitter_active = true;
        self.glitter_elapsed = 0.0;
        self.hovered_day = self.cursor_pos.and_then(|p| self.day_at_point(p));
    }

    /// Selects/focuses `day` in the currently displayed month.
    pub fn select_day(&mut self, day: u32) {
        self.selected_date = Some(LocalDate::new(self.displayed_year, self.displayed_month, day));
    }

    /// Updates hover states for the current cursor position.
    /// Returns `true` if a visual state changed and a redraw is needed.
    pub fn update_hover(&mut self, pos: Option<Point>) -> bool {
        self.cursor_pos = pos;
        let new_close = pos.is_some_and(hit_test_close_button);
        let new_prev = pos.is_some_and(hit_test_prev_month_button);
        let new_next = pos.is_some_and(hit_test_next_month_button);
        let new_pill = pos.is_some_and(|p| hit_test_pill_button(p, self.pill_pressed));
        let new_day = pos.and_then(|p| self.day_at_point(p));

        let changed = self.close_hovered != new_close
            || self.prev_hovered != new_prev
            || self.next_hovered != new_next
            || self.pill_hovered != new_pill
            || self.hovered_day != new_day;

        self.close_hovered = new_close;
        self.prev_hovered = new_prev;
        self.next_hovered = new_next;
        self.pill_hovered = new_pill;
        self.hovered_day = new_day;
        changed
    }

    /// Returns `true` if the cursor is over any interactive button or day cell.
    #[inline]
    pub fn is_pointer_hovered(&self) -> bool {
        self.close_hovered
            || self.prev_hovered
            || self.next_hovered
            || self.pill_hovered
            || self.hovered_day.is_some()
    }

    /// Advances active animations (`pill_hover_t` and `glitter_elapsed`) by `dt_secs`.
    /// Returns `true` if any animated visual state changed.
    pub fn advance_animation(&mut self, dt_secs: f32) -> bool {
        let mut any_changed = false;

        let target = if self.pill_hovered && !self.pill_pressed {
            1.0
        } else {
            0.0
        };
        let prev = self.pill_hover_t;
        if (prev - target).abs() <= f32::EPSILON {
            self.pill_hover_t = target;
        } else {
            let step = (dt_secs / PILL_HOVER_ANIM_SECS).clamp(0.0, 1.0);
            if target > prev {
                self.pill_hover_t = (prev + step).min(target);
            } else {
                self.pill_hover_t = (prev - step).max(target);
            }
            if (self.pill_hover_t - prev).abs() > 1e-5 {
                any_changed = true;
            }
        }

        if self.glitter_active {
            self.glitter_elapsed += dt_secs.max(0.0);
            if self.glitter_elapsed >= GLITTER_DURATION_SECS {
                self.glitter_elapsed = GLITTER_DURATION_SECS;
                self.glitter_active = false;
            }
            any_changed = true;
        }

        any_changed
    }

    /// Returns `true` while any hover transition or glitter burst is actively animating.
    pub fn is_animating(&self) -> bool {
        let target = if self.pill_hovered && !self.pill_pressed {
            1.0
        } else {
            0.0
        };
        self.glitter_active || (self.pill_hover_t - target).abs() > 1e-4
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

/// Hit-test for the `<` previous month header button.
#[inline]
pub fn hit_test_prev_month_button(pt: Point) -> bool {
    hit_test_rounded_rect(PREV_MONTH_RECT, NAV_BUTTON_CORNER_RADIUS, pt)
}

/// Hit-test for the `>` next month header button.
#[inline]
pub fn hit_test_next_month_button(pt: Point) -> bool {
    hit_test_rounded_rect(NEXT_MONTH_RECT, NAV_BUTTON_CORNER_RADIUS, pt)
}

/// Hit-test for the draggable red header band (excluding close, `<`, and `>` buttons).
#[inline]
pub fn hit_test_header_drag(pt: Point) -> bool {
    hit_test_top_rounded_rect(HEADER_RECT, CARD_CORNER_RADIUS, pt)
        && !hit_test_close_button(pt)
        && !hit_test_prev_month_button(pt)
        && !hit_test_next_month_button(pt)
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

/// Hit-tests `pt` against the 6x7 day grid, returning `(row, col)` if inside `DAY_GRID_RECT`.
pub fn hit_test_day_cell(pt: Point) -> Option<(usize, usize)> {
    if pt.x < DAY_GRID_RECT.x
        || pt.x >= DAY_GRID_RECT.right()
        || pt.y < DAY_GRID_RECT.y
        || pt.y >= DAY_GRID_RECT.bottom()
    {
        return None;
    }
    let col_w = DAY_GRID_RECT.w / CALENDAR_COLS as f32;
    let row_h = DAY_GRID_RECT.h / CALENDAR_ROWS as f32;
    let col = ((pt.x - DAY_GRID_RECT.x) / col_w).floor() as usize;
    let row = ((pt.y - DAY_GRID_RECT.y) / row_h).floor() as usize;
    if row < CALENDAR_ROWS && col < CALENDAR_COLS {
        Some((row, col))
    } else {
        None
    }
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

        // Header lower band sits cleanly below grommets (y <= 77) and year ends <= 404
        assert!(PREV_MONTH_RECT.y > 77.0);
        assert!(NEXT_MONTH_RECT.y > 77.0);
        assert!(YEAR_LABEL_RECT.right() <= 404.0);
        // Day grid leaves clear breathing room above Today pill (y = 543)
        assert!(DAY_GRID_RECT.bottom() < PILL_RECT.y - 20.0);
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
        assert!(hit_test_pill_button(Point::new(246.0, 566.0), false));
        assert!(!hit_test_pill_button(Point::new(153.0, 544.0), false));
        assert!(!hit_test_pill_button(Point::new(246.0, 594.0), false));
        assert!(hit_test_pill_button(Point::new(153.0, 566.0), false));
    }

    #[test]
    fn verify_close_nav_and_header_hit_test() {
        assert!(hit_test_close_button(CLOSE_BUTTON_CENTER));
        assert!(!hit_test_header_drag(CLOSE_BUTTON_CENTER));
        assert!(!hit_test_close_button(Point::new(414.5, 60.5)));

        let prev_center = Point::new(PREV_MONTH_RECT.center_x(), PREV_MONTH_RECT.center_y());
        let next_center = Point::new(NEXT_MONTH_RECT.center_x(), NEXT_MONTH_RECT.center_y());
        assert!(hit_test_prev_month_button(prev_center));
        assert!(hit_test_next_month_button(next_center));
        assert!(!hit_test_header_drag(prev_center));
        assert!(!hit_test_header_drag(next_center));

        // Middle of red header is draggable
        assert!(hit_test_header_drag(Point::new(270.0, 99.0)));
        assert!(!hit_test_header_drag(Point::new(37.0, 47.0)));
    }

    #[test]
    fn verify_navigation_and_glitter_lifecycle() {
        let today = LocalDate::new(2026, 12, 1);
        let mut state = UiState::with_today(today);
        assert_eq!(state.displayed_year, 2026);
        assert_eq!(state.displayed_month, 12);

        state.navigate_next_month();
        assert_eq!((state.displayed_year, state.displayed_month), (2027, 1));
        state.navigate_prev_month();
        assert_eq!((state.displayed_year, state.displayed_month), (2026, 12));
        state.navigate_prev_month();
        assert_eq!((state.displayed_year, state.displayed_month), (2026, 11));

        state.jump_to_date_with_glitter(today);
        assert_eq!((state.displayed_year, state.displayed_month), (2026, 12));
        assert_eq!(state.selected_date, Some(today));
        assert!(state.glitter_active);
        assert!(state.is_animating());

        // Advance past 1.8s -> glitter stops cleanly
        for _ in 0..120 {
            state.advance_animation(0.016);
        }
        assert!(!state.glitter_active);
        assert!(!state.is_animating());
        assert!((state.glitter_elapsed - GLITTER_DURATION_SECS).abs() < 1e-4);
    }

    #[test]
    fn verify_day_cell_hit_test() {
        // 2026-12-01 is Tuesday (col 2, row 0)
        let state = UiState::with_today(LocalDate::new(2026, 12, 1));
        let tuesday_cell = day_cell_rect(0, 2);
        assert_eq!(
            state.day_at_point(Point::new(tuesday_cell.center_x(), tuesday_cell.center_y())),
            Some(1)
        );
        // Sunday col 0 row 0 is blank in Dec 2026
        let empty_cell = day_cell_rect(0, 0);
        assert_eq!(
            state.day_at_point(Point::new(empty_cell.center_x(), empty_cell.center_y())),
            None
        );
    }

    #[test]
    fn verify_year_navigation_and_day_clamping() {
        let mut state = UiState::with_today(LocalDate::new(2024, 1, 31));
        assert_eq!(state.selected_date, Some(LocalDate::new(2024, 1, 31)));

        // Jan 31, 2024 -> Feb 29, 2024 (leap year clamp)
        state.navigate_next_month();
        assert_eq!((state.displayed_year, state.displayed_month), (2024, 2));
        assert_eq!(state.selected_date, Some(LocalDate::new(2024, 2, 29)));

        // Feb 29, 2024 -> Up -> Feb 28, 2025 (preserves month, clamps to 28)
        state.navigate_year(1);
        assert_eq!((state.displayed_year, state.displayed_month), (2025, 2));
        assert_eq!(state.selected_date, Some(LocalDate::new(2025, 2, 28)));

        // Feb 2025 -> Down -> Feb 2024 (preserves month)
        state.navigate_year(-1);
        assert_eq!((state.displayed_year, state.displayed_month), (2024, 2));
        assert_eq!(state.selected_date, Some(LocalDate::new(2024, 2, 28)));
    }
}
