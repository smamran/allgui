import { isPointInRect, roundedRectPath } from "./geometry";
import type { CalendarDate, ContentHooks, Point, Rect } from "./types";

export const MONTH_NAMES = [
  "JANUARY",
  "FEBRUARY",
  "MARCH",
  "APRIL",
  "MAY",
  "JUNE",
  "JULY",
  "AUGUST",
  "SEPTEMBER",
  "OCTOBER",
  "NOVEMBER",
  "DECEMBER",
] as const;

export const WEEKDAY_LABELS = [
  "SUN",
  "MON",
  "TUE",
  "WED",
  "THU",
  "FRI",
  "SAT",
] as const;

const DAY_LABELS: readonly string[] = [
  "", "1", "2", "3", "4", "5", "6", "7", "8", "9", "10",
  "11", "12", "13", "14", "15", "16", "17", "18", "19", "20",
  "21", "22", "23", "24", "25", "26", "27", "28", "29", "30", "31",
];

const STAR_UNIT_PATH: Path2D | null = (() => {
  if (typeof Path2D === "undefined") return null;
  const path = new Path2D();
  for (let i = 0; i < 8; i++) {
    const r = i % 2 === 0 ? 1 : 0.28;
    const theta = (i * Math.PI) / 4;
    const px = Math.cos(theta) * r;
    const py = Math.sin(theta) * r;
    if (i === 0) path.moveTo(px, py);
    else path.lineTo(px, py);
  }
  path.closePath();
  return path;
})();

let cachedGlowSprite: HTMLCanvasElement | null = null;
const GLOW_SPRITE_SIZE = 128;
const GLOW_SPRITE_HALF = GLOW_SPRITE_SIZE / 2;
const GLOW_SPRITE_RADIUS = 60;

function getGlowSprite(): HTMLCanvasElement | null {
  if (cachedGlowSprite) return cachedGlowSprite;
  if (typeof document === "undefined") return null;
  const canvas = document.createElement("canvas");
  canvas.width = GLOW_SPRITE_SIZE;
  canvas.height = GLOW_SPRITE_SIZE;
  const gctx = canvas.getContext("2d");
  if (!gctx) return null;
  const grad = gctx.createRadialGradient(
    GLOW_SPRITE_HALF,
    GLOW_SPRITE_HALF,
    2,
    GLOW_SPRITE_HALF,
    GLOW_SPRITE_HALF,
    GLOW_SPRITE_RADIUS,
  );
  grad.addColorStop(0, "rgba(255, 248, 220, 0.34)");
  grad.addColorStop(0.4, "rgba(255, 226, 77, 0.22)");
  grad.addColorStop(0.75, "rgba(255, 193, 7, 0.09)");
  grad.addColorStop(1, "rgba(255, 193, 7, 0)");
  gctx.fillStyle = grad;
  gctx.fillRect(0, 0, GLOW_SPRITE_SIZE, GLOW_SPRITE_SIZE);
  cachedGlowSprite = canvas;
  return cachedGlowSprite;
}

const GRID_ROWS = 6;
const GRID_COLS = 7;
const WEEKDAY_HEADER_HEIGHT = 30;
const DIVIDER_GAP = 14;
const ROW_HEIGHT = 54;
const CELL_PILL_W = 42;
const CELL_PILL_H = 40;
const CELL_PILL_RADIUS = 12;

const GLITTER_DURATION_MS = 1800;
const GLITTER_PARTICLE_COUNT = 22;

const COLOR_SUNDAY = "#F87171";
const COLOR_WEEKDAY_HEADER = "#98A0B3";
const COLOR_DATE_DEFAULT = "#F1F4F9";
const COLOR_AMBER = "#FFC107";
const COLOR_GOLD_LIGHT = "#FFE24D";
const COLOR_GOLD_CORE = "#FFF8DC";

interface GlitterParticle {
  readonly angle: number;
  readonly startDist: number;
  readonly travelDist: number;
  readonly liftY: number;
  readonly baseSize: number;
  readonly color: string;
  readonly twinkleSpeed: number;
  readonly twinklePhase: number;
  readonly rotation: number;
  readonly rotationSpeed: number;
  readonly isStar: boolean;
}

