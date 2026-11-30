import type { Point, Rect } from "./types";

export interface RgbColor {
  readonly r: number;
  readonly g: number;
  readonly b: number;
}

export function rgba255(r: number, g: number, b: number, a255: number): string {
  const alpha = Math.max(0, Math.min(255, a255)) / 255;
  return `rgba(${r}, ${g}, ${b}, ${alpha.toFixed(4)})`;
}

export function hexToRgb(hex: string): RgbColor {
  const clean = hex.startsWith("#") ? hex.slice(1) : hex;
  const num = parseInt(clean, 16);
  return {
    r: (num >> 16) & 0xff,
    g: (num >> 8) & 0xff,
    b: num & 0xff,
  };
}

export function lerpRgb(a: RgbColor, b: RgbColor, t: number): string {
  const clamped = Math.max(0, Math.min(1, t));
  const r = Math.round(a.r + (b.r - a.r) * clamped);
  const g = Math.round(a.g + (b.g - a.g) * clamped);
  const bl = Math.round(a.b + (b.b - a.b) * clamped);
  return `rgb(${r}, ${g}, ${bl})`;
}

/** Trace a uniformly rounded rectangle path. */
export function roundedRectPath(
  ctx: CanvasRenderingContext2D,
  x: number,
  y: number,
  w: number,
  h: number,
  radius: number,
): void {
  const r = Math.max(0, Math.min(radius, w / 2, h / 2));
  ctx.beginPath();
  ctx.moveTo(x + r, y);
  ctx.lineTo(x + w - r, y);
  ctx.arcTo(x + w, y, x + w, y + r, r);
  ctx.lineTo(x + w, y + h - r);
  ctx.arcTo(x + w, y + h, x + w - r, y + h, r);
  ctx.lineTo(x + r, y + h);
  ctx.arcTo(x, y + h, x, y + h - r, r);
  ctx.lineTo(x, y + r);
  ctx.arcTo(x, y, x + r, y, r);
  ctx.closePath();
}

/** Trace a rectangle with rounded top corners and square bottom corners. */
export function topRoundedRectPath(
  ctx: CanvasRenderingContext2D,
  x: number,
  y: number,
  w: number,
  h: number,
  radius: number,
): void {
  const r = Math.max(0, Math.min(radius, w / 2, h));
  ctx.beginPath();
  ctx.moveTo(x + r, y);
  ctx.lineTo(x + w - r, y);
  ctx.arcTo(x + w, y, x + w, y + r, r);
  ctx.lineTo(x + w, y + h);
  ctx.lineTo(x, y + h);
  ctx.lineTo(x, y + r);
  ctx.arcTo(x, y, x + r, y, r);
  ctx.closePath();
}

/** Trace a rectangle with square top corners and rounded bottom corners. */
export function bottomRoundedRectPath(
  ctx: CanvasRenderingContext2D,
  x: number,
  y: number,
  w: number,
  h: number,
  radius: number,
): void {
  const r = Math.max(0, Math.min(radius, w / 2, h));
  ctx.beginPath();
  ctx.moveTo(x, y);
  ctx.lineTo(x + w, y);
  ctx.lineTo(x + w, y + h - r);
  ctx.arcTo(x + w, y + h, x + w - r, y + h, r);
  ctx.lineTo(x + r, y + h);
  ctx.arcTo(x, y + h, x, y + h - r, r);
  ctx.lineTo(x, y);
  ctx.closePath();
}

/** Strict circular hit-test (used for the visible circular close button). */
export function isPointInCircle(
  pt: Point,
  cx: number,
  cy: number,
  radius: number,
): boolean {
  const dx = pt.x - cx;
  const dy = pt.y - cy;
  return dx * dx + dy * dy <= radius * radius;
}

/** Strict stadium/pill hit-test excluding outer shadow padding. */
export function isPointInPill(pt: Point, rect: Rect, radius: number): boolean {
  if (
    pt.x < rect.x ||
    pt.x > rect.x + rect.w ||
    pt.y < rect.y ||
    pt.y > rect.y + rect.h
  ) {
    return false;
  }
  const r = Math.min(radius, rect.w / 2, rect.h / 2);
  const innerLeft = rect.x + r;
  const innerRight = rect.x + rect.w - r;
  const innerTop = rect.y + r;
  const innerBottom = rect.y + rect.h - r;

  const clampedX = Math.max(innerLeft, Math.min(innerRight, pt.x));
  const clampedY = Math.max(innerTop, Math.min(innerBottom, pt.y));

  // Point is inside a corner quadrant only if it lies outside the inner core.
  if (
    (pt.x < innerLeft || pt.x > innerRight) &&
    (pt.y < innerTop || pt.y > innerBottom)
  ) {
    const dx = pt.x - clampedX;
    const dy = pt.y - clampedY;
    return dx * dx + dy * dy <= r * r;
  }

  return true;
}

/** Strict hit-test for a rectangle with rounded top corners and square bottom. */
export function isPointInTopRoundedRect(
  pt: Point,
  rect: Rect,
  radius: number,
): boolean {
  if (
    pt.x < rect.x ||
    pt.x > rect.x + rect.w ||
    pt.y < rect.y ||
    pt.y > rect.y + rect.h
  ) {
    return false;
  }
  const r = Math.min(radius, rect.w / 2, rect.h);
  const topEdge = rect.y + r;
  if (pt.y >= topEdge) {
    return true;
  }
  const innerLeft = rect.x + r;
  const innerRight = rect.x + rect.w - r;
  if (pt.x >= innerLeft && pt.x <= innerRight) {
    return true;
  }
  const cx = pt.x < innerLeft ? innerLeft : innerRight;
  const dx = pt.x - cx;
  const dy = pt.y - topEdge;
  return dx * dx + dy * dy <= r * r;
}

export function isPointInRect(pt: Point, rect: Rect): boolean {
  return (
    pt.x >= rect.x &&
    pt.x <= rect.x + rect.w &&
    pt.y >= rect.y &&
    pt.y <= rect.y + rect.h
  );
}
