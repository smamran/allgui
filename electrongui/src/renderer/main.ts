import {
  buildMonthCells,
  createGlitterBurst,
  findCellByDay,
  getLocalToday,
  stepMonth,
  stepYear,
  syncSelectedDateForNavigation,
} from './calendar';
import {
  PopupRenderState,
  hitTestCalendarDay,
  hitTestCloseButton,
  hitTestHeaderDrag,
  hitTestNextMonthButton,
  hitTestPillButton,
  hitTestPrevMonthButton,
  hitTestVisiblePopup,
  renderPopup,
} from './renderer';
import {
  GLITTER_SPEC,
  PILL_BUTTON_SPEC,
  Point,
  WATERMARK_SPEC,
  WINDOW_SIZE,
} from './theme';

interface WindowAPI {
  getWindowPosition: () => Promise<[number, number]>;
  setWindowPosition: (x: number, y: number) => Promise<void>;
  closeWindow: () => Promise<void>;
  setIgnoreMouseEvents: (ignore: boolean) => Promise<void>;
}

declare global {
  interface Window {
    windowAPI: WindowAPI;
  }
}

interface DragState {
  active: boolean;
  pointerId: number | null;
  startScreenX: number;
  startScreenY: number;
  startWinX: number;
  startWinY: number;
  winReady: boolean;
}

type PressTarget = 'close' | 'prev' | 'next' | 'pill' | 'day' | null;

function getCanvasPoint(canvas: HTMLCanvasElement, e: PointerEvent): Point {
  const rect = canvas.getBoundingClientRect();
  return {
    x: e.clientX - rect.left,
    y: e.clientY - rect.top,
  };
}

