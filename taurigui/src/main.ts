import { getCurrentWindow } from "@tauri-apps/api/window";
import tauriguiLogoUrl from "./assets/taurigui.png";
import {
  advanceGlitter,
  createCalendarContentHooks,
  createInitialCalendarState,
  getLocalToday,
  hitTestCalendarDay,
  stepMonth,
  stepYear,
  stopGlitter,
  syncFocusedDateForNavigation,
  triggerTodayJumpAndGlitter,
} from "./popup/calendar";
import { isPointInCircle, isPointInPill } from "./popup/geometry";
import {
  CLOSE_CENTER_X,
  CLOSE_CENTER_Y,
  CLOSE_RADIUS,
  CONTENT_RECT,
  NEXT_BUTTON_RECT,
  PILL_RADIUS,
  PREV_BUTTON_RECT,
  WINDOW_HEIGHT,
  WINDOW_WIDTH,
  getPillRect,
  hitTestPopup,
  isPointInHeaderNavButton,
  renderPopup,
} from "./popup/renderer";
import type { HitTarget, Point, PopupOptions, PopupState } from "./popup/types";

const HOVER_ANIMATION_MS = 140;

type ActivePointerButton = "close" | "prevMonth" | "nextMonth" | "pill" | "content";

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
  const calendar = createInitialCalendarState();
  const contentHooks =
    options.contentHooks ?? createCalendarContentHooks(calendar);

  const watermark = new Image();
  let disposed = false;

  const state: PopupState = {
    closeHovered: false,
    closePressed: false,
    prevHovered: false,
    prevPressed: false,
    nextHovered: false,
    nextPressed: false,
    pillHovered: false,
    pillPressed: false,
    pillHoverProgress: 0,
    contentHovered: false,
    viewYear: calendar.viewYear,
    viewMonth: calendar.viewMonth,
    watermarkImage: null,
  };

  let dpr = window.devicePixelRatio || 1;
  let needsRender = true;
  let rafId = 0;
  let lastFrameTime = performance.now();
  let activePointerButton: ActivePointerButton | null = null;
  let activePointerId: number | null = null;
  let pressedDay: number | null = null;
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
    renderPopup(ctx, dpr, state, pillLabel, contentHooks, performance.now());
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

    const wasGlittering = calendar.glitter.active;
    const glitterRunning = advanceGlitter(calendar, now);
    if (wasGlittering) {
      // Render final clean frame when glitter transitions from active -> finished.
      needsRender = true;
    }

    if (needsRender) {
      needsRender = false;
      renderPopup(ctx, dpr, state, pillLabel, contentHooks, now);
    }

    if (state.pillHoverProgress !== targetHover || glitterRunning) {
      rafId = requestAnimationFrame(tick);
    }
  };

  const requestRedraw = (): void => {
    needsRender = true;
    scheduleFrame();
  };

  watermark.addEventListener("load", () => {
    if (disposed) return;
    state.watermarkImage = watermark;
    requestRedraw();
  });
  watermark.src = tauriguiLogoUrl;
  if (watermark.complete && watermark.naturalWidth > 0) {
    state.watermarkImage = watermark;
  }

  const applyCalendarView = (
    nextYear: number,
    nextMonth: number,
    syncFocus: boolean,
  ): void => {
    const prevYear = calendar.viewYear;
    const prevMonth = calendar.viewMonth;
    if (nextYear === prevYear && nextMonth === prevMonth) {
      return;
    }
    calendar.viewYear = nextYear;
    calendar.viewMonth = nextMonth;
    if (syncFocus) {
      calendar.focusedDate = syncFocusedDateForNavigation(
        calendar.focusedDate,
        prevYear,
        prevMonth,
        nextYear,
        nextMonth,
      );
    }
    calendar.today = getLocalToday();
    calendar.hoveredDay = null;
    stopGlitter(calendar);
    state.viewYear = nextYear;
    state.viewMonth = nextMonth;
    requestRedraw();
  };

  const navigateMonth = (delta: number, syncFocus = false): void => {
    const next = stepMonth(calendar.viewYear, calendar.viewMonth, delta);
    applyCalendarView(next.year, next.month, syncFocus);
  };

  const navigateYear = (delta: number, syncFocus = false): void => {
    const next = stepYear(calendar.viewYear, calendar.viewMonth, delta);
    applyCalendarView(next.year, next.month, syncFocus);
  };

  const jumpToToday = (): void => {
    triggerTodayJumpAndGlitter(calendar, performance.now());
    state.viewYear = calendar.viewYear;
    state.viewMonth = calendar.viewMonth;
    requestRedraw();
    options.onPillClick?.();
  };

  const getLocalPoint = (e: PointerEvent): Point => {
    const rect = canvas.getBoundingClientRect();
    return {
      x: e.clientX - rect.left,
      y: e.clientY - rect.top,
    };
  };

  let currentCursor = "";
  const updateCursor = (target: HitTarget): void => {
    const nextCursor =
      target === "close" ||
      target === "prevMonth" ||
      target === "nextMonth" ||
      target === "pill" ||
      target === "content"
        ? "pointer"
        : "default";
    if (nextCursor !== currentCursor) {
      currentCursor = nextCursor;
      canvas.style.cursor = nextCursor;
    }
  };

  const resetPointerStates = (): void => {
    const changed =
      state.closeHovered ||
      state.closePressed ||
      state.prevHovered ||
      state.prevPressed ||
      state.nextHovered ||
      state.nextPressed ||
      state.pillHovered ||
      state.pillPressed ||
      state.contentHovered ||
      calendar.hoveredDay !== null;
    state.closeHovered = false;
    state.closePressed = false;
    state.prevHovered = false;
    state.prevPressed = false;
    state.nextHovered = false;
    state.nextPressed = false;
    state.pillHovered = false;
    state.pillPressed = false;
    state.contentHovered = false;
    calendar.hoveredDay = null;
    activePointerButton = null;
    activePointerId = null;
    pressedDay = null;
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
      activePointerButton === null || activePointerButton === "close"
        ? hit === "close"
        : false;
    const nextPrevHovered =
      activePointerButton === null || activePointerButton === "prevMonth"
        ? hit === "prevMonth"
        : false;
    const nextNextHovered =
      activePointerButton === null || activePointerButton === "nextMonth"
        ? hit === "nextMonth"
        : false;
    const nextPillHovered =
      activePointerButton === null || activePointerButton === "pill"
        ? hit === "pill"
        : false;
    const nextContentHovered =
      activePointerButton === null || activePointerButton === "content"
        ? hit === "content"
        : false;

    const nextHoveredDay = nextContentHovered
      ? hitTestCalendarDay(pt, CONTENT_RECT, calendar)
      : null;

    if (
      state.closeHovered !== nextCloseHovered ||
      state.prevHovered !== nextPrevHovered ||
      state.nextHovered !== nextNextHovered ||
      state.pillHovered !== nextPillHovered ||
      state.contentHovered !== nextContentHovered ||
      calendar.hoveredDay !== nextHoveredDay
    ) {
      state.closeHovered = nextCloseHovered;
      state.prevHovered = nextPrevHovered;
      state.nextHovered = nextNextHovered;
      state.pillHovered = nextPillHovered;
      state.contentHovered = nextContentHovered;
      calendar.hoveredDay = nextHoveredDay;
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

    if (hit === "prevMonth") {
      activePointerButton = "prevMonth";
      activePointerId = e.pointerId;
      state.prevPressed = true;
      state.prevHovered = true;
      canvas.setPointerCapture(e.pointerId);
      requestRedraw();
      return;
    }

    if (hit === "nextMonth") {
      activePointerButton = "nextMonth";
      activePointerId = e.pointerId;
      state.nextPressed = true;
      state.nextHovered = true;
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

    if (hit === "content") {
      const day = hitTestCalendarDay(pt, CONTENT_RECT, calendar);
      if (day !== null) {
        activePointerButton = "content";
        activePointerId = e.pointerId;
        pressedDay = day;
        canvas.setPointerCapture(e.pointerId);
      }
      return;
    }

    if (hit === "header") {
      // Drag only inside the red header band (excluding `<`, `>`, and `x` buttons).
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

    const button = activePointerButton;
    activePointerButton = null;
    activePointerId = null;

    if (button === "close") {
      const insideClose = isPointInCircle(
        pt,
        CLOSE_CENTER_X,
        CLOSE_CENTER_Y,
        CLOSE_RADIUS,
      );
      state.closePressed = false;
      state.closeHovered = insideClose;
      requestRedraw();

      if (insideClose) {
        void closeWindowCleanly();
      }
      return;
    }

    if (button === "prevMonth") {
      const insidePrev = isPointInHeaderNavButton(pt, PREV_BUTTON_RECT);
      state.prevPressed = false;
      state.prevHovered = insidePrev;
      requestRedraw();

      if (insidePrev) {
        navigateMonth(-1);
      }
      return;
    }

    if (button === "nextMonth") {
      const insideNext = isPointInHeaderNavButton(pt, NEXT_BUTTON_RECT);
      state.nextPressed = false;
      state.nextHovered = insideNext;
      requestRedraw();

      if (insideNext) {
        navigateMonth(1);
      }
      return;
    }

    if (button === "pill") {
      const insidePill = isPointInPill(
        pt,
        getPillRect(state.pillPressed),
        PILL_RADIUS,
      );
      state.pillPressed = false;
      state.pillHovered = insidePill;
      requestRedraw();

      if (insidePill) {
        jumpToToday();
      }
      return;
    }

    if (button === "content") {
      const releasedDay = hitTestCalendarDay(pt, CONTENT_RECT, calendar);
      const targetDay = pressedDay;
      pressedDay = null;
      if (releasedDay !== null && releasedDay === targetDay) {
        calendar.focusedDate = {
          year: calendar.viewYear,
          month: calendar.viewMonth,
          day: releasedDay,
        };
        requestRedraw();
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
      return;
    }

    if (e.altKey || e.ctrlKey || e.metaKey) {
      return;
    }

    if (e.key === " " || e.code === "Space" || e.key === "Home") {
      e.preventDefault();
      if (!e.repeat) {
        jumpToToday();
      }
      return;
    }

    if (e.key === "ArrowLeft") {
      e.preventDefault();
      navigateMonth(-1, true);
    } else if (e.key === "ArrowRight") {
      e.preventDefault();
      navigateMonth(1, true);
    } else if (e.key === "ArrowUp") {
      e.preventDefault();
      navigateYear(1, true);
    } else if (e.key === "ArrowDown") {
      e.preventDefault();
      navigateYear(-1, true);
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
  renderPopup(ctx, dpr, state, pillLabel, contentHooks, performance.now());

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
    disposed = true;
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
