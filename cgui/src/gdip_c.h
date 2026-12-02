#ifndef CGUI_GDIP_C_H
#define CGUI_GDIP_C_H

/*
 * Pure C (C17/C23) declarations for the Windows GDI+ Flat C API (gdiplus.dll).
 * The Windows SDK <gdiplus.h> requires C++, whereas gdiplus.lib exports these
 * flat C functions using __stdcall (WINGDIPAPI).
 */

#ifndef WIN32_LEAN_AND_MEAN
#define WIN32_LEAN_AND_MEAN
#endif
#include <windows.h>
#include <objidl.h>

#ifdef __cplusplus
extern "C" {
#endif

#define WINGDIPAPI __stdcall
#define GDIPCONST const

typedef float REAL;
typedef DWORD ARGB;
typedef INT PixelFormat;

#define PixelFormat32bppPARGB ((PixelFormat)(11 | (32 << 8) | 0x00040000 | 0x00080000 | 0x00020000))

#define GDIP_ARGB(a, r, g, b) \
    (((ARGB)(BYTE)(a) << 24) | ((ARGB)(BYTE)(r) << 16) | ((ARGB)(BYTE)(g) << 8) | ((ARGB)(BYTE)(b)))

/* Opaque GDI+ handle types */
typedef struct GpGraphics GpGraphics;
typedef struct GpBrush GpBrush;
typedef struct GpSolidFill GpSolidFill;
typedef struct GpLineGradient GpLineGradient;
typedef struct GpPathGradient GpPathGradient;
typedef struct GpPen GpPen;
typedef struct GpImage GpImage;
typedef struct GpBitmap GpBitmap;
typedef struct GpPath GpPath;
typedef struct GpFontFamily GpFontFamily;
typedef struct GpFont GpFont;
typedef struct GpStringFormat GpStringFormat;
typedef struct GpFontCollection GpFontCollection;
typedef struct GpImageAttributes GpImageAttributes;

typedef enum GpStatus {
    GpOk = 0,
    GpGenericError = 1,
    GpInvalidParameter = 2,
    GpOutOfMemory = 3,
    GpObjectBusy = 4,
    GpInsufficientBuffer = 5,
    GpNotImplemented = 6,
    GpWin32Error = 7,
    GpWrongState = 8,
    GpAborted = 9,
    GpFileNotFound = 10,
    GpValueOverflow = 11,
    GpAccessDenied = 12,
    GpUnknownImageFormat = 13,
    GpFontFamilyNotFound = 14,
    GpFontStyleNotFound = 15,
    GpNotTrueTypeFont = 16,
    GpUnsupportedGdiplusVersion = 17,
    GpGdiplusNotInitialized = 18,
    GpPropertyNotFound = 19,
    GpPropertyNotSupported = 20
} GpStatus;

typedef enum GpFillMode {
    GpFillModeAlternate = 0,
    GpFillModeWinding = 1
} GpFillMode;

typedef enum GpUnit {
    GpUnitWorld = 0,
    GpUnitDisplay = 1,
    GpUnitPixel = 2,
    GpUnitPoint = 3,
    GpUnitInch = 4,
    GpUnitDocument = 5,
    GpUnitMillimeter = 6
} GpUnit;

typedef enum GpWrapMode {
    GpWrapModeTile = 0,
    GpWrapModeTileFlipX = 1,
    GpWrapModeTileFlipY = 2,
    GpWrapModeTileFlipXY = 3,
    GpWrapModeClamp = 4
} GpWrapMode;

typedef enum GpLinearGradientMode {
    GpLinearGradientModeHorizontal = 0,
    GpLinearGradientModeVertical = 1,
    GpLinearGradientModeForwardDiagonal = 2,
    GpLinearGradientModeBackwardDiagonal = 3
} GpLinearGradientMode;

typedef enum GpLineCap {
    GpLineCapFlat = 0,
    GpLineCapSquare = 1,
    GpLineCapRound = 2,
    GpLineCapTriangle = 3
} GpLineCap;

typedef enum GpLineJoin {
    GpLineJoinMiter = 0,
    GpLineJoinBevel = 1,
    GpLineJoinRound = 2,
    GpLineJoinMiterClipped = 3
} GpLineJoin;

typedef enum GpCombineMode {
    GpCombineModeReplace = 0,
    GpCombineModeIntersect = 1,
    GpCombineModeUnion = 2,
    GpCombineModeXor = 3,
    GpCombineModeExclude = 4,
    GpCombineModeComplement = 5
} GpCombineMode;

typedef enum GpSmoothingMode {
    GpSmoothingModeInvalid = -1,
    GpSmoothingModeDefault = 0,
    GpSmoothingModeHighSpeed = 1,
    GpSmoothingModeHighQuality = 2,
    GpSmoothingModeNone = 3,
    GpSmoothingModeAntiAlias = 4
} GpSmoothingMode;

typedef enum GpPixelOffsetMode {
    GpPixelOffsetModeInvalid = -1,
    GpPixelOffsetModeDefault = 0,
    GpPixelOffsetModeHighSpeed = 1,
    GpPixelOffsetModeHighQuality = 2,
    GpPixelOffsetModeNone = 3,
    GpPixelOffsetModeHalf = 4
} GpPixelOffsetMode;

typedef enum GpCompositingMode {
    GpCompositingModeSourceOver = 0,
    GpCompositingModeSourceCopy = 1
} GpCompositingMode;

typedef enum GpCompositingQuality {
    GpCompositingQualityInvalid = -1,
    GpCompositingQualityDefault = 0,
    GpCompositingQualityHighSpeed = 1,
    GpCompositingQualityHighQuality = 2,
    GpCompositingQualityGammaCorrected = 3,
    GpCompositingQualityAssumeLinear = 4
} GpCompositingQuality;

typedef enum GpTextRenderingHint {
    GpTextRenderingHintSystemDefault = 0,
    GpTextRenderingHintSingleBitPerPixelGridFit = 1,
    GpTextRenderingHintSingleBitPerPixel = 2,
    GpTextRenderingHintAntiAliasGridFit = 3,
    GpTextRenderingHintAntiAlias = 4,
    GpTextRenderingHintClearTypeGridFit = 5
} GpTextRenderingHint;

typedef enum GpFontStyle {
    GpFontStyleRegular = 0,
    GpFontStyleBold = 1,
    GpFontStyleItalic = 2,
    GpFontStyleBoldItalic = 3,
    GpFontStyleUnderline = 4,
    GpFontStyleStrikeout = 8
} GpFontStyle;

typedef enum GpStringAlignment {
    GpStringAlignmentNear = 0,
    GpStringAlignmentCenter = 1,
    GpStringAlignmentFar = 2
} GpStringAlignment;

typedef enum GpHotkeyPrefix {
    GpHotkeyPrefixNone = 0,
    GpHotkeyPrefixShow = 1,
    GpHotkeyPrefixHide = 2
} GpHotkeyPrefix;

typedef enum GpFlushIntention {
    GpFlushIntentionFlush = 0,
    GpFlushIntentionSync = 1
} GpFlushIntention;

typedef enum GpInterpolationMode {
    GpInterpolationModeInvalid = -1,
    GpInterpolationModeDefault = 0,
    GpInterpolationModeLowQuality = 1,
    GpInterpolationModeHighQuality = 2,
    GpInterpolationModeBilinear = 3,
    GpInterpolationModeBicubic = 4,
    GpInterpolationModeNearestNeighbor = 5,
    GpInterpolationModeHighQualityBilinear = 6,
    GpInterpolationModeHighQualityBicubic = 7
} GpInterpolationMode;

typedef enum GpColorAdjustType {
    GpColorAdjustTypeDefault = 0,
    GpColorAdjustTypeBitmap = 1,
    GpColorAdjustTypeBrush = 2,
    GpColorAdjustTypePen = 3,
    GpColorAdjustTypeText = 4,
    GpColorAdjustTypeCount = 5,
    GpColorAdjustTypeAny = 6
} GpColorAdjustType;

typedef enum GpColorMatrixFlags {
    GpColorMatrixFlagsDefault = 0,
    GpColorMatrixFlagsSkipGrays = 1,
    GpColorMatrixFlagsAltGray = 2
} GpColorMatrixFlags;

#define GpStringFormatFlagsNoWrap 0x00001000

typedef struct GpColorMatrix {
    REAL m[5][5];
} GpColorMatrix;

typedef BOOL (CALLBACK *GpImageAbort)(VOID *);

typedef struct GpPointF {
    REAL X;
    REAL Y;
} GpPointF;

typedef struct GpRectF {
    REAL X;
    REAL Y;
    REAL Width;
    REAL Height;
} GpRectF;

/* Startup / Shutdown */
typedef enum GpDebugEventLevel {
    GpDebugEventLevelFatal = 0,
    GpDebugEventLevelWarning = 1
} GpDebugEventLevel;

typedef VOID (WINAPI *GpDebugEventProc)(GpDebugEventLevel level, CHAR *message);
typedef GpStatus (WINAPI *GpNotificationHookProc)(ULONG_PTR *token);
typedef VOID (WINAPI *GpNotificationUnhookProc)(ULONG_PTR token);

typedef struct GdiplusStartupInput {
    UINT32 GdiplusVersion;
    GpDebugEventProc DebugEventCallback;
    BOOL SuppressBackgroundThread;
    BOOL SuppressExternalCodecs;
} GdiplusStartupInput;

typedef struct GdiplusStartupOutput {
    GpNotificationHookProc NotificationHook;
    GpNotificationUnhookProc NotificationUnhook;
} GdiplusStartupOutput;

GpStatus WINAPI GdiplusStartup(
    ULONG_PTR *token,
    const GdiplusStartupInput *input,
    GdiplusStartupOutput *output);

VOID WINAPI GdiplusShutdown(ULONG_PTR token);

/* Bitmap & Graphics */
GpStatus WINGDIPAPI GdipCreateBitmapFromScan0(
    INT width, INT height, INT stride, PixelFormat format, BYTE *scan0, GpBitmap **bitmap);
GpStatus WINGDIPAPI GdipCreateBitmapFromStream(IStream *stream, GpBitmap **bitmap);
GpStatus WINGDIPAPI GdipBitmapSetResolution(GpBitmap *bitmap, REAL xdpi, REAL ydpi);
GpStatus WINGDIPAPI GdipDisposeImage(GpImage *image);
GpStatus WINGDIPAPI GdipGetImageWidth(GpImage *image, UINT *width);
GpStatus WINGDIPAPI GdipGetImageHeight(GpImage *image, UINT *height);

GpStatus WINGDIPAPI GdipCreateImageAttributes(GpImageAttributes **imageattr);
GpStatus WINGDIPAPI GdipDisposeImageAttributes(GpImageAttributes *imageattr);
GpStatus WINGDIPAPI GdipSetImageAttributesColorMatrix(
    GpImageAttributes *imageattr, GpColorAdjustType type, BOOL enableFlag,
    GDIPCONST GpColorMatrix *colorMatrix, GDIPCONST GpColorMatrix *grayMatrix, GpColorMatrixFlags flags);

GpStatus WINGDIPAPI GdipGetImageGraphicsContext(GpImage *image, GpGraphics **graphics);
GpStatus WINGDIPAPI GdipDeleteGraphics(GpGraphics *graphics);
GpStatus WINGDIPAPI GdipFlush(GpGraphics *graphics, GpFlushIntention intention);
GpStatus WINGDIPAPI GdipGraphicsClear(GpGraphics *graphics, ARGB color);
GpStatus WINGDIPAPI GdipSetSmoothingMode(GpGraphics *graphics, GpSmoothingMode smoothingMode);
GpStatus WINGDIPAPI GdipSetPixelOffsetMode(GpGraphics *graphics, GpPixelOffsetMode pixelOffsetMode);
GpStatus WINGDIPAPI GdipSetCompositingMode(GpGraphics *graphics, GpCompositingMode compositingMode);
GpStatus WINGDIPAPI GdipSetCompositingQuality(GpGraphics *graphics, GpCompositingQuality compositingQuality);
GpStatus WINGDIPAPI GdipSetInterpolationMode(GpGraphics *graphics, GpInterpolationMode interpolationMode);
GpStatus WINGDIPAPI GdipSetTextRenderingHint(GpGraphics *graphics, GpTextRenderingHint mode);
GpStatus WINGDIPAPI GdipSetClipPath(GpGraphics *graphics, GpPath *path, GpCombineMode combineMode);
GpStatus WINGDIPAPI GdipResetClip(GpGraphics *graphics);

/* Path */
GpStatus WINGDIPAPI GdipCreatePath(GpFillMode brushMode, GpPath **path);
GpStatus WINGDIPAPI GdipDeletePath(GpPath *path);
GpStatus WINGDIPAPI GdipResetPath(GpPath *path);
GpStatus WINGDIPAPI GdipStartPathFigure(GpPath *path);
GpStatus WINGDIPAPI GdipClosePathFigure(GpPath *path);
GpStatus WINGDIPAPI GdipAddPathLine(GpPath *path, REAL x1, REAL y1, REAL x2, REAL y2);
GpStatus WINGDIPAPI GdipAddPathArc(
    GpPath *path, REAL x, REAL y, REAL width, REAL height, REAL startAngle, REAL sweepAngle);
GpStatus WINGDIPAPI GdipAddPathEllipse(GpPath *path, REAL x, REAL y, REAL width, REAL height);

/* Brushes */
GpStatus WINGDIPAPI GdipDeleteBrush(GpBrush *brush);
GpStatus WINGDIPAPI GdipCreateSolidFill(ARGB color, GpSolidFill **brush);
GpStatus WINGDIPAPI GdipSetSolidFillColor(GpSolidFill *brush, ARGB color);
GpStatus WINGDIPAPI GdipCreateLineBrush(
    GDIPCONST GpPointF *point1, GDIPCONST GpPointF *point2,
    ARGB color1, ARGB color2, GpWrapMode wrapMode, GpLineGradient **lineGradient);
GpStatus WINGDIPAPI GdipSetLinePresetBlend(
    GpLineGradient *brush, GDIPCONST ARGB *blend, GDIPCONST REAL *positions, INT count);
GpStatus WINGDIPAPI GdipCreatePathGradientFromPath(
    GDIPCONST GpPath *path, GpPathGradient **polyGradient);
GpStatus WINGDIPAPI GdipSetPathGradientCenterPoint(
    GpPathGradient *brush, GDIPCONST GpPointF *points);
GpStatus WINGDIPAPI GdipSetPathGradientPresetBlend(
    GpPathGradient *brush, GDIPCONST ARGB *blend, GDIPCONST REAL *positions, INT count);

/* Pens */
GpStatus WINGDIPAPI GdipCreatePen1(ARGB color, REAL width, GpUnit unit, GpPen **pen);
GpStatus WINGDIPAPI GdipCreatePen2(GpBrush *brush, REAL width, GpUnit unit, GpPen **pen);
GpStatus WINGDIPAPI GdipDeletePen(GpPen *pen);
GpStatus WINGDIPAPI GdipSetPenColor(GpPen *pen, ARGB color);
GpStatus WINGDIPAPI GdipSetPenWidth(GpPen *pen, REAL width);
GpStatus WINGDIPAPI GdipSetPenStartCap(GpPen *pen, GpLineCap startCap);
GpStatus WINGDIPAPI GdipSetPenEndCap(GpPen *pen, GpLineCap endCap);
GpStatus WINGDIPAPI GdipSetPenLineJoin(GpPen *pen, GpLineJoin lineJoin);

/* Drawing & Filling */
GpStatus WINGDIPAPI GdipDrawLine(GpGraphics *graphics, GpPen *pen, REAL x1, REAL y1, REAL x2, REAL y2);
GpStatus WINGDIPAPI GdipDrawEllipse(GpGraphics *graphics, GpPen *pen, REAL x, REAL y, REAL width, REAL height);
GpStatus WINGDIPAPI GdipDrawPath(GpGraphics *graphics, GpPen *pen, GpPath *path);
GpStatus WINGDIPAPI GdipFillEllipse(GpGraphics *graphics, GpBrush *brush, REAL x, REAL y, REAL width, REAL height);
GpStatus WINGDIPAPI GdipFillPath(GpGraphics *graphics, GpBrush *brush, GpPath *path);
GpStatus WINGDIPAPI GdipDrawImageRect(
    GpGraphics *graphics, GpImage *image, REAL x, REAL y, REAL width, REAL height);
GpStatus WINGDIPAPI GdipDrawImageRectRect(
    GpGraphics *graphics, GpImage *image,
    REAL dstx, REAL dsty, REAL dstwidth, REAL dstheight,
    REAL srcx, REAL srcy, REAL srcwidth, REAL srcheight,
    GpUnit srcUnit, GDIPCONST GpImageAttributes *imageAttributes,
    GpImageAbort callback, VOID *callbackData);

/* Fonts & Text */
GpStatus WINGDIPAPI GdipCreateFontFamilyFromName(
    GDIPCONST WCHAR *name, GpFontCollection *fontCollection, GpFontFamily **fontFamily);
GpStatus WINGDIPAPI GdipDeleteFontFamily(GpFontFamily *fontFamily);
GpStatus WINGDIPAPI GdipCreateFont(
    GDIPCONST GpFontFamily *fontFamily, REAL emSize, INT style, GpUnit unit, GpFont **font);
GpStatus WINGDIPAPI GdipDeleteFont(GpFont *font);
GpStatus WINGDIPAPI GdipCreateStringFormat(INT formatAttributes, LANGID language, GpStringFormat **format);
GpStatus WINGDIPAPI GdipDeleteStringFormat(GpStringFormat *format);
GpStatus WINGDIPAPI GdipSetStringFormatAlign(GpStringFormat *format, GpStringAlignment align);
GpStatus WINGDIPAPI GdipSetStringFormatLineAlign(GpStringFormat *format, GpStringAlignment align);
GpStatus WINGDIPAPI GdipSetStringFormatHotkeyPrefix(GpStringFormat *format, INT hotkeyPrefix);
GpStatus WINGDIPAPI GdipSetStringFormatFlags(GpStringFormat *format, INT flags);
GpStatus WINGDIPAPI GdipDrawString(
    GpGraphics *graphics, GDIPCONST WCHAR *string, INT length,
    GDIPCONST GpFont *font, GDIPCONST GpRectF *layoutRect,
    GDIPCONST GpStringFormat *stringFormat, GDIPCONST GpBrush *brush);

#ifdef __cplusplus
}
#endif

#endif /* CGUI_GDIP_C_H */