interface GlitterState {
  active: boolean;
  startTime: number;
  particles: GlitterParticle[];
}

export interface CalendarState {
  viewYear: number;
  viewMonth: number;
  today: CalendarDate;
  focusedDate: CalendarDate | null;
  hoveredDay: number | null;
  glitter: GlitterState;
}

export function getLocalToday(): CalendarDate {
  const now = new Date();
  return {
    year: now.getFullYear(),
    month: now.getMonth(),
    day: now.getDate(),
  };
}

export function stepMonth(
  year: number,
  month: number,
  delta: number,
): { year: number; month: number } {
  const totalMonths = year * 12 + month + delta;
  const nextYear = Math.floor(totalMonths / 12);
  const nextMonth = ((totalMonths % 12) + 12) % 12;
  return { year: nextYear, month: nextMonth };
}

export function stepYear(
  year: number,
  month: number,
  delta: number,
): { year: number; month: number } {
  return { year: year + delta, month };
}

export function syncFocusedDateForNavigation(
  focusedDate: CalendarDate | null,
  prevYear: number,
  prevMonth: number,
  targetYear: number,
  targetMonth: number,
): CalendarDate | null {
  if (
    !focusedDate ||
    focusedDate.year !== prevYear ||
    focusedDate.month !== prevMonth
  ) {
    return focusedDate;
  }
  const maxDay = getDaysInMonth(targetYear, targetMonth);
  return {
    year: targetYear,
    month: targetMonth,
    day: Math.min(focusedDate.day, maxDay),
  };
}

export function getDaysInMonth(year: number, month: number): number {
  return new Date(year, month + 1, 0).getDate();
}

export function getFirstWeekday(year: number, month: number): number {
  return new Date(year, month, 1).getDay();
}

export function datesEqual(a: CalendarDate | null, b: CalendarDate | null): boolean {
  if (!a || !b) return false;
  return a.year === b.year && a.month === b.month && a.day === b.day;
}

function getGridMetrics(contentRect: Rect): {
  colWidth: number;
  gridTop: number;
} {
  return {
    colWidth: contentRect.w / GRID_COLS,
    gridTop: contentRect.y + WEEKDAY_HEADER_HEIGHT + DIVIDER_GAP,
  };
}

function getCellPillRect(
  contentRect: Rect,
  row: number,
  col: number,
): Rect {
  const { colWidth, gridTop } = getGridMetrics(contentRect);
  const cx = contentRect.x + colWidth * (col + 0.5);
  const cy = gridTop + ROW_HEIGHT * (row + 0.5);
  return {
    x: cx - CELL_PILL_W / 2,
    y: cy - CELL_PILL_H / 2,
    w: CELL_PILL_W,
    h: CELL_PILL_H,
  };
}

function createGlitterParticles(): GlitterParticle[] {
  const palette = [COLOR_GOLD_CORE, COLOR_GOLD_LIGHT, COLOR_AMBER];
  const particles: GlitterParticle[] = [];

  for (let i = 0; i < GLITTER_PARTICLE_COUNT; i++) {
    const baseAngle = (Math.PI * 2 * i) / GLITTER_PARTICLE_COUNT;
    const angle = baseAngle + (Math.random() - 0.5) * 0.45;
    const isStar = i % 4 !== 3;
    particles.push({
      angle,
      startDist: 3 + Math.random() * 11,
      travelDist: 14 + Math.random() * 24,
      liftY: -4 - Math.random() * 10,
      baseSize: isStar ? 3.4 + Math.random() * 4.8 : 1.7 + Math.random() * 1.4,
      color: palette[i % palette.length],
      twinkleSpeed: 8 + Math.random() * 9,
      twinklePhase: Math.random() * Math.PI * 2,
      rotation: Math.random() * Math.PI,
      rotationSpeed: (Math.random() - 0.5) * 2.4,
      isStar,
    });
  }

  return particles;
}

