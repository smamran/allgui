import {
  CalendarCell,
  CalendarDate,
  GlitterState,
  MONTH_NAMES,
} from './calendar';
import {
  BODY_RECT,
  BODY_THEME,
  CALENDAR_SPEC,
  CARD_CORNER_RADIUS,
  CARD_RECT,
  CARD_SHADOW_SPEC,
  CLOSE_BUTTON_SPEC,
  CONTENT_RECT,
  GLITTER_SPEC,
  HEADER_NAV_SPEC,
  HEADER_RECT,
  HEADER_THEME,
  PILL_BUTTON_SPEC,
  Point,
  RINGS_SPEC,
  Rect,
  WATERMARK_SPEC,
  WINDOW_SIZE,
  lerpRgbColor,
  rgba,
} from './theme';

export interface PopupRenderState {
  closeHovered: boolean;
  closePressed: boolean;
  prevHovered: boolean;
  prevPressed: boolean;
  nextHovered: boolean;
  nextPressed: boolean;
  pillHovered: boolean;
  pillPressed: boolean;
  /** Smooth 0..1 interpolation factor for pill hover state (~140ms transition). */
  pillHoverProgress: number;
  pillLabel: string;
  viewYear: number;
  viewMonth: number;
  today: CalendarDate;
  selectedDate: CalendarDate | null;
  hoveredDay: number | null;
  cells: readonly CalendarCell[];
  logoImage: HTMLImageElement | null;
  glitter: GlitterState | null;
}

export interface RingGeometry {
  cx: number;
  ringLeft: number;
  ringTop: number;
  grommetY: number;
  ringBottom: number;
}

const DAY_LABELS: readonly string[] = Array.from({ length: 32 }, (_, day) =>
  day === 0 ? '' : String(day)
);

const STAR_UNIT_PATH: Path2D | null =
  typeof Path2D !== 'undefined'
    ? (() => {
        const path = new Path2D();
        const innerRadius = 0.27;
        for (let i = 0; i < 8; i++) {
          const angle = (i * Math.PI) / 4;
          const r = i % 2 === 0 ? 1.0 : innerRadius;
          const px = Math.cos(angle) * r;
          const py = Math.sin(angle) * r;
          if (i === 0) {
            path.moveTo(px, py);
          } else {
            path.lineTo(px, py);
          }
        }
        path.closePath();
        return path;
      })()
    : null;

interface CachedPillShadowSprite {
  canvas: HTMLCanvasElement;
  offsetX: number;
  offsetY: number;
  logicalW: number;
  logicalH: number;
}

interface RendererCache {
  dpr: number;
  hasLogo: boolean;
  staticBaseCanvas: HTMLCanvasElement | null;
  pillShadowNormal: CachedPillShadowSprite | null;
  pillShadowPressed: CachedPillShadowSprite | null;
  glitterGlowCanvas: HTMLCanvasElement | null;
  headerTextCanvas: HTMLCanvasElement | null;
  headerTextYear: number;
  headerTextMonth: number;
  headerTextDpr: number;
}

const rendererCache: RendererCache = {
  dpr: 0,
  hasLogo: false,
  staticBaseCanvas: null,
  pillShadowNormal: null,
  pillShadowPressed: null,
  glitterGlowCanvas: null,
  headerTextCanvas: null,
  headerTextYear: -1,
  headerTextMonth: -1,
  headerTextDpr: 0,
};

function isLogoReady(logoImage: HTMLImageElement | null): logoImage is HTMLImageElement {
  return Boolean(logoImage && logoImage.complete && logoImage.naturalWidth > 0);
}

function createCanvasLayer(logicalW: number, logicalH: number, dpr: number): HTMLCanvasElement | null {
  if (typeof document === 'undefined') {
    return null;
  }
  const canvas = document.createElement('canvas');
  canvas.width = Math.max(1, Math.round(logicalW * dpr));
  canvas.height = Math.max(1, Math.round(logicalH * dpr));
  return canvas;
}

function buildPillShadowSprite(dpr: number, pressed: boolean): CachedPillShadowSprite | null {
  const shadowCfg = pressed ? PILL_BUTTON_SPEC.shadowPressed : PILL_BUTTON_SPEC.shadowNormal;
  const { width, height } = PILL_BUTTON_SPEC.rect;
  const { radius } = PILL_BUTTON_SPEC;
  const padLeft = Math.ceil(0.75 * shadowCfg.maxSpread) + 4;
  const padTop = Math.ceil(Math.max(0, 0.35 * shadowCfg.maxSpread - shadowCfg.offsetY)) + 4;
  const padRight = padLeft;
  const padBottom = Math.ceil(shadowCfg.maxSpread + Math.max(0, shadowCfg.offsetY)) + 4;

  const logicalW = width + padLeft + padRight;
  const logicalH = height + padTop + padBottom;
  const canvas = createCanvasLayer(logicalW, logicalH, dpr);
  if (!canvas) {
    return null;
  }
  const sCtx = canvas.getContext('2d', { alpha: true });
  if (!sCtx) {
    return null;
  }
  sCtx.setTransform(dpr, 0, 0, dpr, 0, 0);

  for (let i = shadowCfg.layers; i >= 1; i--) {
    const ratio = i / shadowCfg.layers;
    const spread = shadowCfg.maxSpread * ratio;
    const alpha = Math.round(Math.pow(1.0 - ratio, 2) * shadowCfg.baseAlpha);
    if (alpha <= 0) {
      continue;
    }
    const left = padLeft - 0.75 * spread;
    const top = padTop - 0.35 * spread + shadowCfg.offsetY;
    const right = padLeft + width + 0.75 * spread;
    const bottom = padTop + height + spread + shadowCfg.offsetY;
    const r = radius + 0.45 * spread;

    traceRoundedRect(sCtx, left, top, right - left, bottom - top, r, r);
    sCtx.fillStyle = rgba(0, 0, 0, alpha);
    sCtx.fill();
  }

  return {
    canvas,
    offsetX: -padLeft,
    offsetY: -padTop,
    logicalW,
    logicalH,
  };
}

function buildGlitterGlowSprite(dpr: number): HTMLCanvasElement | null {
  const logicalSize = 160;
  const half = logicalSize / 2;
  const canvas = createCanvasLayer(logicalSize, logicalSize, dpr);
  if (!canvas) {
    return null;
  }
  const gCtx = canvas.getContext('2d', { alpha: true });
  if (!gCtx) {
    return null;
  }
  gCtx.setTransform(dpr, 0, 0, dpr, 0, 0);
  const grad = gCtx.createRadialGradient(half, half, 4.8, half, half, 72);
  grad.addColorStop(0.0, rgba(255, 248, 220, 255));
  grad.addColorStop(0.35, rgba(255, 226, 77, 210));
  grad.addColorStop(0.7, rgba(255, 193, 7, 115));
  grad.addColorStop(1.0, rgba(255, 193, 7, 0));
  gCtx.beginPath();
  gCtx.arc(half, half, 72, 0, Math.PI * 2);
  gCtx.fillStyle = grad;
  gCtx.fill();
  return canvas;
}

