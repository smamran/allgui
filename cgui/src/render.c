#include "render.h"
#include "calendar.h"
#include "resource.h"

#include <math.h>
#include <stddef.h>
#include <stdlib.h>
#include <string.h>
#include <wchar.h>

#define CGUI_PILL_SPRITE_PAD_X  16.0f
#define CGUI_PILL_SPRITE_PAD_Y  8.0f
#define CGUI_PILL_SPRITE_W      220
#define CGUI_PILL_SPRITE_H      76
#define CGUI_GLOW_SPRITE_SIZE   128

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

static ARGB withAlpha(ARGB color, BYTE alpha) {
    return ((ARGB)alpha << 24) | (color & 0x00FFFFFFu);
}

static GpBitmap *createOwnedPargbBitmap(int w, int h, GpGraphics **outGraphics) {
    GpBitmap *bmp = NULL;
    if (GdipCreateBitmapFromScan0(w, h, 0, PixelFormat32bppPARGB, NULL, &bmp) != GpOk || !bmp) {
        return NULL;
    }
    GdipBitmapSetResolution(bmp, 96.0f, 96.0f);
    if (outGraphics) {
        GpGraphics *g = NULL;
        if (GdipGetImageGraphicsContext((GpImage *)bmp, &g) != GpOk || !g) {
            GdipDisposeImage((GpImage *)bmp);
            return NULL;
        }
        GdipGraphicsClear(g, GDIP_ARGB(0, 0, 0, 0));
        GdipSetSmoothingMode(g, GpSmoothingModeAntiAlias);
        GdipSetPixelOffsetMode(g, GpPixelOffsetModeDefault);
        GdipSetCompositingMode(g, GpCompositingModeSourceOver);
        GdipSetCompositingQuality(g, GpCompositingQualityHighSpeed);
        *outGraphics = g;
    }
    return bmp;
}

static void drawWatermarkLogoCached(GpGraphics *g, const CguiRenderCache *cache) {
    if (!cache || !cache->bakedWatermark) return;
    GdipDrawImageRect(
        g,
        (GpImage *)cache->bakedWatermark,
        cache->watermarkX,
        cache->watermarkY,
        cache->watermarkW,
        cache->watermarkH);
}

static unsigned int hashUint(unsigned int x) {
    x ^= x >> 16;
    x *= 0x7FEB352Du;
    x ^= x >> 15;
    x *= 0x846CA68Bu;
    x ^= x >> 16;
    return x;
}

static REAL hashFloat01(unsigned int seed, unsigned int idx, unsigned int salt) {
    unsigned int h = hashUint(seed * 747796405u + idx * 2891336453u + salt * 1013904223u);
    return (REAL)(h & 0x00FFFFFFu) / (REAL)0x01000000u;
}

static void drawFourPointStar(
    GpGraphics *g,
    CguiRenderCache *cache,
    REAL cx,
    REAL cy,
    REAL outerR,
    REAL rotRad,
    ARGB color)
{
    if (outerR <= 0.4f || !cache || !cache->reusablePath || !cache->dynBrush) return;
    REAL innerR = outerR * 0.24f;
    GpPath *starPath = cache->reusablePath;
    GdipResetPath(starPath);

    REAL ptsX[8];
    REAL ptsY[8];
    const REAL piOver4 = 0.78539816339f;
    for (int i = 0; i < 8; ++i) {
        REAL a = rotRad + (REAL)i * piOver4;
        REAL r = (i % 2 == 0) ? outerR : innerR;
        ptsX[i] = cx + cosf(a) * r;
        ptsY[i] = cy + sinf(a) * r;
    }
    for (int i = 0; i < 7; ++i) {
        GdipAddPathLine(starPath, ptsX[i], ptsY[i], ptsX[i + 1], ptsY[i + 1]);
    }
    GdipClosePathFigure(starPath);

    GdipSetSolidFillColor(cache->dynBrush, color);
    GdipFillPath(g, (GpBrush *)cache->dynBrush, starPath);
}

static void drawGlitterGlow(GpGraphics *g, CguiRenderCache *cache, REAL cx, REAL cy, REAL t) {
    if (!cache || !cache->glitterGlowSprite || !cache->alphaAttrs) return;
    REAL fade = powf(clampf(1.0f - t, 0.0f, 1.0f), 1.45f);
    if (fade <= 0.01f) return;

    REAL easeOut = 1.0f - powf(1.0f - t, 2.2f);
    REAL pulse = 0.86f + 0.14f * sinf(t * 16.0f);
    REAL radius = (34.0f + 22.0f * easeOut) * pulse;
    REAL alphaScale = (120.0f / 255.0f) * fade * pulse;

    GpColorMatrix cm = { {
        { 1.0f, 0.0f, 0.0f, 0.0f, 0.0f },
        { 0.0f, 1.0f, 0.0f, 0.0f, 0.0f },
        { 0.0f, 0.0f, 1.0f, 0.0f, 0.0f },
        { 0.0f, 0.0f, 0.0f, alphaScale, 0.0f },
        { 0.0f, 0.0f, 0.0f, 0.0f, 1.0f }
    } };
    GdipSetImageAttributesColorMatrix(
        cache->alphaAttrs, GpColorAdjustTypeBitmap, TRUE, &cm, NULL, GpColorMatrixFlagsDefault);
    GdipDrawImageRectRect(
        g,
        (GpImage *)cache->glitterGlowSprite,
        cx - radius,
        cy - radius,
        radius * 2.0f,
        radius * 2.0f,
        0.0f,
        0.0f,
        (REAL)CGUI_GLOW_SPRITE_SIZE,
        (REAL)CGUI_GLOW_SPRITE_SIZE,
        GpUnitPixel,
        cache->alphaAttrs,
        NULL,
        NULL);
}

static void drawGlitterShimmerSweep(GpGraphics *g, GpPath *pillPath, REAL px, REAL py, REAL pw, REAL ph, REAL t) {
    if (!pillPath || t > 0.65f) return;
    REAL u = clampf(t / 0.65f, 0.0f, 1.0f);
    REAL fade = sinf(u * 3.14159265f);
    BYTE peakAlpha = (BYTE)lroundf(135.0f * fade);
    if (peakAlpha == 0) return;

    REAL sweepX = px - 24.0f + (pw + 48.0f) * u;
    GpPointF p1 = { sweepX - 18.0f, py };
    GpPointF p2 = { sweepX + 18.0f, py + ph * 0.65f };
    const ARGB colors[3] = {
        GDIP_ARGB(0, 0xFF, 0xE2, 0x4D),
        GDIP_ARGB(peakAlpha, 0xFF, 0xF8, 0xDC),
        GDIP_ARGB(0, 0xFF, 0xC1, 0x07)
    };
    const REAL pos[3] = { 0.0f, 0.5f, 1.0f };
    GpLineGradient *sweep = createGradientBrush(p1, p2, colors, pos, 3);
    if (sweep) {
        GdipSetClipPath(g, pillPath, GpCombineModeReplace);
        GdipFillPath(g, (GpBrush *)sweep, pillPath);
        GdipResetClip(g);
        GdipDeleteBrush((GpBrush *)sweep);
    }
}

