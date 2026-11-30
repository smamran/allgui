#include "render.h"

#include <math.h>
#include <stddef.h>

static REAL clampf(REAL v, REAL lo, REAL hi) {
    if (v < lo) return lo;
    if (v > hi) return hi;
    return v;
}

static BYTE lerpByte(BYTE a, BYTE b, REAL t) {
    REAL v = (REAL)a + ((REAL)b - (REAL)a) * t;
    if (v < 0.0f) v = 0.0f;
    if (v > 255.0f) v = 255.0f;
    return (BYTE)(v + 0.5f);
}

static ARGB lerpArgb(ARGB c0, ARGB c1, REAL t) {
    t = clampf(t, 0.0f, 1.0f);
    BYTE a = lerpByte((BYTE)((c0 >> 24) & 0xFF), (BYTE)((c1 >> 24) & 0xFF), t);
    BYTE r = lerpByte((BYTE)((c0 >> 16) & 0xFF), (BYTE)((c1 >> 16) & 0xFF), t);
    BYTE g = lerpByte((BYTE)((c0 >> 8) & 0xFF), (BYTE)((c1 >> 8) & 0xFF), t);
    BYTE b = lerpByte((BYTE)(c0 & 0xFF), (BYTE)(c1 & 0xFF), t);
    return GDIP_ARGB(a, r, g, b);
}

static GpPath *createRoundRectPath(REAL x, REAL y, REAL w, REAL h, REAL r) {
    GpPath *path = NULL;
    REAL maxR = (w < h ? w : h) * 0.5f;
    if (r > maxR) r = maxR;
    if (r < 0.0f) r = 0.0f;

    if (GdipCreatePath(GpFillModeAlternate, &path) != GpOk || !path) {
        return NULL;
    }

    if (r <= 0.01f) {
        GdipAddPathLine(path, x, y, x + w, y);
        GdipAddPathLine(path, x + w, y, x + w, y + h);
        GdipAddPathLine(path, x + w, y + h, x, y + h);
        GdipClosePathFigure(path);
        return path;
    }

    REAL d = r * 2.0f;
    GdipAddPathArc(path, x, y, d, d, 180.0f, 90.0f);
    GdipAddPathArc(path, x + w - d, y, d, d, 270.0f, 90.0f);
    GdipAddPathArc(path, x + w - d, y + h - d, d, d, 0.0f, 90.0f);
    GdipAddPathArc(path, x, y + h - d, d, d, 90.0f, 90.0f);
    GdipClosePathFigure(path);
    return path;
}

static GpPath *createTopRoundRectPath(REAL x, REAL y, REAL w, REAL h, REAL r) {
    GpPath *path = NULL;
    REAL d = r * 2.0f;

    if (GdipCreatePath(GpFillModeAlternate, &path) != GpOk || !path) {
        return NULL;
    }

    GdipAddPathArc(path, x, y, d, d, 180.0f, 90.0f);
    GdipAddPathArc(path, x + w - d, y, d, d, 270.0f, 90.0f);
    GdipAddPathLine(path, x + w, y + r, x + w, y + h);
    GdipAddPathLine(path, x + w, y + h, x, y + h);
    GdipClosePathFigure(path);
    return path;
}

static GpPath *createBottomRoundRectPath(REAL x, REAL y, REAL w, REAL h, REAL r) {
    GpPath *path = NULL;
    REAL d = r * 2.0f;

    if (GdipCreatePath(GpFillModeAlternate, &path) != GpOk || !path) {
        return NULL;
    }

    GdipAddPathLine(path, x, y, x + w, y);
    GdipAddPathLine(path, x + w, y, x + w, y + h - r);
    GdipAddPathArc(path, x + w - d, y + h - d, d, d, 0.0f, 90.0f);
    GdipAddPathArc(path, x, y + h - d, d, d, 90.0f, 90.0f);
    GdipClosePathFigure(path);
    return path;
}

static GpPath *createBodyInnerBorderPath(REAL x, REAL y, REAL w, REAL h, REAL r) {
    GpPath *path = NULL;
    const REAL inset = 0.6f;
    REAL ix = x + inset;
    REAL iw = w - 2.0f * inset;
    REAL ih = h - inset;
    REAL ir = r - inset;
    REAL d = ir * 2.0f;

    if (GdipCreatePath(GpFillModeAlternate, &path) != GpOk || !path) {
        return NULL;
    }

    /* Open path along left, bottom rounded arc, and right edges */
    GdipAddPathLine(path, ix, y, ix, y + ih - ir);
    GdipAddPathArc(path, ix, y + ih - d, d, d, 180.0f, -90.0f);
    GdipAddPathArc(path, ix + iw - d, y + ih - d, d, d, 90.0f, -90.0f);
    GdipAddPathLine(path, ix + iw, y + ih - ir, ix + iw, y);
    return path;
}

