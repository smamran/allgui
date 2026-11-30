#ifndef CGUI_H
#define CGUI_H

#ifndef WIN32_LEAN_AND_MEAN
#define WIN32_LEAN_AND_MEAN
#endif
#include <windows.h>
#include <stdbool.h>
#include "gdip_c.h"

#ifdef __cplusplus
extern "C" {
#endif

/* Window and layout geometry constants (px) */
enum {
    CGUI_WIN_W      = 492,
    CGUI_WIN_H      = 622,
    CGUI_PAD_LEFT   = 36,
    CGUI_PAD_TOP    = 46,
    CGUI_PAD_RIGHT  = 36,
    CGUI_PAD_BOTTOM = 56,
    CGUI_CARD_W     = 420,
    CGUI_CARD_H     = 520,
    CGUI_HEADER_H   = 78,
    CGUI_BODY_H     = 442,
    CGUI_RING_COUNT = 4
};

#define CGUI_CARD_X         ((REAL)CGUI_PAD_LEFT)
#define CGUI_CARD_Y         ((REAL)CGUI_PAD_TOP)
#define CGUI_CARD_RIGHT     ((REAL)(CGUI_PAD_LEFT + CGUI_CARD_W))
#define CGUI_CARD_BOTTOM    ((REAL)(CGUI_PAD_TOP + CGUI_CARD_H))
#define CGUI_CARD_CENTER_X  (CGUI_CARD_X + (REAL)CGUI_CARD_W * 0.5f)
#define CGUI_CARD_RADIUS    22.0f

#define CGUI_HEADER_Y       CGUI_CARD_Y
#define CGUI_BODY_Y         (CGUI_CARD_Y + (REAL)CGUI_HEADER_H)

#define CGUI_CONTENT_X      56.0f
#define CGUI_CONTENT_Y      140.0f
#define CGUI_CONTENT_W      380.0f
#define CGUI_CONTENT_H      385.0f

#define CGUI_RING_INSET         70.0f
#define CGUI_RING_WIDTH         13.0f
#define CGUI_RING_PROTRUDE_TOP  26.0f
#define CGUI_RING_PENETRATE     19.0f
#define CGUI_GROMMET_RADIUS     10.5f

#define CGUI_CLOSE_SIZE     28.0f
#define CGUI_CLOSE_MARGIN   14.0f
#define CGUI_CLOSE_X        (CGUI_CARD_RIGHT - CGUI_CLOSE_MARGIN - CGUI_CLOSE_SIZE)
#define CGUI_CLOSE_Y        (CGUI_CARD_Y + CGUI_CLOSE_MARGIN)

#define CGUI_PILL_W         188.0f
#define CGUI_PILL_H         46.0f
#define CGUI_PILL_RADIUS    23.0f
#define CGUI_PILL_X         (CGUI_CARD_CENTER_X - CGUI_PILL_W * 0.5f)
#define CGUI_PILL_Y         (CGUI_CARD_BOTTOM - CGUI_PILL_H * 0.5f)

/* Crimson header lower-band controls (y=78..120, below rings & clear of close) */
#define CGUI_NAV_BTN_SIZE   26.0f
#define CGUI_NAV_BTN_Y      87.0f
#define CGUI_PREV_BTN_X     52.0f
#define CGUI_MONTH_X        82.0f
#define CGUI_MONTH_W        134.0f
#define CGUI_MONTH_Y        82.0f
#define CGUI_MONTH_H        36.0f
#define CGUI_NEXT_BTN_X     220.0f
#define CGUI_YEAR_X         284.0f
#define CGUI_YEAR_W         120.0f
#define CGUI_YEAR_Y         80.0f
#define CGUI_YEAR_H         38.0f

/* Centered watermark logo inside dark card body */
#define CGUI_LOGO_CENTER_X  246.0f
#define CGUI_LOGO_CENTER_Y  335.0f
#define CGUI_LOGO_SIZE      180.0f
#define CGUI_LOGO_ALPHA     0.12f

/* Monthly calendar grid inside dark card body (x=56..436, y=140..525) */
#define CGUI_CAL_X          56.0f
#define CGUI_CAL_W          380.0f
#define CGUI_CAL_COLS       7
#define CGUI_CAL_ROWS       6
#define CGUI_CAL_COL_W      (CGUI_CAL_W / 7.0f)
#define CGUI_WEEKDAY_Y      144.0f
#define CGUI_WEEKDAY_H      28.0f
#define CGUI_GRID_DIVIDER_Y 177.0f
#define CGUI_GRID_Y         185.0f
#define CGUI_GRID_ROW_H     56.0f
#define CGUI_CELL_PILL_W    44.0f
#define CGUI_CELL_PILL_H    40.0f
#define CGUI_CELL_PILL_R    12.0f

#define CGUI_GLITTER_DURATION_MS 1800.0f

typedef enum CguiHitZone {
    CGUI_HIT_NONE = 0,
    CGUI_HIT_HEADER,
    CGUI_HIT_CLOSE,
    CGUI_HIT_PREV_MONTH,
    CGUI_HIT_NEXT_MONTH,
    CGUI_HIT_PILL,
    CGUI_HIT_DAY_CELL,
    CGUI_HIT_CONTENT
} CguiHitZone;

typedef struct CguiState CguiState;

/*
 * Extensible hooks for rendering and hit-testing custom content inside the
 * dark card body's middle area (x=56, y=140, w=380, h=385).
 */
typedef void (*PaintContentFn)(
    GpGraphics *graphics,
    const GpRectF *contentRect,
    const CguiState *state);

typedef int (*HitTestContentFn)(
    REAL x,
    REAL y,
    const GpRectF *contentRect,
    const CguiState *state);

typedef void (*OnPillClickFn)(CguiState *state);

struct CguiState {
    HWND hwnd;

    /* Configurable pill button label (defaults to L"Today") */
    WCHAR pillLabel[64];

    /* Hover / press / drag state */
    bool closeHovered;
    bool closePressed;
    bool prevHovered;
    bool prevPressed;
    bool nextHovered;
    bool nextPressed;
    bool pillHovered;
    bool pillPressed;
    bool mouseTracked;

    /* Smooth ~140ms hover transition [0.0 .. 1.0] for the pill button */
    float pillHoverAnim;
    ULONGLONG lastAnimTickMs;

    /* Embedded project watermark logo bitmap (owned by window) */
    GpBitmap *logoBitmap;

    /* Calendar state */
    int todayYear;
    int todayMonth;
    int todayDay;
    int viewYear;
    int viewMonth;
    int selectedYear;
    int selectedMonth;
    int selectedDay;
    bool todayFocused;
    int hoveredDay;
    int pressedDay;

    /* Golden glitter animation state */
    bool glitterActive;
    ULONGLONG glitterStartTickMs;
    float glitterElapsedMs;
    unsigned int glitterSeed;

    /* Window dragging state */
    bool dragging;
    POINT dragStartCursor;
    POINT dragStartWindow;

    /* Extensible content hooks and caller context */
    PaintContentFn paintContent;
    HitTestContentFn hitTestContent;
    OnPillClickFn onPillClick;
    int hoveredContentId;
    int pressedContentId;
    void *userData;
};

#ifdef __cplusplus
}
#endif

#endif /* CGUI_H */
