#ifndef CGUI_RENDER_H
#define CGUI_RENDER_H

#include "cgui.h"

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
bool RenderPopupFrame(RenderSurface *surface, const CguiState *state);

/* Renders the popup frame into the offscreen ARGB surface without presenting a window (for tests). */
void RenderPopupToSurface(RenderSurface *surface, const CguiState *state);

/* Loads a PNG image from an embedded Win32 RCDATA resource into a GpBitmap. */
GpBitmap *Cgui_LoadPngResourceBitmap(HINSTANCE hInstance, UINT resourceId);

/* Exact shape hit-testing helpers matching the rendered geometry. */
CguiHitZone Cgui_HitTest(const CguiState *state, REAL x, REAL y, int *outContentId);
bool Cgui_HitTestCloseButton(REAL x, REAL y);
bool Cgui_HitTestPrevButton(REAL x, REAL y);
bool Cgui_HitTestNextButton(REAL x, REAL y);
bool Cgui_HitTestPillButton(REAL x, REAL y, bool pressed);
bool Cgui_HitTestHeaderBand(REAL x, REAL y);

#ifdef __cplusplus
}
#endif

#endif /* CGUI_RENDER_H */