static GpPath *createHeaderTopGlossPath(REAL x, REAL y, REAL w, REAL r) {
    GpPath *path = NULL;
    const REAL inset = 0.75f;
    REAL ix = x + inset;
    REAL iy = y + inset;
    REAL iw = w - 2.0f * inset;
    REAL ir = r - inset;
    REAL d = ir * 2.0f;

    if (GdipCreatePath(GpFillModeAlternate, &path) != GpOk || !path) {
        return NULL;
    }

    GdipAddPathArc(path, ix, iy, d, d, 180.0f, 90.0f);
    GdipAddPathArc(path, ix + iw - d, iy, d, d, 270.0f, 90.0f);
    return path;
}

static GpLineGradient *createGradientBrush(
    GpPointF p1,
    GpPointF p2,
    const ARGB *colors,
    const REAL *positions,
    INT count)
{
    GpLineGradient *brush = NULL;
    if (count < 2) return NULL;

    if (GdipCreateLineBrush(&p1, &p2, colors[0], colors[count - 1], GpWrapModeTileFlipXY, &brush) != GpOk || !brush) {
        return NULL;
    }
    if (count > 2 || positions[0] != 0.0f || positions[1] != 1.0f) {
        GdipSetLinePresetBlend(brush, colors, positions, count);
    }
    return brush;
}

static void drawMultiLayerShadow(
    GpGraphics *g,
    REAL x,
    REAL y,
    REAL w,
    REAL h,
    REAL baseRadius,
    int layers,
    REAL maxSpread,
    REAL offsetY,
    REAL baseAlpha,
    REAL expandX,
    REAL expandTop,
    REAL expandBottom,
    REAL radiusScale)
{
    for (int i = layers; i >= 1; --i) {
        REAL ratio = (REAL)i / (REAL)layers;
        REAL spread = maxSpread * ratio;
        REAL oneMinus = 1.0f - ratio;
        int alpha = (int)lroundf(oneMinus * oneMinus * baseAlpha);
        if (alpha <= 0) continue;

        REAL sx = x - expandX * spread;
        REAL sy = y - expandTop * spread + offsetY;
        REAL sw = w + (expandX * 2.0f) * spread;
        REAL sh = h + (expandTop + expandBottom) * spread;
        REAL sr = baseRadius + radiusScale * spread;

        GpPath *path = createRoundRectPath(sx, sy, sw, sh, sr);
        GpSolidFill *brush = NULL;
        if (path && GdipCreateSolidFill(GDIP_ARGB(alpha, 0, 0, 0), &brush) == GpOk && brush) {
            GdipFillPath(g, (GpBrush *)brush, path);
        }
        if (brush) GdipDeleteBrush((GpBrush *)brush);
        if (path) GdipDeletePath(path);
    }
}

static void drawDarkBody(GpGraphics *g, const AppccuteState *state) {
    const REAL x = APPCCUTE_CARD_X;
    const REAL y = APPCCUTE_BODY_Y;
    const REAL w = (REAL)APPCCUTE_CARD_W;
    const REAL h = (REAL)APPCCUTE_BODY_H;

    /* Extend 1px under the header seam so row y=124 has 100% opaque coverage */
    GpPath *bodyPath = createBottomRoundRectPath(x, y - 1.0f, w, h + 1.0f, APPCCUTE_CARD_RADIUS);
    if (bodyPath) {
        GpPointF p1 = { x, y - 0.5f };
        GpPointF p2 = { x, y + h + 0.5f };
        const ARGB colors[2] = { GDIP_ARGB(255, 0x13, 0x14, 0x18), GDIP_ARGB(255, 0x0B, 0x0C, 0x0F) };
        const REAL pos[2] = { 0.0f, 1.0f };
        GpLineGradient *grad = createGradientBrush(p1, p2, colors, pos, 2);
        if (grad) {
            GdipFillPath(g, (GpBrush *)grad, bodyPath);
            GdipDeleteBrush((GpBrush *)grad);
        }
        GdipDeletePath(bodyPath);
    }

    /* 1px subtle top seam highlight at y = 124.5 */
    {
        GpPen *seamPen = NULL;
        if (GdipCreatePen1(GDIP_ARGB(14, 255, 255, 255), 1.0f, GpUnitPixel, &seamPen) == GpOk && seamPen) {
            GdipDrawLine(g, seamPen, x + 0.6f, 124.5f, x + w - 0.6f, 124.5f);
            GdipDeletePen(seamPen);
        }
    }

    /* 1px subtle inner border along left, bottom arc, and right edges (0.6px inset) */
    {
        GpPath *borderPath = createBodyInnerBorderPath(x, y, w, h, APPCCUTE_CARD_RADIUS);
        GpPen *borderPen = NULL;
        if (borderPath && GdipCreatePen1(GDIP_ARGB(20, 255, 255, 255), 1.0f, GpUnitPixel, &borderPen) == GpOk && borderPen) {
            GdipSetPenLineJoin(borderPen, GpLineJoinRound);
            GdipDrawPath(g, borderPen, borderPath);
        }
        if (borderPen) GdipDeletePen(borderPen);
        if (borderPath) GdipDeletePath(borderPath);
    }

    /* Extensible middle content area (x=56, y=140, w=380, h=385), clean by default */
    if (state && state->paintContent) {
        GpRectF contentRect = {
            APPCCUTE_CONTENT_X,
            APPCCUTE_CONTENT_Y,
            APPCCUTE_CONTENT_W,
            APPCCUTE_CONTENT_H
        };
        state->paintContent(g, &contentRect, state);
    }
}

