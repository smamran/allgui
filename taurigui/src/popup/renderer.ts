import { MONTH_NAMES } from "./calendar";
import {
  bottomRoundedRectPath,
  hexToRgb,
  isPointInCircle,
  isPointInPill,
  isPointInRect,
  isPointInTopRoundedRect,
  lerpRgb,
  rgba255,
  roundedRectPath,
  topRoundedRectPath,
} from "./geometry";
import type { ContentHooks, HitTarget, Point, PopupState, Rect } from "./types";

export const WINDOW_WIDTH = 492;
export const WINDOW_HEIGHT = 622;

export const CARD_RECT: Rect = { x: 36, y: 46, w: 420, h: 520 };
export const CARD_RADIUS = 22.0;

export const HEADER_RECT: Rect = { x: 36, y: 46, w: 420, h: 78 };
export const BODY_RECT: Rect = { x: 36, y: 124, w: 420, h: 442 };
export const CONTENT_RECT: Rect = { x: 56, y: 140, w: 380, h: 385 };

export const CLOSE_BUTTON_RECT: Rect = {
  x: HEADER_RECT.x + HEADER_RECT.w - 14 - 28, // 414
  y: HEADER_RECT.y + 14, // 60
  w: 28,
  h: 28,
};
export const CLOSE_CENTER_X = CLOSE_BUTTON_RECT.x + CLOSE_BUTTON_RECT.w / 2; // 428
export const CLOSE_CENTER_Y = CLOSE_BUTTON_RECT.y + CLOSE_BUTTON_RECT.h / 2; // 74
export const CLOSE_RADIUS = 14.0;

// Lower band of crimson header (y = 78..120, cleanly below grommets ending at y = 77)
export const HEADER_NAV_CENTER_Y = 100;
export const HEADER_NAV_RADIUS = 13.0;
export const PREV_BUTTON_RECT: Rect = {
  x: 54,
  y: HEADER_NAV_CENTER_Y - 13, // 87
  w: 26,
  h: 26,
};
export const NEXT_BUTTON_RECT: Rect = {
  x: 208,
  y: HEADER_NAV_CENTER_Y - 13, // 87
  w: 26,
  h: 26,
};
const MONTH_LABEL_CENTER_X = 144;
const MONTH_LABEL_MAX_WIDTH = 120;
const YEAR_RIGHT_X = 404;

const WATERMARK_CENTER_X = 246;
const WATERMARK_CENTER_Y = 335;
const WATERMARK_SIZE = 180;
const WATERMARK_ALPHA = 0.12;

export const PILL_BASE_RECT: Rect = {
  x: CARD_RECT.x + CARD_RECT.w / 2 - 188 / 2, // 152
  y: CARD_RECT.y + CARD_RECT.h - 46 / 2, // 543
  w: 188,
  h: 46,
};
export const PILL_RADIUS = 23.0;
export const PILL_PRESS_OFFSET_Y = 1.5;

const RING_COUNT = 4;
const RING_INSET_X = 70.0;
const RING_WIDTH = 13.0;
const RING_PROTRUDE_TOP = 26.0;
const RING_PENETRATE = 19.0;
const GROMMET_RADIUS = 10.5;

const PILL_GRADIENT_NORMAL = [
  hexToRgb("#FFE24D"),
  hexToRgb("#FFC20E"),
  hexToRgb("#F59A00"),
] as const;

const PILL_GRADIENT_HOVER = [
  hexToRgb("#FFEC75"),
  hexToRgb("#FFD02E"),
  hexToRgb("#FFAA00"),
] as const;

const PILL_GRADIENT_PRESSED = ["#F2AF00", "#E29300", "#CC7A00"] as const;

export function getPillRect(pressed: boolean): Rect {
  return {
    x: PILL_BASE_RECT.x,
    y: PILL_BASE_RECT.y + (pressed ? PILL_PRESS_OFFSET_Y : 0),
    w: PILL_BASE_RECT.w,
    h: PILL_BASE_RECT.h,
  };
}

export function isPointInHeaderNavButton(pt: Point, rect: Rect): boolean {
  return isPointInCircle(
    pt,
    rect.x + rect.w / 2,
    rect.y + rect.h / 2,
    HEADER_NAV_RADIUS,
  );
}