static void drawGlitterSparkles(
    GpGraphics *g,
    CguiRenderCache *cache,
    REAL cx,
    REAL cy,
    REAL t,
    unsigned int seed)
{
    static const ARGB kPalette[3] = {
        GDIP_ARGB(255, 0xFF, 0xF8, 0xDC), /* #FFF8DC */
        GDIP_ARGB(255, 0xFF, 0xE2, 0x4D), /* #FFE24D */
        GDIP_ARGB(255, 0xFF, 0xC1, 0x07)  /* #FFC107 */
    };

    if (!cache || !cache->dynBrush) return;
    const REAL twoPi = 6.283185307f;
    const int starCount = 20;
    const int dustCount = 14;
    REAL globalFade = (t < 0.08f) ? (t / 0.08f) : powf(clampf(1.0f - (t - 0.08f) / 0.92f, 0.0f, 1.0f), 1.35f);
    if (globalFade <= 0.01f) return;

    REAL easeOut = 1.0f - powf(1.0f - t, 2.3f);

    for (int i = 0; i < starCount; ++i) {
        REAL r0 = hashFloat01(seed, (unsigned int)i, 1u);
        REAL r1 = hashFloat01(seed, (unsigned int)i, 2u);
        REAL r2 = hashFloat01(seed, (unsigned int)i, 3u);
        REAL r3 = hashFloat01(seed, (unsigned int)i, 4u);
        REAL r4 = hashFloat01(seed, (unsigned int)i, 5u);

        REAL angle = ((REAL)i / (REAL)starCount) * twoPi + (r0 - 0.5f) * 0.45f;
        REAL startR = 6.0f + r1 * 12.0f;
        REAL endR = 24.0f + r2 * 30.0f;
        REAL dist = startR + (endR - startR) * easeOut;

        REAL sx = cx + cosf(angle) * dist;
        REAL sy = cy + sinf(angle) * dist - 7.0f * t;

        REAL twinkle = 0.35f + 0.65f * fabsf(sinf(t * (10.0f + r3 * 12.0f) + r4 * twoPi));
        REAL starR = (3.4f + r2 * 5.6f) * (0.55f + 0.45f * twinkle) * (0.4f + 0.6f * globalFade);
        BYTE alpha = (BYTE)lroundf(245.0f * globalFade * twinkle);
        if (alpha < 4) continue;

        ARGB baseColor = kPalette[(i + (int)(r0 * 3.0f)) % 3];
        REAL rot = r4 * 1.57f + (r1 - 0.5f) * 1.8f * t;
        drawFourPointStar(g, cache, sx, sy, starR, rot, withAlpha(baseColor, alpha));

        if (starR > 5.0f) {
            BYTE coreA = (BYTE)lroundf((REAL)alpha * 0.85f);
            REAL cr = starR * 0.22f;
            GdipSetSolidFillColor(cache->dynBrush, GDIP_ARGB(coreA, 0xFF, 0xF8, 0xDC));
            GdipFillEllipse(g, (GpBrush *)cache->dynBrush, sx - cr, sy - cr, cr * 2.0f, cr * 2.0f);
        }
    }

    for (int i = 0; i < dustCount; ++i) {
        REAL r0 = hashFloat01(seed, (unsigned int)(i + 100), 1u);
        REAL r1 = hashFloat01(seed, (unsigned int)(i + 100), 2u);
        REAL r2 = hashFloat01(seed, (unsigned int)(i + 100), 3u);
        REAL r3 = hashFloat01(seed, (unsigned int)(i + 100), 4u);

        REAL angle = r0 * twoPi;
        REAL dist = (8.0f + r1 * 10.0f) + (18.0f + r2 * 28.0f) * easeOut;
        REAL dx = cx + cosf(angle) * dist;
        REAL dy = cy + sinf(angle) * dist - 9.0f * t;

        REAL twinkle = 0.25f + 0.75f * fabsf(sinf(t * (14.0f + r3 * 14.0f) + r0 * twoPi));
        BYTE alpha = (BYTE)lroundf(210.0f * globalFade * twinkle);
        if (alpha < 4) continue;

        REAL dotR = 1.1f + r2 * 1.4f;
        GdipSetSolidFillColor(cache->dynBrush, withAlpha(kPalette[i % 3], alpha));
        GdipFillEllipse(g, (GpBrush *)cache->dynBrush, dx - dotR, dy - dotR, dotR * 2.0f, dotR * 2.0f);
    }
}

static void drawStaticWeekdayHeader(GpGraphics *g, const CguiRenderCache *cache) {
    if (cache && cache->weekdayFont && cache->fmtCenter && cache->sunBrush && cache->dynBrush) {
        GdipSetSolidFillColor(cache->dynBrush, GDIP_ARGB(255, 0x98, 0xA0, 0xB3));
        for (int col = 0; col < CGUI_CAL_COLS; ++col) {
            GpRectF rect = {
                CGUI_CAL_X + (REAL)col * CGUI_CAL_COL_W,
                CGUI_WEEKDAY_Y,
                CGUI_CAL_COL_W,
                CGUI_WEEKDAY_H
            };
            GpBrush *brush = (col == 0) ? (GpBrush *)cache->sunBrush : (GpBrush *)cache->dynBrush;
            GdipDrawString(g, CguiCalendar_WeekdayNameUpper(col), -1, cache->weekdayFont, &rect, cache->fmtCenter, brush);
        }
    }
    if (cache && cache->dynPen) {
        GdipSetPenColor(cache->dynPen, GDIP_ARGB(18, 255, 255, 255));
        GdipSetPenWidth(cache->dynPen, 1.0f);
        GdipDrawLine(g, cache->dynPen, CGUI_CAL_X + 8.0f, CGUI_GRID_DIVIDER_Y, CGUI_CAL_X + CGUI_CAL_W - 8.0f, CGUI_GRID_DIVIDER_Y);
    }
}

