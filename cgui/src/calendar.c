#include "calendar.h"

static bool isLeapYear(int year) {
    return (year % 4 == 0 && year % 100 != 0) || (year % 400 == 0);
}

int CguiCalendar_DaysInMonth(int year, int month) {
    static const int kDays[12] = { 31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31 };
    if (month < 1 || month > 12) return 30;
    int days = kDays[month - 1];
    if (month == 2 && isLeapYear(year)) {
        days = 29;
    }
    return days;
}

int CguiCalendar_FirstWeekday(int year, int month) {
    /* Sakamoto's algorithm: 0 = Sunday .. 6 = Saturday */
    static const int t[12] = { 0, 3, 2, 5, 0, 3, 5, 1, 4, 6, 2, 4 };
    int y = year;
    int m = month;
    if (m < 1) m = 1;
    if (m > 12) m = 12;
    if (m < 3) {
        y -= 1;
    }
    return (y + y / 4 - y / 100 + y / 400 + t[m - 1] + 1) % 7;
}

const WCHAR *CguiCalendar_MonthNameUpper(int month) {
    static const WCHAR *const kMonths[12] = {
        L"JANUARY", L"FEBRUARY", L"MARCH", L"APRIL",
        L"MAY", L"JUNE", L"JULY", L"AUGUST",
        L"SEPTEMBER", L"OCTOBER", L"NOVEMBER", L"DECEMBER"
    };
    if (month < 1 || month > 12) return L"";
    return kMonths[month - 1];
}

const WCHAR *CguiCalendar_WeekdayNameUpper(int weekday) {
    static const WCHAR *const kWeekdays[7] = {
        L"SUN", L"MON", L"TUE", L"WED", L"THU", L"FRI", L"SAT"
    };
    if (weekday < 0 || weekday > 6) return L"";
    return kWeekdays[weekday];
}

void CguiCalendar_InitToday(CguiState *state) {
    if (!state) return;
    SYSTEMTIME st;
    GetLocalTime(&st);

    state->todayYear = (int)st.wYear;
    state->todayMonth = (int)st.wMonth;
    state->todayDay = (int)st.wDay;

    state->viewYear = state->todayYear;
    state->viewMonth = state->todayMonth;

    state->selectedYear = state->todayYear;
    state->selectedMonth = state->todayMonth;
    state->selectedDay = state->todayDay;
    state->todayFocused = true;
    state->hoveredDay = 0;
    state->pressedDay = 0;
}

void CguiCalendar_JumpToToday(CguiState *state) {
    if (!state) return;
    CguiCalendar_InitToday(state);
}

static void syncSelectionAfterViewChange(CguiState *state, int oldYear, int oldMonth) {
    if (!state) return;
    if (state->selectedDay > 0 &&
        state->selectedYear == oldYear &&
        state->selectedMonth == oldMonth) {
        int maxDay = CguiCalendar_DaysInMonth(state->viewYear, state->viewMonth);
        int clampedDay = state->selectedDay;
        if (clampedDay > maxDay) {
            clampedDay = maxDay;
        }
        state->selectedYear = state->viewYear;
        state->selectedMonth = state->viewMonth;
        state->selectedDay = clampedDay;
        state->todayFocused = (state->selectedYear == state->todayYear &&
                               state->selectedMonth == state->todayMonth &&
                               state->selectedDay == state->todayDay);
    }
    state->hoveredDay = 0;
    state->pressedDay = 0;
}

void CguiCalendar_StepMonth(CguiState *state, int delta) {
    if (!state || delta == 0) return;

    int oldYear = state->viewYear;
    int oldMonth = state->viewMonth;
    int totalMonths = (state->viewYear * 12) + (state->viewMonth - 1) + delta;
    if (totalMonths < 12) totalMonths = 12;             /* clamp >= year 1 */
    if (totalMonths > 9999 * 12 + 11) totalMonths = 9999 * 12 + 11;

    state->viewYear = totalMonths / 12;
    state->viewMonth = (totalMonths % 12) + 1;
    syncSelectionAfterViewChange(state, oldYear, oldMonth);
}

void CguiCalendar_StepYear(CguiState *state, int delta) {
    if (!state || delta == 0) return;

    int oldYear = state->viewYear;
    int oldMonth = state->viewMonth;
    int newYear = state->viewYear + delta;
    if (newYear < 1) newYear = 1;
    if (newYear > 9999) newYear = 9999;

    state->viewYear = newYear;
    syncSelectionAfterViewChange(state, oldYear, oldMonth);
}

void CguiCalendar_GetCellRect(int row, int col, GpRectF *outRect) {
    if (!outRect) return;
    outRect->X = CGUI_CAL_X + (REAL)col * CGUI_CAL_COL_W;
    outRect->Y = CGUI_GRID_Y + (REAL)row * CGUI_GRID_ROW_H;
    outRect->Width = CGUI_CAL_COL_W;
    outRect->Height = CGUI_GRID_ROW_H;
}

bool CguiCalendar_GetDayCenter(int year, int month, int day, REAL *outCx, REAL *outCy) {
    int days = CguiCalendar_DaysInMonth(year, month);
    if (day < 1 || day > days) return false;

    int firstWday = CguiCalendar_FirstWeekday(year, month);
    int idx = firstWday + (day - 1);
    int row = idx / CGUI_CAL_COLS;
    int col = idx % CGUI_CAL_COLS;

    GpRectF rect;
    CguiCalendar_GetCellRect(row, col, &rect);
    if (outCx) *outCx = rect.X + rect.Width * 0.5f;
    if (outCy) *outCy = rect.Y + rect.Height * 0.5f;
    return true;
}

int CguiCalendar_HitTestDay(const CguiState *state, REAL x, REAL y) {
    if (!state) return 0;
    if (x < CGUI_CAL_X || x >= CGUI_CAL_X + CGUI_CAL_W) return 0;
    if (y < CGUI_GRID_Y || y >= CGUI_GRID_Y + (REAL)CGUI_CAL_ROWS * CGUI_GRID_ROW_H) return 0;

    int col = (int)((x - CGUI_CAL_X) / CGUI_CAL_COL_W);
    int row = (int)((y - CGUI_GRID_Y) / CGUI_GRID_ROW_H);
    if (col < 0 || col >= CGUI_CAL_COLS || row < 0 || row >= CGUI_CAL_ROWS) return 0;

    int firstWday = CguiCalendar_FirstWeekday(state->viewYear, state->viewMonth);
    int days = CguiCalendar_DaysInMonth(state->viewYear, state->viewMonth);
    int day = row * CGUI_CAL_COLS + col - firstWday + 1;
    if (day < 1 || day > days) return 0;

    /* Check inside the cell's interactive pill region (or slightly generous padding) */
    GpRectF cell;
    CguiCalendar_GetCellRect(row, col, &cell);
    REAL px = cell.X + (cell.Width - CGUI_CELL_PILL_W) * 0.5f - 2.0f;
    REAL py = cell.Y + (cell.Height - CGUI_CELL_PILL_H) * 0.5f - 2.0f;
    REAL pw = CGUI_CELL_PILL_W + 4.0f;
    REAL ph = CGUI_CELL_PILL_H + 4.0f;
    if (x >= px && x <= px + pw && y >= py && y <= py + ph) {
        return day;
    }
    return 0;
}