/** Hit-test interactive targets strictly within their visible geometry. */
export function hitTestPopup(
  pt: Point,
  state: PopupState,
  contentHooks: ContentHooks,
): HitTarget {
  if (isPointInCircle(pt, CLOSE_CENTER_X, CLOSE_CENTER_Y, CLOSE_RADIUS)) {
    return "close";
  }

  if (isPointInHeaderNavButton(pt, PREV_BUTTON_RECT)) {
    return "prevMonth";
  }

  if (isPointInHeaderNavButton(pt, NEXT_BUTTON_RECT)) {
    return "nextMonth";
  }

  const activePillRect = getPillRect(state.pillPressed);
  if (isPointInPill(pt, activePillRect, PILL_RADIUS)) {
    return "pill";
  }

  if (isPointInTopRoundedRect(pt, HEADER_RECT, CARD_RADIUS)) {
    return "header";
  }

  if (
    isPointInRect(pt, CONTENT_RECT) &&
    contentHooks.hitTestContent(pt, CONTENT_RECT)
  ) {
    return "content";
  }

  return "none";
}

function drawCardDropShadow(ctx: CanvasRenderingContext2D): void {
  const cardRight = CARD_RECT.x + CARD_RECT.w;
  const cardBottom = CARD_RECT.y + CARD_RECT.h;
  const offsetY = 10.0;

  for (let i = 18; i >= 1; i--) {
    const ratio = i / 18.0;
    const spread = 24.0 * ratio;
    const alpha = Math.round(Math.pow(1.0 - ratio, 2) * 26.0);
    if (alpha <= 0) continue;

    const left = CARD_RECT.x - 0.85 * spread;
    const top = CARD_RECT.y - 0.45 * spread + offsetY;
    const right = cardRight + 0.85 * spread;
    const bottom = cardBottom + spread + offsetY;
    const radius = CARD_RADIUS + 0.45 * spread;

    roundedRectPath(ctx, left, top, right - left, bottom - top, radius);
    ctx.fillStyle = rgba255(0, 0, 0, alpha);
    ctx.fill();
  }
}

function drawWatermarkLogo(
  ctx: CanvasRenderingContext2D,
  watermark: HTMLImageElement | null,
): void {
  if (!watermark || !watermark.complete || watermark.naturalWidth === 0) {
    return;
  }

  ctx.save();
  ctx.globalAlpha = WATERMARK_ALPHA;
  ctx.imageSmoothingEnabled = true;
  ctx.imageSmoothingQuality = "high";
  ctx.drawImage(
    watermark,
    WATERMARK_CENTER_X - WATERMARK_SIZE / 2,
    WATERMARK_CENTER_Y - WATERMARK_SIZE / 2,
    WATERMARK_SIZE,
    WATERMARK_SIZE,
  );
  ctx.restore();
}

function drawDarkBodyChrome(ctx: CanvasRenderingContext2D): void {
  const { x, y, w, h } = BODY_RECT;
  const right = x + w;
  const bottom = y + h;

  bottomRoundedRectPath(ctx, x, y, w, h, CARD_RADIUS);
  const bodyGrad = ctx.createLinearGradient(0, y, 0, bottom);
  bodyGrad.addColorStop(0, "#131418");
  bodyGrad.addColorStop(1, "#0B0C0F");
  ctx.fillStyle = bodyGrad;
  ctx.fill();

  // 1px subtle top seam highlight at y = 124.5
  ctx.beginPath();
  ctx.moveTo(x + 0.6, y + 0.5);
  ctx.lineTo(right - 0.6, y + 0.5);
  ctx.lineWidth = 1.0;
  ctx.strokeStyle = rgba255(255, 255, 255, 14);
  ctx.stroke();

  // 1px subtle inner border along left, bottom rounded arc, and right edges (0.6px inset)
  const inset = 0.6;
  const innerLeft = x + inset;
  const innerRight = right - inset;
  const innerBottom = bottom - inset;
  const innerRadius = CARD_RADIUS - inset;

  ctx.beginPath();
  ctx.moveTo(innerLeft, y);
  ctx.lineTo(innerLeft, innerBottom - innerRadius);
  ctx.arcTo(
    innerLeft,
    innerBottom,
    innerLeft + innerRadius,
    innerBottom,
    innerRadius,
  );
  ctx.lineTo(innerRight - innerRadius, innerBottom);
  ctx.arcTo(
    innerRight,
    innerBottom,
    innerRight,
    innerBottom - innerRadius,
    innerRadius,
  );
  ctx.lineTo(innerRight, y);
  ctx.lineWidth = 1.0;
  ctx.strokeStyle = rgba255(255, 255, 255, 20);
  ctx.stroke();
}

