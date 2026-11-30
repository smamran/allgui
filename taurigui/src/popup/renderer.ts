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

/** Hit-test interactive targets strictly within their visible geometry. */
export function hitTestPopup(
  pt: Point,
  state: PopupState,
  contentHooks: ContentHooks,
): HitTarget {
  if (isPointInCircle(pt, CLOSE_CENTER_X, CLOSE_CENTER_Y, CLOSE_RADIUS)) {
    return "close";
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

function drawDarkBody(
  ctx: CanvasRenderingContext2D,
  contentHooks: ContentHooks,
): void {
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

  // Modular content hook clipped inside contentRect
  ctx.save();
  ctx.beginPath();
  ctx.rect(CONTENT_RECT.x, CONTENT_RECT.y, CONTENT_RECT.w, CONTENT_RECT.h);
  ctx.clip();
  contentHooks.paintContent(ctx, CONTENT_RECT);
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
): void {
  const pressed = state.pillPressed;
  const pillRect = getPillRect(pressed);

  // Multi-layer drop shadow underneath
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
): void {
  ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
  ctx.clearRect(0, 0, WINDOW_WIDTH, WINDOW_HEIGHT);

  drawCardDropShadow(ctx);
  drawDarkBody(ctx, contentHooks);
  drawRedHeader(ctx);
  drawBindingRings(ctx);
  drawCloseButton(ctx, state.closeHovered, state.closePressed);
  drawPillButton(ctx, pillLabel, state);
}