static void drawRedHeader(GpGraphics *g) {
    const REAL x = APPCCUTE_CARD_X;
    const REAL y = APPCCUTE_HEADER_Y;
    const REAL w = (REAL)APPCCUTE_CARD_W;
    const REAL h = (REAL)APPCCUTE_HEADER_H;

    GpPath *headerPath = createTopRoundRectPath(x, y, w, h, APPCCUTE_CARD_RADIUS);
    if (headerPath) {
        GpPointF p1 = { x, y - 0.5f };
        GpPointF p2 = { x, y + h + 0.5f };
        const ARGB colors[3] = {
            GDIP_ARGB(255, 0xE5, 0x39, 0x35),
            GDIP_ARGB(255, 0xC9, 0x23, 0x20),
            GDIP_ARGB(255, 0x9B, 0x15, 0x13)
        };
        const REAL pos[3] = { 0.0f, 0.55f, 1.0f };
        GpLineGradient *grad = createGradientBrush(p1, p2, colors, pos, 3);
        if (grad) {
            GdipFillPath(g, (GpBrush *)grad, headerPath);
            GdipDeleteBrush((GpBrush *)grad);
        }
        GdipDeletePath(headerPath);
    }

    /* Glossy inner highlight along the top rounded curve (0.75px inset, 1.3px stroke) */
    {
        GpPath *glossPath = createHeaderTopGlossPath(x, y, w, APPCCUTE_CARD_RADIUS);
        GpPen *glossPen = NULL;
        if (glossPath && GdipCreatePen1(GDIP_ARGB(62, 255, 255, 255), 1.3f, GpUnitPixel, &glossPen) == GpOk && glossPen) {
            GdipSetPenLineJoin(glossPen, GpLineJoinRound);
            GdipDrawPath(g, glossPen, glossPath);
        }
        if (glossPen) GdipDeletePen(glossPen);
        if (glossPath) GdipDeletePath(glossPath);
    }

    /* Bottom divider seam at y = 123.5 (1.2px stroke) */
    {
        GpPen *seamPen = NULL;
        if (GdipCreatePen1(GDIP_ARGB(165, 0, 0, 0), 1.2f, GpUnitPixel, &seamPen) == GpOk && seamPen) {
            GdipDrawLine(g, seamPen, x, 123.5f, x + w, 123.5f);
            GdipDeletePen(seamPen);
        }
    }
}

