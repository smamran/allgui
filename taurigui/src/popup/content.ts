import type { ContentHooks, Point, Rect } from "./types";

/**
 * Default empty content hook keeping the middle content area
 * (`x = 56, y = 140, w = 380, h = 385`) clean and uncluttered.
 */
export const defaultContentHooks: ContentHooks = {
  paintContent(
    _ctx: CanvasRenderingContext2D,
    _contentRect: Rect,
    _now: number,
  ): void {
    // Intentionally empty by default.
  },

  hitTestContent(_pt: Point, _contentRect: Rect): boolean {
    return false;
  },
};