export function createInitialCalendarState(): CalendarState {
  const today = getLocalToday();
  return {
    viewYear: today.year,
    viewMonth: today.month,
    today,
    focusedDate: null,
    hoveredDay: null,
    glitter: {
      active: false,
      startTime: 0,
      particles: [],
    },
  };
}

export function triggerTodayJumpAndGlitter(
  cal: CalendarState,
  now: number,
): void {
  const today = getLocalToday();
  cal.today = today;
  cal.viewYear = today.year;
  cal.viewMonth = today.month;
  cal.focusedDate = today;
  cal.hoveredDay = null;
  cal.glitter = {
    active: true,
    startTime: now,
    particles: createGlitterParticles(),
  };
}

export function stopGlitter(cal: CalendarState): void {
  cal.glitter.active = false;
  cal.glitter.particles = [];
}

export function advanceGlitter(cal: CalendarState, now: number): boolean {
  if (!cal.glitter.active) return false;
  const elapsed = now - cal.glitter.startTime;
  if (elapsed >= GLITTER_DURATION_MS) {
    stopGlitter(cal);
    return false;
  }
  return true;
}

export function hitTestCalendarDay(
  pt: Point,
  contentRect: Rect,
  cal: CalendarState,
): number | null {
  if (!isPointInRect(pt, contentRect)) {
    return null;
  }

  const daysInMonth = getDaysInMonth(cal.viewYear, cal.viewMonth);
  const firstWeekday = getFirstWeekday(cal.viewYear, cal.viewMonth);
  const { colWidth, gridTop } = getGridMetrics(contentRect);

  const relX = pt.x - contentRect.x;
  const relY = pt.y - gridTop;
  if (relY < 0 || relY >= GRID_ROWS * ROW_HEIGHT) {
    return null;
  }

  const col = Math.floor(relX / colWidth);
  const row = Math.floor(relY / ROW_HEIGHT);
  if (col < 0 || col >= GRID_COLS || row < 0 || row >= GRID_ROWS) {
    return null;
  }

  const day = row * GRID_COLS + col - firstWeekday + 1;
  if (day < 1 || day > daysInMonth) {
    return null;
  }

  const pillRect = getCellPillRect(contentRect, row, col);
  return isPointInRect(pt, pillRect) ? day : null;
}

function drawFourPointStar(
  ctx: CanvasRenderingContext2D,
  x: number,
  y: number,
  outerR: number,
  rotation: number,
  color: string,
  alpha: number,
): void {
  if (alpha <= 0.005 || outerR <= 0.3) return;

  ctx.save();
  ctx.translate(x, y);
  ctx.rotate(rotation);
  ctx.globalAlpha = Math.max(0, Math.min(1, alpha));

  if (STAR_UNIT_PATH) {
    ctx.scale(outerR, outerR);
    ctx.fillStyle = color;
    ctx.fill(STAR_UNIT_PATH);

    // Crisp bright pinpoint center
    ctx.beginPath();
    ctx.arc(0, 0, Math.max(0.7 / outerR, 0.2), 0, Math.PI * 2);
    ctx.fillStyle = COLOR_GOLD_CORE;
    ctx.fill();
  } else {
    const innerR = outerR * 0.28;
    ctx.beginPath();
    for (let i = 0; i < 8; i++) {
      const r = i % 2 === 0 ? outerR : innerR;
      const theta = (i * Math.PI) / 4;
      const px = Math.cos(theta) * r;
      const py = Math.sin(theta) * r;
      if (i === 0) {
        ctx.moveTo(px, py);
      } else {
        ctx.lineTo(px, py);
      }
    }
    ctx.closePath();
    ctx.fillStyle = color;
    ctx.fill();

    // Crisp bright pinpoint center
    ctx.beginPath();
    ctx.arc(0, 0, Math.max(0.7, outerR * 0.2), 0, Math.PI * 2);
    ctx.fillStyle = COLOR_GOLD_CORE;
    ctx.fill();
  }

  ctx.restore();
}