static void drawSingleBindingRing(GpGraphics *g, REAL cx) {
    const REAL ringTop = APPCCUTE_CARD_Y - APPCCUTE_RING_PROTRUDE_TOP; /* 20.0 */
    const REAL grommetY = APPCCUTE_CARD_Y + APPCCUTE_RING_PENETRATE;   /* 65.0 */
    const REAL ringBottom = grommetY + 2.5f;                           /* 67.5 */
    const REAL ringW = APPCCUTE_RING_WIDTH;                            /* 13.0 */
    const REAL ringLeft = cx - ringW * 0.5f;
    const REAL ringRadius = ringW * 0.5f;                              /* 6.5 */
    const REAL ringH = ringBottom - ringTop;                           /* 47.5 */

    /* 1. Cast shadow onto header: rounded capsule (cx - 8.5, cardTop + 1.0, 18.0, 24.0) */
    {
        GpPath *shadowPath = createRoundRectPath(cx - 8.5f, APPCCUTE_CARD_Y + 1.0f, 18.0f, 24.0f, 9.0f);
        GpSolidFill *shadowBrush = NULL;
        if (shadowPath && GdipCreateSolidFill(GDIP_ARGB(55, 0, 0, 0), &shadowBrush) == GpOk && shadowBrush) {
            GdipFillPath(g, (GpBrush *)shadowBrush, shadowPath);
        }
        if (shadowBrush) GdipDeleteBrush((GpBrush *)shadowBrush);
        if (shadowPath) GdipDeletePath(shadowPath);
    }

    /* 2. Grommet outer recessed rim: circle at (cx, grommetY), r = 12.0 */
    {
        const REAL rRim = 12.0f;
        GpPointF p1 = { cx, grommetY - rRim - 0.5f };
        GpPointF p2 = { cx, grommetY + rRim + 0.5f };
        const ARGB colors[2] = { GDIP_ARGB(110, 0, 0, 0), GDIP_ARGB(42, 255, 140, 140) };
        const REAL pos[2] = { 0.0f, 1.0f };
        GpLineGradient *rimGrad = createGradientBrush(p1, p2, colors, pos, 2);
        if (rimGrad) {
            GdipFillEllipse(g, (GpBrush *)rimGrad, cx - rRim, grommetY - rRim, rRim * 2.0f, rRim * 2.0f);
            GdipDeleteBrush((GpBrush *)rimGrad);
        }
    }

    /* 3. Dark hole interior: circle at (cx, grommetY), r = 10.5, radial gradient shifted y + 1.5 */
    {
        const REAL rHole = APPCCUTE_GROMMET_RADIUS;
        GpPath *holePath = NULL;
        if (GdipCreatePath(GpFillModeAlternate, &holePath) == GpOk && holePath) {
            GdipAddPathEllipse(holePath, cx - rHole, grommetY - rHole, rHole * 2.0f, rHole * 2.0f);
            GpPathGradient *holeBrush = NULL;
            if (GdipCreatePathGradientFromPath(holePath, &holeBrush) == GpOk && holeBrush) {
                GpPointF centerPt = { cx, grommetY + 1.5f };
                GdipSetPathGradientCenterPoint(holeBrush, &centerPt);
                /*
                 * GDI+ PathGradient preset blend positions run from 0.0 (boundary) to 1.0 (center),
                 * so stops 0.0 -> 0.75 -> 1.0 (center -> edge) map to 1.0 -> 0.25 -> 0.0.
                 */
                const ARGB holeColors[3] = {
                    GDIP_ARGB(255, 0x29, 0x07, 0x08),
                    GDIP_ARGB(255, 0x10, 0x05, 0x06),
                    GDIP_ARGB(255, 0x07, 0x02, 0x03)
                };
                const REAL holePos[3] = { 0.0f, 0.25f, 1.0f };
                GdipSetPathGradientPresetBlend(holeBrush, holeColors, holePos, 3);
                GdipFillEllipse(g, (GpBrush *)holeBrush, cx - rHole, grommetY - rHole, rHole * 2.0f, rHole * 2.0f);
                GdipDeleteBrush((GpBrush *)holeBrush);
            }
            GdipDeletePath(holePath);
        }
    }

    /* 4. Vertical metallic ring capsule */
    {
        GpPath *ringPath = createRoundRectPath(ringLeft, ringTop, ringW, ringH, ringRadius);
        if (!ringPath) return;

        /* Horizontal cylindrical gradient */
        {
            GpPointF hp1 = { ringLeft - 0.5f, ringTop };
            GpPointF hp2 = { ringLeft + ringW + 0.5f, ringTop };
            const ARGB cylColors[6] = {
                GDIP_ARGB(255, 0x57, 0x5D, 0x66),
                GDIP_ARGB(255, 0xBD, 0xC5, 0xCE),
                GDIP_ARGB(255, 0xF4, 0xF7, 0xFA),
                GDIP_ARGB(255, 0x9A, 0xA2, 0xAC),
                GDIP_ARGB(255, 0x67, 0x6E, 0x78),
                GDIP_ARGB(255, 0x3B, 0x40, 0x48)
            };
            const REAL cylPos[6] = { 0.00f, 0.18f, 0.36f, 0.56f, 0.82f, 1.00f };
            GpLineGradient *cylGrad = createGradientBrush(hp1, hp2, cylColors, cylPos, 6);
            if (cylGrad) {
                GdipFillPath(g, (GpBrush *)cylGrad, ringPath);
                GdipDeleteBrush((GpBrush *)cylGrad);
            }
        }

        /* Vertical depth overlay */
        {
            GpPointF vp1 = { ringLeft, ringTop - 0.5f };
            GpPointF vp2 = { ringLeft, ringBottom + 0.5f };
            const ARGB vColors[4] = {
                GDIP_ARGB(65, 255, 255, 255),
                GDIP_ARGB(10, 255, 255, 255),
                GDIP_ARGB(10, 0, 0, 0),
                GDIP_ARGB(125, 0, 0, 0)
            };
            const REAL vPos[4] = { 0.00f, 0.22f, 0.72f, 1.00f };
            GpLineGradient *vGrad = createGradientBrush(vp1, vp2, vColors, vPos, 4);
            if (vGrad) {
                GdipFillPath(g, (GpBrush *)vGrad, ringPath);
                GdipDeleteBrush((GpBrush *)vGrad);
            }
        }

        /* Specular highlight line clipped inside capsule */
        {
            const REAL specX = ringLeft + ringW * 0.34f;
            const REAL specY0 = ringTop + 3.5f;
            const REAL specY1 = ringBottom - 4.0f;
            GpPointF sp1 = { specX, specY0 };
            GpPointF sp2 = { specX, specY1 };
            const ARGB sColors[3] = {
                GDIP_ARGB(200, 255, 255, 255),
                GDIP_ARGB(130, 255, 255, 255),
                GDIP_ARGB(20, 255, 255, 255)
            };
            const REAL sPos[3] = { 0.00f, 0.50f, 1.00f };
            GpLineGradient *specBrush = createGradientBrush(sp1, sp2, sColors, sPos, 3);
            GpPen *specPen = NULL;

            GdipSetClipPath(g, ringPath, GpCombineModeReplace);
            if (specBrush && GdipCreatePen2((GpBrush *)specBrush, 1.4f, GpUnitPixel, &specPen) == GpOk && specPen) {
                GdipSetPenStartCap(specPen, GpLineCapRound);
                GdipSetPenEndCap(specPen, GpLineCapRound);
                GdipDrawLine(g, specPen, specX, specY0, specX, specY1);
            }
            GdipResetClip(g);

            if (specPen) GdipDeletePen(specPen);
            if (specBrush) GdipDeleteBrush((GpBrush *)specBrush);
        }

        /* Outer contour */
        {
            GpPen *contourPen = NULL;
            if (GdipCreatePen1(GDIP_ARGB(150, 18, 20, 24), 0.9f, GpUnitPixel, &contourPen) == GpOk && contourPen) {
                GdipDrawPath(g, contourPen, ringPath);
                GdipDeletePen(contourPen);
            }
        }

        GdipDeletePath(ringPath);
    }
}

