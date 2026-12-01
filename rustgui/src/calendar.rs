//! Calendar date calculations and system local date retrieval.

/// A calendar date (`year`, `month` in `1..=12`, `day` in `1..=31`).
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub struct LocalDate {
    pub year: i32,
    pub month: u32,
    pub day: u32,
}

impl LocalDate {
    pub const fn new(year: i32, month: u32, day: u32) -> Self {
        Self { year, month, day }
    }

    /// Returns the host system's current local date.
    pub fn today() -> Self {
        #[cfg(target_os = "windows")]
        {
            use windows_sys::Win32::Foundation::SYSTEMTIME;
            use windows_sys::Win32::System::SystemInformation::GetLocalTime;

            let mut st: SYSTEMTIME = unsafe { std::mem::zeroed() };
            unsafe { GetLocalTime(&mut st) };
            Self {
                year: st.wYear as i32,
                month: st.wMonth as u32,
                day: st.wDay as u32,
            }
        }

        #[cfg(not(target_os = "windows"))]
        {
            use std::time::{SystemTime, UNIX_EPOCH};
            let secs = SystemTime::now()
                .duration_since(UNIX_EPOCH)
                .map(|d| d.as_secs() as i64)
                .unwrap_or(0);
            civil_from_days(secs.div_euclid(86_400))
        }
    }
}

/// Converts days since 1970-01-01 into `(year, month, day)` using Howard Hinnant's algorithm.
#[cfg(any(not(target_os = "windows"), test))]
fn civil_from_days(days_since_epoch: i64) -> LocalDate {
    let z = days_since_epoch + 719_468;
    let era = if z >= 0 { z } else { z - 146_096 } / 146_097;
    let doe = z - era * 146_097;
    let yoe = (doe - doe / 1460 + doe / 36_524 - doe / 146_096) / 365;
    let y = yoe + era * 400;
    let doy = doe - (365 * yoe + yoe / 4 - yoe / 100);
    let mp = (5 * doy + 2) / 153;
    let d = doy - (153 * mp + 2) / 5 + 1;
    let m = mp + if mp < 10 { 3 } else { -9 };
    let year = y + if m <= 2 { 1 } else { 0 };
    LocalDate::new(year as i32, m as u32, d as u32)
}

/// Returns `true` if `year` is a Gregorian leap year.
#[inline]
pub const fn is_leap_year(year: i32) -> bool {
    (year % 4 == 0 && year % 100 != 0) || (year % 400 == 0)
}

/// Returns the number of days in `(year, month)` where `month` is `1..=12`.
pub const fn days_in_month(year: i32, month: u32) -> u32 {
    match month {
        1 | 3 | 5 | 7 | 8 | 10 | 12 => 31,
        4 | 6 | 9 | 11 => 30,
        2 => {
            if is_leap_year(year) {
                29
            } else {
                28
            }
        }
        _ => 30,
    }
}

/// Returns the day of the week (`0 = Sunday .. 6 = Saturday`) for `(year, month, day)`.
/// Uses Tomohiko Sakamoto's algorithm.
pub const fn weekday_of(year: i32, month: u32, day: u32) -> usize {
    const OFFSETS: [i32; 12] = [0, 3, 2, 5, 0, 3, 5, 1, 4, 6, 2, 4];
    let mut y = year;
    if month < 3 {
        y -= 1;
    }
    let idx = if month >= 1 && month <= 12 {
        (month - 1) as usize
    } else {
        0
    };
    let w = (y + y / 4 - y / 100 + y / 400 + OFFSETS[idx] + day as i32).rem_euclid(7);
    w as usize
}

/// Returns `(year, month)` for the previous month, wrapping `January -> December` of `year - 1`.
pub const fn prev_month(year: i32, month: u32) -> (i32, u32) {
    if year <= 1 && month <= 1 {
        (1, 1)
    } else if month <= 1 {
        (year - 1, 12)
    } else {
        (year, month - 1)
    }
}