function drawTodayGlitter(
  ctx: CanvasRenderingContext2D,
  pillRect: Rect,
  glitter: GlitterState,
  now: number,
): void {
  if (!glitter.active) return;

  const elapsed = Math.max(0, now - glitter.startTime);
  const t = Math.min(1, elapsed / GLITTER_DURATION_MS);
  if (t >= 1) return;

  // Quick 70ms attack, smooth 1.8s fade-out to zero
  const attack = Math.min(1, elapsed / 70);
  const decay = Math.pow(1 - Math.max(0, (elapsed - 70) / (GLITTER_DURATION_MS - 70)), 1.65);
  const fade = attack * decay;

  const cx = pillRect.x + pillRect.w / 2;
  const cy = pillRect.y + pillRect.h / 2;

  ctx.save();

  // 1. Soft pulsing amber radial glow centered on today's date cell
  const pulse = 1 + 0.14 * Math.sin(elapsed * 0.013);
  const glowRadius = 42 * pulse;
  const glowSprite = getGlowSprite();
  if (glowSprite && fade > 0.002) {
    const drawHalf = glowRadius * (GLOW_SPRITE_HALF / GLOW_SPRITE_RADIUS);
    ctx.globalAlpha = fade;
    ctx.drawImage(glowSprite, cx - drawHalf, cy - drawHalf, drawHalf * 2, drawHalf * 2);
    ctx.globalAlpha = 1;
  } else {
    const glowGrad = ctx.createRadialGradient(cx, cy, 2, cx, cy, glowRadius);
    glowGrad.addColorStop(0, `rgba(255, 248, 220, ${(0.34 * fade).toFixed(4)})`);
    glowGrad.addColorStop(0.4, `rgba(255, 226, 77, ${(0.22 * fade).toFixed(4)})`);
    glowGrad.addColorStop(0.75, `rgba(255, 193, 7, ${(0.09 * fade).toFixed(4)})`);
    glowGrad.addColorStop(1, "rgba(255, 193, 7, 0)");
    ctx.fillStyle = glowGrad;
    ctx.beginPath();
    ctx.arc(cx, cy, glowRadius, 0, Math.PI * 2);
    ctx.fill();
  }

  // 2. Expanding soft golden burst halo ring during initial 750ms
  const ringT = Math.min(1, elapsed / 750);
  if (ringT < 1) {
    const ringEase = 1 - Math.pow(1 - ringT, 3);
    const ringAlpha = (1 - ringT) * 0.55 * attack;
    const expand = 16 * ringEase;
    roundedRectPath(
      ctx,
      pillRect.x - expand * 0.5,
      pillRect.y - expand * 0.5,
      pillRect.w + expand,
      pillRect.h + expand,
      CELL_PILL_RADIUS + expand * 0.35,
    );
    ctx.lineWidth = 1.6 * (1 - ringT * 0.5);
    ctx.strokeStyle = `rgba(255, 226, 77, ${ringAlpha.toFixed(4)})`;
    ctx.stroke();
  }

  // 3. Subtle golden shimmer sweep clipped inside today's focus pill
  const sweepT = Math.min(1, elapsed / 950);
  if (sweepT < 1) {
    ctx.save();
    roundedRectPath(
      ctx,
      pillRect.x,
      pillRect.y,
      pillRect.w,
      pillRect.h,
      CELL_PILL_RADIUS,
    );
    ctx.clip();

    const bandPos = -0.4 + sweepT * 1.8;
    const sx0 = pillRect.x + pillRect.w * (bandPos - 0.35);
    const sy0 = pillRect.y;
    const sx1 = pillRect.x + pillRect.w * (bandPos + 0.35);
    const sy1 = pillRect.y + pillRect.h;

    const shimmerAlpha = Math.sin(sweepT * Math.PI) * 0.5 * fade;
    const sweepGrad = ctx.createLinearGradient(sx0, sy0, sx1, sy1);
    sweepGrad.addColorStop(0, "rgba(255, 248, 220, 0)");
    sweepGrad.addColorStop(0.5, `rgba(255, 248, 220, ${shimmerAlpha.toFixed(4)})`);
    sweepGrad.addColorStop(1, "rgba(255, 226, 77, 0)");

    ctx.fillStyle = sweepGrad;
    ctx.fillRect(pillRect.x, pillRect.y, pillRect.w, pillRect.h);
    ctx.restore();
  }

  // 4. Twinkling 4-point star sparkles & gold dust
  const motionEase = 1 - Math.pow(1 - t, 2.2);
  for (const p of glitter.particles) {
    const dist = p.startDist + p.travelDist * motionEase;
    const px = cx + Math.cos(p.angle) * dist;
    const py = cy + Math.sin(p.angle) * dist + p.liftY * motionEase;

    const twinkleWave = Math.sin(elapsed * 0.001 * p.twinkleSpeed + p.twinklePhase);
    const twinkle = 0.35 + 0.65 * twinkleWave * twinkleWave;
    const particleAlpha = fade * twinkle;

    if (p.isStar) {
      const size = p.baseSize * (0.65 + 0.4 * twinkle) * (0.45 + 0.55 * fade);
      const rot = p.rotation + elapsed * 0.001 * p.rotationSpeed;
      drawFourPointStar(ctx, px, py, size, rot, p.color, particleAlpha);
    } else {
      ctx.globalAlpha = Math.max(0, Math.min(1, particleAlpha * 0.85));
      ctx.beginPath();
      ctx.arc(px, py, p.baseSize * (0.5 + 0.5 * fade), 0, Math.PI * 2);
      ctx.fillStyle = p.color;
      ctx.fill();
    }
  }

  ctx.restore();
}