function drawDarkBody(
  ctx: CanvasRenderingContext2D,
  state: PopupState,
  contentHooks: ContentHooks,
  now: number,
): void {
  const { x, y, w, h } = BODY_RECT;
  drawDarkBodyChrome(ctx);

  // Watermark & calendar content clipped to the rounded dark card body
  ctx.save();
  bottomRoundedRectPath(ctx, x, y, w, h, CARD_RADIUS);
  ctx.clip();
  drawWatermarkLogo(ctx, state.watermarkImage);
  contentHooks.paintContent(ctx, CONTENT_RECT, now);
  ctx.restore();
}

function drawRedHeader(ctx: CanvasRenderingContext2D): void {
  const { x, y, w, h } = HEADER_RECT;
  const right = x + w;
  const bottom = y + h;

  topRoundedRectPath(ctx, x, y, w, h, CARD_RADIUS);
  const headerGrad = ctx.createLinearGradient(0, y, 0, bottom);
  headerGrad.addColorStop(0.0, "#E53935");
  headerGrad.addColorStop(0.55, "#C92320");
  headerGrad.addColorStop(1.0, "#9B1513");
  ctx.fillStyle = headerGrad;
  ctx.fill();

  // Glossy inner highlight along the top rounded curve (0.75px inset, 1.3px stroke)
  const inset = 0.75;
  const hlLeft = x + inset;
  const hlTop = y + inset;
  const hlRight = right - inset;
  const hlRadius = CARD_RADIUS - inset;

  ctx.beginPath();
  ctx.moveTo(hlLeft, hlTop + hlRadius);
  ctx.arcTo(hlLeft, hlTop, hlLeft + hlRadius, hlTop, hlRadius);
  ctx.lineTo(hlRight - hlRadius, hlTop);
  ctx.arcTo(hlRight, hlTop, hlRight, hlTop + hlRadius, hlRadius);
  ctx.lineWidth = 1.3;
  ctx.strokeStyle = rgba255(255, 255, 255, 62);
  ctx.stroke();

  // Bottom divider seam at y = 123.5 (1.2px stroke)
  ctx.beginPath();
  ctx.moveTo(x, bottom - 0.5);
  ctx.lineTo(right, bottom - 0.5);
  ctx.lineWidth = 1.2;
  ctx.strokeStyle = rgba255(0, 0, 0, 165);
  ctx.stroke();
}

function drawHeaderArrowButton(
  ctx: CanvasRenderingContext2D,
  rect: Rect,
  direction: "prev" | "next",
  hovered: boolean,
  pressed: boolean,
): void {
  const cx = rect.x + rect.w / 2;
  const cy = rect.y + rect.h / 2;

  if (pressed) {
    ctx.beginPath();
    ctx.arc(cx, cy, HEADER_NAV_RADIUS, 0, Math.PI * 2);
    ctx.fillStyle = rgba255(0, 0, 0, 90);
    ctx.fill();
  } else if (hovered) {
    ctx.beginPath();
    ctx.arc(cx, cy, HEADER_NAV_RADIUS, 0, Math.PI * 2);
    ctx.fillStyle = rgba255(0, 0, 0, 50);
    ctx.fill();

    ctx.beginPath();
    ctx.arc(cx, cy, HEADER_NAV_RADIUS - 0.5, 0, Math.PI * 2);
    ctx.lineWidth = 1.0;
    ctx.strokeStyle = rgba255(255, 255, 255, 48);
    ctx.stroke();
  }

  const shiftY = pressed ? 0.5 : 0;
  const chevronHalfW = 3.2;
  const chevronHalfH = 5.2;
  const tipOffset = direction === "prev" ? -chevronHalfW : chevronHalfW;
  const wingOffset = -tipOffset;

  ctx.beginPath();
  ctx.moveTo(cx + wingOffset, cy - chevronHalfH + shiftY);
  ctx.lineTo(cx + tipOffset, cy + shiftY);
  ctx.lineTo(cx + wingOffset, cy + chevronHalfH + shiftY);
  ctx.lineCap = "round";
  ctx.lineJoin = "round";
  ctx.lineWidth = 2.0;
  ctx.strokeStyle = rgba255(255, 255, 255, pressed ? 250 : hovered ? 245 : 210);
  ctx.stroke();
}

interface PillShadowCache {
  canvas: HTMLCanvasElement;
  logicalX: number;
  logicalY: number;
  logicalW: number;
  logicalH: number;
}