/**
 * Computes the exact center X and vertical coordinates for all 4 binding rings.
 */
export function getRingGeometries(): RingGeometry[] {
  const usableSpan = CARD_RECT.width - RINGS_SPEC.horizontalInset * 2;
  const step = usableSpan / (RINGS_SPEC.count - 1);
  const ringTop = CARD_RECT.y - RINGS_SPEC.ringProtrudeTop;
  const grommetY = CARD_RECT.y + RINGS_SPEC.ringPenetrate;
  const ringBottom = grommetY + RINGS_SPEC.ringBottomExtra;

  const rings: RingGeometry[] = [];
  for (let i = 0; i < RINGS_SPEC.count; i++) {
    const cx = CARD_RECT.x + RINGS_SPEC.horizontalInset + i * step;
    rings.push({
      cx,
      ringLeft: cx - RINGS_SPEC.ringWidth / 2,
      ringTop,
      grommetY,
      ringBottom,
    });
  }
  return rings;
}

const RING_GEOMETRIES = getRingGeometries();

/**
 * Builds a rounded-rectangle path with independent corner radii.
 */
function traceRoundedRect(
  ctx: CanvasRenderingContext2D,
  x: number,
  y: number,
  width: number,
  height: number,
  topRadius: number,
  bottomRadius: number
): void {
  const tr = Math.min(topRadius, width / 2, height / 2);
  const br = Math.min(bottomRadius, width / 2, height / 2);
  const right = x + width;
  const bottom = y + height;

  ctx.beginPath();
  ctx.moveTo(x + tr, y);
  ctx.lineTo(right - tr, y);
  if (tr > 0) {
    ctx.arcTo(right, y, right, y + tr, tr);
  } else {
    ctx.lineTo(right, y);
  }
  ctx.lineTo(right, bottom - br);
  if (br > 0) {
    ctx.arcTo(right, bottom, right - br, bottom, br);
  } else {
    ctx.lineTo(right, bottom);
  }
  ctx.lineTo(x + br, bottom);
  if (br > 0) {
    ctx.arcTo(x, bottom, x, bottom - br, br);
  } else {
    ctx.lineTo(x, bottom);
  }
  ctx.lineTo(x, y + tr);
  if (tr > 0) {
    ctx.arcTo(x, y, x + tr, y, tr);
  } else {
    ctx.lineTo(x, y);
  }
  ctx.closePath();
}

/**
 * Exact rounded-rectangle point-in-shape test using corner circle distances.
 */
export function isPointInRoundedRect(
  pt: Point,
  rect: Rect,
  topRadius: number,
  bottomRadius: number
): boolean {
  if (
    pt.x < rect.x ||
    pt.x > rect.x + rect.width ||
    pt.y < rect.y ||
    pt.y > rect.y + rect.height
  ) {
    return false;
  }

  const rTop = Math.min(topRadius, rect.width / 2, rect.height / 2);
  const rBottom = Math.min(bottomRadius, rect.width / 2, rect.height / 2);
  const right = rect.x + rect.width;
  const bottom = rect.y + rect.height;

  // Top-left corner
  if (rTop > 0 && pt.x < rect.x + rTop && pt.y < rect.y + rTop) {
    const dx = pt.x - (rect.x + rTop);
    const dy = pt.y - (rect.y + rTop);
    return dx * dx + dy * dy <= rTop * rTop;
  }
  // Top-right corner
  if (rTop > 0 && pt.x > right - rTop && pt.y < rect.y + rTop) {
    const dx = pt.x - (right - rTop);
    const dy = pt.y - (rect.y + rTop);
    return dx * dx + dy * dy <= rTop * rTop;
  }
  // Bottom-left corner
  if (rBottom > 0 && pt.x < rect.x + rBottom && pt.y > bottom - rBottom) {
    const dx = pt.x - (rect.x + rBottom);
    const dy = pt.y - (bottom - rBottom);
    return dx * dx + dy * dy <= rBottom * rBottom;
  }
  // Bottom-right corner
  if (rBottom > 0 && pt.x > right - rBottom && pt.y > bottom - rBottom) {
    const dx = pt.x - (right - rBottom);
    const dy = pt.y - (bottom - rBottom);
    return dx * dx + dy * dy <= rBottom * rBottom;
  }

  return true;
}

/**
 * Exact circular hit-test for the top-right close ("X") button.
 */
export function hitTestCloseButton(pt: Point): boolean {
  const r = CLOSE_BUTTON_SPEC.size / 2;
  const cx = CLOSE_BUTTON_SPEC.rect.x + r;
  const cy = CLOSE_BUTTON_SPEC.rect.y + r;
  const dx = pt.x - cx;
  const dy = pt.y - cy;
  return dx * dx + dy * dy <= r * r;
}

/**
 * Exact capsule/pill hit-test for the bottom overlapping yellow pill button.
 */
export function hitTestPillButton(pt: Point, pressed = false): boolean {
  const rect: Rect = {
    x: PILL_BUTTON_SPEC.rect.x,
    y: PILL_BUTTON_SPEC.rect.y + (pressed ? PILL_BUTTON_SPEC.pressedOffsetY : 0),
    width: PILL_BUTTON_SPEC.rect.width,
    height: PILL_BUTTON_SPEC.rect.height,
  };
  return isPointInRoundedRect(pt, rect, PILL_BUTTON_SPEC.radius, PILL_BUTTON_SPEC.radius);
}

/**
 * Exact circular hit-test for the header previous-month ("<") button.
 */
export function hitTestPrevMonthButton(pt: Point): boolean {
  const { prevButtonRect, buttonRadius } = HEADER_NAV_SPEC;
  const cx = prevButtonRect.x + prevButtonRect.width / 2;
  const cy = prevButtonRect.y + prevButtonRect.height / 2;
  const dx = pt.x - cx;
  const dy = pt.y - cy;
  return dx * dx + dy * dy <= buttonRadius * buttonRadius;
}

/**
 * Exact circular hit-test for the header next-month (">") button.
 */
export function hitTestNextMonthButton(pt: Point): boolean {
  const { nextButtonRect, buttonRadius } = HEADER_NAV_SPEC;
  const cx = nextButtonRect.x + nextButtonRect.width / 2;
  const cy = nextButtonRect.y + nextButtonRect.height / 2;
  const dx = pt.x - cx;
  const dy = pt.y - cy;
  return dx * dx + dy * dy <= buttonRadius * buttonRadius;
}

/**
 * Hit-test for dragging the popup by the red header band (excluding interactive buttons).
 */
export function hitTestHeaderDrag(pt: Point): boolean {
  if (
    hitTestCloseButton(pt) ||
    hitTestPrevMonthButton(pt) ||
    hitTestNextMonthButton(pt)
  ) {
    return false;
  }
  return isPointInRoundedRect(pt, HEADER_RECT, CARD_CORNER_RADIUS, 0);
}

/**
 * Hit-tests interactive day cells inside the middle dark content area.
 * Returns the day number (1..31) if hovering/clicking an active day pill, or null.
 */