function paintStaticWeekdayHeader(
  ctx: CanvasRenderingContext2D,
  contentRect: Rect,
): void {
  const { colWidth } = getGridMetrics(contentRect);

  // 1. Weekday header row (`SUN` .. `SAT`)
  const headerCenterY = contentRect.y + WEEKDAY_HEADER_HEIGHT / 2;
  ctx.font = '700 11.5px "Segoe UI", system-ui, -apple-system, sans-serif';
  ctx.textAlign = "center";
  ctx.textBaseline = "middle";

  for (let col = 0; col < GRID_COLS; col++) {
    const cx = contentRect.x + colWidth * (col + 0.5);
    ctx.fillStyle = col === 0 ? COLOR_SUNDAY : COLOR_WEEKDAY_HEADER;
    ctx.fillText(WEEKDAY_LABELS[col], cx, headerCenterY);
  }

  // Subtle hairline divider below weekday headers
  const dividerY = contentRect.y + WEEKDAY_HEADER_HEIGHT + 5.5;
  ctx.beginPath();
  ctx.moveTo(contentRect.x + 8, dividerY);
  ctx.lineTo(contentRect.x + contentRect.w - 8, dividerY);
  ctx.lineWidth = 1;
  ctx.strokeStyle = "rgba(255, 255, 255, 0.06)";
  ctx.stroke();
}