const popupRenderCache: {
  dpr: number;
  watermark: HTMLImageElement | null;
  watermarkReady: boolean;
  hasStaticHook: boolean;
  staticBaseCanvas: HTMLCanvasElement | null;
  headerTextDpr: number;
  headerTextYear: number;
  headerTextMonth: number;
  headerTextCanvas: HTMLCanvasElement | null;
  pillShadowDpr: number;
  pillShadowNormal: PillShadowCache | null;
  pillShadowPressed: PillShadowCache | null;
} = {
  dpr: 0,
  watermark: null,
  watermarkReady: false,
  hasStaticHook: false,
  staticBaseCanvas: null,
  headerTextDpr: 0,
  headerTextYear: -1,
  headerTextMonth: -1,
  headerTextCanvas: null,
  pillShadowDpr: 0,
  pillShadowNormal: null,
  pillShadowPressed: null,
};

function buildPillShadowSprite(pressed: boolean, dpr: number): PillShadowCache | null {
  if (typeof document === "undefined") return null;
  const pillRect = getPillRect(pressed);
  const layers = pressed ? 8 : 13;
  const maxSpread = pressed ? 7.0 : 13.0;
  const offsetY = pressed ? 3.0 : 7.0;
  const baseAlpha = pressed ? 24.0 : 28.0;

  const pad = 2;
  const logicalX = Math.floor(pillRect.x - 0.75 * maxSpread - pad);
  const logicalY = Math.floor(
    Math.min(pillRect.y - pad, pillRect.y - 0.35 * maxSpread + offsetY - pad),
  );
  const logicalRight = Math.ceil(pillRect.x + pillRect.w + 0.75 * maxSpread + pad);
  const logicalBottom = Math.ceil(
    pillRect.y + pillRect.h + maxSpread + offsetY + pad,
  );
  const logicalW = logicalRight - logicalX;
  const logicalH = logicalBottom - logicalY;

  const canvas = document.createElement("canvas");
  canvas.width = Math.max(1, Math.round(logicalW * dpr));
  canvas.height = Math.max(1, Math.round(logicalH * dpr));
  const sctx = canvas.getContext("2d");
  if (!sctx) return null;
  sctx.setTransform(dpr, 0, 0, dpr, -logicalX * dpr, -logicalY * dpr);

  for (let i = layers; i >= 1; i--) {
    const ratio = i / layers;
    const spread = maxSpread * ratio;
    const alpha = Math.round(Math.pow(1.0 - ratio, 2) * baseAlpha);
    if (alpha <= 0) continue;

    const sx = pillRect.x - 0.75 * spread;
    const sy = pillRect.y - 0.35 * spread + offsetY;
    const sw = pillRect.w + 1.5 * spread;
    const sh = pillRect.h + 1.35 * spread;
    const sr = sh / 2;

    roundedRectPath(sctx, sx, sy, sw, sh, sr);
    sctx.fillStyle = rgba255(0, 0, 0, alpha);
    sctx.fill();
  }

  return { canvas, logicalX, logicalY, logicalW, logicalH };
}

function getPillShadowSprite(
  pressed: boolean,
  dpr: number,
): PillShadowCache | null {
  if (popupRenderCache.pillShadowDpr !== dpr) {
    popupRenderCache.pillShadowDpr = dpr;
    popupRenderCache.pillShadowNormal = buildPillShadowSprite(false, dpr);
    popupRenderCache.pillShadowPressed = buildPillShadowSprite(true, dpr);
  }
  return pressed
    ? popupRenderCache.pillShadowPressed
    : popupRenderCache.pillShadowNormal;
}

function getHeaderTextCanvas(
  dpr: number,
  viewYear: number,
  viewMonth: number,
): HTMLCanvasElement | null {
  if (typeof document === "undefined") return null;
  if (
    popupRenderCache.headerTextCanvas &&
    popupRenderCache.headerTextDpr === dpr &&
    popupRenderCache.headerTextYear === viewYear &&
    popupRenderCache.headerTextMonth === viewMonth
  ) {
    return popupRenderCache.headerTextCanvas;
  }

  const canvas =
    popupRenderCache.headerTextCanvas ?? document.createElement("canvas");
  const pw = Math.max(1, Math.round(HEADER_RECT.w * dpr));
  const ph = Math.max(1, Math.round(HEADER_RECT.h * dpr));
  if (canvas.width !== pw || canvas.height !== ph) {
    canvas.width = pw;
    canvas.height = ph;
  }
  const hctx = canvas.getContext("2d");
  if (!hctx) return null;

  hctx.setTransform(dpr, 0, 0, dpr, -HEADER_RECT.x * dpr, -HEADER_RECT.y * dpr);
  hctx.clearRect(HEADER_RECT.x, HEADER_RECT.y, HEADER_RECT.w, HEADER_RECT.h);

  const monthName = MONTH_NAMES[viewMonth] ?? "";
  const yearLabel = String(viewYear);

  hctx.save();
  hctx.shadowColor = "rgba(0, 0, 0, 0.35)";
  hctx.shadowBlur = 2;
  hctx.shadowOffsetY = 1;

  // Left: bold uppercase month name centered between `<` and `>`
  hctx.font = '700 17px "Segoe UI", system-ui, -apple-system, sans-serif';
  hctx.fillStyle = "#FFFFFF";
  hctx.textAlign = "center";
  hctx.textBaseline = "middle";
  hctx.fillText(
    monthName,
    MONTH_LABEL_CENTER_X,
    HEADER_NAV_CENTER_Y + 0.5,
    MONTH_LABEL_MAX_WIDTH,
  );

  // Right: large bold 4-digit year clear of the top-right `x` close button
  hctx.font = '700 22px "Segoe UI", system-ui, -apple-system, sans-serif';
  hctx.fillStyle = "#FFFFFF";
  hctx.textAlign = "right";
  hctx.textBaseline = "middle";
  hctx.fillText(yearLabel, YEAR_RIGHT_X, HEADER_NAV_CENTER_Y + 0.5);
  hctx.restore();

  popupRenderCache.headerTextCanvas = canvas;
  popupRenderCache.headerTextDpr = dpr;
  popupRenderCache.headerTextYear = viewYear;
  popupRenderCache.headerTextMonth = viewMonth;
  return canvas;
}