static void drawBindingRings(GpGraphics *g) {
    const REAL span = (REAL)APPCCUTE_CARD_W - 2.0f * APPCCUTE_RING_INSET; /* 280.0 */
    for (int i = 0; i < APPCCUTE_RING_COUNT; ++i) {
        REAL cx = APPCCUTE_CARD_X + APPCCUTE_RING_INSET + span * ((REAL)i / (REAL)(APPCCUTE_RING_COUNT - 1));
        drawSingleBindingRing(g, cx);
    }
}

static void drawCloseButton(GpGraphics *g, const AppccuteState *state) {
    const REAL x = APPCCUTE_CLOSE_X;
    const REAL y = APPCCUTE_CLOSE_Y;
    const REAL sz = APPCCUTE_CLOSE_SIZE;
    const bool hovered = state && state->closeHovered;
    const bool pressed = state && state->closePressed;

    if (pressed) {
        GpSolidFill *fill = NULL;
        if (GdipCreateSolidFill(GDIP_ARGB(95, 0, 0, 0), &fill) == GpOk && fill) {
            GdipFillEllipse(g, (GpBrush *)fill, x, y, sz, sz);
            GdipDeleteBrush((GpBrush *)fill);
        }
    } else if (hovered) {
        GpSolidFill *fill = NULL;
        GpPen *border = NULL;
        if (GdipCreateSolidFill(GDIP_ARGB(55, 0, 0, 0), &fill) == GpOk && fill) {
            GdipFillEllipse(g, (GpBrush *)fill, x, y, sz, sz);
            GdipDeleteBrush((GpBrush *)fill);
        }
        if (GdipCreatePen1(GDIP_ARGB(45, 255, 255, 255), 1.0f, GpUnitPixel, &border) == GpOk && border) {
            GdipDrawEllipse(g, border, x + 0.5f, y + 0.5f, sz - 1.0f, sz - 1.0f);
            GdipDeletePen(border);
        }
    }

    /* Vector "X": 9px inset, 1.85px round-cap stroke */
    {
        const BYTE alpha = pressed ? 245 : (hovered ? 235 : 170);
        const REAL yOff = pressed ? 0.5f : 0.0f;
        const REAL x0 = x + 9.0f;
        const REAL y0 = y + 9.0f + yOff;
        const REAL x1 = x + sz - 9.0f;
        const REAL y1 = y + sz - 9.0f + yOff;

        GpPen *xPen = NULL;
        if (GdipCreatePen1(GDIP_ARGB(alpha, 255, 255, 255), 1.85f, GpUnitPixel, &xPen) == GpOk && xPen) {
            GdipSetPenStartCap(xPen, GpLineCapRound);
            GdipSetPenEndCap(xPen, GpLineCapRound);
            GdipDrawLine(g, xPen, x0, y0, x1, y1);
            GdipDrawLine(g, xPen, x1, y0, x0, y1);
            GdipDeletePen(xPen);
        }
    }
}