function init(): void {
  const canvas = document.getElementById('popup-canvas') as HTMLCanvasElement | null;
  if (!canvas) {
    throw new Error('Missing #popup-canvas element');
  }

  const ctx = canvas.getContext('2d', { alpha: true });
  if (!ctx) {
    throw new Error('Failed to acquire 2D canvas context');
  }

  const initialToday = getLocalToday();
  const logoImage = new Image();

  const state: PopupRenderState = {
    closeHovered: false,
    closePressed: false,
    prevHovered: false,
    prevPressed: false,
    nextHovered: false,
    nextPressed: false,
    pillHovered: false,
    pillPressed: false,
    pillHoverProgress: 0,
    pillLabel: PILL_BUTTON_SPEC.labelDefault,
    viewYear: initialToday.year,
    viewMonth: initialToday.month,
    today: initialToday,
    selectedDate: { ...initialToday },
    hoveredDay: null,
    cells: buildMonthCells(initialToday.year, initialToday.month),
    logoImage,
    glitter: null,
  };

  const drag: DragState = {
    active: false,
    pointerId: null,
    startScreenX: 0,
    startScreenY: 0,
    startWinX: 0,
    startWinY: 0,
    winReady: false,
  };

  let activePressTarget: PressTarget = null;
  let pressedDay: number | null = null;
  let lastIgnoreMouse: boolean | null = null;
  let lastCursor = '';
  let rafId: number | null = null;
  let dragRafId: number | null = null;
  let pendingDragPos: { x: number; y: number } | null = null;
  let lastFrameTime = performance.now();
  let currentDpr = Math.max(1, window.devicePixelRatio || 1);
  let cellsYear = initialToday.year;
  let cellsMonth = initialToday.month;

  const ensureCellsFresh = (): void => {
    if (cellsYear !== state.viewYear || cellsMonth !== state.viewMonth) {
      state.cells = buildMonthCells(state.viewYear, state.viewMonth);
      cellsYear = state.viewYear;
      cellsMonth = state.viewMonth;
    }
  };

  const setCanvasCursor = (cursor: string): void => {
    if (lastCursor !== cursor) {
      lastCursor = cursor;
      canvas.style.cursor = cursor;
    }
  };

  const flushDragPosition = (): void => {
    dragRafId = null;
    if (!drag.active || !drag.winReady || !pendingDragPos) {
      pendingDragPos = null;
      return;
    }
    const pos = pendingDragPos;
    pendingDragPos = null;
    void window.windowAPI.setWindowPosition(pos.x, pos.y);
  };

  const scheduleDragFlush = (): void => {
    if (dragRafId !== null) {
      return;
    }
    dragRafId = requestAnimationFrame(flushDragPosition);
  };

  const syncCanvasScale = (): void => {
    currentDpr = Math.max(1, window.devicePixelRatio || 1);
    const targetW = Math.round(WINDOW_SIZE.width * currentDpr);
    const targetH = Math.round(WINDOW_SIZE.height * currentDpr);
    if (canvas.width !== targetW || canvas.height !== targetH) {
      canvas.width = targetW;
      canvas.height = targetH;
      canvas.style.width = `${WINDOW_SIZE.width}px`;
      canvas.style.height = `${WINDOW_SIZE.height}px`;
    }
  };

  const updateIgnoreMouse = (pt: Point): void => {
    if (drag.active || activePressTarget !== null) {
      if (lastIgnoreMouse !== false) {
        lastIgnoreMouse = false;
        void window.windowAPI.setIgnoreMouseEvents(false);
      }
      return;
    }

    const isVisible = hitTestVisiblePopup(pt, state.pillPressed);
    const shouldIgnore = !isVisible;
    if (shouldIgnore !== lastIgnoreMouse) {
      lastIgnoreMouse = shouldIgnore;
      void window.windowAPI.setIgnoreMouseEvents(shouldIgnore);
    }
  };

  const updateCursor = (pt: Point): void => {
    if (drag.active) {
      setCanvasCursor('grabbing');
      return;
    }
    ensureCellsFresh();
    if (
      hitTestCloseButton(pt) ||
      hitTestPrevMonthButton(pt) ||
      hitTestNextMonthButton(pt) ||
      hitTestPillButton(pt, state.pillPressed) ||
      hitTestCalendarDay(pt, state.cells) !== null
    ) {
      setCanvasCursor('pointer');
    } else {
      setCanvasCursor('default');
    }
  };

  const scheduleDraw = (): void => {
    if (rafId !== null) {
      return;
    }
    lastFrameTime = performance.now();
    const tick = (now: number): void => {
      rafId = null;
      const dt = Math.max(0, now - lastFrameTime);
      lastFrameTime = now;

      const targetHover = state.pillHovered && !state.pillPressed ? 1 : 0;
      const step = dt / PILL_BUTTON_SPEC.hoverAnimationMs;
      let needsAnotherFrame = false;

      if (state.pillHoverProgress < targetHover) {
        state.pillHoverProgress = Math.min(1, state.pillHoverProgress + step);
        needsAnotherFrame = state.pillHoverProgress < targetHover;
      } else if (state.pillHoverProgress > targetHover) {
        state.pillHoverProgress = Math.max(0, state.pillHoverProgress - step);
        needsAnotherFrame = state.pillHoverProgress > targetHover;
      }

      if (state.glitter && state.glitter.active) {
        state.glitter.elapsedMs = Math.max(0, now - state.glitter.startTime);
        if (state.glitter.elapsedMs >= GLITTER_SPEC.durationMs) {
          state.glitter.active = false;
          state.glitter = null;
        } else {
          needsAnotherFrame = true;
        }
      }

      ensureCellsFresh();
      syncCanvasScale();
      renderPopup(ctx, currentDpr, state);

      if (needsAnotherFrame) {
        rafId = requestAnimationFrame(tick);
      }
    };
    rafId = requestAnimationFrame(tick);
  };

  logoImage.addEventListener('load', () => {
    scheduleDraw();
  });
  logoImage.src = WATERMARK_SPEC.src;

  const applyCalendarView = (
    nextYear: number,
    nextMonth: number,
    syncSelection: boolean
  ): void => {
    const prevYear = state.viewYear;
    const prevMonth = state.viewMonth;
    if (nextYear === prevYear && nextMonth === prevMonth) {
      return;
    }
    state.viewYear = nextYear;
    state.viewMonth = nextMonth;
    if (syncSelection) {
      state.selectedDate = syncSelectedDateForNavigation(
        state.selectedDate,
        prevYear,
        prevMonth,
        nextYear,
        nextMonth
      );
    }
    state.today = getLocalToday();
    state.hoveredDay = null;
    state.glitter = null;
    scheduleDraw();
  };

  const navigateMonth = (delta: number, syncSelection = false): void => {
    const next = stepMonth(state.viewYear, state.viewMonth, delta);
    applyCalendarView(next.year, next.month, syncSelection);
  };

  const navigateYear = (delta: number, syncSelection = false): void => {
    const next = stepYear(state.viewYear, state.viewMonth, delta);
    applyCalendarView(next.year, next.month, syncSelection);
  };

  const onPillClick = (): void => {
    const nowToday = getLocalToday();
    state.today = nowToday;
    state.viewYear = nowToday.year;
    state.viewMonth = nowToday.month;
    ensureCellsFresh();
    state.selectedDate = { ...nowToday };

    const todayCell = findCellByDay(state.cells, nowToday.day);
    if (todayCell) {
      state.glitter = createGlitterBurst(
        performance.now(),
        todayCell.center,
        todayCell.pillRect
      );
    }

    window.dispatchEvent(new CustomEvent('popup:pill-click'));
    scheduleDraw();
  };

  canvas.addEventListener('pointermove', (e: PointerEvent) => {
    if (drag.active && drag.winReady) {
      pendingDragPos = {
        x: drag.startWinX + (e.screenX - drag.startScreenX),
        y: drag.startWinY + (e.screenY - drag.startScreenY),
      };
      scheduleDragFlush();
      return;
    }

    ensureCellsFresh();
    const pt = getCanvasPoint(canvas, e);
    updateIgnoreMouse(pt);

    const nextCloseHovered = hitTestCloseButton(pt);
    const nextPrevHovered = hitTestPrevMonthButton(pt);
    const nextNextHovered = hitTestNextMonthButton(pt);
    const nextPillHovered = hitTestPillButton(pt, state.pillPressed);
    const nextHoveredDay = hitTestCalendarDay(pt, state.cells);

    let dirty = false;
    if (nextCloseHovered !== state.closeHovered) {
      state.closeHovered = nextCloseHovered;
      dirty = true;
    }
    if (nextPrevHovered !== state.prevHovered) {
      state.prevHovered = nextPrevHovered;
      dirty = true;
    }
    if (nextNextHovered !== state.nextHovered) {
      state.nextHovered = nextNextHovered;
      dirty = true;
    }
    if (nextPillHovered !== state.pillHovered) {
      state.pillHovered = nextPillHovered;
      dirty = true;
    }
    if (nextHoveredDay !== state.hoveredDay) {
      state.hoveredDay = nextHoveredDay;
      dirty = true;
    }

    if (activePressTarget === 'close') {
      if (nextCloseHovered !== state.closePressed) {
        state.closePressed = nextCloseHovered;
        dirty = true;
      }
    } else if (activePressTarget === 'prev') {
      if (nextPrevHovered !== state.prevPressed) {
        state.prevPressed = nextPrevHovered;
        dirty = true;
      }
    } else if (activePressTarget === 'next') {
      if (nextNextHovered !== state.nextPressed) {
        state.nextPressed = nextNextHovered;
        dirty = true;
      }
    } else if (activePressTarget === 'pill') {
      const nextPressed = hitTestPillButton(pt, state.pillPressed);
      if (nextPressed !== state.pillPressed) {
        state.pillPressed = nextPressed;
        dirty = true;
      }
    }

    setCanvasCursor(
      nextCloseHovered ||
        nextPrevHovered ||
        nextNextHovered ||
        nextPillHovered ||
        nextHoveredDay !== null
        ? 'pointer'
        : 'default'
    );
    if (dirty) {
      scheduleDraw();
    }
  });

  canvas.addEventListener('pointerdown', (e: PointerEvent) => {
    if (e.button !== 0) {
      return;
    }

    const pt = getCanvasPoint(canvas, e);
    updateIgnoreMouse(pt);

    if (hitTestCloseButton(pt)) {
      activePressTarget = 'close';
      state.closePressed = true;
      state.closeHovered = true;
      canvas.setPointerCapture(e.pointerId);
      scheduleDraw();
      return;
    }

    if (hitTestPrevMonthButton(pt)) {
      activePressTarget = 'prev';
      state.prevPressed = true;
      state.prevHovered = true;
      canvas.setPointerCapture(e.pointerId);
      scheduleDraw();
      return;
    }

    if (hitTestNextMonthButton(pt)) {
      activePressTarget = 'next';
      state.nextPressed = true;
      state.nextHovered = true;
      canvas.setPointerCapture(e.pointerId);
      scheduleDraw();
      return;
    }

    if (hitTestPillButton(pt, false)) {
      activePressTarget = 'pill';
      state.pillPressed = true;
      state.pillHovered = true;
      canvas.setPointerCapture(e.pointerId);
      scheduleDraw();
      return;
    }

    ensureCellsFresh();
    const day = hitTestCalendarDay(pt, state.cells);
    if (day !== null) {
      activePressTarget = 'day';
      pressedDay = day;
      state.hoveredDay = day;
      canvas.setPointerCapture(e.pointerId);
      scheduleDraw();
      return;
    }

    if (hitTestHeaderDrag(pt)) {
      drag.active = true;
      drag.pointerId = e.pointerId;
      drag.startScreenX = e.screenX;
      drag.startScreenY = e.screenY;
      drag.winReady = false;
      canvas.setPointerCapture(e.pointerId);
      updateCursor(pt);

      void window.windowAPI.getWindowPosition().then(([winX, winY]) => {
        if (!drag.active || drag.pointerId !== e.pointerId) {
          return;
        }
        drag.startWinX = winX;
        drag.startWinY = winY;
        drag.winReady = true;
      });
    }
  });

  const endPointerInteraction = (e: PointerEvent, isCancel: boolean): void => {
    const pt = getCanvasPoint(canvas, e);

    if (drag.active && drag.pointerId === e.pointerId) {
      if (dragRafId !== null) {
        cancelAnimationFrame(dragRafId);
        dragRafId = null;
      }
      pendingDragPos = null;
      if (drag.winReady && !isCancel) {
        const nextX = drag.startWinX + (e.screenX - drag.startScreenX);
        const nextY = drag.startWinY + (e.screenY - drag.startScreenY);
        void window.windowAPI.setWindowPosition(nextX, nextY);
      }
      drag.active = false;
      drag.pointerId = null;
      drag.winReady = false;
      if (canvas.hasPointerCapture(e.pointerId)) {
        canvas.releasePointerCapture(e.pointerId);
      }
      updateCursor(pt);
      updateIgnoreMouse(pt);
      return;
    }

    if (activePressTarget === 'close') {
      const shouldClose = !isCancel && hitTestCloseButton(pt);
      activePressTarget = null;
      state.closePressed = false;
      if (canvas.hasPointerCapture(e.pointerId)) {
        canvas.releasePointerCapture(e.pointerId);
      }
      scheduleDraw();
      updateIgnoreMouse(pt);
      if (shouldClose) {
        void window.windowAPI.closeWindow();
      }
      return;
    }

    if (activePressTarget === 'prev') {
      const shouldStep = !isCancel && hitTestPrevMonthButton(pt);
      activePressTarget = null;
      state.prevPressed = false;
      state.prevHovered = !isCancel && hitTestPrevMonthButton(pt);
      if (canvas.hasPointerCapture(e.pointerId)) {
        canvas.releasePointerCapture(e.pointerId);
      }
      if (shouldStep) {
        navigateMonth(-1);
      } else {
        scheduleDraw();
      }
      updateCursor(pt);
      updateIgnoreMouse(pt);
      return;
    }

    if (activePressTarget === 'next') {
      const shouldStep = !isCancel && hitTestNextMonthButton(pt);
      activePressTarget = null;
      state.nextPressed = false;
      state.nextHovered = !isCancel && hitTestNextMonthButton(pt);
      if (canvas.hasPointerCapture(e.pointerId)) {
        canvas.releasePointerCapture(e.pointerId);
      }
      if (shouldStep) {
        navigateMonth(1);
      } else {
        scheduleDraw();
      }
      updateCursor(pt);
      updateIgnoreMouse(pt);
      return;
    }

    if (activePressTarget === 'day') {
      ensureCellsFresh();
      const targetDay = pressedDay;
      const releasedDay = !isCancel ? hitTestCalendarDay(pt, state.cells) : null;
      activePressTarget = null;
      pressedDay = null;
      state.hoveredDay = releasedDay;
      if (canvas.hasPointerCapture(e.pointerId)) {
        canvas.releasePointerCapture(e.pointerId);
      }
      if (targetDay !== null && releasedDay === targetDay) {
        state.selectedDate = {
          year: state.viewYear,
          month: state.viewMonth,
          day: targetDay,
        };
      }
      scheduleDraw();
      updateCursor(pt);
      updateIgnoreMouse(pt);
      return;
    }

    if (activePressTarget === 'pill') {
      const shouldTrigger = !isCancel && hitTestPillButton(pt, state.pillPressed);
      activePressTarget = null;
      state.pillPressed = false;
      state.pillHovered = !isCancel && hitTestPillButton(pt, false);
      if (canvas.hasPointerCapture(e.pointerId)) {
        canvas.releasePointerCapture(e.pointerId);
      }
      updateCursor(pt);
      updateIgnoreMouse(pt);
      if (shouldTrigger) {
        onPillClick();
      } else {
        scheduleDraw();
      }
    }
  };

  canvas.addEventListener('pointerup', (e: PointerEvent) => {
    endPointerInteraction(e, false);
  });

  canvas.addEventListener('pointercancel', (e: PointerEvent) => {
    endPointerInteraction(e, true);
  });

  canvas.addEventListener('pointerleave', () => {
    if (drag.active || activePressTarget !== null) {
      return;
    }
    let dirty = false;
    if (state.closeHovered) {
      state.closeHovered = false;
      dirty = true;
    }
    if (state.prevHovered) {
      state.prevHovered = false;
      dirty = true;
    }
    if (state.nextHovered) {
      state.nextHovered = false;
      dirty = true;
    }
    if (state.pillHovered) {
      state.pillHovered = false;
      dirty = true;
    }
    if (state.hoveredDay !== null) {
      state.hoveredDay = null;
      dirty = true;
    }
    setCanvasCursor('default');
    if (dirty) {
      scheduleDraw();
    }
  });

  window.addEventListener('keydown', (e: KeyboardEvent) => {
    if (e.key === 'Escape') {
      e.preventDefault();
      void window.windowAPI.closeWindow();
      return;
    }

    if (e.altKey || e.ctrlKey || e.metaKey) {
      return;
    }

    if (e.key === ' ' || e.code === 'Space' || e.key === 'Home') {
      e.preventDefault();
      if (!e.repeat) {
        onPillClick();
      }
      return;
    }

    if (e.key === 'ArrowLeft') {
      e.preventDefault();
      navigateMonth(-1, true);
    } else if (e.key === 'ArrowRight') {
      e.preventDefault();
      navigateMonth(1, true);
    } else if (e.key === 'ArrowUp') {
      e.preventDefault();
      navigateYear(1, true);
    } else if (e.key === 'ArrowDown') {
      e.preventDefault();
      navigateYear(-1, true);
    }
  });

  // Re-render crisply if display DPI changes (e.g. moving window across monitors)
  window.addEventListener('resize', () => {
    scheduleDraw();
  });

  const watchDpr = (): void => {
    const mq = window.matchMedia(`(resolution: ${window.devicePixelRatio}dppx)`);
    mq.addEventListener(
      'change',
      () => {
        scheduleDraw();
        watchDpr();
      },
      { once: true }
    );
  };
  watchDpr();

  syncCanvasScale();
  renderPopup(ctx, currentDpr, state);
}

window.addEventListener('DOMContentLoaded', init);