export function hitTestCalendarDay(
  pt: Point,
  cells: readonly CalendarCell[]
): number | null {
  for (const cell of cells) {
    if (
      isPointInRoundedRect(
        pt,
        cell.pillRect,
        CALENDAR_SPEC.pillRadius,
        CALENDAR_SPEC.pillRadius
      )
    ) {
      return cell.day;
    }
  }
  return null;
}

/**
 * Extension hook for hit-testing interactive cells inside the middle dark content area.
 */
export function hitTestContent(pt: Point, contentRect: Rect = CONTENT_RECT): boolean {
  return (
    pt.x >= contentRect.x &&
    pt.x <= contentRect.x + contentRect.width &&
    pt.y >= contentRect.y &&
    pt.y <= contentRect.y + contentRect.height
  );
}

/**
 * Returns true if the cursor is over any visible element of the popup
 * (card body/header, protruding top binding rings, or bottom pill button),
 * and false when hovering pure transparent outer padding / shadow margins.
 */
export function hitTestVisiblePopup(pt: Point, pillPressed = false): boolean {
  if (isPointInRoundedRect(pt, CARD_RECT, CARD_CORNER_RADIUS, CARD_CORNER_RADIUS)) {
    return true;
  }

  if (hitTestPillButton(pt, pillPressed)) {
    return true;
  }

  for (const ring of RING_GEOMETRIES) {
    const ringRect: Rect = {
      x: ring.ringLeft,
      y: ring.ringTop,
      width: RINGS_SPEC.ringWidth,
      height: ring.ringBottom - ring.ringTop,
    };
    if (
      isPointInRoundedRect(
        pt,
        ringRect,
        RINGS_SPEC.ringCornerRadius,
        RINGS_SPEC.ringCornerRadius
      )
    ) {
      return true;
    }
  }

  return false;
}

/**
 * Renders the 18-layer concentric outer drop shadow underneath the card.
 */
function paintCardShadow(ctx: CanvasRenderingContext2D): void {
  ctx.save();
  const {
    layers,
    maxSpread,
    offsetY,
    baseAlpha,
    expandXFactor,
    expandTopFactor,
    expandBottomFactor,
    radiusSpreadFactor,
  } = CARD_SHADOW_SPEC;

  for (let i = layers; i >= 1; i--) {
    const ratio = i / layers;
    const spread = maxSpread * ratio;
    const alpha = Math.round(Math.pow(1.0 - ratio, 2) * baseAlpha);
    if (alpha <= 0) {
      continue;
    }

    const left = CARD_RECT.x - expandXFactor * spread;
    const top = CARD_RECT.y - expandTopFactor * spread + offsetY;
    const right = CARD_RECT.x + CARD_RECT.width + expandXFactor * spread;
    const bottom = CARD_RECT.y + CARD_RECT.height + expandBottomFactor * spread + offsetY;
    const radius = CARD_CORNER_RADIUS + radiusSpreadFactor * spread;

    traceRoundedRect(ctx, left, top, right - left, bottom - top, radius, radius);
    ctx.fillStyle = rgba(0, 0, 0, alpha);
    ctx.fill();
  }
  ctx.restore();
}

/**
 * Renders the dark lower card body (`y: 124 .. 566`) with top seam and subtle edge highlight.
 */
function paintCardBody(ctx: CanvasRenderingContext2D): void {
  ctx.save();
  const { x, y, width, height } = BODY_RECT;

  traceRoundedRect(ctx, x, y, width, height, 0, CARD_CORNER_RADIUS);
  const grad = ctx.createLinearGradient(0, y, 0, y + height);
  grad.addColorStop(0, BODY_THEME.gradientTop);
  grad.addColorStop(1, BODY_THEME.gradientBottom);
  ctx.fillStyle = grad;
  ctx.fill();

  // 1px subtle top seam highlight at y = 124.5
  ctx.beginPath();
  ctx.moveTo(x + BODY_THEME.innerBorderInset, y + 0.5);
  ctx.lineTo(x + width - BODY_THEME.innerBorderInset, y + 0.5);
  ctx.lineWidth = 1;
  ctx.strokeStyle = BODY_THEME.topSeamHighlight;
  ctx.stroke();

  // 1px subtle inner border along left, bottom rounded arc, and right edges (0.6px inset)
  const inset = BODY_THEME.innerBorderInset;
  const r = CARD_CORNER_RADIUS - inset;
  const innerLeft = x + inset;
  const innerRight = x + width - inset;
  const innerBottom = y + height - inset;

  ctx.beginPath();
  ctx.moveTo(innerLeft, y);
  ctx.lineTo(innerLeft, innerBottom - r);
  ctx.arcTo(innerLeft, innerBottom, innerLeft + r, innerBottom, r);
  ctx.lineTo(innerRight - r, innerBottom);
  ctx.arcTo(innerRight, innerBottom, innerRight, innerBottom - r, r);
  ctx.lineTo(innerRight, y);
  ctx.lineWidth = 1;
  ctx.strokeStyle = BODY_THEME.innerBorder;
  ctx.stroke();

  ctx.restore();
}

/**
 * Renders the faded project logo watermark centered inside the dark card body
 * behind all calendar text.
 */
function paintWatermark(
  ctx: CanvasRenderingContext2D,
  logoImage: HTMLImageElement | null
): void {
  if (!logoImage || !logoImage.complete || logoImage.naturalWidth <= 0) {
    return;
  }

  ctx.save();
  traceRoundedRect(
    ctx,
    BODY_RECT.x,
    BODY_RECT.y,
    BODY_RECT.width,
    BODY_RECT.height,
    0,
    CARD_CORNER_RADIUS
  );
  ctx.clip();

  const half = WATERMARK_SPEC.size / 2;
  ctx.globalAlpha = WATERMARK_SPEC.opacity;
  ctx.drawImage(
    logoImage,
    WATERMARK_SPEC.centerX - half,
    WATERMARK_SPEC.centerY - half,
    WATERMARK_SPEC.size,
    WATERMARK_SPEC.size
  );
  ctx.restore();
}

/**
 * Draws a 4-point concave sparkle star centered at `(cx, cy)`.
 */
function drawFourPointStar(
  ctx: CanvasRenderingContext2D,
  cx: number,
  cy: number,
  outerRadius: number,
  rotation: number,
  color: string,
  alpha: number
): void {
  if (alpha <= 0.005 || outerRadius <= 0.2) {
    return;
  }
  const innerRadius = outerRadius * 0.27;
  ctx.save();
  ctx.translate(cx, cy);
  ctx.rotate(rotation);
  ctx.globalAlpha = Math.max(0, Math.min(1, alpha));
  ctx.beginPath();
  for (let i = 0; i < 8; i++) {
    const angle = (i * Math.PI) / 4;
    const r = i % 2 === 0 ? outerRadius : innerRadius;
    const px = Math.cos(angle) * r;
    const py = Math.sin(angle) * r;
    if (i === 0) {
      ctx.moveTo(px, py);
    } else {
      ctx.lineTo(px, py);
    }
  }
  ctx.closePath();
  ctx.fillStyle = color;
  ctx.fill();
  ctx.restore();
}

