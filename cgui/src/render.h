#ifndef APPCCUTE_RENDER_H
#define APPCCUTE_RENDER_H

#include "appccute.h"

#ifdef __cplusplus
extern "C" {
#endif

typedef struct RenderSurface {
    HDC memDC;
    HBITMAP dibBitmap;
    HBITMAP prevBitmap;
    void *bits;
    GpBitmap *gdipBitmap;
    GpGraphics *graphics;
    int width;
    int height;
} RenderSurface;

/* Allocates a 32-bit top-down premultiplied ARGB DIB section and GDI+ context. */
bool RenderSurface_Create(RenderSurface *surface, int width, int height);

/* Frees all GDI and GDI+ resources held by the surface. */
void RenderSurface_Destroy(RenderSurface *surface);

/* Renders the full popup frame into the surface and presents it via UpdateLayeredWindow. */
bool RenderPopupFrame(RenderSurface *surface, const AppccuteState *state);

/* Renders the popup frame into the offscreen ARGB surface without presenting a window (for tests). */
void RenderPopupToSurface(RenderSurface *surface, const AppccuteState *state);

/* Exact shape hit-testing helpers matching the rendered geometry. */
AppccuteHitZone Appccute_HitTest(const AppccuteState *state, REAL x, REAL y, int *outContentId);
bool Appccute_HitTestCloseButton(REAL x, REAL y);
bool Appccute_HitTestPillButton(REAL x, REAL y, bool pressed);
bool Appccute_HitTestHeaderBand(REAL x, REAL y);

#ifdef __cplusplus
}
#endif

#endif /* APPCCUTE_RENDER_H */
