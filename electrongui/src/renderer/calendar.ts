import {
  CALENDAR_SPEC,
  CONTENT_RECT,
  GLITTER_SPEC,
  Point,
  Rect,
} from './theme';

export interface CalendarDate {
  year: number;
  month: number; // 0..11
  day: number; // 1..31
}

export interface CalendarCell {
  row: number;
  col: number;
  day: number;
  cellRect: Rect;
  pillRect: Rect;
  center: Point;
}

export interface GlitterParticle {
  kind: 'star' | 'dust';
  angle: number;
  startRadius: number;
  travelDist: number;
  liftY: number;
  size: number;
  rotation: number;
  rotationSpeed: number;
  twinkleFreq: number;
  twinklePhase: number;
  color: string;
  delayRatio: number;
}

export interface GlitterState {
  active: boolean;
  startTime: number;
  elapsedMs: number;
  origin: Point;
  pillRect: Rect;
  particles: GlitterParticle[];
}

export const MONTH_NAMES: readonly string[] = [
  'JANUARY',
  'FEBRUARY',
  'MARCH',
  'APRIL',
  'MAY',
  'JUNE',
  'JULY',
  'AUGUST',
  'SEPTEMBER',
  'OCTOBER',
  'NOVEMBER',
  'DECEMBER',
];

/**
 * Returns the system's current local year, month (0..11), and day of month.
 */
export function getLocalToday(): CalendarDate {
  const now = new Date();
  return {
    year: now.getFullYear(),
    month: now.getMonth(),
    day: now.getDate(),
  };
}

/**
 * Returns the number of days in the given (year, month) where month is 0..11.
 */
export function getDaysInMonth(year: number, month: number): number {
  return new Date(year, month + 1, 0).getDate();
}

/**
 * Steps a (year, month) pair by `delta` months, wrapping cleanly across year boundaries.
 */
export function stepMonth(
  year: number,
  month: number,
  delta: number
): { year: number; month: number } {
  const totalMonths = year * 12 + month + delta;
  const nextYear = Math.floor(totalMonths / 12);
  const nextMonth = ((totalMonths % 12) + 12) % 12;
  return { year: nextYear, month: nextMonth };
}

/**
 * Steps a (year, month) pair by `delta` years while keeping the month unchanged.
 */
export function stepYear(
  year: number,
  month: number,
  delta: number
): { year: number; month: number } {
  return { year: year + delta, month };
}

/**
 * Moves a currently active selection in `(prevYear, prevMonth)` to `(targetYear, targetMonth)`,
 * clamping the day to the last valid day of the target month.
 */
export function syncSelectedDateForNavigation(
  selectedDate: CalendarDate | null,
  prevYear: number,
  prevMonth: number,
  targetYear: number,
  targetMonth: number
): CalendarDate | null {
  if (
    !selectedDate ||
    selectedDate.year !== prevYear ||
    selectedDate.month !== prevMonth
  ) {
    return selectedDate;
  }
  const maxDay = getDaysInMonth(targetYear, targetMonth);
  return {
    year: targetYear,
    month: targetMonth,
    day: Math.min(selectedDate.day, maxDay),
  };
}

/**
 * Builds the laid-out day cells for the given (year, month) in a 6x7 SUN-SAT grid.
 */
export function buildMonthCells(year: number, month: number): CalendarCell[] {
  const firstDayOfWeek = new Date(year, month, 1).getDay();
  const daysInMonth = new Date(year, month + 1, 0).getDate();
  const { cellWidth, cellHeight, gridTop, pillSize } = CALENDAR_SPEC;

  const cells: CalendarCell[] = [];
  for (let day = 1; day <= daysInMonth; day++) {
    const slot = firstDayOfWeek + (day - 1);
    const row = Math.floor(slot / CALENDAR_SPEC.columns);
    const col = slot % CALENDAR_SPEC.columns;

    const cellX = CONTENT_RECT.x + col * cellWidth;
    const cellY = gridTop + row * cellHeight;
    const pillX = cellX + (cellWidth - pillSize) / 2;
    const pillY = cellY + (cellHeight - pillSize) / 2;

    cells.push({
      row,
      col,
      day,
      cellRect: {
        x: cellX,
        y: cellY,
        width: cellWidth,
        height: cellHeight,
      },
      pillRect: {
        x: pillX,
        y: pillY,
        width: pillSize,
        height: pillSize,
      },
      center: {
        x: cellX + cellWidth / 2,
        y: cellY + cellHeight / 2,
      },
    });
  }

  return cells;
}

/**
 * Finds the day cell for a specific day of month, if present.
 */
export function findCellByDay(
  cells: readonly CalendarCell[],
  day: number
): CalendarCell | null {
  if (day < 1 || day > cells.length) {
    return null;
  }
  return cells[day - 1] ?? null;
}

/**
 * Creates a fresh ~1.8s golden glitter burst centered on the target cell.
 */
export function createGlitterBurst(
  nowMs: number,
  origin: Point,
  pillRect: Rect
): GlitterState {
  const particles: GlitterParticle[] = [];
  const colors = GLITTER_SPEC.colors;

  for (let i = 0; i < GLITTER_SPEC.starCount; i++) {
    const baseAngle = (i / GLITTER_SPEC.starCount) * Math.PI * 2;
    const angle = baseAngle + (Math.random() - 0.5) * 0.35;
    particles.push({
      kind: 'star',
      angle,
      startRadius: 10 + Math.random() * 14,
      travelDist: 16 + Math.random() * 28,
      liftY: -4 - Math.random() * 10,
      size: 3.8 + Math.random() * 4.4,
      rotation: Math.random() * Math.PI * 2,
      rotationSpeed: (Math.random() - 0.5) * 3.2,
      twinkleFreq: 8 + Math.random() * 8,
      twinklePhase: Math.random() * Math.PI * 2,
      color: colors[i % colors.length],
      delayRatio: Math.random() * 0.14,
    });
  }

  for (let i = 0; i < GLITTER_SPEC.dustCount; i++) {
    const angle = Math.random() * Math.PI * 2;
    particles.push({
      kind: 'dust',
      angle,
      startRadius: 12 + Math.random() * 16,
      travelDist: 14 + Math.random() * 26,
      liftY: -3 - Math.random() * 9,
      size: 1.4 + Math.random() * 1.6,
      rotation: 0,
      rotationSpeed: 0,
      twinkleFreq: 10 + Math.random() * 10,
      twinklePhase: Math.random() * Math.PI * 2,
      color: colors[(i + 1) % colors.length],
      delayRatio: Math.random() * 0.18,
    });
  }

  return {
    active: true,
    startTime: nowMs,
    elapsedMs: 0,
    origin,
    pillRect,
    particles,
  };
}