static void drawPillButton(GpGraphics *g, const AppccuteState *state) {
    const bool pressed = state && state->pillPressed;
    const REAL hoverT = state ? clampf(state->pillHoverAnim, 0.0f, 1.0f) : 0.0f;

    const REAL px = APPCCUTE_PILL_X;
    const REAL py = APPCCUTE_PILL_Y + (pressed ? 1.5f : 0.0f);
    const REAL pw = APPCCUTE_PILL_W;
    const REAL ph = APPCCUTE_PILL_H;
    const REAL pr = APPCCUTE_PILL_RADIUS;

    /* 1. Multi-layer drop shadow underneath */
    if (pressed) {
        drawMultiLayerShadow(g, px, py, pw, ph, pr, 8, 7.0f, 3.0f, 24.0f, 0.75f, 0.35f, 1.0f, 0.45f);
    } else {
        drawMultiLayerShadow(g, px, py, pw, ph, pr, 13, 13.0f, 7.0f, 28.0f, 0.75f, 0.35f, 1.0f, 0.45f);
    }

    /* 2. Pill body vertical gradient fill */
    GpPath *pillPath = createRoundRectPath(px, py, pw, ph, pr);
    if (!pillPath) return;

    {
        ARGB stops[3];
        if (pressed) {
            stops[0] = GDIP_ARGB(255, 0xF2, 0xAF, 0x00);
            stops[1] = GDIP_ARGB(255, 0xE2, 0x93, 0x00);
            stops[2] = GDIP_ARGB(255, 0xCC, 0x7A, 0x00);
        } else {
            const ARGB norm[3] = {
                GDIP_ARGB(255, 0xFF, 0xE2, 0x4D),
                GDIP_ARGB(255, 0xFF, 0xC2, 0x0E),
                GDIP_ARGB(255, 0xF5, 0x9A, 0x00)
            };
            const ARGB hov[3] = {
                GDIP_ARGB(255, 0xFF, 0xEC, 0x75),
                GDIP_ARGB(255, 0xFF, 0xD0, 0x2E),
                GDIP_ARGB(255, 0xFF, 0xAA, 0x00)
            };
            for (int i = 0; i < 3; ++i) {
                stops[i] = lerpArgb(norm[i], hov[i], hoverT);
            }
        }

        const REAL pos[3] = { 0.00f, 0.48f, 1.00f };
        GpPointF p1 = { px, py - 0.5f };
        GpPointF p2 = { px, py + ph + 0.5f };
        GpLineGradient *fillGrad = createGradientBrush(p1, p2, stops, pos, 3);
        if (fillGrad) {
            GdipFillPath(g, (GpBrush *)fillGrad, pillPath);
            GdipDeleteBrush((GpBrush *)fillGrad);
        }
    }

    /* 3. Top inner specular rim (1px inset, 1.4px stroke): alpha 145 (80 pressed) fading to 0 at 0.45 */
    {
        GpPath *rimPath = createRoundRectPath(px + 1.0f, py + 1.0f, pw - 2.0f, ph - 2.0f, pr - 1.0f);
        if (rimPath) {
            const BYTE topA = pressed ? 80 : 145;
            const ARGB rimColors[3] = {
                GDIP_ARGB(topA, 255, 255, 255),
                GDIP_ARGB(0, 255, 255, 255),
                GDIP_ARGB(0, 255, 255, 255)
            };
            const REAL rimPos[3] = { 0.00f, 0.45f, 1.00f };
            GpPointF rp1 = { px, py + 1.0f };
            GpPointF rp2 = { px, py + ph - 1.0f };
            GpLineGradient *rimBrush = createGradientBrush(rp1, rp2, rimColors, rimPos, 3);
            GpPen *rimPen = NULL;
            if (rimBrush && GdipCreatePen2((GpBrush *)rimBrush, 1.4f, GpUnitPixel, &rimPen) == GpOk && rimPen) {
                GdipDrawPath(g, rimPen, rimPath);
            }
            if (rimPen) GdipDeletePen(rimPen);
            if (rimBrush) GdipDeleteBrush((GpBrush *)rimBrush);
            GdipDeletePath(rimPath);
        }
    }

    /* 4. Outer border: 1.0px RGBA(130, 78, 0, 110) */
    {
        GpPen *borderPen = NULL;
        if (GdipCreatePen1(GDIP_ARGB(110, 130, 78, 0), 1.0f, GpUnitPixel, &borderPen) == GpOk && borderPen) {
            GdipDrawPath(g, borderPen, pillPath);
            GdipDeletePen(borderPen);
        }
    }

    GdipDeletePath(pillPath);

    /* 5. Centered label text: Segoe UI 11pt DemiBold (600), #1F1500 */
    {
        const WCHAR *label = (state && state->pillLabel[0] != L'\0') ? state->pillLabel : L"Today";
        GpFontFamily *family = NULL;
        INT fontStyle = GpFontStyleRegular;
        if (GdipCreateFontFamilyFromName(L"Segoe UI Semibold", NULL, &family) != GpOk || !family) {
            GdipCreateFontFamilyFromName(L"Segoe UI", NULL, &family);
            fontStyle = GpFontStyleBold;
        }

        GpFont *font = NULL;
        GpStringFormat *fmt = NULL;
        GpSolidFill *textBrush = NULL;

        if (family) {
            GdipCreateFont(family, 11.0f, fontStyle, GpUnitPoint, &font);
        }
        if (GdipCreateStringFormat(0, 0, &fmt) == GpOk && fmt) {
            GdipSetStringFormatAlign(fmt, GpStringAlignmentCenter);
            GdipSetStringFormatLineAlign(fmt, GpStringAlignmentCenter);
            GdipSetStringFormatHotkeyPrefix(fmt, GpHotkeyPrefixNone);
        }
        GdipCreateSolidFill(GDIP_ARGB(255, 0x1F, 0x15, 0x00), &textBrush);

        if (font && fmt && textBrush) {
            GpRectF layout = { px, py - 0.5f, pw, ph };
            GdipDrawString(g, label, -1, font, &layout, fmt, (GpBrush *)textBrush);
        }

        if (textBrush) GdipDeleteBrush((GpBrush *)textBrush);
        if (fmt) GdipDeleteStringFormat(fmt);
        if (font) GdipDeleteFont(font);
        if (family) GdipDeleteFontFamily(family);
    }
}

