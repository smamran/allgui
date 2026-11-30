import { getCurrentWindow } from "@tauri-apps/api/window";
import { defaultContentHooks } from "./popup/content";
import {
  CLOSE_CENTER_X,
  CLOSE_CENTER_Y,
  CLOSE_RADIUS,
  WINDOW_HEIGHT,
  WINDOW_WIDTH,
  getPillRect,
  hitTestPopup,
  renderPopup,
} from "./popup/renderer";
import { isPointInCircle, isPointInPill } from "./popup/geometry";
import type { HitTarget, Point, PopupOptions, PopupState } from "./popup/types";
import { PILL_RADIUS } from "./popup/renderer";

const HOVER_ANIMATION_MS = 140;

export function mountPopup(
  canvas: HTMLCanvasElement,
  options: PopupOptions = {},
): () => void {
  const ctx = canvas.getContext("2d", { alpha: true });
  if (!ctx) {
    throw new Error("2D canvas context with alpha transparency is unavailable.");
  }

  const appWindow = getCurrentWindow();
  const pillLabel = options.pillLabel ?? "Today";
  const contentHooks = options.contentHooks ?? defaultContentHooks;

  const state: PopupState = {
    closeHovered: false,
    closePressed: false,
    pillHovered: false,
    pillPressed: false,
    pillHoverProgress: 0,
    contentHovered: false,
  };

  let dpr = window.devicePixelRatio || 1;
  let needsRender = true;
  let rafId = 0;
  let lastFrameTime = performance.now();
  let activePointerButton: "close" | "pill" | null = null;
  let activePointerId: number | null = null;
  let dpiMediaQuery: MediaQueryList | null = null;

  const syncCanvasScale = (): void => {
    dpr = window.devicePixelRatio || 1;
    const targetW = Math.round(WINDOW_WIDTH * dpr);
    const targetH = Math.round(WINDOW_HEIGHT * dpr);
    if (canvas.width !== targetW || canvas.height !== targetH) {
      canvas.width = targetW;
      canvas.height = targetH;
    }
    canvas.style.width = `${WINDOW_WIDTH}px`;
    canvas.style.height = `${WINDOW_HEIGHT}px`;
    needsRender = true;
  };

  const onDpiChange = (): void => {
    syncCanvasScale();
    renderPopup(ctx, dpr, state, pillLabel, contentHooks);
    watchDpi();
  };

  const watchDpi = (): void => {
    dpiMediaQuery?.removeEventListener("change", onDpiChange);
    dpiMediaQuery = window.matchMedia(
      `(resolution: ${window.devicePixelRatio || 1}dppx)`,
    );
    dpiMediaQuery.addEventListener("change", onDpiChange, { once: true });
  };

  const scheduleFrame = (): void => {
    if (rafId !== 0) return;
    lastFrameTime = performance.now();
    rafId = requestAnimationFrame(tick);
  };

  const tick = (now: number): void => {
    rafId = 0;
    const dt = Math.max(0, now - lastFrameTime);
    lastFrameTime = now;

    const targetHover = state.pillHovered && !state.pillPressed ? 1 : 0;
    if (state.pillHoverProgress !== targetHover) {
      const step = dt / HOVER_ANIMATION_MS;
      if (state.pillHoverProgress < targetHover) {
        state.pillHoverProgress = Math.min(1, state.pillHoverProgress + step);
      } else {
        state.pillHoverProgress = Math.max(0, state.pillHoverProgress - step);
      }
      needsRender = true;
    }

    if (needsRender) {
      needsRender = false;
      renderPopup(ctx, dpr, state, pillLabel, contentHooks);
    }

    if (state.pillHoverProgress !== targetHover) {
      rafId = requestAnimationFrame(tick);
    }
  };

  const requestRedraw = (): void => {
    needsRender = true;
    scheduleFrame();
  };

  const getLocalPoint = (e: PointerEvent): Point => {
    const rect = canvas.getBoundingClientRect();
    return {
      x: e.clientX - rect.left,
      y: e.clientY - rect.top,
    };
  };

  const updateCursor = (target: HitTarget): void => {
    if (target === "close" || target === "pill" || target === "content") {
      canvas.style.cursor = "pointer";
    } else {
      canvas.style.cursor = "default";
    }
  };

  const resetPointerStates = (): void => {
    const changed =
      state.closeHovered ||
      state.closePressed ||
      state.pillHovered ||
      state.pillPressed ||
      state.contentHovered;
    state.closeHovered = false;
    state.closePressed = false;
    state.pillHovered = false;
    state.pillPressed = false;
    state.contentHovered = false;
    activePointerButton = null;
    activePointerId = null;
    canvas.style.cursor = "default";
    if (changed) {
      requestRedraw();
    }
  };

  const closeWindowCleanly = async (): Promise<void> => {
    try {
      await appWindow.close();
    } catch {
      await appWindow.destroy();
    }
  };

  const onPointerMove = (e: PointerEvent): void => {
    const pt = getLocalPoint(e);
    const hit = hitTestPopup(pt, state, contentHooks);

    const nextCloseHovered =
      activePointerButton === "pill" ? false : hit === "close";
    const nextPillHovered =
      activePointerButton === "close" ? false : hit === "pill";
    const nextContentHovered =
      activePointerButton === null ? hit === "content" : false;

    if (
      state.closeHovered !== nextCloseHovered ||
      state.pillHovered !== nextPillHovered ||
      state.contentHovered !== nextContentHovered
    ) {
      state.closeHovered = nextCloseHovered;
      state.pillHovered = nextPillHovered;
      state.contentHovered = nextContentHovered;
      requestRedraw();
    }

    updateCursor(hit);
  };

  const onPointerDown = (e: PointerEvent): void => {
    if (e.button !== 0) return;

    const pt = getLocalPoint(e);
    const hit = hitTestPopup(pt, state, contentHooks);

    if (hit === "close") {
      activePointerButton = "close";
      activePointerId = e.pointerId;
      state.closePressed = true;
      state.closeHovered = true;
      canvas.setPointerCapture(e.pointerId);
      requestRedraw();
      return;
    }

    if (hit === "pill") {
      activePointerButton = "pill";
      activePointerId = e.pointerId;
      state.pillPressed = true;
      state.pillHovered = true;
      canvas.setPointerCapture(e.pointerId);
      requestRedraw();
      return;
    }

    if (hit === "header") {
      // Drag only inside the red header band (excluding the close button).
      void appWindow.startDragging();
    }
  };

  const onPointerUp = (e: PointerEvent): void => {
    if (activePointerButton === null) return;

    const pt = getLocalPoint(e);
    if (
      activePointerId !== null &&
      canvas.hasPointerCapture(activePointerId)
    ) {
      canvas.releasePointerCapture(activePointerId);
    }

    if (activePointerButton === "close") {
      const insideClose = isPointInCircle(
        pt,
        CLOSE_CENTER_X,
        CLOSE_CENTER_Y,
        CLOSE_RADIUS,
      );
      state.closePressed = false;
      state.closeHovered = insideClose;
      activePointerButton = null;
      activePointerId = null;
      requestRedraw();

      if (insideClose) {
        void closeWindowCleanly();
      }
      return;
    }

    if (activePointerButton === "pill") {
      const insidePill = isPointInPill(
        pt,
        getPillRect(state.pillPressed),
        PILL_RADIUS,
      );
      state.pillPressed = false;
      state.pillHovered = insidePill;
      activePointerButton = null;
      activePointerId = null;
      requestRedraw();

      if (insidePill) {
        options.onPillClick?.();
      }
    }
  };

  const onPointerCancel = (): void => {
    resetPointerStates();
  };

  const onPointerLeave = (): void => {
    if (activePointerButton === null) {
      resetPointerStates();
    }
  };

  const onWindowBlur = (): void => {
    resetPointerStates();
  };

  const onKeyDown = (e: KeyboardEvent): void => {
    if (e.key === "Escape") {
      e.preventDefault();
      void closeWindowCleanly();
    }
  };

  const onResize = (): void => {
    syncCanvasScale();
    requestRedraw();
  };

  const onContextMenu = (e: MouseEvent): void => {
    e.preventDefault();
  };

  syncCanvasScale();
  watchDpi();
  renderPopup(ctx, dpr, state, pillLabel, contentHooks);

  canvas.addEventListener("pointermove", onPointerMove);
  canvas.addEventListener("pointerdown", onPointerDown);
  canvas.addEventListener("pointerup", onPointerUp);
  canvas.addEventListener("pointercancel", onPointerCancel);
  canvas.addEventListener("pointerleave", onPointerLeave);
  canvas.addEventListener("contextmenu", onContextMenu);
  window.addEventListener("blur", onWindowBlur);
  window.addEventListener("keydown", onKeyDown);
  window.addEventListener("resize", onResize);

  return () => {
    if (rafId !== 0) {
      cancelAnimationFrame(rafId);
      rafId = 0;
    }
    dpiMediaQuery?.removeEventListener("change", onDpiChange);
    canvas.removeEventListener("pointermove", onPointerMove);
    canvas.removeEventListener("pointerdown", onPointerDown);
    canvas.removeEventListener("pointerup", onPointerUp);
    canvas.removeEventListener("pointercancel", onPointerCancel);
    canvas.removeEventListener("pointerleave", onPointerLeave);
    canvas.removeEventListener("contextmenu", onContextMenu);
    window.removeEventListener("blur", onWindowBlur);
    window.removeEventListener("keydown", onKeyDown);
    window.removeEventListener("resize", onResize);
  };
}

const canvas = document.getElementById("popup-canvas");
if (canvas instanceof HTMLCanvasElement) {
  mountPopup(canvas, {
    pillLabel: "Today",
  });
}