function paintWeekdayHeader(ctx: CanvasRenderingContext2D): void {
  ctx.save();
  const {
    columns,
    weekdayLabels,
    weekdayRowTop,
    weekdayRowHeight,
    weekdayFont,
    cellWidth,
    dividerY,
    dividerColor,
  } = CALENDAR_SPEC;
  const weekdayCenterY = weekdayRowTop + weekdayRowHeight / 2;

  ctx.font = weekdayFont;
  ctx.textAlign = 'center';
  ctx.textBaseline = 'middle';

  for (let col = 0; col < columns; col++) {
    const cx = CONTENT_RECT.x + col * cellWidth + cellWidth / 2;
    ctx.fillStyle =
      col === 0 ? CALENDAR_SPEC.sundayColor : CALENDAR_SPEC.mutedWeekdayColor;
    ctx.fillText(weekdayLabels[col], cx, weekdayCenterY);
  }

  ctx.beginPath();
  ctx.moveTo(CONTENT_RECT.x + 4, dividerY);
  ctx.lineTo(CONTENT_RECT.x + CONTENT_RECT.width - 4, dividerY);
  ctx.lineWidth = 1;
  ctx.strokeStyle = dividerColor;
  ctx.stroke();
  ctx.restore();
}

function paintDayGrid(
  ctx: CanvasRenderingContext2D,
  state: PopupRenderState
): void {
  ctx.save();
  const { pillRadius } = CALENDAR_SPEC;

  // Day cells (1..days_in_month)
  const isViewingCurrentMonth =
    state.viewYear === state.today.year && state.viewMonth === state.today.month;

  for (const cell of state.cells) {
    const isToday = isViewingCurrentMonth && cell.day === state.today.day;
    const isSelected =
      state.selectedDate !== null &&
      state.selectedDate.year === state.viewYear &&
      state.selectedDate.month === state.viewMonth &&
      state.selectedDate.day === cell.day;
    const isHovered = state.hoveredDay === cell.day;
    const isSunday = cell.col === 0;

    // Cell pill background / accent ring
    if (isToday) {
      if (isSelected) {
        // Soft outer amber halo for focused today cell
        ctx.save();
        traceRoundedRect(
          ctx,
          cell.pillRect.x - 2,
          cell.pillRect.y - 2,
          cell.pillRect.width + 4,
          cell.pillRect.height + 4,
          pillRadius + 2,
          pillRadius + 2
        );
        ctx.strokeStyle = rgba(255, 226, 77, 52);
        ctx.lineWidth = 2.5;
        ctx.stroke();
        ctx.restore();
      }

      traceRoundedRect(
        ctx,
        cell.pillRect.x,
        cell.pillRect.y,
        cell.pillRect.width,
        cell.pillRect.height,
        pillRadius,
        pillRadius
      );
      ctx.fillStyle = isSelected
        ? CALENDAR_SPEC.todayFocusedFill
        : isHovered
          ? rgba(255, 193, 7, 48)
          : CALENDAR_SPEC.todayFill;
      ctx.fill();
      ctx.lineWidth = isSelected
        ? CALENDAR_SPEC.todayFocusedBorderWidth
        : CALENDAR_SPEC.todayBorderWidth;
      ctx.strokeStyle = isSelected
        ? CALENDAR_SPEC.todayBrightColor
        : CALENDAR_SPEC.todayAccentColor;
      ctx.stroke();
    } else if (isSelected || isHovered) {
      traceRoundedRect(
        ctx,
        cell.pillRect.x,
        cell.pillRect.y,
        cell.pillRect.width,
        cell.pillRect.height,
        pillRadius,
        pillRadius
      );
      ctx.fillStyle = isSelected
        ? CALENDAR_SPEC.selectedFill
        : CALENDAR_SPEC.hoverFill;
      ctx.fill();
      ctx.lineWidth = isSelected ? 1.4 : 1.0;
      ctx.strokeStyle = isSelected
        ? CALENDAR_SPEC.selectedBorder
        : CALENDAR_SPEC.hoverBorder;
      ctx.stroke();
    }

    // Numeral color and weight
    ctx.font = isToday ? CALENDAR_SPEC.todayFont : CALENDAR_SPEC.dayFont;
    if (isToday) {
      ctx.fillStyle = isSelected
        ? CALENDAR_SPEC.todayBrightColor
        : CALENDAR_SPEC.todayAccentColor;
    } else if (isSunday) {
      ctx.fillStyle = CALENDAR_SPEC.sundayColor;
    } else {
      ctx.fillStyle = CALENDAR_SPEC.regularColor;
    }

    ctx.textAlign = 'center';
    ctx.textBaseline = 'middle';
    ctx.fillText(DAY_LABELS[cell.day] ?? String(cell.day), cell.center.x, cell.center.y + 0.5);
  }

  ctx.restore();
}

/**
 * Renders the monthly SUN-SAT weekday row and 6x7 day grid inside the dark card body.
 */
export function paintContent(
  ctx: CanvasRenderingContext2D,
  _contentRect: Rect,
  state?: PopupRenderState
): void {
  if (!state) {
    return;
  }

  paintWeekdayHeader(ctx);
  paintDayGrid(ctx, state);
}

/**
 * Renders the golden glitter burst, shimmer sweep, and pulsing amber glow
 * centered on today's cell, smoothly fading out over ~1.8 seconds.
 */