function getStaticBaseCanvas(
  dpr: number,
  state: PopupState,
  contentHooks: ContentHooks,
): HTMLCanvasElement | null {
  if (typeof document === "undefined" || !contentHooks.paintStaticContent) {
    return null;
  }
  const watermarkReady = Boolean(
    state.watermarkImage &&
      state.watermarkImage.complete &&
      state.watermarkImage.naturalWidth > 0,
  );
  if (
    popupRenderCache.staticBaseCanvas &&
    popupRenderCache.dpr === dpr &&
    popupRenderCache.watermark === state.watermarkImage &&
    popupRenderCache.watermarkReady === watermarkReady &&
    popupRenderCache.hasStaticHook
  ) {
    return popupRenderCache.staticBaseCanvas;
  }

  const canvas =
    popupRenderCache.staticBaseCanvas ?? document.createElement("canvas");
  const pw = Math.max(1, Math.round(WINDOW_WIDTH * dpr));
  const ph = Math.max(1, Math.round(WINDOW_HEIGHT * dpr));
  if (canvas.width !== pw || canvas.height !== ph) {
    canvas.width = pw;
    canvas.height = ph;
  }
  const bctx = canvas.getContext("2d");
  if (!bctx) return null;

  bctx.setTransform(dpr, 0, 0, dpr, 0, 0);
  bctx.clearRect(0, 0, WINDOW_WIDTH, WINDOW_HEIGHT);

  drawCardDropShadow(bctx);
  drawDarkBodyChrome(bctx);

  bctx.save();
  bottomRoundedRectPath(
    bctx,
    BODY_RECT.x,
    BODY_RECT.y,
    BODY_RECT.w,
    BODY_RECT.h,
    CARD_RADIUS,
  );
  bctx.clip();
  drawWatermarkLogo(bctx, state.watermarkImage);
  contentHooks.paintStaticContent(bctx, CONTENT_RECT);
  bctx.restore();

  drawRedHeader(bctx);
  drawBindingRings(bctx);

  popupRenderCache.staticBaseCanvas = canvas;
  popupRenderCache.dpr = dpr;
  popupRenderCache.watermark = state.watermarkImage;
  popupRenderCache.watermarkReady = watermarkReady;
  popupRenderCache.hasStaticHook = true;
  return canvas;
}

