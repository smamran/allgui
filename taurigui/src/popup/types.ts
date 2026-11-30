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

export type HitTarget = "none" | "close" | "header" | "pill" | "content";

export interface ContentHooks {
  /** Paint custom content inside the dark body content area (`56, 140, 380, 385`). */
  paintContent(ctx: CanvasRenderingContext2D, contentRect: Rect): void;
  /** Hit-test interactive elements inside the content area. */
  hitTestContent(pt: Point, contentRect: Rect): boolean;
}

export interface PopupState {
  closeHovered: boolean;
  closePressed: boolean;
  pillHovered: boolean;
  pillPressed: boolean;
  /** Animated hover factor in [0, 1] for smooth ~140ms pill transitions. */
  pillHoverProgress: number;
  contentHovered: boolean;
}

export interface PopupOptions {
  /** Label rendered inside the bottom yellow pill button. Defaults to `"Today"`. */
  pillLabel?: string;
  /** Modular content area hooks for future calendar grids or interactive widgets. */
  contentHooks?: ContentHooks;
  /** Callback invoked when the bottom pill button is clicked. */
  onPillClick?: () => void;
}
