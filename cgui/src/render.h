#ifndef CGUI_RENDER_H
#define CGUI_RENDER_H

#include "cgui.h"

#ifdef __cplusplus
extern "C" {
#endif

typedef struct CguiRenderCache {
    bool initialized;
    bool staticValid;
    GpBitmap *cachedLogoPtr;
    void *staticBits;
    size_t staticByteSize;

    /* Pre-baked sprites (32bppPARGB) */
    GpBitmap *bakedWatermark;
    REAL watermarkX;
    REAL watermarkY;
    REAL watermarkW;
    REAL watermarkH;
    GpBitmap *pillShadowNormal;
    GpBitmap *pillShadowPressed;
    GpBitmap *glitterGlowSprite;
    GpImageAttributes *alphaAttrs;

    /* Cached GDI+ fonts, formats, paths, and reusable brushes/pens */
    GpFontFamily *segoeFamily;
    GpFontFamily *segoeSemiFamily;
    GpFont *monthFont;
    GpFont *yearFont;
    GpFont *weekdayFont;
    GpFont *dayRegFont;
    GpFont *dayBoldFont;
    GpFont *pillFont;
    GpStringFormat *fmtCenter;
    GpStringFormat *fmtFarCenter;
    GpSolidFill *dynBrush;
    GpSolidFill *whiteBrush;
    GpSolidFill *headerShadowBrush;
    GpSolidFill *dayRegBrush;
    GpSolidFill *sunBrush;
    GpSolidFill *pillTextBrush;
    GpPen *dynPen;
    GpPath *bodyClipPath;
    GpPath *reusablePath;
} CguiRenderCache;

typedef struct RenderSurface {
    HDC memDC;
    HBITMAP dibBitmap;
    HBITMAP prevBitmap;
    void *bits;
    GpBitmap *gdipBitmap;
    GpGraphics *graphics;
    int width;
    int height;
    CguiRenderCache cache;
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