function drawHeaderCalendarControls(
  ctx: CanvasRenderingContext2D,
  state: PopupState,
  dpr: number,
): void {
  drawHeaderArrowButton(
    ctx,
    PREV_BUTTON_RECT,
    "prev",
    state.prevHovered,
    state.prevPressed,
  );
  drawHeaderArrowButton(
    ctx,
    NEXT_BUTTON_RECT,
    "next",
    state.nextHovered,
    state.nextPressed,
  );

  const cachedHeaderText = getHeaderTextCanvas(
    dpr,
    state.viewYear,
    state.viewMonth,
  );
  if (cachedHeaderText) {
    ctx.drawImage(
      cachedHeaderText,
      HEADER_RECT.x,
      HEADER_RECT.y,
      HEADER_RECT.w,
      HEADER_RECT.h,
    );
    return;
  }

  const monthName = MONTH_NAMES[state.viewMonth] ?? "";
  const yearLabel = String(state.viewYear);

  ctx.save();
  ctx.shadowColor = "rgba(0, 0, 0, 0.35)";
  ctx.shadowBlur = 2;
  ctx.shadowOffsetY = 1;

  // Left: bold uppercase month name centered between `<` and `>`
  ctx.font = '700 17px "Segoe UI", system-ui, -apple-system, sans-serif';
  ctx.fillStyle = "#FFFFFF";
  ctx.textAlign = "center";
  ctx.textBaseline = "middle";
  ctx.fillText(
    monthName,
    MONTH_LABEL_CENTER_X,
    HEADER_NAV_CENTER_Y + 0.5,
    MONTH_LABEL_MAX_WIDTH,
  );

  // Right: large bold 4-digit year clear of the top-right `x` close button
  ctx.font = '700 22px "Segoe UI", system-ui, -apple-system, sans-serif';
  ctx.fillStyle = "#FFFFFF";
  ctx.textAlign = "right";
  ctx.textBaseline = "middle";
  ctx.fillText(yearLabel, YEAR_RIGHT_X, HEADER_NAV_CENTER_Y + 0.5);

  ctx.restore();
}

function drawBindingRings(ctx: CanvasRenderingContext2D): void {
  const ringTop = CARD_RECT.y - RING_PROTRUDE_TOP; // 20.0
  const grommetY = CARD_RECT.y + RING_PENETRATE; // 65.0
  const ringBottom = grommetY + 2.5; // 67.5
  const ringHeight = ringBottom - ringTop; // 47.5
  const span = CARD_RECT.w - 2 * RING_INSET_X; // 280.0

  for (let i = 0; i < RING_COUNT; i++) {
    const cx = CARD_RECT.x + RING_INSET_X + (span * i) / (RING_COUNT - 1);
    const ringLeft = cx - RING_WIDTH / 2; // cx - 6.5

    // 1. Cast shadow onto header
    roundedRectPath(ctx, cx - 8.5, CARD_RECT.y + 1.0, 18.0, 24.0, 9.0);
    ctx.fillStyle = rgba255(0, 0, 0, 55);
    ctx.fill();

    // 2. Grommet outer recessed rim
    ctx.beginPath();
    ctx.arc(cx, grommetY, 12.0, 0, Math.PI * 2);
    const rimGrad = ctx.createLinearGradient(
      0,
      grommetY - 12.0,
      0,
      grommetY + 12.0,
    );
    rimGrad.addColorStop(0.0, rgba255(0, 0, 0, 110));
    rimGrad.addColorStop(1.0, rgba255(255, 140, 140, 42));
    ctx.fillStyle = rimGrad;
    ctx.fill();

    // 3. Dark hole interior
    ctx.beginPath();
    ctx.arc(cx, grommetY, GROMMET_RADIUS, 0, Math.PI * 2);
    const holeGrad = ctx.createRadialGradient(
      cx,
      grommetY + 1.5,
      0,
      cx,
      grommetY,
      GROMMET_RADIUS,
    );
    holeGrad.addColorStop(0.0, "#070203");
    holeGrad.addColorStop(0.75, "#100506");
    holeGrad.addColorStop(1.0, "#290708");
    ctx.fillStyle = holeGrad;
    ctx.fill();

    // 4. Vertical metallic ring capsule
    roundedRectPath(
      ctx,
      ringLeft,
      ringTop,
      RING_WIDTH,
      ringHeight,
      RING_WIDTH / 2,
    );

    const cylGrad = ctx.createLinearGradient(
      ringLeft,
      0,
      ringLeft + RING_WIDTH,
      0,
    );
    cylGrad.addColorStop(0.0, "#575D66");
    cylGrad.addColorStop(0.18, "#BDC5CE");
    cylGrad.addColorStop(0.36, "#F4F7FA");
    cylGrad.addColorStop(0.56, "#9AA2AC");
    cylGrad.addColorStop(0.82, "#676E78");
    cylGrad.addColorStop(1.0, "#3B4048");
    ctx.fillStyle = cylGrad;
    ctx.fill();

    const depthGrad = ctx.createLinearGradient(0, ringTop, 0, ringBottom);
    depthGrad.addColorStop(0.0, rgba255(255, 255, 255, 65));
    depthGrad.addColorStop(0.22, rgba255(255, 255, 255, 10));
    depthGrad.addColorStop(0.72, rgba255(0, 0, 0, 10));
    depthGrad.addColorStop(1.0, rgba255(0, 0, 0, 125));
    ctx.fillStyle = depthGrad;
    ctx.fill();

    // Specular highlight line clipped inside capsule
    ctx.save();
    roundedRectPath(
      ctx,
      ringLeft,
      ringTop,
      RING_WIDTH,
      ringHeight,
      RING_WIDTH / 2,
    );
    ctx.clip();

    const specX = ringLeft + RING_WIDTH * 0.34;
    const specTop = ringTop + 3.5;
    const specBottom = ringBottom - 4.0;
    const specGrad = ctx.createLinearGradient(0, specTop, 0, specBottom);
    specGrad.addColorStop(0.0, rgba255(255, 255, 255, 200));
    specGrad.addColorStop(0.5, rgba255(255, 255, 255, 130));
    specGrad.addColorStop(1.0, rgba255(255, 255, 255, 20));

    ctx.beginPath();
    ctx.moveTo(specX, specTop);
    ctx.lineTo(specX, specBottom);
    ctx.lineCap = "round";
    ctx.lineWidth = 1.4;
    ctx.strokeStyle = specGrad;
    ctx.stroke();
    ctx.restore();

    // Outer contour
    roundedRectPath(
      ctx,
      ringLeft,
      ringTop,
      RING_WIDTH,
      ringHeight,
      RING_WIDTH / 2,
    );
    ctx.lineWidth = 0.9;
    ctx.strokeStyle = rgba255(18, 20, 24, 150);
    ctx.stroke();
  }
}