function paintGlitterEffect(
  ctx: CanvasRenderingContext2D,
  dpr: number,
  glitter: GlitterState | null
): void {
  if (!glitter || !glitter.active) {
    return;
  }

  const progress = Math.max(
    0,
    Math.min(1, glitter.elapsedMs / GLITTER_SPEC.durationMs)
  );
  if (progress >= 1) {
    return;
  }

  // Smooth fade-out envelope (ramps up fast, fades cleanly to 0 at progress = 1)
  const fadeIn = Math.min(1, progress / 0.08);
  const fadeOut = Math.pow(1 - progress, 1.75);
  const envelope = fadeIn * fadeOut;

  ctx.save();
  traceRoundedRect(
    ctx,
    BODY_RECT.x,
    BODY_RECT.y,
    BODY_RECT.width,
    BODY_RECT.height,
    0,
    CARD_CORNER_RADIUS
  );
  ctx.clip();

  // 1. Soft pulsing amber radial glow (pre-baked sprite when DOM canvas is available)
  const pulse = 0.78 + 0.22 * Math.sin(progress * Math.PI * 5.0);
  const glowRadius = 56 + 10 * Math.sin(progress * Math.PI * 2.5);
  const glowAlpha = Math.max(0, Math.min(1, 0.42 * envelope * pulse));
  const glowSprite = rendererCache.glitterGlowCanvas;
  if (glowSprite) {
    const drawHalf = glowRadius * (80 / 72);
    ctx.globalAlpha = glowAlpha;
    ctx.drawImage(
      glowSprite,
      glitter.origin.x - drawHalf,
      glitter.origin.y - drawHalf,
      drawHalf * 2,
      drawHalf * 2
    );
    ctx.globalAlpha = 1;
  } else {
    const glowGrad = ctx.createRadialGradient(
      glitter.origin.x,
      glitter.origin.y,
      4,
      glitter.origin.x,
      glitter.origin.y,
      glowRadius
    );
    glowGrad.addColorStop(0.0, rgba(255, 248, 220, Math.round(255 * glowAlpha)));
    glowGrad.addColorStop(
      0.35,
      rgba(255, 226, 77, Math.round(210 * glowAlpha))
    );
    glowGrad.addColorStop(
      0.7,
      rgba(255, 193, 7, Math.round(115 * glowAlpha))
    );
    glowGrad.addColorStop(1.0, rgba(255, 193, 7, 0));

    ctx.beginPath();
    ctx.arc(glitter.origin.x, glitter.origin.y, glowRadius, 0, Math.PI * 2);
    ctx.fillStyle = glowGrad;
    ctx.fill();
  }

  // 2. Subtle golden shimmer sweep clipped inside today's focus pill
  if (progress < 0.55) {
    const sweepT = progress / 0.55;
    const sweepAlpha = Math.sin(sweepT * Math.PI) * 0.65;
    const { x, y, width, height } = glitter.pillRect;
    const sweepCenterX = x - width * 0.4 + sweepT * width * 1.8;

    ctx.save();
    traceRoundedRect(
      ctx,
      x,
      y,
      width,
      height,
      CALENDAR_SPEC.pillRadius,
      CALENDAR_SPEC.pillRadius
    );
    ctx.clip();

    const shimmerGrad = ctx.createLinearGradient(
      sweepCenterX - 18,
      y,
      sweepCenterX + 18,
      y + height
    );
    shimmerGrad.addColorStop(0.0, rgba(255, 248, 220, 0));
    shimmerGrad.addColorStop(
      0.5,
      rgba(255, 248, 220, Math.round(220 * sweepAlpha))
    );
    shimmerGrad.addColorStop(1.0, rgba(255, 226, 77, 0));

    ctx.fillStyle = shimmerGrad;
    ctx.fillRect(x, y, width, height);
    ctx.restore();
  }

  // 3. Twinkling 4-point star sparkles and dust specks
  let baseTransform = true;
  for (const p of glitter.particles) {
    const localProgress =
      (progress - p.delayRatio) / Math.max(0.01, 1 - p.delayRatio);
    if (localProgress <= 0 || localProgress >= 1) {
      continue;
    }

    const easeOut = 1 - Math.pow(1 - localProgress, 2.2);
    const radius = p.startRadius + p.travelDist * easeOut;
    const px = glitter.origin.x + Math.cos(p.angle) * radius;
    const py =
      glitter.origin.y + Math.sin(p.angle) * radius + p.liftY * easeOut;

    const particleFade =
      Math.min(1, localProgress / 0.12) * Math.pow(1 - localProgress, 1.65);
    const twinkle =
      0.28 +
      0.72 *
        Math.pow(
          Math.abs(Math.sin(localProgress * p.twinkleFreq + p.twinklePhase)),
          1.4
        );
    const alpha = particleFade * twinkle;

    if (p.kind === 'star') {
      const sizeScale = 0.6 + 0.55 * twinkle;
      const outerRadius = p.size * sizeScale;
      if (alpha <= 0.005 || outerRadius <= 0.2) {
        continue;
      }
      if (STAR_UNIT_PATH) {
        ctx.setTransform(dpr, 0, 0, dpr, px * dpr, py * dpr);
        ctx.rotate(p.rotation + localProgress * p.rotationSpeed);
        ctx.scale(outerRadius, outerRadius);
        ctx.globalAlpha = Math.max(0, Math.min(1, alpha));
        ctx.fillStyle = p.color;
        ctx.fill(STAR_UNIT_PATH);
        baseTransform = false;
      } else {
        if (!baseTransform) {
          ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
          baseTransform = true;
        }
        drawFourPointStar(
          ctx,
          px,
          py,
          outerRadius,
          p.rotation + localProgress * p.rotationSpeed,
          p.color,
          alpha
        );
      }
    } else if (alpha > 0.01) {
      if (!baseTransform) {
        ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
        baseTransform = true;
      }
      ctx.globalAlpha = Math.max(0, Math.min(1, alpha));
      ctx.beginPath();
      ctx.arc(px, py, p.size, 0, Math.PI * 2);
      ctx.fillStyle = p.color;
      ctx.fill();
    }
  }

  ctx.restore();
}

/**
 * Renders the "<", month name, ">", and 4-digit year in the lower clear band
 * of the glossy crimson header (y ~ 78..120, below rings and clear of close button).
 */
function paintHeaderNavigationWithDpr(
  ctx: CanvasRenderingContext2D,
  dpr: number,
  state: PopupRenderState
): void {
  const drawArrowButton = (
    rect: Rect,
    direction: 'prev' | 'next',
    hovered: boolean,
    pressed: boolean
  ): void => {
    ctx.save();
    const cx = rect.x + rect.width / 2;
    const cy = rect.y + rect.height / 2;
    const r = HEADER_NAV_SPEC.buttonRadius;

    if (pressed) {
      ctx.beginPath();
      ctx.arc(cx, cy, r, 0, Math.PI * 2);
      ctx.fillStyle = HEADER_NAV_SPEC.pressedFill;
      ctx.fill();
    } else if (hovered) {
      ctx.beginPath();
      ctx.arc(cx, cy, r - 0.5, 0, Math.PI * 2);
      ctx.fillStyle = HEADER_NAV_SPEC.hoverFill;
      ctx.fill();
      ctx.lineWidth = 1;
      ctx.strokeStyle = HEADER_NAV_SPEC.hoverBorder;
      ctx.stroke();
    }

    const yShift = pressed ? HEADER_NAV_SPEC.pressedOffsetY : 0;
    const hw = HEADER_NAV_SPEC.chevronHalfW;
    const hh = HEADER_NAV_SPEC.chevronHalfH;
    const tipX = direction === 'prev' ? cx - hw * 0.65 : cx + hw * 0.65;
    const armX = direction === 'prev' ? cx + hw * 0.65 : cx - hw * 0.65;

    ctx.beginPath();
    ctx.moveTo(armX, cy - hh + yShift);
    ctx.lineTo(tipX, cy + yShift);
    ctx.lineTo(armX, cy + hh + yShift);
    ctx.lineWidth = HEADER_NAV_SPEC.chevronStrokeWidth;
    ctx.lineCap = 'round';
    ctx.lineJoin = 'round';
    ctx.strokeStyle = pressed
      ? HEADER_NAV_SPEC.chevronPressed
      : hovered
        ? HEADER_NAV_SPEC.chevronHover
        : HEADER_NAV_SPEC.chevronNormal;
    ctx.stroke();
    ctx.restore();
  };

  drawArrowButton(
    HEADER_NAV_SPEC.prevButtonRect,
    'prev',
    state.prevHovered,
    state.prevPressed
  );
  drawArrowButton(
    HEADER_NAV_SPEC.nextButtonRect,
    'next',
    state.nextHovered,
    state.nextPressed
  );

  const headerCanvas = ensureHeaderTextCanvas(dpr, state.viewYear, state.viewMonth);
  if (headerCanvas) {
    ctx.drawImage(
      headerCanvas,
      HEADER_RECT.x,
      HEADER_RECT.y,
      HEADER_RECT.width,
      HEADER_RECT.height
    );
    return;
  }

  ctx.save();
  ctx.textBaseline = 'middle';
  ctx.shadowColor = HEADER_NAV_SPEC.textShadowColor;
  ctx.shadowBlur = 2;
  ctx.shadowOffsetY = 1;
  ctx.fillStyle = HEADER_NAV_SPEC.textColor;

  const monthLabel = MONTH_NAMES[state.viewMonth] ?? '';
  ctx.font = HEADER_NAV_SPEC.monthFont;
  ctx.textAlign = 'center';
  ctx.fillText(
    monthLabel,
    HEADER_NAV_SPEC.monthCenterX,
    HEADER_NAV_SPEC.textCenterY
  );

  ctx.font = HEADER_NAV_SPEC.yearFont;
  ctx.textAlign = 'right';
  ctx.fillText(
    String(state.viewYear),
    HEADER_NAV_SPEC.yearRightX,
    HEADER_NAV_SPEC.textCenterY
  );
  ctx.restore();
}

