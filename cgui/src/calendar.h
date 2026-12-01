#ifndef CGUI_CALENDAR_H
#define CGUI_CALENDAR_H

#include "cgui.h"

#ifdef __cplusplus
extern "C" {
#endif

/* Initializes today's date, displayed month, and focus state from local system time. */
void CguiCalendar_InitToday(CguiState *state);

/* Refreshes today's date and jumps the displayed month and focus back to today. */
void CguiCalendar_JumpToToday(CguiState *state);

/* Steps the displayed month by delta (-1 or +1), wrapping across year boundaries. */
void CguiCalendar_StepMonth(CguiState *state, int delta);

/* Steps the displayed year by delta (-1 or +1), preserving the displayed month. */
void CguiCalendar_StepYear(CguiState *state, int delta);

/* Returns number of days (28..31) in the given Gregorian year and 1-based month. */
int CguiCalendar_DaysInMonth(int year, int month);

/* Returns weekday index (0=SUN .. 6=SAT) for the 1st day of the given year and month. */
int CguiCalendar_FirstWeekday(int year, int month);

/* Returns uppercase English month name (JANUARY..DECEMBER) for 1-based month. */
const WCHAR *CguiCalendar_MonthNameUpper(int month);

/* Returns 3-letter uppercase weekday label (SUN..SAT) for weekday index 0..6. */
const WCHAR *CguiCalendar_WeekdayNameUpper(int weekday);

/* Computes the bounding rectangle of cell (row, col) in window coordinates. */
void CguiCalendar_GetCellRect(int row, int col, GpRectF *outRect);

/* Computes the center (cx, cy) of the given 1-based day in (year, month). */
bool CguiCalendar_GetDayCenter(int year, int month, int day, REAL *outCx, REAL *outCy);

/* Hit-tests valid day cells in the displayed month; returns 1..days or 0 if none. */
int CguiCalendar_HitTestDay(const CguiState *state, REAL x, REAL y);

#ifdef __cplusplus
}
#endif

#endif /* CGUI_CALENDAR_H */
