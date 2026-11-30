import type { ContentHooks, Point, Rect } from "./types";

/**
 * Default empty content hook keeping the middle content area
 * (`x = 56, y = 140, w = 380, h = 385`) clean and uncluttered.
 *
 * Replace or extend these hooks to render calendar grids, dates,
 * or interactive cells inside `contentRect`.
 */
export const defaultContentHooks: ContentHooks = {
  paintContent(_ctx: CanvasRenderingContext2D, _contentRect: Rect): void {
    // Intentionally empty by default.
  },

  hitTestContent(_pt: Point, _contentRect: Rect): boolean {
    return false;
  },
};