/**
 * Renders the top red gradient header (`x = 36, y = 46, w = 420, h = 78`),
 * glossy top inner curve, and dark bottom divider seam.
 */
function paintRedHeader(ctx: CanvasRenderingContext2D): void {
  ctx.save();
  const { x, y, width, height } = HEADER_RECT;

  traceRoundedRect(ctx, x, y, width, height, CARD_CORNER_RADIUS, 0);
  const grad = ctx.createLinearGradient(0, y, 0, y + height);
  for (const stop of HEADER_THEME.stops) {
    grad.addColorStop(stop.offset, stop.color);
  }
  ctx.fillStyle = grad;
  ctx.fill();

  // Glossy inner highlight along the top rounded curve (0.75px inset, 1.3px stroke)
  const inset = HEADER_THEME.glossInset;
  const r = CARD_CORNER_RADIUS - inset;
  const innerLeft = x + inset;
  const innerTop = y + inset;
  const innerRight = x + width - inset;

  ctx.beginPath();
  ctx.moveTo(innerLeft, y + CARD_CORNER_RADIUS);
  ctx.arcTo(innerLeft, innerTop, innerLeft + r, innerTop, r);
  ctx.lineTo(innerRight - r, innerTop);
  ctx.arcTo(innerRight, innerTop, innerRight, y + CARD_CORNER_RADIUS, r);
  ctx.lineWidth = HEADER_THEME.glossStrokeWidth;
  ctx.strokeStyle = HEADER_THEME.glossHighlight;
  ctx.stroke();

  // Bottom divider seam at y = 123.5 (1.2px stroke)
  ctx.beginPath();
  ctx.moveTo(x, y + height - 0.5);
  ctx.lineTo(x + width, y + height - 0.5);
  ctx.lineWidth = HEADER_THEME.bottomDividerWidth;
  ctx.strokeStyle = HEADER_THEME.bottomDivider;
  ctx.stroke();

  ctx.restore();
}

/**
 * Renders all four metallic binding rings, cast shadows, and recessed grommets.
 */
function paintBindingRings(ctx: CanvasRenderingContext2D): void {
  for (const ring of RING_GEOMETRIES) {
    const { cx, ringLeft, ringTop, grommetY, ringBottom } = ring;
    const ringHeight = ringBottom - ringTop;

    // 1. Cast shadow onto header
    ctx.save();
    traceRoundedRect(
      ctx,
      cx + RINGS_SPEC.castShadowOffsetX,
      CARD_RECT.y + RINGS_SPEC.castShadowTopOffset,
      RINGS_SPEC.castShadowWidth,
      RINGS_SPEC.castShadowHeight,
      RINGS_SPEC.castShadowWidth / 2,
      RINGS_SPEC.castShadowWidth / 2
    );
    ctx.fillStyle = RINGS_SPEC.castShadowColor;
    ctx.fill();
    ctx.restore();

    // 2. Grommet outer recessed rim (radius 12.0)
    ctx.save();
    ctx.beginPath();
    ctx.arc(cx, grommetY, RINGS_SPEC.grommetRimRadius, 0, Math.PI * 2);
    const rimGrad = ctx.createLinearGradient(
      0,
      grommetY - RINGS_SPEC.grommetRimRadius,
      0,
      grommetY + RINGS_SPEC.grommetRimRadius
    );
    rimGrad.addColorStop(0, RINGS_SPEC.grommetRimTopColor);
    rimGrad.addColorStop(1, RINGS_SPEC.grommetRimBottomColor);
    ctx.fillStyle = rimGrad;
    ctx.fill();
    ctx.restore();

    // 3. Dark hole interior (radius 10.5, radial center shifted y + 1.5)
    ctx.save();
    ctx.beginPath();
    ctx.arc(cx, grommetY, RINGS_SPEC.grommetRadius, 0, Math.PI * 2);
    const holeGrad = ctx.createRadialGradient(
      cx,
      grommetY + 1.5,
      0,
      cx,
      grommetY + 1.5,
      RINGS_SPEC.grommetRadius
    );
    for (const stop of RINGS_SPEC.holeGradientStops) {
      holeGrad.addColorStop(stop.offset, stop.color);
    }
    ctx.fillStyle = holeGrad;
    ctx.fill();
    ctx.restore();

    // 4. Vertical metallic ring capsule
    ctx.save();
    traceRoundedRect(
      ctx,
      ringLeft,
      ringTop,
      RINGS_SPEC.ringWidth,
      ringHeight,
      RINGS_SPEC.ringCornerRadius,
      RINGS_SPEC.ringCornerRadius
    );

    // Horizontal cylindrical metallic gradient
    const cylGrad = ctx.createLinearGradient(
      ringLeft,
      0,
      ringLeft + RINGS_SPEC.ringWidth,
      0
    );
    for (const stop of RINGS_SPEC.cylindricalStops) {
      cylGrad.addColorStop(stop.offset, stop.color);
    }
    ctx.fillStyle = cylGrad;
    ctx.fill();

    // Vertical depth overlay
    const depthGrad = ctx.createLinearGradient(0, ringTop, 0, ringBottom);
    for (const stop of RINGS_SPEC.verticalDepthStops) {
      depthGrad.addColorStop(stop.offset, stop.color);
    }
    ctx.fillStyle = depthGrad;
    ctx.fill();

    // Specular highlight line clipped inside capsule
    ctx.save();
    ctx.clip();
    const specX = ringLeft + RINGS_SPEC.ringWidth * 0.34;
    const specY1 = ringTop + 3.5;
    const specY2 = ringBottom - 4.0;
    const specGrad = ctx.createLinearGradient(0, specY1, 0, specY2);
    for (const stop of RINGS_SPEC.specularStops) {
      specGrad.addColorStop(stop.offset, stop.color);
    }
    ctx.beginPath();
    ctx.moveTo(specX, specY1);
    ctx.lineTo(specX, specY2);
    ctx.lineWidth = 1.4;
    ctx.lineCap = 'round';
    ctx.strokeStyle = specGrad;
    ctx.stroke();
    ctx.restore();

    // Outer contour stroke (re-trace cleanly for crisp edge)
    traceRoundedRect(
      ctx,
      ringLeft,
      ringTop,
      RINGS_SPEC.ringWidth,
      ringHeight,
      RINGS_SPEC.ringCornerRadius,
      RINGS_SPEC.ringCornerRadius
    );
    ctx.lineWidth = RINGS_SPEC.outerContourWidth;
    ctx.strokeStyle = RINGS_SPEC.outerContourColor;
    ctx.stroke();
    ctx.restore();
  }
}

