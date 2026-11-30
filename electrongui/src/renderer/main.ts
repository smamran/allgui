import {
  PopupRenderState,
  hitTestCloseButton,
  hitTestContent,
  hitTestHeaderDrag,
  hitTestPillButton,
  hitTestVisiblePopup,
  renderPopup,
} from './renderer';
import { PILL_BUTTON_SPEC, Point, WINDOW_SIZE } from './theme';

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

  const state: PopupRenderState = {
    closeHovered: false,
    closePressed: false,
    pillHovered: false,
    pillPressed: false,
    pillHoverProgress: 0,
    pillLabel: PILL_BUTTON_SPEC.labelDefault,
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

  let activePressTarget: 'close' | 'pill' | null = null;
  let lastIgnoreMouse: boolean | null = null;
  let rafId: number | null = null;
  let lastFrameTime = performance.now();
  let currentDpr = Math.max(1, window.devicePixelRatio || 1);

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
      canvas.style.cursor = 'grabbing';
      return;
    }
    if (hitTestCloseButton(pt) || hitTestPillButton(pt, state.pillPressed)) {
      canvas.style.cursor = 'pointer';
    } else {
      canvas.style.cursor = 'default';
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

      syncCanvasScale();
      renderPopup(ctx, currentDpr, state);

      if (needsAnotherFrame) {
        rafId = requestAnimationFrame(tick);
      }
    };
    rafId = requestAnimationFrame(tick);
  };

  const onPillClick = (): void => {
    // Hook for primary pill button action (e.g. jump to today's date).
    // Dispatches a custom event so future content modules can subscribe cleanly.
    window.dispatchEvent(new CustomEvent('popup:pill-click'));
  };

  canvas.addEventListener('pointermove', (e: PointerEvent) => {
    if (drag.active && drag.winReady) {
      const nextX = drag.startWinX + (e.screenX - drag.startScreenX);
      const nextY = drag.startWinY + (e.screenY - drag.startScreenY);
      void window.windowAPI.setWindowPosition(nextX, nextY);
      return;
    }

    const pt = getCanvasPoint(canvas, e);
    updateIgnoreMouse(pt);

    const nextCloseHovered = hitTestCloseButton(pt);
    const nextPillHovered = hitTestPillButton(pt, state.pillPressed);
    // Keep hitTestContent wired for future interactive content grids
    hitTestContent(pt);

    let dirty = false;
    if (nextCloseHovered !== state.closeHovered) {
      state.closeHovered = nextCloseHovered;
      dirty = true;
    }
    if (nextPillHovered !== state.pillHovered) {
      state.pillHovered = nextPillHovered;
      dirty = true;
    }

    if (activePressTarget === 'close') {
      const nextPressed = nextCloseHovered;
      if (nextPressed !== state.closePressed) {
        state.closePressed = nextPressed;
        dirty = true;
      }
    } else if (activePressTarget === 'pill') {
      const nextPressed = hitTestPillButton(pt, state.pillPressed);
      if (nextPressed !== state.pillPressed) {
        state.pillPressed = nextPressed;
        dirty = true;
      }
    }

    updateCursor(pt);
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

    if (hitTestPillButton(pt, false)) {
      activePressTarget = 'pill';
      state.pillPressed = true;
      state.pillHovered = true;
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

    if (activePressTarget === 'pill') {
      const shouldTrigger = !isCancel && hitTestPillButton(pt, state.pillPressed);
      activePressTarget = null;
      state.pillPressed = false;
      state.pillHovered = !isCancel && hitTestPillButton(pt, false);
      if (canvas.hasPointerCapture(e.pointerId)) {
        canvas.releasePointerCapture(e.pointerId);
      }
      scheduleDraw();
      updateCursor(pt);
      updateIgnoreMouse(pt);
      if (shouldTrigger) {
        onPillClick();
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
    if (state.pillHovered) {
      state.pillHovered = false;
      dirty = true;
    }
    canvas.style.cursor = 'default';
    if (dirty) {
      scheduleDraw();
    }
  });

  window.addEventListener('keydown', (e: KeyboardEvent) => {
    if (e.key === 'Escape') {
      e.preventDefault();
      void window.windowAPI.closeWindow();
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