bool RenderSurface_Create(RenderSurface *surface, int width, int height) {
    if (!surface || width <= 0 || height <= 0) return false;
    *surface = (RenderSurface){0};
    surface->width = width;
    surface->height = height;

    HDC screenDC = GetDC(NULL);
    surface->memDC = CreateCompatibleDC(screenDC);
    ReleaseDC(NULL, screenDC);
    if (!surface->memDC) return false;

    BITMAPINFO bmi = {0};
    bmi.bmiHeader.biSize = sizeof(BITMAPINFOHEADER);
    bmi.bmiHeader.biWidth = width;
    bmi.bmiHeader.biHeight = -height; /* Top-down DIB */
    bmi.bmiHeader.biPlanes = 1;
    bmi.bmiHeader.biBitCount = 32;
    bmi.bmiHeader.biCompression = BI_RGB;

    surface->dibBitmap = CreateDIBSection(surface->memDC, &bmi, DIB_RGB_COLORS, &surface->bits, NULL, 0);
    if (!surface->dibBitmap || !surface->bits) {
        RenderSurface_Destroy(surface);
        return false;
    }
    surface->prevBitmap = (HBITMAP)SelectObject(surface->memDC, surface->dibBitmap);

    if (GdipCreateBitmapFromScan0(
            width,
            height,
            width * 4,
            PixelFormat32bppPARGB,
            (BYTE *)surface->bits,
            &surface->gdipBitmap) != GpOk || !surface->gdipBitmap) {
        RenderSurface_Destroy(surface);
        return false;
    }

    GdipBitmapSetResolution(surface->gdipBitmap, 96.0f, 96.0f);

    if (GdipGetImageGraphicsContext((GpImage *)surface->gdipBitmap, &surface->graphics) != GpOk || !surface->graphics) {
        RenderSurface_Destroy(surface);
        return false;
    }

    GdipSetSmoothingMode(surface->graphics, GpSmoothingModeAntiAlias);
    GdipSetPixelOffsetMode(surface->graphics, GpPixelOffsetModeDefault);
    GdipSetCompositingMode(surface->graphics, GpCompositingModeSourceOver);
    GdipSetCompositingQuality(surface->graphics, GpCompositingQualityHighQuality);
    GdipSetTextRenderingHint(surface->graphics, GpTextRenderingHintAntiAliasGridFit);

    return true;
}

void RenderSurface_Destroy(RenderSurface *surface) {
    if (!surface) return;
    if (surface->graphics) {
        GdipDeleteGraphics(surface->graphics);
        surface->graphics = NULL;
    }
    if (surface->gdipBitmap) {
        GdipDisposeImage((GpImage *)surface->gdipBitmap);
        surface->gdipBitmap = NULL;
    }
    if (surface->memDC) {
        if (surface->prevBitmap) {
            SelectObject(surface->memDC, surface->prevBitmap);
            surface->prevBitmap = NULL;
        }
        DeleteDC(surface->memDC);
        surface->memDC = NULL;
    }
    if (surface->dibBitmap) {
        DeleteObject(surface->dibBitmap);
        surface->dibBitmap = NULL;
    }
    surface->bits = NULL;
}

void RenderPopupToSurface(RenderSurface *surface, const AppccuteState *state) {
    if (!surface || !surface->graphics) return;
    GpGraphics *g = surface->graphics;

    GdipGraphicsClear(g, GDIP_ARGB(0, 0, 0, 0));

    /* 1. Card Outer Drop Shadow (18 layers) */
    drawMultiLayerShadow(
        g,
        APPCCUTE_CARD_X,
        APPCCUTE_CARD_Y,
        (REAL)APPCCUTE_CARD_W,
        (REAL)APPCCUTE_CARD_H,
        APPCCUTE_CARD_RADIUS,
        18,
        24.0f,
        10.0f,
        26.0f,
        0.85f,
        0.45f,
        1.0f,
        0.45f);

    /* 2. Main Dark Body */
    drawDarkBody(g, state);

    /* 3. Top Red Gradient Header */
    drawRedHeader(g);

    /* 4. Four Metallic Binding Rings & Grommets */
    drawBindingRings(g);

    /* 5. Subtle Top-Right Close ("X") Button */
    drawCloseButton(g, state);

    /* 6. Bottom Overlapping Yellow Pill Button */
    drawPillButton(g, state);

    GdipFlush(g, GpFlushIntentionSync);
}