function drawCloseButton(
  ctx: CanvasRenderingContext2D,
  hovered: boolean,
  pressed: boolean,
): void {
  if (pressed) {
    ctx.beginPath();
    ctx.arc(CLOSE_CENTER_X, CLOSE_CENTER_Y, CLOSE_RADIUS, 0, Math.PI * 2);
    ctx.fillStyle = rgba255(0, 0, 0, 95);
    ctx.fill();
  } else if (hovered) {
    ctx.beginPath();
    ctx.arc(CLOSE_CENTER_X, CLOSE_CENTER_Y, CLOSE_RADIUS, 0, Math.PI * 2);
    ctx.fillStyle = rgba255(0, 0, 0, 55);
    ctx.fill();

    ctx.beginPath();
    ctx.arc(CLOSE_CENTER_X, CLOSE_CENTER_Y, CLOSE_RADIUS - 0.5, 0, Math.PI * 2);
    ctx.lineWidth = 1.0;
    ctx.strokeStyle = rgba255(255, 255, 255, 45);
    ctx.stroke();
  }

  const inset = 9.0;
  const shiftY = pressed ? 0.5 : 0.0;
  const x1 = CLOSE_BUTTON_RECT.x + inset;
  const x2 = CLOSE_BUTTON_RECT.x + CLOSE_BUTTON_RECT.w - inset;
  const y1 = CLOSE_BUTTON_RECT.y + inset + shiftY;
  const y2 = CLOSE_BUTTON_RECT.y + CLOSE_BUTTON_RECT.h - inset + shiftY;

  const alpha = pressed ? 245 : hovered ? 235 : 170;
  ctx.beginPath();
  ctx.moveTo(x1, y1);
  ctx.lineTo(x2, y2);
  ctx.moveTo(x2, y1);
  ctx.lineTo(x1, y2);
  ctx.lineCap = "round";
  ctx.lineWidth = 1.85;
  ctx.strokeStyle = rgba255(255, 255, 255, alpha);
  ctx.stroke();
}

