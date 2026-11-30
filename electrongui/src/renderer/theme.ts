export interface Rect {
  x: number;
  y: number;
  width: number;
  height: number;
}

export interface Point {
  x: number;
  y: number;
}

export interface RgbColor {
  r: number;
  g: number;
  b: number;
}

/**
 * Formats an RGBA color using 0..255 alpha (matching native 8-bit channel specs).
 */
export function rgba(r: number, g: number, b: number, alpha255: number): string {
  const a = Math.max(0, Math.min(255, alpha255)) / 255;
  return `rgba(${r}, ${g}, ${b}, ${a.toFixed(4)})`;
}

export function hexToRgb(hex: string): RgbColor {
  const clean = hex.replace('#', '');
  return {
    r: parseInt(clean.slice(0, 2), 16),
    g: parseInt(clean.slice(2, 4), 16),
    b: parseInt(clean.slice(4, 6), 16),
  };
}

export function lerpRgbColor(fromHex: string, toHex: string, t: number): string {
  const clamped = Math.max(0, Math.min(1, t));
  const a = hexToRgb(fromHex);
  const b = hexToRgb(toHex);
  const r = Math.round(a.r + (b.r - a.r) * clamped);
  const g = Math.round(a.g + (b.g - a.g) * clamped);
  const bl = Math.round(a.b + (b.b - a.b) * clamped);
  return `rgb(${r}, ${g}, ${bl})`;
}

export const WINDOW_SIZE = {
  width: 492,
  height: 622,
} as const;

export const PADDING = {
  left: 36,
  top: 46,
  right: 36,
  bottom: 56,
} as const;

export const CARD_RECT: Rect = {
  x: PADDING.left,
  y: PADDING.top,
  width: 420,
  height: 520,
};

export const CARD_CORNER_RADIUS = 22.0;

export const HEADER_HEIGHT = 78;
export const HEADER_RECT: Rect = {
  x: CARD_RECT.x,
  y: CARD_RECT.y,
  width: CARD_RECT.width,
  height: HEADER_HEIGHT,
};

export const BODY_RECT: Rect = {
  x: CARD_RECT.x,
  y: CARD_RECT.y + HEADER_HEIGHT, // 124
  width: CARD_RECT.width,
  height: CARD_RECT.height - HEADER_HEIGHT, // 442
};

export const CONTENT_RECT: Rect = {
  x: 56,
  y: 140,
  width: 380,
  height: 384,
};

export const HEADER_NAV_SPEC = {
  prevButtonRect: {
    x: 52,
    y: 86,
    width: 26,
    height: 26,
  } as Rect,
  nextButtonRect: {
    x: 210,
    y: 86,
    width: 26,
    height: 26,
  } as Rect,
  buttonRadius: 13,
  chevronHalfW: 3.5,
  chevronHalfH: 5.5,
  chevronStrokeWidth: 2.0,
  hoverFill: rgba(0, 0, 0, 56),
  hoverBorder: rgba(255, 255, 255, 65),
  pressedFill: rgba(0, 0, 0, 96),
  pressedOffsetY: 0.5,
  chevronNormal: rgba(255, 255, 255, 225),
  chevronHover: rgba(255, 255, 255, 255),
  chevronPressed: '#FFE24D',
  monthCenterX: 144,
  textCenterY: 99.5,
  monthFont: '700 17px "Segoe UI", system-ui, -apple-system, sans-serif',
  yearRightX: 404,
  yearFont: '700 22px "Segoe UI", system-ui, -apple-system, sans-serif',
  textColor: '#FFFFFF',
  textShadowColor: rgba(0, 0, 0, 90),
} as const;

export const WATERMARK_SPEC = {
  centerX: 246,
  centerY: 335,
  size: 180,
  opacity: 0.12,
  src: './electrongui.png',
} as const;

export const CALENDAR_SPEC = {
  columns: 7,
  rows: 6,
  weekdayLabels: ['SUN', 'MON', 'TUE', 'WED', 'THU', 'FRI', 'SAT'] as const,
  weekdayRowTop: 140,
  weekdayRowHeight: 28,
  weekdayFont: '700 11px "Segoe UI", system-ui, -apple-system, sans-serif',
  dividerY: 173.5,
  dividerColor: rgba(255, 255, 255, 16),
  gridTop: 180,
  cellHeight: 57,
  cellWidth: 380 / 7,
  pillSize: 44,
  pillRadius: 13,
  dayFont: '600 15px "Segoe UI", system-ui, -apple-system, sans-serif',
  todayFont: '700 15px "Segoe UI", system-ui, -apple-system, sans-serif',
  sundayColor: '#F87171',
  regularColor: '#F1F4F9',
  mutedWeekdayColor: '#98A0B3',
  hoverFill: rgba(255, 255, 255, 20),
  hoverBorder: rgba(255, 255, 255, 34),
  selectedFill: rgba(255, 255, 255, 28),
  selectedBorder: rgba(255, 255, 255, 96),
  todayAccentColor: '#FFC107',
  todayBrightColor: '#FFE24D',
  todayCreamColor: '#FFF8DC',
  todayFill: rgba(255, 193, 7, 36),
  todayFocusedFill: rgba(255, 193, 7, 62),
  todayBorderWidth: 1.5,
  todayFocusedBorderWidth: 2.0,
} as const;

