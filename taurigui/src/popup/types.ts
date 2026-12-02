export interface Rect {
  readonly x: number;
  readonly y: number;
  readonly w: number;
  readonly h: number;
}

export interface Point {
  readonly x: number;
  readonly y: number;
}

export type HitTarget =
  | "none"
  | "close"
  | "prevMonth"
  | "nextMonth"
  | "header"
  | "pill"
  | "content";

export interface CalendarDate {
  readonly year: number;
  /** 0-indexed month (0 = January .. 11 = December). */
  readonly month: number;
  readonly day: number;
}

export interface ContentHooks {
  /** Paint custom content inside the dark body content area (`56, 140, 380, 385`). */
  paintContent(ctx: CanvasRenderingContext2D, contentRect: Rect, now: number): void;
  /** Optional split static layer hook (e.g., weekday headers & divider) eligible for offscreen caching. */
  paintStaticContent?(ctx: CanvasRenderingContext2D, contentRect: Rect): void;
  /** Optional split dynamic layer hook (e.g., day cells & animations) drawn over cached static layer. */
  paintDynamicContent?(ctx: CanvasRenderingContext2D, contentRect: Rect, now: number): void;
  /** Hit-test interactive elements inside the content area. */
  hitTestContent(pt: Point, contentRect: Rect): boolean;
}

export interface PopupState {
  closeHovered: boolean;
  closePressed: boolean;
  prevHovered: boolean;
  prevPressed: boolean;
  nextHovered: boolean;
  nextPressed: boolean;
  pillHovered: boolean;
  pillPressed: boolean;
  /** Animated hover factor in [0, 1] for smooth ~140ms pill transitions. */
  pillHoverProgress: number;
  contentHovered: boolean;
  /** Currently displayed calendar year. */
  viewYear: number;
  /** Currently displayed 0-indexed calendar month (`0..11`). */
  viewMonth: number;
  /** Optional watermark logo image drawn behind body content. */
  watermarkImage: HTMLImageElement | null;
}

export interface PopupOptions {
  /** Label rendered inside the bottom yellow pill button. Defaults to `"Today"`. */
  pillLabel?: string;
  /** Modular content area hooks for calendar grids or interactive widgets. */
  contentHooks?: ContentHooks;
  /** Callback invoked when the bottom pill button is clicked. */
  onPillClick?: () => void;
}