function drawPillButton(
  ctx: CanvasRenderingContext2D,
  label: string,
  state: PopupState,
  dpr: number,
): void {
  const pressed = state.pillPressed;
  const pillRect = getPillRect(pressed);

  // Multi-layer drop shadow underneath (cached per state & DPI)
  const cachedShadow = getPillShadowSprite(pressed, dpr);
  if (cachedShadow) {
    ctx.drawImage(
      cachedShadow.canvas,
      cachedShadow.logicalX,
      cachedShadow.logicalY,
      cachedShadow.logicalW,
      cachedShadow.logicalH,
    );
  } else {
    const layers = pressed ? 8 : 13;
    const maxSpread = pressed ? 7.0 : 13.0;
    const offsetY = pressed ? 3.0 : 7.0;
    const baseAlpha = pressed ? 24.0 : 28.0;

    for (let i = layers; i >= 1; i--) {
      const ratio = i / layers;
      const spread = maxSpread * ratio;
      const alpha = Math.round(Math.pow(1.0 - ratio, 2) * baseAlpha);
      if (alpha <= 0) continue;

      const sx = pillRect.x - 0.75 * spread;
      const sy = pillRect.y - 0.35 * spread + offsetY;
      const sw = pillRect.w + 1.5 * spread;
      const sh = pillRect.h + 1.35 * spread;
      const sr = sh / 2;

      roundedRectPath(ctx, sx, sy, sw, sh, sr);
      ctx.fillStyle = rgba255(0, 0, 0, alpha);
      ctx.fill();
    }
  }

  // Pill body vertical fill gradient
  roundedRectPath(ctx, pillRect.x, pillRect.y, pillRect.w, pillRect.h, PILL_RADIUS);
  const fillGrad = ctx.createLinearGradient(
    0,
    pillRect.y,
    0,
    pillRect.y + pillRect.h,
  );

  if (pressed) {
    fillGrad.addColorStop(0.0, PILL_GRADIENT_PRESSED[0]);
    fillGrad.addColorStop(0.48, PILL_GRADIENT_PRESSED[1]);
    fillGrad.addColorStop(1.0, PILL_GRADIENT_PRESSED[2]);
  } else {
    const t = state.pillHoverProgress;
    fillGrad.addColorStop(
      0.0,
      lerpRgb(PILL_GRADIENT_NORMAL[0], PILL_GRADIENT_HOVER[0], t),
    );
    fillGrad.addColorStop(
      0.48,
      lerpRgb(PILL_GRADIENT_NORMAL[1], PILL_GRADIENT_HOVER[1], t),
    );
    fillGrad.addColorStop(
      1.0,
      lerpRgb(PILL_GRADIENT_NORMAL[2], PILL_GRADIENT_HOVER[2], t),
    );
  }
  ctx.fillStyle = fillGrad;
  ctx.fill();

  // Top inner specular rim (1px inset, 1.4px stroke)
  const specGrad = ctx.createLinearGradient(
    0,
    pillRect.y + 1.0,
    0,
    pillRect.y + pillRect.h - 1.0,
  );
  specGrad.addColorStop(0.0, rgba255(255, 255, 255, pressed ? 80 : 145));
  specGrad.addColorStop(0.45, rgba255(255, 255, 255, 0));
  specGrad.addColorStop(1.0, rgba255(255, 255, 255, 0));

  roundedRectPath(
    ctx,
    pillRect.x + 1.0,
    pillRect.y + 1.0,
    pillRect.w - 2.0,
    pillRect.h - 2.0,
    PILL_RADIUS - 1.0,
  );
  ctx.lineWidth = 1.4;
  ctx.strokeStyle = specGrad;
  ctx.stroke();

  // Outer border
  roundedRectPath(ctx, pillRect.x, pillRect.y, pillRect.w, pillRect.h, PILL_RADIUS);
  ctx.lineWidth = 1.0;
  ctx.strokeStyle = rgba255(130, 78, 0, 110);
  ctx.stroke();

  // Centered label text: Segoe UI 11pt (~14.67px) SemiBold (600), #1F1500
  ctx.font = '600 14.67px "Segoe UI", system-ui, -apple-system, sans-serif';
  ctx.fillStyle = "#1F1500";
  ctx.textAlign = "center";
  ctx.textBaseline = "middle";
  ctx.fillText(
    label,
    pillRect.x + pillRect.w / 2,
    pillRect.y + pillRect.h / 2 + 0.5,
  );
}

export function renderPopup(
  ctx: CanvasRenderingContext2D,
  dpr: number,
  state: PopupState,
  pillLabel: string,
  contentHooks: ContentHooks,
  now: number = performance.now(),
): void {
  const staticBase = getStaticBaseCanvas(dpr, state, contentHooks);
  if (staticBase && contentHooks.paintDynamicContent) {
    ctx.setTransform(1, 0, 0, 1, 0, 0);
    ctx.clearRect(0, 0, staticBase.width, staticBase.height);
    ctx.drawImage(staticBase, 0, 0);
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);

    ctx.save();
    bottomRoundedRectPath(
      ctx,
      BODY_RECT.x,
      BODY_RECT.y,
      BODY_RECT.w,
      BODY_RECT.h,
      CARD_RADIUS,
    );
    ctx.clip();
    contentHooks.paintDynamicContent(ctx, CONTENT_RECT, now);
    ctx.restore();
  } else {
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    ctx.clearRect(0, 0, WINDOW_WIDTH, WINDOW_HEIGHT);

    drawCardDropShadow(ctx);
    drawDarkBody(ctx, state, contentHooks, now);
    drawRedHeader(ctx);
    drawBindingRings(ctx);
  }

  drawHeaderCalendarControls(ctx, state, dpr);
  drawCloseButton(ctx, state.closeHovered, state.closePressed);
  drawPillButton(ctx, pillLabel, state, dpr);
}