export const GLITTER_SPEC = {
  durationMs: 1800,
  starCount: 24,
  dustCount: 12,
  colors: ['#FFF8DC', '#FFE24D', '#FFC107'] as const,
} as const;

export const CARD_SHADOW_SPEC = {
  layers: 18,
  maxSpread: 24.0,
  offsetY: 10.0,
  baseAlpha: 26.0,
  expandXFactor: 0.85,
  expandTopFactor: 0.45,
  expandBottomFactor: 1.0,
  radiusSpreadFactor: 0.45,
} as const;

export const BODY_THEME = {
  gradientTop: '#131418',
  gradientBottom: '#0B0C0F',
  topSeamHighlight: rgba(255, 255, 255, 14),
  innerBorder: rgba(255, 255, 255, 20),
  innerBorderInset: 0.6,
} as const;

export const HEADER_THEME = {
  stops: [
    { offset: 0.0, color: '#E53935' },
    { offset: 0.55, color: '#C92320' },
    { offset: 1.0, color: '#9B1513' },
  ],
  glossHighlight: rgba(255, 255, 255, 62),
  glossInset: 0.75,
  glossStrokeWidth: 1.3,
  bottomDivider: rgba(0, 0, 0, 165),
  bottomDividerWidth: 1.2,
} as const;

export const RINGS_SPEC = {
  count: 4,
  horizontalInset: 70.0,
  ringWidth: 13.0,
  ringProtrudeTop: 26.0,
  ringPenetrate: 19.0,
  grommetRadius: 10.5,
  grommetRimRadius: 12.0,
  ringBottomExtra: 2.5,
  ringCornerRadius: 6.5,
  castShadowOffsetX: -8.5,
  castShadowTopOffset: 1.0,
  castShadowWidth: 18.0,
  castShadowHeight: 24.0,
  castShadowColor: rgba(0, 0, 0, 55),
  grommetRimTopColor: rgba(0, 0, 0, 110),
  grommetRimBottomColor: rgba(255, 140, 140, 42),
  holeGradientStops: [
    { offset: 0.0, color: '#070203' },
    { offset: 0.75, color: '#100506' },
    { offset: 1.0, color: '#290708' },
  ],
  cylindricalStops: [
    { offset: 0.0, color: '#575D66' },
    { offset: 0.18, color: '#BDC5CE' },
    { offset: 0.36, color: '#F4F7FA' },
    { offset: 0.56, color: '#9AA2AC' },
    { offset: 0.82, color: '#676E78' },
    { offset: 1.0, color: '#3B4048' },
  ],
  verticalDepthStops: [
    { offset: 0.0, color: rgba(255, 255, 255, 65) },
    { offset: 0.22, color: rgba(255, 255, 255, 10) },
    { offset: 0.72, color: rgba(0, 0, 0, 10) },
    { offset: 1.0, color: rgba(0, 0, 0, 125) },
  ],
  specularStops: [
    { offset: 0.0, color: rgba(255, 255, 255, 200) },
    { offset: 0.5, color: rgba(255, 255, 255, 130) },
    { offset: 1.0, color: rgba(255, 255, 255, 20) },
  ],
  outerContourColor: rgba(18, 20, 24, 150),
  outerContourWidth: 0.9,
} as const;

export const CLOSE_BUTTON_SPEC = {
  size: 28,
  margin: 14,
  rect: {
    x: CARD_RECT.x + CARD_RECT.width - 14 - 28, // 414
    y: CARD_RECT.y + 14, // 60
    width: 28,
    height: 28,
  } as Rect,
  glyphInset: 9,
  strokeWidth: 1.85,
  hoverFill: rgba(0, 0, 0, 55),
  hoverBorder: rgba(255, 255, 255, 45),
  pressedFill: rgba(0, 0, 0, 95),
  glyphNormal: rgba(255, 255, 255, 170),
  glyphHover: rgba(255, 255, 255, 235),
  glyphPressed: rgba(255, 255, 255, 245),
  pressedOffsetY: 0.5,
} as const;

export const PILL_BUTTON_SPEC = {
  width: 188,
  height: 46,
  radius: 23.0,
  rect: {
    x: CARD_RECT.x + CARD_RECT.width / 2 - 188 / 2, // 152
    y: CARD_RECT.y + CARD_RECT.height - 46 / 2, // 543
    width: 188,
    height: 46,
  } as Rect,
  pressedOffsetY: 1.5,
  hoverAnimationMs: 140,
  shadowNormal: {
    layers: 13,
    maxSpread: 13.0,
    offsetY: 7.0,
    baseAlpha: 28.0,
  },
  shadowPressed: {
    layers: 8,
    maxSpread: 7.0,
    offsetY: 3.0,
    baseAlpha: 24.0,
  },
  gradientNormal: ['#FFE24D', '#FFC20E', '#F59A00'] as const,
  gradientHover: ['#FFEC75', '#FFD02E', '#FFAA00'] as const,
  gradientPressed: ['#F2AF00', '#E29300', '#CC7A00'] as const,
  specularNormalAlpha: 145,
  specularPressedAlpha: 80,
  specularFadeEnd: 0.45,
  specularStrokeWidth: 1.4,
  borderColor: rgba(130, 78, 0, 110),
  borderWidth: 1.0,
  labelDefault: 'Today',
  labelColor: '#1F1500',
  labelFont: '600 14.67px "Segoe UI", system-ui, -apple-system, sans-serif',
} as const;