function paintDynamicCalendarDays(
  ctx: CanvasRenderingContext2D,
  contentRect: Rect,
  cal: CalendarState,
  now: number,
): void {
  // 2. Monthly day grid (6 rows x 7 columns)
  const firstWeekday = getFirstWeekday(cal.viewYear, cal.viewMonth);
  const daysInMonth = getDaysInMonth(cal.viewYear, cal.viewMonth);
  const isCurrentMonth =
    cal.viewYear === cal.today.year && cal.viewMonth === cal.today.month;
  const focusedDay =
    cal.focusedDate !== null &&
    cal.focusedDate.year === cal.viewYear &&
    cal.focusedDate.month === cal.viewMonth
      ? cal.focusedDate.day
      : -1;

  let todayPillRect: Rect | null = null;
  ctx.textAlign = "center";
  ctx.textBaseline = "middle";
  let lastBoldState: boolean | null = null;

  for (let day = 1; day <= daysInMonth; day++) {
    const idx = firstWeekday + day - 1;
    const row = (idx / GRID_COLS) | 0;
    const col = idx % GRID_COLS;
    const pillRect = getCellPillRect(contentRect, row, col);
    const cx = pillRect.x + pillRect.w / 2;
    const cy = pillRect.y + pillRect.h / 2 + 0.5;

    const isToday = isCurrentMonth && day === cal.today.day;
    const isFocused = day === focusedDay;
    const isHovered = cal.hoveredDay === day;

    if (isToday) {
      todayPillRect = pillRect;
    }

    // Cell pill/ring background & border
    if (isToday && isFocused) {
      roundedRectPath(
        ctx,
        pillRect.x,
        pillRect.y,
        pillRect.w,
        pillRect.h,
        CELL_PILL_RADIUS,
      );
      ctx.fillStyle = isHovered
        ? "rgba(255, 193, 7, 0.28)"
        : "rgba(255, 193, 7, 0.22)";
      ctx.fill();
      ctx.lineWidth = 1.8;
      ctx.strokeStyle = COLOR_AMBER;
      ctx.stroke();
    } else if (isToday) {
      roundedRectPath(
        ctx,
        pillRect.x,
        pillRect.y,
        pillRect.w,
        pillRect.h,
        CELL_PILL_RADIUS,
      );
      ctx.fillStyle = isHovered
        ? "rgba(255, 193, 7, 0.18)"
        : "rgba(255, 193, 7, 0.11)";
      ctx.fill();
      ctx.lineWidth = 1.4;
      ctx.strokeStyle = "rgba(255, 193, 7, 0.72)";
      ctx.stroke();
    } else if (isFocused) {
      roundedRectPath(
        ctx,
        pillRect.x,
        pillRect.y,
        pillRect.w,
        pillRect.h,
        CELL_PILL_RADIUS,
      );
      ctx.fillStyle = isHovered
        ? "rgba(255, 255, 255, 0.13)"
        : "rgba(255, 255, 255, 0.09)";
      ctx.fill();
      ctx.lineWidth = 1.4;
      ctx.strokeStyle = "rgba(255, 255, 255, 0.34)";
      ctx.stroke();
    } else if (isHovered) {
      roundedRectPath(
        ctx,
        pillRect.x,
        pillRect.y,
        pillRect.w,
        pillRect.h,
        CELL_PILL_RADIUS,
      );
      ctx.fillStyle = "rgba(255, 255, 255, 0.075)";
      ctx.fill();
      ctx.lineWidth = 1.0;
      ctx.strokeStyle = "rgba(255, 255, 255, 0.14)";
      ctx.stroke();
    }

    // Day number
    const useBold = isToday || isFocused;
    if (useBold !== lastBoldState) {
      ctx.font = useBold
        ? '700 15px "Segoe UI", system-ui, -apple-system, sans-serif'
        : '500 15px "Segoe UI", system-ui, -apple-system, sans-serif';
      lastBoldState = useBold;
    }
    if (isToday) {
      ctx.fillStyle = isFocused ? COLOR_GOLD_CORE : COLOR_GOLD_LIGHT;
    } else if (col === 0) {
      ctx.fillStyle = COLOR_SUNDAY;
    } else {
      ctx.fillStyle = COLOR_DATE_DEFAULT;
    }
    ctx.fillText(DAY_LABELS[day] ?? String(day), cx, cy);
  }

  // 3. Golden glitter animation centered on today's cell (when active)
  if (todayPillRect && cal.glitter.active) {
    drawTodayGlitter(ctx, todayPillRect, cal.glitter, now);
  }
}

export function createCalendarContentHooks(cal: CalendarState): ContentHooks {
  return {
    paintStaticContent(
      ctx: CanvasRenderingContext2D,
      contentRect: Rect,
    ): void {
      paintStaticWeekdayHeader(ctx, contentRect);
    },

    paintDynamicContent(
      ctx: CanvasRenderingContext2D,
      contentRect: Rect,
      now: number,
    ): void {
      paintDynamicCalendarDays(ctx, contentRect, cal, now);
    },

    paintContent(
      ctx: CanvasRenderingContext2D,
      contentRect: Rect,
      now: number,
    ): void {
      paintStaticWeekdayHeader(ctx, contentRect);
      paintDynamicCalendarDays(ctx, contentRect, cal, now);
    },

    hitTestContent(pt: Point, contentRect: Rect): boolean {
      return hitTestCalendarDay(pt, contentRect, cal) !== null;
    },
  };
}