static void drawCalendarBodyDynamic(GpGraphics *g, CguiRenderCache *cache, const CguiState *state) {
    if (!state || state->viewYear <= 0 || !cache) return;

    if (cache->bodyClipPath) {
        GdipSetClipPath(g, cache->bodyClipPath, GpCombineModeReplace);
    }

    /* Glitter progress [0..1] if active and viewing today's month */
    bool showGlitter = state->glitterActive &&
        state->viewYear == state->todayYear &&
        state->viewMonth == state->todayMonth;
    REAL glitterT = showGlitter
        ? clampf(state->glitterElapsedMs / CGUI_GLITTER_DURATION_MS, 0.0f, 1.0f)
        : 0.0f;
    REAL todayCx = 0.0f;
    REAL todayCy = 0.0f;
    bool hasTodayCenter = CguiCalendar_GetDayCenter(
        state->todayYear, state->todayMonth, state->todayDay, &todayCx, &todayCy);

    if (showGlitter && hasTodayCenter) {
        drawGlitterGlow(g, cache, todayCx, todayCy, glitterT);
    }

    /* Monthly Day Grid (6 rows x 7 columns) using cached fonts, brushes, and reusable path */
    {
        int firstWday = CguiCalendar_FirstWeekday(state->viewYear, state->viewMonth);
        int days = CguiCalendar_DaysInMonth(state->viewYear, state->viewMonth);
        GpPath *pillPath = cache->reusablePath;

        for (int row = 0; row < CGUI_CAL_ROWS; ++row) {
            for (int col = 0; col < CGUI_CAL_COLS; ++col) {
                int dayNum = row * CGUI_CAL_COLS + col - firstWday + 1;
                if (dayNum < 1 || dayNum > days) continue;

                GpRectF cell;
                CguiCalendar_GetCellRect(row, col, &cell);
                REAL px = cell.X + (cell.Width - CGUI_CELL_PILL_W) * 0.5f;
                REAL py = cell.Y + (cell.Height - CGUI_CELL_PILL_H) * 0.5f;

                bool isToday = (state->viewYear == state->todayYear &&
                                state->viewMonth == state->todayMonth &&
                                dayNum == state->todayDay);
                bool isSelected = (state->viewYear == state->selectedYear &&
                                   state->viewMonth == state->selectedMonth &&
                                   dayNum == state->selectedDay);
                bool isHovered = (state->hoveredDay == dayNum);
                bool isPressed = (state->pressedDay == dayNum);

                if (isPressed) {
                    py += 0.8f;
                }

                if (pillPath && (isToday || isSelected || isHovered || isPressed)) {
                    REAL d = CGUI_CELL_PILL_R * 2.0f;
                    GdipResetPath(pillPath);
                    GdipAddPathArc(pillPath, px, py, d, d, 180.0f, 90.0f);
                    GdipAddPathArc(pillPath, px + CGUI_CELL_PILL_W - d, py, d, d, 270.0f, 90.0f);
                    GdipAddPathArc(pillPath, px + CGUI_CELL_PILL_W - d, py + CGUI_CELL_PILL_H - d, d, d, 0.0f, 90.0f);
                    GdipAddPathArc(pillPath, px, py + CGUI_CELL_PILL_H - d, d, d, 90.0f, 90.0f);
                    GdipClosePathFigure(pillPath);

                    if (isToday) {
                        REAL boost = showGlitter ? powf(1.0f - glitterT, 1.3f) : 0.0f;
                        BYTE fillAlpha = (BYTE)lroundf(
                            (state->todayFocused ? 54.0f : (isHovered ? 48.0f : 34.0f)) + 52.0f * boost);
                        if (cache->dynBrush) {
                            GdipSetSolidFillColor(cache->dynBrush, GDIP_ARGB(fillAlpha, 0xFF, 0xC1, 0x07));
                            GdipFillPath(g, (GpBrush *)cache->dynBrush, pillPath);
                        }
                        if (showGlitter) {
                            drawGlitterShimmerSweep(g, pillPath, px, py, CGUI_CELL_PILL_W, CGUI_CELL_PILL_H, glitterT);
                            if (cache->bodyClipPath) {
                                GdipSetClipPath(g, cache->bodyClipPath, GpCombineModeReplace);
                            }
                        }
                        if (cache->dynPen) {
                            ARGB ringColor = lerpArgb(
                                GDIP_ARGB(state->todayFocused ? 245 : 210, 0xFF, 0xC1, 0x07),
                                GDIP_ARGB(255, 0xFF, 0xF8, 0xDC),
                                boost * 0.65f);
                            REAL ringWidth = state->todayFocused ? (1.85f + 0.55f * boost) : 1.55f;
                            GdipSetPenColor(cache->dynPen, ringColor);
                            GdipSetPenWidth(cache->dynPen, ringWidth);
                            GdipDrawPath(g, cache->dynPen, pillPath);
                        }
                    } else if (isSelected) {
                        BYTE fillA = isHovered ? 38 : 28;
                        if (cache->dynBrush) {
                            GdipSetSolidFillColor(cache->dynBrush, GDIP_ARGB(fillA, 255, 255, 255));
                            GdipFillPath(g, (GpBrush *)cache->dynBrush, pillPath);
                        }
                        if (cache->dynPen) {
                            GdipSetPenColor(cache->dynPen, GDIP_ARGB(110, 255, 255, 255));
                            GdipSetPenWidth(cache->dynPen, 1.25f);
                            GdipDrawPath(g, cache->dynPen, pillPath);
                        }
                    } else {
                        BYTE fillA = isPressed ? 34 : 20;
                        BYTE borderA = isPressed ? 60 : 38;
                        if (cache->dynBrush) {
                            GdipSetSolidFillColor(cache->dynBrush, GDIP_ARGB(fillA, 255, 255, 255));
                            GdipFillPath(g, (GpBrush *)cache->dynBrush, pillPath);
                        }
                        if (cache->dynPen) {
                            GdipSetPenColor(cache->dynPen, GDIP_ARGB(borderA, 255, 255, 255));
                            GdipSetPenWidth(cache->dynPen, 1.0f);
                            GdipDrawPath(g, cache->dynPen, pillPath);
                        }
                    }
                }

                WCHAR numBuf[8];
                swprintf(numBuf, sizeof(numBuf) / sizeof(numBuf[0]), L"%d", dayNum);

                GpRectF textRect = { cell.X, isPressed ? (cell.Y + 0.8f) : cell.Y, cell.Width, cell.Height };
                GpFont *useFont = (isToday && cache->dayBoldFont) ? cache->dayBoldFont : cache->dayRegFont;
                if (useFont && cache->fmtCenter) {
                    if (isToday && cache->dynBrush) {
                        REAL boost = showGlitter ? powf(1.0f - glitterT, 1.3f) : 0.0f;
                        ARGB tCol = lerpArgb(
                            GDIP_ARGB(255, 0xFF, 0xE2, 0x4D),
                            GDIP_ARGB(255, 0xFF, 0xF8, 0xDC),
                            boost * 0.75f);
                        GdipSetSolidFillColor(cache->dynBrush, tCol);
                        GdipDrawString(g, numBuf, -1, useFont, &textRect, cache->fmtCenter, (GpBrush *)cache->dynBrush);
                    } else {
                        GpBrush *txtBrush = (col == 0) ? (GpBrush *)cache->sunBrush : (GpBrush *)cache->dayRegBrush;
                        if (txtBrush) {
                            GdipDrawString(g, numBuf, -1, useFont, &textRect, cache->fmtCenter, txtBrush);
                        }
                    }
                }
            }
        }
    }

    /* Twinkling golden glitter sparkles & dust motes on top of day cells */
    if (showGlitter && hasTodayCenter) {
        drawGlitterSparkles(g, cache, todayCx, todayCy, glitterT, state->glitterSeed);
    }

    if (cache->bodyClipPath) {
        GdipResetClip(g);
    }
}

static void drawDarkBodyStatic(GpGraphics *g, const CguiRenderCache *cache) {
    const REAL x = CGUI_CARD_X;
    const REAL y = CGUI_BODY_Y;
    const REAL w = (REAL)CGUI_CARD_W;
    const REAL h = (REAL)CGUI_BODY_H;

    /* Extend 1px under the header seam so row y=124 has 100% opaque coverage */
    GpPath *bodyPath = createBottomRoundRectPath(x, y - 1.0f, w, h + 1.0f, CGUI_CARD_RADIUS);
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
        GpPath *borderPath = createBodyInnerBorderPath(x, y, w, h, CGUI_CARD_RADIUS);
        GpPen *borderPen = NULL;
        if (borderPath && GdipCreatePen1(GDIP_ARGB(20, 255, 255, 255), 1.0f, GpUnitPixel, &borderPen) == GpOk && borderPen) {
            GdipSetPenLineJoin(borderPen, GpLineJoinRound);
            GdipDrawPath(g, borderPen, borderPath);
        }
        if (borderPen) GdipDeletePen(borderPen);
        if (borderPath) GdipDeletePath(borderPath);
    }

    if (bodyPath) {
        GdipSetClipPath(g, bodyPath, GpCombineModeReplace);
        drawWatermarkLogoCached(g, cache);
        drawStaticWeekdayHeader(g, cache);
        GdipResetClip(g);
        GdipDeletePath(bodyPath);
    }
}

