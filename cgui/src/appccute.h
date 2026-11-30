#ifndef APPCCUTE_H
#define APPCCUTE_H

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
    APPCCUTE_WIN_W      = 492,
    APPCCUTE_WIN_H      = 622,
    APPCCUTE_PAD_LEFT   = 36,
    APPCCUTE_PAD_TOP    = 46,
    APPCCUTE_PAD_RIGHT  = 36,
    APPCCUTE_PAD_BOTTOM = 56,
    APPCCUTE_CARD_W     = 420,
    APPCCUTE_CARD_H     = 520,
    APPCCUTE_HEADER_H   = 78,
    APPCCUTE_BODY_H     = 442,
    APPCCUTE_RING_COUNT = 4
};

#define APPCCUTE_CARD_X         ((REAL)APPCCUTE_PAD_LEFT)
#define APPCCUTE_CARD_Y         ((REAL)APPCCUTE_PAD_TOP)
#define APPCCUTE_CARD_RIGHT     ((REAL)(APPCCUTE_PAD_LEFT + APPCCUTE_CARD_W))
#define APPCCUTE_CARD_BOTTOM    ((REAL)(APPCCUTE_PAD_TOP + APPCCUTE_CARD_H))
#define APPCCUTE_CARD_CENTER_X  (APPCCUTE_CARD_X + (REAL)APPCCUTE_CARD_W * 0.5f)
#define APPCCUTE_CARD_RADIUS    22.0f

#define APPCCUTE_HEADER_Y       APPCCUTE_CARD_Y
#define APPCCUTE_BODY_Y         (APPCCUTE_CARD_Y + (REAL)APPCCUTE_HEADER_H)

#define APPCCUTE_CONTENT_X      56.0f
#define APPCCUTE_CONTENT_Y      140.0f
#define APPCCUTE_CONTENT_W      380.0f
#define APPCCUTE_CONTENT_H      385.0f

#define APPCCUTE_RING_INSET         70.0f
#define APPCCUTE_RING_WIDTH         13.0f
#define APPCCUTE_RING_PROTRUDE_TOP  26.0f
#define APPCCUTE_RING_PENETRATE     19.0f
#define APPCCUTE_GROMMET_RADIUS     10.5f

#define APPCCUTE_CLOSE_SIZE     28.0f
#define APPCCUTE_CLOSE_MARGIN   14.0f
#define APPCCUTE_CLOSE_X        (APPCCUTE_CARD_RIGHT - APPCCUTE_CLOSE_MARGIN - APPCCUTE_CLOSE_SIZE)
#define APPCCUTE_CLOSE_Y        (APPCCUTE_CARD_Y + APPCCUTE_CLOSE_MARGIN)

#define APPCCUTE_PILL_W         188.0f
#define APPCCUTE_PILL_H         46.0f
#define APPCCUTE_PILL_RADIUS    23.0f
#define APPCCUTE_PILL_X         (APPCCUTE_CARD_CENTER_X - APPCCUTE_PILL_W * 0.5f)
#define APPCCUTE_PILL_Y         (APPCCUTE_CARD_BOTTOM - APPCCUTE_PILL_H * 0.5f)

typedef enum AppccuteHitZone {
    APPCCUTE_HIT_NONE = 0,
    APPCCUTE_HIT_HEADER,
    APPCCUTE_HIT_CLOSE,
    APPCCUTE_HIT_PILL,
    APPCCUTE_HIT_CONTENT
} AppccuteHitZone;

typedef struct AppccuteState AppccuteState;

/*
 * Extensible hooks for rendering and hit-testing custom content inside the
 * dark card body's middle area (x=56, y=140, w=380, h=385).
 */
typedef void (*PaintContentFn)(
    GpGraphics *graphics,
    const GpRectF *contentRect,
    const AppccuteState *state);

typedef int (*HitTestContentFn)(
    REAL x,
    REAL y,
    const GpRectF *contentRect,
    const AppccuteState *state);

typedef void (*OnPillClickFn)(AppccuteState *state);

struct AppccuteState {
    HWND hwnd;

    /* Configurable pill button label (defaults to L"Today") */
    WCHAR pillLabel[64];

    /* Hover / press / drag state */
    bool closeHovered;
    bool closePressed;
    bool pillHovered;
    bool pillPressed;
    bool mouseTracked;

    /* Smooth ~140ms hover transition [0.0 .. 1.0] for the pill button */
    float pillHoverAnim;
    ULONGLONG lastAnimTickMs;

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

#endif /* APPCCUTE_H */