/// Returns `(year, month)` for the next month, wrapping `December -> January` of `year + 1`.
pub const fn next_month(year: i32, month: u32) -> (i32, u32) {
    if year >= 9999 && month >= 12 {
        (9999, 12)
    } else if month >= 12 {
        (year + 1, 1)
    } else {
        (year, month + 1)
    }
}

/// Returns `(year + delta, month)` clamped to `1..=9999`, preserving `month`.
pub fn step_year(year: i32, month: u32, delta: i32) -> (i32, u32) {
    (year.saturating_add(delta).clamp(1, 9999), month)
}

/// Returns the uppercase English name of `month` (`1..=12`).
pub const fn month_name_upper(month: u32) -> &'static str {
    match month {
        1 => "JANUARY",
        2 => "FEBRUARY",
        3 => "MARCH",
        4 => "APRIL",
        5 => "MAY",
        6 => "JUNE",
        7 => "JULY",
        8 => "AUGUST",
        9 => "SEPTEMBER",
        10 => "OCTOBER",
        11 => "NOVEMBER",
        12 => "DECEMBER",
        _ => "UNKNOWN",
    }
}

/// Weekday column headers from Sunday (`0`) to Saturday (`6`).
pub const WEEKDAY_LABELS: [&str; 7] = ["SUN", "MON", "TUE", "WED", "THU", "FRI", "SAT"];

/// Builds the 6x7 (42-cell) monthly grid for `(year, month)`.
/// Leading and trailing cells outside the month are `None`.
pub fn build_month_grid(year: i32, month: u32) -> [Option<u32>; 42] {
    let mut cells = [None; 42];
    let first_col = weekday_of(year, month, 1);
    let total_days = days_in_month(year, month);
    for day in 1..=total_days {
        let slot = first_col + (day as usize - 1);
        if slot < 42 {
            cells[slot] = Some(day);
        }
    }
    cells
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn leap_year_and_month_lengths() {
        assert!(is_leap_year(2024));
        assert!(is_leap_year(2000));
        assert!(!is_leap_year(1900));
        assert!(!is_leap_year(2026));

        assert_eq!(days_in_month(2024, 2), 29);
        assert_eq!(days_in_month(2026, 2), 28);
        assert_eq!(days_in_month(2026, 12), 31);
        assert_eq!(days_in_month(2026, 4), 30);
    }

    #[test]
    fn known_weekdays_and_grid_alignment() {
        // 2026-12-01 is Tuesday (2)
        assert_eq!(weekday_of(2026, 12, 1), 2);
        // 2026-01-01 is Thursday (4)
        assert_eq!(weekday_of(2026, 1, 1), 4);
        // 2026-02-01 is Sunday (0)
        assert_eq!(weekday_of(2026, 2, 1), 0);

        let dec_2026 = build_month_grid(2026, 12);
        assert_eq!(dec_2026[0], None);
        assert_eq!(dec_2026[1], None);
        assert_eq!(dec_2026[2], Some(1));
        assert_eq!(dec_2026[32], Some(31));
        assert_eq!(dec_2026[33], None);
    }

    #[test]
    fn month_wrapping_across_years() {
        assert_eq!(prev_month(2026, 1), (2025, 12));
        assert_eq!(next_month(2026, 12), (2027, 1));
        assert_eq!(prev_month(2026, 6), (2026, 5));
        assert_eq!(next_month(2026, 6), (2026, 7));
    }

    #[test]
    fn civil_date_epoch_conversion() {
        assert_eq!(civil_from_days(0), LocalDate::new(1970, 1, 1));
        assert_eq!(civil_from_days(20_788), LocalDate::new(2026, 12, 1));
    }

    #[test]
    fn local_today_returns_valid_calendar_date() {
        let today = LocalDate::today();
        assert!(today.year >= 2020 && today.year <= 2100);
        assert!((1..=12).contains(&today.month));
        assert!((1..=days_in_month(today.year, today.month)).contains(&today.day));
    }
}