/**
 * Renders the top-right subtle close ("X") button in normal, hover, and pressed states.
 */
function paintCloseButton(
  ctx: CanvasRenderingContext2D,
  hovered: boolean,
  pressed: boolean
): void {
  ctx.save();
  const { rect, size, glyphInset, strokeWidth } = CLOSE_BUTTON_SPEC;
  const radius = size / 2;
  const cx = rect.x + radius;
  const cy = rect.y + radius;

  if (pressed) {
    ctx.beginPath();
    ctx.arc(cx, cy, radius, 0, Math.PI * 2);
    ctx.fillStyle = CLOSE_BUTTON_SPEC.pressedFill;
    ctx.fill();
  } else if (hovered) {
    ctx.beginPath();
    ctx.arc(cx, cy, radius - 0.5, 0, Math.PI * 2);
    ctx.fillStyle = CLOSE_BUTTON_SPEC.hoverFill;
    ctx.fill();
    ctx.lineWidth = 1;
    ctx.strokeStyle = CLOSE_BUTTON_SPEC.hoverBorder;
    ctx.stroke();
  }

  const yShift = pressed ? CLOSE_BUTTON_SPEC.pressedOffsetY : 0;
  const x1 = rect.x + glyphInset;
  const x2 = rect.x + size - glyphInset;
  const y1 = rect.y + glyphInset + yShift;
  const y2 = rect.y + size - glyphInset + yShift;

  ctx.beginPath();
  ctx.moveTo(x1, y1);
  ctx.lineTo(x2, y2);
  ctx.moveTo(x2, y1);
  ctx.lineTo(x1, y2);
  ctx.lineWidth = strokeWidth;
  ctx.lineCap = 'round';
  ctx.strokeStyle = pressed
    ? CLOSE_BUTTON_SPEC.glyphPressed
    : hovered
      ? CLOSE_BUTTON_SPEC.glyphHover
      : CLOSE_BUTTON_SPEC.glyphNormal;
  ctx.stroke();

  ctx.restore();
}

/**
 * Renders the bottom overlapping golden-yellow pill button with multi-layer drop shadow,
 * animated hover / pressed gradient, top inner specular rim, outer border, and label.
 */
function paintPillButton(
  ctx: CanvasRenderingContext2D,
  state: PopupRenderState
): void {
  ctx.save();
  const { pressedOffsetY, radius } = PILL_BUTTON_SPEC;
  const pillRect: Rect = {
    x: PILL_BUTTON_SPEC.rect.x,
    y: PILL_BUTTON_SPEC.rect.y + (state.pillPressed ? pressedOffsetY : 0),
    width: PILL_BUTTON_SPEC.rect.width,
    height: PILL_BUTTON_SPEC.rect.height,
  };

  // 1. Multi-layer drop shadow underneath (pre-baked sprite when DOM canvas is available)
  const cachedShadow = state.pillPressed
    ? rendererCache.pillShadowPressed
    : rendererCache.pillShadowNormal;
  if (cachedShadow) {
    ctx.drawImage(
      cachedShadow.canvas,
      pillRect.x + cachedShadow.offsetX,
      pillRect.y + cachedShadow.offsetY,
      cachedShadow.logicalW,
      cachedShadow.logicalH
    );
  } else {
    const shadowCfg = state.pillPressed
      ? PILL_BUTTON_SPEC.shadowPressed
      : PILL_BUTTON_SPEC.shadowNormal;
    for (let i = shadowCfg.layers; i >= 1; i--) {
      const ratio = i / shadowCfg.layers;
      const spread = shadowCfg.maxSpread * ratio;
      const alpha = Math.round(Math.pow(1.0 - ratio, 2) * shadowCfg.baseAlpha);
      if (alpha <= 0) {
        continue;
      }
      const left = pillRect.x - 0.75 * spread;
      const top = pillRect.y - 0.35 * spread + shadowCfg.offsetY;
      const right = pillRect.x + pillRect.width + 0.75 * spread;
      const bottom = pillRect.y + pillRect.height + spread + shadowCfg.offsetY;
      const r = radius + 0.45 * spread;

      traceRoundedRect(ctx, left, top, right - left, bottom - top, r, r);
      ctx.fillStyle = rgba(0, 0, 0, alpha);
      ctx.fill();
    }
  }

  // 2. Pill fill gradient
  traceRoundedRect(
    ctx,
    pillRect.x,
    pillRect.y,
    pillRect.width,
    pillRect.height,
    radius,
    radius
  );

  const fillGrad = ctx.createLinearGradient(
    0,
    pillRect.y,
    0,
    pillRect.y + pillRect.height
  );

  if (state.pillPressed) {
    fillGrad.addColorStop(0.0, PILL_BUTTON_SPEC.gradientPressed[0]);
    fillGrad.addColorStop(0.48, PILL_BUTTON_SPEC.gradientPressed[1]);
    fillGrad.addColorStop(1.0, PILL_BUTTON_SPEC.gradientPressed[2]);
  } else {
    const t = state.pillHoverProgress;
    fillGrad.addColorStop(
      0.0,
      lerpRgbColor(PILL_BUTTON_SPEC.gradientNormal[0], PILL_BUTTON_SPEC.gradientHover[0], t)
    );
    fillGrad.addColorStop(
      0.48,
      lerpRgbColor(PILL_BUTTON_SPEC.gradientNormal[1], PILL_BUTTON_SPEC.gradientHover[1], t)
    );
    fillGrad.addColorStop(
      1.0,
      lerpRgbColor(PILL_BUTTON_SPEC.gradientNormal[2], PILL_BUTTON_SPEC.gradientHover[2], t)
    );
  }

  ctx.fillStyle = fillGrad;
  ctx.fill();

  // 3. Top inner specular rim (1px inset, 1.4px stroke, fading 0.0 -> 0.45 vertically)
  const specInset = 1.0;
  const specAlpha = state.pillPressed
    ? PILL_BUTTON_SPEC.specularPressedAlpha
    : PILL_BUTTON_SPEC.specularNormalAlpha;
  const specYStart = pillRect.y + specInset;
  const specYEnd = pillRect.y + pillRect.height * PILL_BUTTON_SPEC.specularFadeEnd;
  const specGrad = ctx.createLinearGradient(0, specYStart, 0, specYEnd);
  specGrad.addColorStop(0.0, rgba(255, 255, 255, specAlpha));
  specGrad.addColorStop(1.0, rgba(255, 255, 255, 0));

  traceRoundedRect(
    ctx,
    pillRect.x + specInset,
    pillRect.y + specInset,
    pillRect.width - specInset * 2,
    pillRect.height - specInset * 2,
    radius - specInset,
    radius - specInset
  );
  ctx.lineWidth = PILL_BUTTON_SPEC.specularStrokeWidth;
  ctx.strokeStyle = specGrad;
  ctx.stroke();

  // 4. Outer border (1.0px)
  traceRoundedRect(
    ctx,
    pillRect.x,
    pillRect.y,
    pillRect.width,
    pillRect.height,
    radius,
    radius
  );
  ctx.lineWidth = PILL_BUTTON_SPEC.borderWidth;
  ctx.strokeStyle = PILL_BUTTON_SPEC.borderColor;
  ctx.stroke();

  // 5. Centered label text
  ctx.font = PILL_BUTTON_SPEC.labelFont;
  ctx.fillStyle = PILL_BUTTON_SPEC.labelColor;
  ctx.textAlign = 'center';
  ctx.textBaseline = 'middle';
  ctx.fillText(
    state.pillLabel,
    pillRect.x + pillRect.width / 2,
    pillRect.y + pillRect.height / 2 + 0.5
  );

  ctx.restore();
}