static void drawNavArrowButton(
    GpGraphics *g,
    CguiRenderCache *cache,
    REAL x,
    REAL y,
    REAL sz,
    bool isNext,
    bool hovered,
    bool pressed)
{
    if (cache && cache->dynBrush) {
        if (pressed) {
            GdipSetSolidFillColor(cache->dynBrush, GDIP_ARGB(95, 0, 0, 0));
            GdipFillEllipse(g, (GpBrush *)cache->dynBrush, x, y, sz, sz);
        } else if (hovered) {
            GdipSetSolidFillColor(cache->dynBrush, GDIP_ARGB(55, 0, 0, 0));
            GdipFillEllipse(g, (GpBrush *)cache->dynBrush, x, y, sz, sz);
            if (cache->dynPen) {
                GdipSetPenColor(cache->dynPen, GDIP_ARGB(55, 255, 255, 255));
                GdipSetPenWidth(cache->dynPen, 1.0f);
                GdipDrawEllipse(g, cache->dynPen, x + 0.5f, y + 0.5f, sz - 1.0f, sz - 1.0f);
            }
        } else {
            GdipSetSolidFillColor(cache->dynBrush, GDIP_ARGB(24, 0, 0, 0));
            GdipFillEllipse(g, (GpBrush *)cache->dynBrush, x, y, sz, sz);
            if (cache->dynPen) {
                GdipSetPenColor(cache->dynPen, GDIP_ARGB(22, 255, 255, 255));
                GdipSetPenWidth(cache->dynPen, 1.0f);
                GdipDrawEllipse(g, cache->dynPen, x + 0.5f, y + 0.5f, sz - 1.0f, sz - 1.0f);
            }
        }
    }

    const REAL cx = x + sz * 0.5f;
    const REAL cy = y + sz * 0.5f + (pressed ? 0.5f : 0.0f);
    const REAL dir = isNext ? 1.0f : -1.0f;
    const BYTE alpha = pressed ? 245 : (hovered ? 255 : 220);

    if (cache && cache->reusablePath && cache->dynPen) {
        GpPath *chev = cache->reusablePath;
        GdipResetPath(chev);
        GdipAddPathLine(chev, cx - 2.2f * dir, cy - 4.8f, cx + 2.6f * dir, cy);
        GdipAddPathLine(chev, cx + 2.6f * dir, cy, cx - 2.2f * dir, cy + 4.8f);
        GdipSetPenColor(cache->dynPen, GDIP_ARGB(alpha, 255, 255, 255));
        GdipSetPenWidth(cache->dynPen, 1.95f);
        GdipSetPenStartCap(cache->dynPen, GpLineCapRound);
        GdipSetPenEndCap(cache->dynPen, GpLineCapRound);
        GdipSetPenLineJoin(cache->dynPen, GpLineJoinRound);
        GdipDrawPath(g, cache->dynPen, chev);
        GdipSetPenStartCap(cache->dynPen, GpLineCapFlat);
        GdipSetPenEndCap(cache->dynPen, GpLineCapFlat);
        GdipSetPenLineJoin(cache->dynPen, GpLineJoinMiter);
    }
}