bool RenderPopupFrame(RenderSurface *surface, const AppccuteState *state) {
    if (!surface || !state || !state->hwnd) return false;

    RenderPopupToSurface(surface, state);

    RECT winRect = {0};
    GetWindowRect(state->hwnd, &winRect);

    POINT ptDst = { winRect.left, winRect.top };
    SIZE sz = { surface->width, surface->height };
    POINT ptSrc = { 0, 0 };
    BLENDFUNCTION bf = { AC_SRC_OVER, 0, 255, AC_SRC_ALPHA };

    HDC screenDC = GetDC(NULL);
    BOOL ok = UpdateLayeredWindow(
        state->hwnd,
        screenDC,
        &ptDst,
        &sz,
        surface->memDC,
        &ptSrc,
        0,
        &bf,
        ULW_ALPHA);
    ReleaseDC(NULL, screenDC);

    return ok != FALSE;
}

static bool pointInRoundedRect(REAL px, REAL py, REAL x, REAL y, REAL w, REAL h, REAL r) {
    if (px < x || px > x + w || py < y || py > y + h) {
        return false;
    }
    REAL cx = x + w * 0.5f;
    REAL cy = y + h * 0.5f;
    REAL bx = w * 0.5f - r;
    REAL by = h * 0.5f - r;
    REAL dx = fabsf(px - cx) - bx;
    REAL dy = fabsf(py - cy) - by;
    if (dx <= 0.0f || dy <= 0.0f) {
        return true;
    }
    return (dx * dx + dy * dy) <= (r * r);
}

bool Appccute_HitTestCloseButton(REAL x, REAL y) {
    const REAL r = APPCCUTE_CLOSE_SIZE * 0.5f;
    const REAL cx = APPCCUTE_CLOSE_X + r;
    const REAL cy = APPCCUTE_CLOSE_Y + r;
    const REAL dx = x - cx;
    const REAL dy = y - cy;
    return (dx * dx + dy * dy) <= (r * r);
}

bool Appccute_HitTestPillButton(REAL x, REAL y, bool pressed) {
    const REAL py = APPCCUTE_PILL_Y + (pressed ? 1.5f : 0.0f);
    return pointInRoundedRect(x, y, APPCCUTE_PILL_X, py, APPCCUTE_PILL_W, APPCCUTE_PILL_H, APPCCUTE_PILL_RADIUS);
}

bool Appccute_HitTestHeaderBand(REAL x, REAL y) {
    if (y < APPCCUTE_HEADER_Y || y >= APPCCUTE_BODY_Y) {
        return false;
    }
    /* Rounded top corners (r = 22), square bottom corners */
    if (y >= APPCCUTE_HEADER_Y + APPCCUTE_CARD_RADIUS) {
        return x >= APPCCUTE_CARD_X && x <= APPCCUTE_CARD_RIGHT;
    }
    return pointInRoundedRect(
        x, y,
        APPCCUTE_CARD_X, APPCCUTE_HEADER_Y,
        (REAL)APPCCUTE_CARD_W, (REAL)APPCCUTE_HEADER_H + APPCCUTE_CARD_RADIUS,
        APPCCUTE_CARD_RADIUS);
}

AppccuteHitZone Appccute_HitTest(const AppccuteState *state, REAL x, REAL y, int *outContentId) {
    if (outContentId) *outContentId = -1;

    if (Appccute_HitTestCloseButton(x, y)) {
        return APPCCUTE_HIT_CLOSE;
    }
    if (Appccute_HitTestPillButton(x, y, state ? state->pillPressed : false)) {
        return APPCCUTE_HIT_PILL;
    }
    if (Appccute_HitTestHeaderBand(x, y)) {
        return APPCCUTE_HIT_HEADER;
    }
    if (state && state->hitTestContent) {
        GpRectF contentRect = {
            APPCCUTE_CONTENT_X,
            APPCCUTE_CONTENT_Y,
            APPCCUTE_CONTENT_W,
            APPCCUTE_CONTENT_H
        };
        if (x >= contentRect.X && x < contentRect.X + contentRect.Width &&
            y >= contentRect.Y && y < contentRect.Y + contentRect.Height) {
            int cid = state->hitTestContent(x, y, &contentRect, state);
            if (cid >= 0) {
                if (outContentId) *outContentId = cid;
                return APPCCUTE_HIT_CONTENT;
            }
        }
    }
    return APPCCUTE_HIT_NONE;
}