function ensureDprCaches(dpr: number, logoImage: HTMLImageElement | null): HTMLCanvasElement | null {
  const logoReady = isLogoReady(logoImage);

  if (rendererCache.dpr !== dpr) {
    rendererCache.pillShadowNormal = buildPillShadowSprite(dpr, false);
    rendererCache.pillShadowPressed = buildPillShadowSprite(dpr, true);
    rendererCache.glitterGlowCanvas = buildGlitterGlowSprite(dpr);
  }

  if (
    rendererCache.staticBaseCanvas &&
    rendererCache.dpr === dpr &&
    rendererCache.hasLogo === logoReady
  ) {
    return rendererCache.staticBaseCanvas;
  }

  const base = createCanvasLayer(WINDOW_SIZE.width, WINDOW_SIZE.height, dpr);
  if (!base) {
    rendererCache.dpr = dpr;
    rendererCache.hasLogo = logoReady;
    rendererCache.staticBaseCanvas = null;
    return null;
  }

  const sCtx = base.getContext('2d', { alpha: true });
  if (!sCtx) {
    rendererCache.staticBaseCanvas = null;
    return null;
  }

  sCtx.setTransform(dpr, 0, 0, dpr, 0, 0);
  sCtx.clearRect(0, 0, WINDOW_SIZE.width, WINDOW_SIZE.height);
  sCtx.imageSmoothingEnabled = true;
  sCtx.imageSmoothingQuality = 'high';

  paintCardShadow(sCtx);
  paintCardBody(sCtx);
  paintWatermark(sCtx, logoImage);
  paintWeekdayHeader(sCtx);
  paintRedHeader(sCtx);
  paintBindingRings(sCtx);

  rendererCache.dpr = dpr;
  rendererCache.hasLogo = logoReady;
  rendererCache.staticBaseCanvas = base;
  return base;
}

function ensureHeaderTextCanvas(
  dpr: number,
  viewYear: number,
  viewMonth: number
): HTMLCanvasElement | null {
  if (
    rendererCache.headerTextCanvas &&
    rendererCache.headerTextDpr === dpr &&
    rendererCache.headerTextYear === viewYear &&
    rendererCache.headerTextMonth === viewMonth
  ) {
    return rendererCache.headerTextCanvas;
  }

  const canvas = createCanvasLayer(HEADER_RECT.width, HEADER_RECT.height, dpr);
  if (!canvas) {
    return null;
  }
  const hCtx = canvas.getContext('2d', { alpha: true });
  if (!hCtx) {
    return null;
  }

  hCtx.setTransform(dpr, 0, 0, dpr, 0, 0);
  hCtx.clearRect(0, 0, HEADER_RECT.width, HEADER_RECT.height);
  hCtx.textBaseline = 'middle';
  hCtx.shadowColor = HEADER_NAV_SPEC.textShadowColor;
  hCtx.shadowBlur = 2;
  hCtx.shadowOffsetY = 1;
  hCtx.fillStyle = HEADER_NAV_SPEC.textColor;

  const monthLabel = MONTH_NAMES[viewMonth] ?? '';
  hCtx.font = HEADER_NAV_SPEC.monthFont;
  hCtx.textAlign = 'center';
  hCtx.fillText(
    monthLabel,
    HEADER_NAV_SPEC.monthCenterX - HEADER_RECT.x,
    HEADER_NAV_SPEC.textCenterY - HEADER_RECT.y
  );

  hCtx.font = HEADER_NAV_SPEC.yearFont;
  hCtx.textAlign = 'right';
  hCtx.fillText(
    String(viewYear),
    HEADER_NAV_SPEC.yearRightX - HEADER_RECT.x,
    HEADER_NAV_SPEC.textCenterY - HEADER_RECT.y
  );

  rendererCache.headerTextCanvas = canvas;
  rendererCache.headerTextDpr = dpr;
  rendererCache.headerTextYear = viewYear;
  rendererCache.headerTextMonth = viewMonth;
  return canvas;
}

/**
 * Full anti-aliased frame render pass for the transparent popup window.
 */
export function renderPopup(
  ctx: CanvasRenderingContext2D,
  dpr: number,
  state: PopupRenderState
): void {
  ctx.save();
  ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
  ctx.clearRect(0, 0, WINDOW_SIZE.width, WINDOW_SIZE.height);

  const staticBase = ensureDprCaches(dpr, state.logoImage);
  if (staticBase) {
    ctx.drawImage(staticBase, 0, 0, WINDOW_SIZE.width, WINDOW_SIZE.height);
    paintDayGrid(ctx, state);
    paintGlitterEffect(ctx, dpr, state.glitter);
    paintHeaderNavigationWithDpr(ctx, dpr, state);
    paintCloseButton(ctx, state.closeHovered, state.closePressed);
    paintPillButton(ctx, state);
  } else {
    ctx.imageSmoothingEnabled = true;
    ctx.imageSmoothingQuality = 'high';

    paintCardShadow(ctx);
    paintCardBody(ctx);
    paintWatermark(ctx, state.logoImage);
    paintContent(ctx, CONTENT_RECT, state);
    paintGlitterEffect(ctx, dpr, state.glitter);
    paintRedHeader(ctx);
    paintHeaderNavigationWithDpr(ctx, dpr, state);
    paintBindingRings(ctx);
    paintCloseButton(ctx, state.closeHovered, state.closePressed);
    paintPillButton(ctx, state);
  }

  ctx.restore();
}