static void drawRedHeaderStatic(GpGraphics *g) {
    const REAL x = CGUI_CARD_X;
    const REAL y = CGUI_HEADER_Y;
    const REAL w = (REAL)CGUI_CARD_W;
    const REAL h = (REAL)CGUI_HEADER_H;

    GpPath *headerPath = createTopRoundRectPath(x, y, w, h, CGUI_CARD_RADIUS);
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
        GpPath *glossPath = createHeaderTopGlossPath(x, y, w, CGUI_CARD_RADIUS);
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

static void drawRedHeaderDynamic(GpGraphics *g, CguiRenderCache *cache, const CguiState *state) {
    if (!cache || !state || state->viewYear <= 0) return;

    drawNavArrowButton(
        g, cache, CGUI_PREV_BTN_X, CGUI_NAV_BTN_Y, CGUI_NAV_BTN_SIZE,
        false, state->prevHovered, state->prevPressed);
    drawNavArrowButton(
        g, cache, CGUI_NEXT_BTN_X, CGUI_NAV_BTN_Y, CGUI_NAV_BTN_SIZE,
        true, state->nextHovered, state->nextPressed);

    /* Month label */
    if (cache->monthFont && cache->fmtCenter && cache->whiteBrush) {
        const WCHAR *mName = CguiCalendar_MonthNameUpper(state->viewMonth);
        if (cache->headerShadowBrush) {
            GpRectF sRect = { CGUI_MONTH_X, CGUI_MONTH_Y + 1.0f, CGUI_MONTH_W, CGUI_MONTH_H };
            GdipDrawString(g, mName, -1, cache->monthFont, &sRect, cache->fmtCenter, (GpBrush *)cache->headerShadowBrush);
        }
        GpRectF mRect = { CGUI_MONTH_X, CGUI_MONTH_Y, CGUI_MONTH_W, CGUI_MONTH_H };
        GdipDrawString(g, mName, -1, cache->monthFont, &mRect, cache->fmtCenter, (GpBrush *)cache->whiteBrush);
    }

    /* Year label (right-aligned <= x=404, left of close button) */
    if (cache->yearFont && cache->fmtFarCenter && cache->whiteBrush) {
        WCHAR yearBuf[16];
        swprintf(yearBuf, sizeof(yearBuf) / sizeof(yearBuf[0]), L"%04d", state->viewYear);
        if (cache->headerShadowBrush) {
            GpRectF sRect = { CGUI_YEAR_X, CGUI_YEAR_Y + 1.0f, CGUI_YEAR_W, CGUI_YEAR_H };
            GdipDrawString(g, yearBuf, -1, cache->yearFont, &sRect, cache->fmtFarCenter, (GpBrush *)cache->headerShadowBrush);
        }
        GpRectF yRect = { CGUI_YEAR_X, CGUI_YEAR_Y, CGUI_YEAR_W, CGUI_YEAR_H };
        GdipDrawString(g, yearBuf, -1, cache->yearFont, &yRect, cache->fmtFarCenter, (GpBrush *)cache->whiteBrush);
    }
}

static void drawSingleBindingRing(GpGraphics *g, REAL cx) {
    const REAL ringTop = CGUI_CARD_Y - CGUI_RING_PROTRUDE_TOP; /* 20.0 */
    const REAL grommetY = CGUI_CARD_Y + CGUI_RING_PENETRATE;   /* 65.0 */
    const REAL ringBottom = grommetY + 2.5f;                   /* 67.5 */
    const REAL ringW = CGUI_RING_WIDTH;                        /* 13.0 */
    const REAL ringLeft = cx - ringW * 0.5f;
    const REAL ringRadius = ringW * 0.5f;                      /* 6.5 */
    const REAL ringH = ringBottom - ringTop;                   /* 47.5 */

    /* 1. Cast shadow onto header: rounded capsule (cx - 8.5, cardTop + 1.0, 18.0, 24.0) */
    {
        GpPath *shadowPath = createRoundRectPath(cx - 8.5f, CGUI_CARD_Y + 1.0f, 18.0f, 24.0f, 9.0f);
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
        const REAL rHole = CGUI_GROMMET_RADIUS;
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
    const REAL span = (REAL)CGUI_CARD_W - 2.0f * CGUI_RING_INSET; /* 280.0 */
    for (int i = 0; i < CGUI_RING_COUNT; ++i) {
        REAL cx = CGUI_CARD_X + CGUI_RING_INSET + span * ((REAL)i / (REAL)(CGUI_RING_COUNT - 1));
        drawSingleBindingRing(g, cx);
    }
}

static void drawCloseButton(GpGraphics *g, CguiRenderCache *cache, const CguiState *state) {
    if (!cache) return;
    const REAL x = CGUI_CLOSE_X;
    const REAL y = CGUI_CLOSE_Y;
    const REAL sz = CGUI_CLOSE_SIZE;
    const bool hovered = state && state->closeHovered;
    const bool pressed = state && state->closePressed;

    if (pressed) {
        if (cache->dynBrush) {
            GdipSetSolidFillColor(cache->dynBrush, GDIP_ARGB(95, 0, 0, 0));
            GdipFillEllipse(g, (GpBrush *)cache->dynBrush, x, y, sz, sz);
        }
    } else if (hovered) {
        if (cache->dynBrush) {
            GdipSetSolidFillColor(cache->dynBrush, GDIP_ARGB(55, 0, 0, 0));
            GdipFillEllipse(g, (GpBrush *)cache->dynBrush, x, y, sz, sz);
        }
        if (cache->dynPen) {
            GdipSetPenColor(cache->dynPen, GDIP_ARGB(45, 255, 255, 255));
            GdipSetPenWidth(cache->dynPen, 1.0f);
            GdipDrawEllipse(g, cache->dynPen, x + 0.5f, y + 0.5f, sz - 1.0f, sz - 1.0f);
        }
    }

    /* Vector "X": 9px inset, 1.85px round-cap stroke */
    if (cache->dynPen) {
        const BYTE alpha = pressed ? 245 : (hovered ? 235 : 170);
        const REAL yOff = pressed ? 0.5f : 0.0f;
        const REAL x0 = x + 9.0f;
        const REAL y0 = y + 9.0f + yOff;
        const REAL x1 = x + sz - 9.0f;
        const REAL y1 = y + sz - 9.0f + yOff;

        GdipSetPenColor(cache->dynPen, GDIP_ARGB(alpha, 255, 255, 255));
        GdipSetPenWidth(cache->dynPen, 1.85f);
        GdipSetPenStartCap(cache->dynPen, GpLineCapRound);
        GdipSetPenEndCap(cache->dynPen, GpLineCapRound);
        GdipDrawLine(g, cache->dynPen, x0, y0, x1, y1);
        GdipDrawLine(g, cache->dynPen, x1, y0, x0, y1);
        GdipSetPenStartCap(cache->dynPen, GpLineCapFlat);
        GdipSetPenEndCap(cache->dynPen, GpLineCapFlat);
    }
}

static void resetPathAsRoundRect(GpPath *path, REAL x, REAL y, REAL w, REAL h, REAL r) {
    if (!path) return;
    GdipResetPath(path);
    REAL d = r * 2.0f;
    GdipAddPathArc(path, x, y, d, d, 180.0f, 90.0f);
    GdipAddPathArc(path, x + w - d, y, d, d, 270.0f, 90.0f);
    GdipAddPathArc(path, x + w - d, y + h - d, d, d, 0.0f, 90.0f);
    GdipAddPathArc(path, x, y + h - d, d, d, 90.0f, 90.0f);
    GdipClosePathFigure(path);
}

static void drawPillButton(GpGraphics *g, CguiRenderCache *cache, const CguiState *state) {
    if (!cache || !cache->reusablePath) return;
    const bool pressed = state && state->pillPressed;
    const REAL hoverT = state ? clampf(state->pillHoverAnim, 0.0f, 1.0f) : 0.0f;

    const REAL px = CGUI_PILL_X;
    const REAL py = CGUI_PILL_Y + (pressed ? 1.5f : 0.0f);
    const REAL pw = CGUI_PILL_W;
    const REAL ph = CGUI_PILL_H;
    const REAL pr = CGUI_PILL_RADIUS;

    /* 1. Pre-baked drop shadow sprite underneath */
    GpBitmap *shadowBmp = pressed ? cache->pillShadowPressed : cache->pillShadowNormal;
    if (shadowBmp) {
        GdipDrawImageRect(
            g,
            (GpImage *)shadowBmp,
            px - CGUI_PILL_SPRITE_PAD_X,
            py - CGUI_PILL_SPRITE_PAD_Y,
            (REAL)CGUI_PILL_SPRITE_W,
            (REAL)CGUI_PILL_SPRITE_H);
    }

    /* 2. Pill body vertical gradient fill */
    GpPath *pillPath = cache->reusablePath;
    resetPathAsRoundRect(pillPath, px, py, pw, ph, pr);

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

    /* 3. Outer border: 1.0px RGBA(130, 78, 0, 110) before reusing pillPath for rim */
    if (cache->dynPen) {
        GdipSetPenColor(cache->dynPen, GDIP_ARGB(110, 130, 78, 0));
        GdipSetPenWidth(cache->dynPen, 1.0f);
        GdipDrawPath(g, cache->dynPen, pillPath);
    }

    /* 4. Top inner specular rim (1px inset, 1.4px stroke): alpha 145 (80 pressed) fading to 0 at 0.45 */
    {
        resetPathAsRoundRect(pillPath, px + 1.0f, py + 1.0f, pw - 2.0f, ph - 2.0f, pr - 1.0f);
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
            GdipDrawPath(g, rimPen, pillPath);
        }
        if (rimPen) GdipDeletePen(rimPen);
        if (rimBrush) GdipDeleteBrush((GpBrush *)rimBrush);
    }

    /* 5. Centered label text: Segoe UI 11pt DemiBold (600), #1F1500 */
    {
        const WCHAR *label = (state && state->pillLabel[0] != L'\0') ? state->pillLabel : L"Today";
        if (cache->pillFont && cache->fmtCenter && cache->pillTextBrush) {
            GpRectF layout = { px, py - 0.5f, pw, ph };
            GdipDrawString(g, label, -1, cache->pillFont, &layout, cache->fmtCenter, (GpBrush *)cache->pillTextBrush);
        }
    }
}

static GpBitmap *buildPillShadowSprite(bool pressed) {
    GpGraphics *sg = NULL;
    GpBitmap *bmp = createOwnedPargbBitmap(CGUI_PILL_SPRITE_W, CGUI_PILL_SPRITE_H, &sg);
    if (!bmp || !sg) {
        if (sg) GdipDeleteGraphics(sg);
        if (bmp) GdipDisposeImage((GpImage *)bmp);
        return NULL;
    }

    if (pressed) {
        drawMultiLayerShadow(
            sg,
            CGUI_PILL_SPRITE_PAD_X, CGUI_PILL_SPRITE_PAD_Y,
            CGUI_PILL_W, CGUI_PILL_H, CGUI_PILL_RADIUS,
            8, 7.0f, 3.0f, 24.0f, 0.75f, 0.35f, 1.0f, 0.45f);
    } else {
        drawMultiLayerShadow(
            sg,
            CGUI_PILL_SPRITE_PAD_X, CGUI_PILL_SPRITE_PAD_Y,
            CGUI_PILL_W, CGUI_PILL_H, CGUI_PILL_RADIUS,
            13, 13.0f, 7.0f, 28.0f, 0.75f, 0.35f, 1.0f, 0.45f);
    }
    GdipFlush(sg, GpFlushIntentionSync);
    GdipDeleteGraphics(sg);
    return bmp;
}

static GpBitmap *buildGlitterGlowSprite(void) {
    GpGraphics *sg = NULL;
    GpBitmap *bmp = createOwnedPargbBitmap(CGUI_GLOW_SPRITE_SIZE, CGUI_GLOW_SPRITE_SIZE, &sg);
    if (!bmp || !sg) {
        if (sg) GdipDeleteGraphics(sg);
        if (bmp) GdipDisposeImage((GpImage *)bmp);
        return NULL;
    }

    const REAL size = (REAL)CGUI_GLOW_SPRITE_SIZE;
    GpPath *circle = NULL;
    if (GdipCreatePath(GpFillModeAlternate, &circle) == GpOk && circle) {
        GdipAddPathEllipse(circle, 0.0f, 0.0f, size, size);
        GpPathGradient *grad = NULL;
        if (GdipCreatePathGradientFromPath(circle, &grad) == GpOk && grad) {
            GpPointF center = { size * 0.5f, size * 0.5f };
            const ARGB colors[3] = {
                GDIP_ARGB(0, 255, 194, 14),
                GDIP_ARGB(140, 255, 214, 60),
                GDIP_ARGB(255, 255, 224, 96)
            };
            const REAL pos[3] = { 0.0f, 0.48f, 1.0f };
            GdipSetPathGradientCenterPoint(grad, &center);
            GdipSetPathGradientPresetBlend(grad, colors, pos, 3);
            GdipFillEllipse(sg, (GpBrush *)grad, 0.0f, 0.0f, size, size);
            GdipDeleteBrush((GpBrush *)grad);
        }
        GdipDeletePath(circle);
    }

    GdipFlush(sg, GpFlushIntentionSync);
    GdipDeleteGraphics(sg);
    return bmp;
}

static void bakeWatermarkBitmap(CguiRenderCache *cache, GpImage *logoBitmap) {
    if (!cache) return;
    if (cache->bakedWatermark) {
        GdipDisposeImage((GpImage *)cache->bakedWatermark);
        cache->bakedWatermark = NULL;
    }
    cache->cachedLogoPtr = (GpBitmap *)logoBitmap;
    if (!logoBitmap) return;

    UINT imgW = 0, imgH = 0;
    if (GdipGetImageWidth(logoBitmap, &imgW) != GpOk ||
        GdipGetImageHeight(logoBitmap, &imgH) != GpOk ||
        imgW == 0 || imgH == 0) {
        return;
    }

    const REAL minSide = (CGUI_CARD_W < CGUI_BODY_H) ? (REAL)CGUI_CARD_W : (REAL)CGUI_BODY_H;
    REAL targetSize = minSide * 0.48f;
    if (targetSize < 120.0f) targetSize = 120.0f;
    if (targetSize > 190.0f) targetSize = 190.0f;

    const REAL srcW = (REAL)imgW;
    const REAL srcH = (REAL)imgH;
    const REAL maxDim = (srcW > srcH) ? srcW : srcH;
    const REAL scale = targetSize / maxDim;
    const REAL dstW = srcW * scale;
    const REAL dstH = srcH * scale;
    const REAL dstX = CGUI_CARD_X + ((REAL)CGUI_CARD_W - dstW) * 0.5f;
    const REAL dstY = CGUI_BODY_Y + ((REAL)CGUI_BODY_H - dstH) * 0.5f + 8.0f;

    const int bmpW = (int)ceilf(dstW);
    const int bmpH = (int)ceilf(dstH);
    if (bmpW <= 0 || bmpH <= 0) return;

    GpGraphics *wg = NULL;
    GpBitmap *baked = createOwnedPargbBitmap(bmpW, bmpH, &wg);
    if (!baked || !wg) {
        if (wg) GdipDeleteGraphics(wg);
        if (baked) GdipDisposeImage((GpImage *)baked);
        return;
    }

    GdipSetInterpolationMode(wg, GpInterpolationModeHighQualityBicubic);
    GdipSetCompositingQuality(wg, GpCompositingQualityHighQuality);

    GpImageAttributes *attrs = NULL;
    if (GdipCreateImageAttributes(&attrs) == GpOk && attrs) {
        GpColorMatrix cm = { {
            { 1.0f, 0.0f, 0.0f, 0.0f, 0.0f },
            { 0.0f, 1.0f, 0.0f, 0.0f, 0.0f },
            { 0.0f, 0.0f, 1.0f, 0.0f, 0.0f },
            { 0.0f, 0.0f, 0.0f, 0.12f, 0.0f },
            { 0.0f, 0.0f, 0.0f, 0.0f, 1.0f }
        } };
        GdipSetImageAttributesColorMatrix(attrs, GpColorAdjustTypeBitmap, TRUE, &cm, NULL, GpColorMatrixFlagsDefault);
        GdipDrawImageRectRect(wg, logoBitmap, 0.0f, 0.0f, dstW, dstH, 0.0f, 0.0f, srcW, srcH, GpUnitPixel, attrs, NULL, NULL);
        GdipDisposeImageAttributes(attrs);
    }

    GdipFlush(wg, GpFlushIntentionSync);
    GdipDeleteGraphics(wg);

    cache->bakedWatermark = baked;
    cache->watermarkX = dstX;
    cache->watermarkY = dstY;
    cache->watermarkW = dstW;
    cache->watermarkH = dstH;
}

static void destroyRenderCache(CguiRenderCache *cache) {
    if (!cache) return;
    if (cache->staticBits) {
        free(cache->staticBits);
        cache->staticBits = NULL;
    }
    cache->staticByteSize = 0;
    cache->staticValid = false;
    cache->cachedLogoPtr = NULL;

    if (cache->bakedWatermark) { GdipDisposeImage((GpImage *)cache->bakedWatermark); cache->bakedWatermark = NULL; }
    if (cache->pillShadowNormal) { GdipDisposeImage((GpImage *)cache->pillShadowNormal); cache->pillShadowNormal = NULL; }
    if (cache->pillShadowPressed) { GdipDisposeImage((GpImage *)cache->pillShadowPressed); cache->pillShadowPressed = NULL; }
    if (cache->glitterGlowSprite) { GdipDisposeImage((GpImage *)cache->glitterGlowSprite); cache->glitterGlowSprite = NULL; }
    if (cache->alphaAttrs) { GdipDisposeImageAttributes(cache->alphaAttrs); cache->alphaAttrs = NULL; }

    if (cache->monthFont) { GdipDeleteFont(cache->monthFont); cache->monthFont = NULL; }
    if (cache->yearFont) { GdipDeleteFont(cache->yearFont); cache->yearFont = NULL; }
    if (cache->weekdayFont) { GdipDeleteFont(cache->weekdayFont); cache->weekdayFont = NULL; }
    if (cache->dayRegFont) { GdipDeleteFont(cache->dayRegFont); cache->dayRegFont = NULL; }
    if (cache->dayBoldFont) { GdipDeleteFont(cache->dayBoldFont); cache->dayBoldFont = NULL; }
    if (cache->pillFont) { GdipDeleteFont(cache->pillFont); cache->pillFont = NULL; }

    if (cache->segoeFamily) { GdipDeleteFontFamily(cache->segoeFamily); cache->segoeFamily = NULL; }
    if (cache->segoeSemiFamily) { GdipDeleteFontFamily(cache->segoeSemiFamily); cache->segoeSemiFamily = NULL; }

    if (cache->fmtCenter) { GdipDeleteStringFormat(cache->fmtCenter); cache->fmtCenter = NULL; }
    if (cache->fmtFarCenter) { GdipDeleteStringFormat(cache->fmtFarCenter); cache->fmtFarCenter = NULL; }

    if (cache->dynBrush) { GdipDeleteBrush((GpBrush *)cache->dynBrush); cache->dynBrush = NULL; }
    if (cache->whiteBrush) { GdipDeleteBrush((GpBrush *)cache->whiteBrush); cache->whiteBrush = NULL; }
    if (cache->headerShadowBrush) { GdipDeleteBrush((GpBrush *)cache->headerShadowBrush); cache->headerShadowBrush = NULL; }
    if (cache->dayRegBrush) { GdipDeleteBrush((GpBrush *)cache->dayRegBrush); cache->dayRegBrush = NULL; }
    if (cache->sunBrush) { GdipDeleteBrush((GpBrush *)cache->sunBrush); cache->sunBrush = NULL; }
    if (cache->pillTextBrush) { GdipDeleteBrush((GpBrush *)cache->pillTextBrush); cache->pillTextBrush = NULL; }

    if (cache->dynPen) { GdipDeletePen(cache->dynPen); cache->dynPen = NULL; }
    if (cache->bodyClipPath) { GdipDeletePath(cache->bodyClipPath); cache->bodyClipPath = NULL; }
    if (cache->reusablePath) { GdipDeletePath(cache->reusablePath); cache->reusablePath = NULL; }

    cache->initialized = false;
}

static bool initRenderCache(RenderSurface *surface) {
    if (!surface || surface->width <= 0 || surface->height <= 0) return false;
    CguiRenderCache *cache = &surface->cache;
    *cache = (CguiRenderCache){0};

    cache->staticByteSize = (size_t)surface->width * (size_t)surface->height * 4u;
    cache->staticBits = malloc(cache->staticByteSize);
    if (!cache->staticBits) {
        destroyRenderCache(cache);
        return false;
    }

    if (GdipCreateFontFamilyFromName(L"Segoe UI", NULL, &cache->segoeFamily) != GpOk || !cache->segoeFamily) {
        GdipCreateFontFamilyFromName(L"Arial", NULL, &cache->segoeFamily);
    }
    INT pillStyle = GpFontStyleRegular;
    if (GdipCreateFontFamilyFromName(L"Segoe UI Semibold", NULL, &cache->segoeSemiFamily) != GpOk || !cache->segoeSemiFamily) {
        if (GdipCreateFontFamilyFromName(L"Segoe UI", NULL, &cache->segoeSemiFamily) != GpOk || !cache->segoeSemiFamily) {
            GdipCreateFontFamilyFromName(L"Arial", NULL, &cache->segoeSemiFamily);
        }
        pillStyle = GpFontStyleBold;
    }

    if (cache->segoeFamily) {
        GdipCreateFont(cache->segoeFamily, 13.0f, GpFontStyleBold, GpUnitPoint, &cache->monthFont);
        GdipCreateFont(cache->segoeFamily, 18.5f, GpFontStyleBold, GpUnitPoint, &cache->yearFont);
        GdipCreateFont(cache->segoeFamily, 8.2f, GpFontStyleBold, GpUnitPoint, &cache->weekdayFont);
        GdipCreateFont(cache->segoeFamily, 10.8f, GpFontStyleRegular, GpUnitPoint, &cache->dayRegFont);
        GdipCreateFont(cache->segoeFamily, 10.8f, GpFontStyleBold, GpUnitPoint, &cache->dayBoldFont);
    }
    if (cache->segoeSemiFamily) {
        GdipCreateFont(cache->segoeSemiFamily, 11.0f, pillStyle, GpUnitPoint, &cache->pillFont);
    }

    if (GdipCreateStringFormat(0, 0, &cache->fmtCenter) == GpOk && cache->fmtCenter) {
        GdipSetStringFormatAlign(cache->fmtCenter, GpStringAlignmentCenter);
        GdipSetStringFormatLineAlign(cache->fmtCenter, GpStringAlignmentCenter);
        GdipSetStringFormatHotkeyPrefix(cache->fmtCenter, GpHotkeyPrefixNone);
        GdipSetStringFormatFlags(cache->fmtCenter, GpStringFormatFlagsNoWrap);
    }
    if (GdipCreateStringFormat(0, 0, &cache->fmtFarCenter) == GpOk && cache->fmtFarCenter) {
        GdipSetStringFormatAlign(cache->fmtFarCenter, GpStringAlignmentFar);
        GdipSetStringFormatLineAlign(cache->fmtFarCenter, GpStringAlignmentCenter);
        GdipSetStringFormatHotkeyPrefix(cache->fmtFarCenter, GpHotkeyPrefixNone);
        GdipSetStringFormatFlags(cache->fmtFarCenter, GpStringFormatFlagsNoWrap);
    }

    GdipCreateSolidFill(GDIP_ARGB(255, 255, 255, 255), &cache->dynBrush);
    GdipCreateSolidFill(GDIP_ARGB(255, 255, 255, 255), &cache->whiteBrush);
    GdipCreateSolidFill(GDIP_ARGB(72, 0, 0, 0), &cache->headerShadowBrush);
    GdipCreateSolidFill(GDIP_ARGB(255, 0xD4, 0xD6, 0xDC), &cache->dayRegBrush);
    GdipCreateSolidFill(GDIP_ARGB(255, 0xE5, 0x39, 0x35), &cache->sunBrush);
    GdipCreateSolidFill(GDIP_ARGB(255, 0x1F, 0x15, 0x00), &cache->pillTextBrush);

    GdipCreatePen1(GDIP_ARGB(255, 255, 255, 255), 1.0f, GpUnitPixel, &cache->dynPen);
    GdipCreatePath(GpFillModeAlternate, &cache->reusablePath);
    cache->bodyClipPath = createBottomRoundRectPath(
        CGUI_CARD_X, CGUI_BODY_Y, (REAL)CGUI_CARD_W, (REAL)CGUI_BODY_H, CGUI_CARD_RADIUS);

    cache->pillShadowNormal = buildPillShadowSprite(false);
    cache->pillShadowPressed = buildPillShadowSprite(true);
    cache->glitterGlowSprite = buildGlitterGlowSprite();
    GdipCreateImageAttributes(&cache->alphaAttrs);

    cache->initialized = true;
    return true;
}

static void ensureStaticCache(RenderSurface *surface, const CguiState *state) {
    if (!surface || !surface->graphics || !surface->bits) return;
    CguiRenderCache *cache = &surface->cache;
    if (!cache->initialized || !cache->staticBits) return;

    GpImage *logoImg = state ? (GpImage *)state->logoBitmap : NULL;
    if (cache->staticValid && cache->cachedLogoPtr == (GpBitmap *)logoImg) {
        return;
    }

    bakeWatermarkBitmap(cache, logoImg);

    GpGraphics *g = surface->graphics;
    GdipGraphicsClear(g, GDIP_ARGB(0, 0, 0, 0));

    /* 1. Card Outer Drop Shadow (18 layers) */
    drawMultiLayerShadow(
        g,
        CGUI_CARD_X,
        CGUI_CARD_Y,
        (REAL)CGUI_CARD_W,
        (REAL)CGUI_CARD_H,
        CGUI_CARD_RADIUS,
        18,
        24.0f,
        10.0f,
        26.0f,
        0.85f,
        0.45f,
        1.0f,
        0.45f);

    /* 2. Static Dark Body, Borders, Cached Watermark, Weekday Header */
    drawDarkBodyStatic(g, cache);

    /* 3. Static Red Gradient Header, Gloss, Divider */
    drawRedHeaderStatic(g);

    /* 4. Four Metallic Binding Rings & Grommets */
    drawBindingRings(g);

    GdipFlush(g, GpFlushIntentionSync);
    memcpy(cache->staticBits, surface->bits, cache->staticByteSize);
    cache->staticValid = true;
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
    GdipSetCompositingQuality(surface->graphics, GpCompositingQualityHighSpeed);
    GdipSetTextRenderingHint(surface->graphics, GpTextRenderingHintAntiAliasGridFit);

    if (!initRenderCache(surface)) {
        RenderSurface_Destroy(surface);
        return false;
    }

    return true;
}

void RenderSurface_Destroy(RenderSurface *surface) {
    if (!surface) return;
    destroyRenderCache(&surface->cache);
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

void RenderPopupToSurface(RenderSurface *surface, const CguiState *state) {
    if (!surface || !surface->graphics || !surface->bits) return;
    GpGraphics *g = surface->graphics;

    ensureStaticCache(surface, state);
    if (surface->cache.staticValid && surface->cache.staticBits) {
        memcpy(surface->bits, surface->cache.staticBits, surface->cache.staticByteSize);
    } else {
        GdipGraphicsClear(g, GDIP_ARGB(0, 0, 0, 0));
    }

    /* Dynamic body content (day grid + glitter) */
    if (state && state->paintContent) {
        GpPath *bodyPath = surface->cache.bodyClipPath;
        if (bodyPath) {
            GdipSetClipPath(g, bodyPath, GpCombineModeReplace);
            GpRectF bodyBounds = { CGUI_CARD_X, CGUI_BODY_Y, (REAL)CGUI_CARD_W, (REAL)CGUI_BODY_H };
            state->paintContent(g, &bodyBounds, state);
            GdipResetClip(g);
        }
    } else {
        drawCalendarBodyDynamic(g, &surface->cache, state);
    }

    /* Dynamic red header elements (arrows + month + year) */
    drawRedHeaderDynamic(g, &surface->cache, state);

    /* Close ("X") button */
    drawCloseButton(g, &surface->cache, state);

    /* Bottom overlapping yellow pill button */
    drawPillButton(g, &surface->cache, state);

    GdipFlush(g, GpFlushIntentionSync);
}

bool RenderPopupFrame(RenderSurface *surface, const CguiState *state) {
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

GpBitmap *Cgui_LoadPngResourceBitmap(HINSTANCE hInstance, UINT resourceId) {
    HRSRC hRes = FindResourceW(hInstance, MAKEINTRESOURCEW(resourceId), RT_RCDATA);
    if (!hRes) return NULL;

    DWORD resSize = SizeofResource(hInstance, hRes);
    if (resSize == 0) return NULL;

    HGLOBAL hMem = LoadResource(hInstance, hRes);
    if (!hMem) return NULL;

    const void *resData = LockResource(hMem);
    if (!resData) return NULL;

    HGLOBAL hBuf = GlobalAlloc(GMEM_MOVEABLE, resSize);
    if (!hBuf) return NULL;

    void *bufPtr = GlobalLock(hBuf);
    if (!bufPtr) {
        GlobalFree(hBuf);
        return NULL;
    }
    memcpy(bufPtr, resData, resSize);
    GlobalUnlock(hBuf);

    IStream *stream = NULL;
    if (FAILED(CreateStreamOnHGlobal(hBuf, TRUE, &stream)) || !stream) {
        GlobalFree(hBuf);
        return NULL;
    }

    GpBitmap *bitmap = NULL;
    if (GdipCreateBitmapFromStream(stream, &bitmap) != GpOk) {
        bitmap = NULL;
    }
    stream->lpVtbl->Release(stream);
    return bitmap;
}

static bool pointInCircle(REAL x, REAL y, REAL left, REAL top, REAL size) {
    const REAL r = size * 0.5f;
    const REAL cx = left + r;
    const REAL cy = top + r;
    const REAL dx = x - cx;
    const REAL dy = y - cy;
    return (dx * dx + dy * dy) <= (r * r);
}

bool Cgui_HitTestCloseButton(REAL x, REAL y) {
    return pointInCircle(x, y, CGUI_CLOSE_X, CGUI_CLOSE_Y, CGUI_CLOSE_SIZE);
}

bool Cgui_HitTestPrevButton(REAL x, REAL y) {
    return pointInCircle(x, y, CGUI_PREV_BTN_X, CGUI_NAV_BTN_Y, CGUI_NAV_BTN_SIZE);
}

bool Cgui_HitTestNextButton(REAL x, REAL y) {
    return pointInCircle(x, y, CGUI_NEXT_BTN_X, CGUI_NAV_BTN_Y, CGUI_NAV_BTN_SIZE);
}

bool Cgui_HitTestPillButton(REAL x, REAL y, bool pressed) {
    const REAL py = CGUI_PILL_Y + (pressed ? 1.5f : 0.0f);
    return pointInRoundedRect(x, y, CGUI_PILL_X, py, CGUI_PILL_W, CGUI_PILL_H, CGUI_PILL_RADIUS);
}

bool Cgui_HitTestHeaderBand(REAL x, REAL y) {
    if (y < CGUI_HEADER_Y || y >= CGUI_BODY_Y) {
        return false;
    }
    /* Rounded top corners (r = 22), square bottom corners */
    if (y >= CGUI_HEADER_Y + CGUI_CARD_RADIUS) {
        return x >= CGUI_CARD_X && x <= CGUI_CARD_RIGHT;
    }
    return pointInRoundedRect(
        x, y,
        CGUI_CARD_X, CGUI_HEADER_Y,
        (REAL)CGUI_CARD_W, (REAL)CGUI_HEADER_H + CGUI_CARD_RADIUS,
        CGUI_CARD_RADIUS);
}

CguiHitZone Cgui_HitTest(const CguiState *state, REAL x, REAL y, int *outContentId) {
    if (outContentId) *outContentId = -1;

    if (Cgui_HitTestCloseButton(x, y)) {
        return CGUI_HIT_CLOSE;
    }
    if (Cgui_HitTestPrevButton(x, y)) {
        return CGUI_HIT_PREV_MONTH;
    }
    if (Cgui_HitTestNextButton(x, y)) {
        return CGUI_HIT_NEXT_MONTH;
    }
    if (Cgui_HitTestPillButton(x, y, state ? state->pillPressed : false)) {
        return CGUI_HIT_PILL;
    }
    if (Cgui_HitTestHeaderBand(x, y)) {
        return CGUI_HIT_HEADER;
    }
    if (state && state->viewYear > 0) {
        int day = CguiCalendar_HitTestDay(state, x, y);
        if (day > 0) {
            if (outContentId) *outContentId = day;
            return CGUI_HIT_DAY_CELL;
        }
    }
    if (state && state->hitTestContent) {
        GpRectF contentRect = {
            CGUI_CONTENT_X,
            CGUI_CONTENT_Y,
            CGUI_CONTENT_W,
            CGUI_CONTENT_H
        };
        if (x >= contentRect.X && x < contentRect.X + contentRect.Width &&
            y >= contentRect.Y && y < contentRect.Y + contentRect.Height) {
            int cid = state->hitTestContent(x, y, &contentRect, state);
            if (cid >= 0) {
                if (outContentId) *outContentId = cid;
                return CGUI_HIT_CONTENT;
            }
        }
    }
    return CGUI_HIT_NONE;
}
