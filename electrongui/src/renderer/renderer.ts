import {
  BODY_RECT,
  BODY_THEME,
  CARD_CORNER_RADIUS,
  CARD_RECT,
  CARD_SHADOW_SPEC,
  CLOSE_BUTTON_SPEC,
  CONTENT_RECT,
  HEADER_RECT,
  HEADER_THEME,
  PILL_BUTTON_SPEC,
  Point,
  RINGS_SPEC,
  Rect,
  WINDOW_SIZE,
  lerpRgbColor,
  rgba,
} from './theme';

export interface PopupRenderState {
  closeHovered: boolean;
  closePressed: boolean;
  pillHovered: boolean;
  pillPressed: boolean;
  /** Smooth 0..1 interpolation factor for pill hover state (~140ms transition). */
  pillHoverProgress: number;
  pillLabel: string;
}

export interface RingGeometry {
  cx: number;
  ringLeft: number;
  ringTop: number;
  grommetY: number;
  ringBottom: number;
}

/**
 * Computes the exact center X and vertical coordinates for all 4 binding rings.
 */
export function getRingGeometries(): RingGeometry[] {
  const usableSpan = CARD_RECT.width - RINGS_SPEC.horizontalInset * 2;
  const step = usableSpan / (RINGS_SPEC.count - 1);
  const ringTop = CARD_RECT.y - RINGS_SPEC.ringProtrudeTop;
  const grommetY = CARD_RECT.y + RINGS_SPEC.ringPenetrate;
  const ringBottom = grommetY + RINGS_SPEC.ringBottomExtra;

  const rings: RingGeometry[] = [];
  for (let i = 0; i < RINGS_SPEC.count; i++) {
    const cx = CARD_RECT.x + RINGS_SPEC.horizontalInset + i * step;
    rings.push({
      cx,
      ringLeft: cx - RINGS_SPEC.ringWidth / 2,
      ringTop,
      grommetY,
      ringBottom,
    });
  }
  return rings;
}

const RING_GEOMETRIES = getRingGeometries();

/**
 * Builds a rounded-rectangle path with independent corner radii.
 */
function traceRoundedRect(
  ctx: CanvasRenderingContext2D,
  x: number,
  y: number,
  width: number,
  height: number,
  topRadius: number,
  bottomRadius: number
): void {
  const tr = Math.min(topRadius, width / 2, height / 2);
  const br = Math.min(bottomRadius, width / 2, height / 2);
  const right = x + width;
  const bottom = y + height;

  ctx.beginPath();
  ctx.moveTo(x + tr, y);
  ctx.lineTo(right - tr, y);
  if (tr > 0) {
    ctx.arcTo(right, y, right, y + tr, tr);
  } else {
    ctx.lineTo(right, y);
  }
  ctx.lineTo(right, bottom - br);
  if (br > 0) {
    ctx.arcTo(right, bottom, right - br, bottom, br);
  } else {
    ctx.lineTo(right, bottom);
  }
  ctx.lineTo(x + br, bottom);
  if (br > 0) {
    ctx.arcTo(x, bottom, x, bottom - br, br);
  } else {
    ctx.lineTo(x, bottom);
  }
  ctx.lineTo(x, y + tr);
  if (tr > 0) {
    ctx.arcTo(x, y, x + tr, y, tr);
  } else {
    ctx.lineTo(x, y);
  }
  ctx.closePath();
}

/**
 * Exact rounded-rectangle point-in-shape test using corner circle distances.
 */
export function isPointInRoundedRect(
  pt: Point,
  rect: Rect,
  topRadius: number,
  bottomRadius: number
): boolean {
  if (
    pt.x < rect.x ||
    pt.x > rect.x + rect.width ||
    pt.y < rect.y ||
    pt.y > rect.y + rect.height
  ) {
    return false;
  }

  const rTop = Math.min(topRadius, rect.width / 2, rect.height / 2);
  const rBottom = Math.min(bottomRadius, rect.width / 2, rect.height / 2);
  const right = rect.x + rect.width;
  const bottom = rect.y + rect.height;

  // Top-left corner
  if (rTop > 0 && pt.x < rect.x + rTop && pt.y < rect.y + rTop) {
    const dx = pt.x - (rect.x + rTop);
    const dy = pt.y - (rect.y + rTop);
    return dx * dx + dy * dy <= rTop * rTop;
  }
  // Top-right corner
  if (rTop > 0 && pt.x > right - rTop && pt.y < rect.y + rTop) {
    const dx = pt.x - (right - rTop);
    const dy = pt.y - (rect.y + rTop);
    return dx * dx + dy * dy <= rTop * rTop;
  }
  // Bottom-left corner
  if (rBottom > 0 && pt.x < rect.x + rBottom && pt.y > bottom - rBottom) {
    const dx = pt.x - (rect.x + rBottom);
    const dy = pt.y - (bottom - rBottom);
    return dx * dx + dy * dy <= rBottom * rBottom;
  }
  // Bottom-right corner
  if (rBottom > 0 && pt.x > right - rBottom && pt.y > bottom - rBottom) {
    const dx = pt.x - (right - rBottom);
    const dy = pt.y - (bottom - rBottom);
    return dx * dx + dy * dy <= rBottom * rBottom;
  }

  return true;
}

/**
 * Exact circular hit-test for the top-right close ("X") button.
 */
export function hitTestCloseButton(pt: Point): boolean {
  const r = CLOSE_BUTTON_SPEC.size / 2;
  const cx = CLOSE_BUTTON_SPEC.rect.x + r;
  const cy = CLOSE_BUTTON_SPEC.rect.y + r;
  const dx = pt.x - cx;
  const dy = pt.y - cy;
  return dx * dx + dy * dy <= r * r;
}

/**
 * Exact capsule/pill hit-test for the bottom overlapping yellow pill button.
 */
export function hitTestPillButton(pt: Point, pressed = false): boolean {
  const rect: Rect = {
    x: PILL_BUTTON_SPEC.rect.x,
    y: PILL_BUTTON_SPEC.rect.y + (pressed ? PILL_BUTTON_SPEC.pressedOffsetY : 0),
    width: PILL_BUTTON_SPEC.rect.width,
    height: PILL_BUTTON_SPEC.rect.height,
  };
  return isPointInRoundedRect(pt, rect, PILL_BUTTON_SPEC.radius, PILL_BUTTON_SPEC.radius);
}

/**
 * Hit-test for dragging the popup by the red header band (excluding the close button).
 */
export function hitTestHeaderDrag(pt: Point): boolean {
  if (hitTestCloseButton(pt)) {
    return false;
  }
  return isPointInRoundedRect(pt, HEADER_RECT, CARD_CORNER_RADIUS, 0);
}

/**
 * Extension hook for hit-testing interactive cells inside the middle dark content area.
 */
export function hitTestContent(pt: Point, contentRect: Rect = CONTENT_RECT): boolean {
  return (
    pt.x >= contentRect.x &&
    pt.x <= contentRect.x + contentRect.width &&
    pt.y >= contentRect.y &&
    pt.y <= contentRect.y + contentRect.height
  );
}

/**
 * Returns true if the cursor is over any visible element of the popup
 * (card body/header, protruding top binding rings, or bottom pill button),
 * and false when hovering pure transparent outer padding / shadow margins.
 */
export function hitTestVisiblePopup(pt: Point, pillPressed = false): boolean {
  if (isPointInRoundedRect(pt, CARD_RECT, CARD_CORNER_RADIUS, CARD_CORNER_RADIUS)) {
    return true;
  }

  if (hitTestPillButton(pt, pillPressed)) {
    return true;
  }

  for (const ring of RING_GEOMETRIES) {
    const ringRect: Rect = {
      x: ring.ringLeft,
      y: ring.ringTop,
      width: RINGS_SPEC.ringWidth,
      height: ring.ringBottom - ring.ringTop,
    };
    if (
      isPointInRoundedRect(
        pt,
        ringRect,
        RINGS_SPEC.ringCornerRadius,
        RINGS_SPEC.ringCornerRadius
      )
    ) {
      return true;
    }
  }

  return false;
}

/**
 * Renders the 18-layer concentric outer drop shadow underneath the card.
 */
function paintCardShadow(ctx: CanvasRenderingContext2D): void {
  ctx.save();
  const {
    layers,
    maxSpread,
    offsetY,
    baseAlpha,
    expandXFactor,
    expandTopFactor,
    expandBottomFactor,
    radiusSpreadFactor,
  } = CARD_SHADOW_SPEC;

  for (let i = layers; i >= 1; i--) {
    const ratio = i / layers;
    const spread = maxSpread * ratio;
    const alpha = Math.round(Math.pow(1.0 - ratio, 2) * baseAlpha);
    if (alpha <= 0) {
      continue;
    }

    const left = CARD_RECT.x - expandXFactor * spread;
    const top = CARD_RECT.y - expandTopFactor * spread + offsetY;
    const right = CARD_RECT.x + CARD_RECT.width + expandXFactor * spread;
    const bottom = CARD_RECT.y + CARD_RECT.height + expandBottomFactor * spread + offsetY;
    const radius = CARD_CORNER_RADIUS + radiusSpreadFactor * spread;

    traceRoundedRect(ctx, left, top, right - left, bottom - top, radius, radius);
    ctx.fillStyle = rgba(0, 0, 0, alpha);
    ctx.fill();
  }
  ctx.restore();
}

/**
 * Renders the dark lower card body (`y: 124 .. 566`) with top seam and subtle edge highlight.
 */
function paintCardBody(ctx: CanvasRenderingContext2D): void {
  ctx.save();
  const { x, y, width, height } = BODY_RECT;

  traceRoundedRect(ctx, x, y, width, height, 0, CARD_CORNER_RADIUS);
  const grad = ctx.createLinearGradient(0, y, 0, y + height);
  grad.addColorStop(0, BODY_THEME.gradientTop);
  grad.addColorStop(1, BODY_THEME.gradientBottom);
  ctx.fillStyle = grad;
  ctx.fill();

  // 1px subtle top seam highlight at y = 124.5
  ctx.beginPath();
  ctx.moveTo(x + BODY_THEME.innerBorderInset, y + 0.5);
  ctx.lineTo(x + width - BODY_THEME.innerBorderInset, y + 0.5);
  ctx.lineWidth = 1;
  ctx.strokeStyle = BODY_THEME.topSeamHighlight;
  ctx.stroke();

  // 1px subtle inner border along left, bottom rounded arc, and right edges (0.6px inset)
  const inset = BODY_THEME.innerBorderInset;
  const r = CARD_CORNER_RADIUS - inset;
  const innerLeft = x + inset;
  const innerRight = x + width - inset;
  const innerBottom = y + height - inset;

  ctx.beginPath();
  ctx.moveTo(innerLeft, y);
  ctx.lineTo(innerLeft, innerBottom - r);
  ctx.arcTo(innerLeft, innerBottom, innerLeft + r, innerBottom, r);
  ctx.lineTo(innerRight - r, innerBottom);
  ctx.arcTo(innerRight, innerBottom, innerRight, innerBottom - r, r);
  ctx.lineTo(innerRight, y);
  ctx.lineWidth = 1;
  ctx.strokeStyle = BODY_THEME.innerBorder;
  ctx.stroke();

  ctx.restore();
}

/**
 * Extension hook for custom calendar grids, dates, or interactive cells
 * inside the middle dark content area (`x = 56, y = 140, w = 380, h = 385`).
 */
export function paintContent(
  _ctx: CanvasRenderingContext2D,
  _contentRect: Rect
): void {
  // Intentionally clean and empty by design; add custom content rendering here.
}

/**
 * Renders the top red gradient header (`x = 36, y = 46, w = 420, h = 78`),
 * glossy top inner curve, and dark bottom divider seam.
 */
function paintRedHeader(ctx: CanvasRenderingContext2D): void {
  ctx.save();
  const { x, y, width, height } = HEADER_RECT;

  traceRoundedRect(ctx, x, y, width, height, CARD_CORNER_RADIUS, 0);
  const grad = ctx.createLinearGradient(0, y, 0, y + height);
  for (const stop of HEADER_THEME.stops) {
    grad.addColorStop(stop.offset, stop.color);
  }
  ctx.fillStyle = grad;
  ctx.fill();

  // Glossy inner highlight along the top rounded curve (0.75px inset, 1.3px stroke)
  const inset = HEADER_THEME.glossInset;
  const r = CARD_CORNER_RADIUS - inset;
  const innerLeft = x + inset;
  const innerTop = y + inset;
  const innerRight = x + width - inset;

  ctx.beginPath();
  ctx.moveTo(innerLeft, y + CARD_CORNER_RADIUS);
  ctx.arcTo(innerLeft, innerTop, innerLeft + r, innerTop, r);
  ctx.lineTo(innerRight - r, innerTop);
  ctx.arcTo(innerRight, innerTop, innerRight, y + CARD_CORNER_RADIUS, r);
  ctx.lineWidth = HEADER_THEME.glossStrokeWidth;
  ctx.strokeStyle = HEADER_THEME.glossHighlight;
  ctx.stroke();

  // Bottom divider seam at y = 123.5 (1.2px stroke)
  ctx.beginPath();
  ctx.moveTo(x, y + height - 0.5);
  ctx.lineTo(x + width, y + height - 0.5);
  ctx.lineWidth = HEADER_THEME.bottomDividerWidth;
  ctx.strokeStyle = HEADER_THEME.bottomDivider;
  ctx.stroke();

  ctx.restore();
}

/**
 * Renders all four metallic binding rings, cast shadows, and recessed grommets.
 */
function paintBindingRings(ctx: CanvasRenderingContext2D): void {
  for (const ring of RING_GEOMETRIES) {
    const { cx, ringLeft, ringTop, grommetY, ringBottom } = ring;
    const ringHeight = ringBottom - ringTop;

    // 1. Cast shadow onto header
    ctx.save();
    traceRoundedRect(
      ctx,
      cx + RINGS_SPEC.castShadowOffsetX,
      CARD_RECT.y + RINGS_SPEC.castShadowTopOffset,
      RINGS_SPEC.castShadowWidth,
      RINGS_SPEC.castShadowHeight,
      RINGS_SPEC.castShadowWidth / 2,
      RINGS_SPEC.castShadowWidth / 2
    );
    ctx.fillStyle = RINGS_SPEC.castShadowColor;
    ctx.fill();
    ctx.restore();

    // 2. Grommet outer recessed rim (radius 12.0)
    ctx.save();
    ctx.beginPath();
    ctx.arc(cx, grommetY, RINGS_SPEC.grommetRimRadius, 0, Math.PI * 2);
    const rimGrad = ctx.createLinearGradient(
      0,
      grommetY - RINGS_SPEC.grommetRimRadius,
      0,
      grommetY + RINGS_SPEC.grommetRimRadius
    );
    rimGrad.addColorStop(0, RINGS_SPEC.grommetRimTopColor);
    rimGrad.addColorStop(1, RINGS_SPEC.grommetRimBottomColor);
    ctx.fillStyle = rimGrad;
    ctx.fill();
    ctx.restore();

    // 3. Dark hole interior (radius 10.5, radial center shifted y + 1.5)
    ctx.save();
    ctx.beginPath();
    ctx.arc(cx, grommetY, RINGS_SPEC.grommetRadius, 0, Math.PI * 2);
    const holeGrad = ctx.createRadialGradient(
      cx,
      grommetY + 1.5,
      0,
      cx,
      grommetY + 1.5,
      RINGS_SPEC.grommetRadius
    );
    for (const stop of RINGS_SPEC.holeGradientStops) {
      holeGrad.addColorStop(stop.offset, stop.color);
    }
    ctx.fillStyle = holeGrad;
    ctx.fill();
    ctx.restore();

    // 4. Vertical metallic ring capsule
    ctx.save();
    traceRoundedRect(
      ctx,
      ringLeft,
      ringTop,
      RINGS_SPEC.ringWidth,
      ringHeight,
      RINGS_SPEC.ringCornerRadius,
      RINGS_SPEC.ringCornerRadius
    );

    // Horizontal cylindrical metallic gradient
    const cylGrad = ctx.createLinearGradient(
      ringLeft,
      0,
      ringLeft + RINGS_SPEC.ringWidth,
      0
    );
    for (const stop of RINGS_SPEC.cylindricalStops) {
      cylGrad.addColorStop(stop.offset, stop.color);
    }
    ctx.fillStyle = cylGrad;
    ctx.fill();

    // Vertical depth overlay
    const depthGrad = ctx.createLinearGradient(0, ringTop, 0, ringBottom);
    for (const stop of RINGS_SPEC.verticalDepthStops) {
      depthGrad.addColorStop(stop.offset, stop.color);
    }
    ctx.fillStyle = depthGrad;
    ctx.fill();

    // Specular highlight line clipped inside capsule
    ctx.save();
    ctx.clip();
    const specX = ringLeft + RINGS_SPEC.ringWidth * 0.34;
    const specY1 = ringTop + 3.5;
    const specY2 = ringBottom - 4.0;
    const specGrad = ctx.createLinearGradient(0, specY1, 0, specY2);
    for (const stop of RINGS_SPEC.specularStops) {
      specGrad.addColorStop(stop.offset, stop.color);
    }
    ctx.beginPath();
    ctx.moveTo(specX, specY1);
    ctx.lineTo(specX, specY2);
    ctx.lineWidth = 1.4;
    ctx.lineCap = 'round';
    ctx.strokeStyle = specGrad;
    ctx.stroke();
    ctx.restore();

    // Outer contour stroke (re-trace cleanly for crisp edge)
    traceRoundedRect(
      ctx,
      ringLeft,
      ringTop,
      RINGS_SPEC.ringWidth,
      ringHeight,
      RINGS_SPEC.ringCornerRadius,
      RINGS_SPEC.ringCornerRadius
    );
    ctx.lineWidth = RINGS_SPEC.outerContourWidth;
    ctx.strokeStyle = RINGS_SPEC.outerContourColor;
    ctx.stroke();
    ctx.restore();
  }
}

/**
 * Renders the top-right subtle close ("X") button in normal, hover, and pressed states.
 */
function paintCloseButton(
  ctx: CanvasRenderingContext2D,
  hovered: boolean,
  pressed: boolean
): void {
  ctx.save();
  const { rect, size, glyphInset, strokeWidth } = CLOSE_BUTTON_SPEC;
  const radius = size / 2;
  const cx = rect.x + radius;
  const cy = rect.y + radius;

  if (pressed) {
    ctx.beginPath();
    ctx.arc(cx, cy, radius, 0, Math.PI * 2);
    ctx.fillStyle = CLOSE_BUTTON_SPEC.pressedFill;
    ctx.fill();
  } else if (hovered) {
    ctx.beginPath();
    ctx.arc(cx, cy, radius - 0.5, 0, Math.PI * 2);
    ctx.fillStyle = CLOSE_BUTTON_SPEC.hoverFill;
    ctx.fill();
    ctx.lineWidth = 1;
    ctx.strokeStyle = CLOSE_BUTTON_SPEC.hoverBorder;
    ctx.stroke();
  }

  const yShift = pressed ? CLOSE_BUTTON_SPEC.pressedOffsetY : 0;
  const x1 = rect.x + glyphInset;
  const x2 = rect.x + size - glyphInset;
  const y1 = rect.y + glyphInset + yShift;
  const y2 = rect.y + size - glyphInset + yShift;

  ctx.beginPath();
  ctx.moveTo(x1, y1);
  ctx.lineTo(x2, y2);
  ctx.moveTo(x2, y1);
  ctx.lineTo(x1, y2);
  ctx.lineWidth = strokeWidth;
  ctx.lineCap = 'round';
  ctx.strokeStyle = pressed
    ? CLOSE_BUTTON_SPEC.glyphPressed
    : hovered
      ? CLOSE_BUTTON_SPEC.glyphHover
      : CLOSE_BUTTON_SPEC.glyphNormal;
  ctx.stroke();

  ctx.restore();
}

/**
 * Renders the bottom overlapping golden-yellow pill button with multi-layer drop shadow,
 * animated hover / pressed gradient, top inner specular rim, outer border, and label.
 */
function paintPillButton(
  ctx: CanvasRenderingContext2D,
  state: PopupRenderState
): void {
  ctx.save();
  const { pressedOffsetY, radius } = PILL_BUTTON_SPEC;
  const pillRect: Rect = {
    x: PILL_BUTTON_SPEC.rect.x,
    y: PILL_BUTTON_SPEC.rect.y + (state.pillPressed ? pressedOffsetY : 0),
    width: PILL_BUTTON_SPEC.rect.width,
    height: PILL_BUTTON_SPEC.rect.height,
  };

  // 1. Multi-layer drop shadow underneath
  const shadowCfg = state.pillPressed
    ? PILL_BUTTON_SPEC.shadowPressed
    : PILL_BUTTON_SPEC.shadowNormal;
  for (let i = shadowCfg.layers; i >= 1; i--) {
    const ratio = i / shadowCfg.layers;
    const spread = shadowCfg.maxSpread * ratio;
    const alpha = Math.round(Math.pow(1.0 - ratio, 2) * shadowCfg.baseAlpha);
    if (alpha <= 0) {
      continue;
    }
    const left = pillRect.x - 0.75 * spread;
    const top = pillRect.y - 0.35 * spread + shadowCfg.offsetY;
    const right = pillRect.x + pillRect.width + 0.75 * spread;
    const bottom = pillRect.y + pillRect.height + spread + shadowCfg.offsetY;
    const r = radius + 0.45 * spread;

    traceRoundedRect(ctx, left, top, right - left, bottom - top, r, r);
    ctx.fillStyle = rgba(0, 0, 0, alpha);
    ctx.fill();
  }

  // 2. Pill fill gradient
  traceRoundedRect(
    ctx,
    pillRect.x,
    pillRect.y,
    pillRect.width,
    pillRect.height,
    radius,
    radius
  );

  const fillGrad = ctx.createLinearGradient(
    0,
    pillRect.y,
    0,
    pillRect.y + pillRect.height
  );

  if (state.pillPressed) {
    fillGrad.addColorStop(0.0, PILL_BUTTON_SPEC.gradientPressed[0]);
    fillGrad.addColorStop(0.48, PILL_BUTTON_SPEC.gradientPressed[1]);
    fillGrad.addColorStop(1.0, PILL_BUTTON_SPEC.gradientPressed[2]);
  } else {
    const t = state.pillHoverProgress;
    fillGrad.addColorStop(
      0.0,
      lerpRgbColor(PILL_BUTTON_SPEC.gradientNormal[0], PILL_BUTTON_SPEC.gradientHover[0], t)
    );
    fillGrad.addColorStop(
      0.48,
      lerpRgbColor(PILL_BUTTON_SPEC.gradientNormal[1], PILL_BUTTON_SPEC.gradientHover[1], t)
    );
    fillGrad.addColorStop(
      1.0,
      lerpRgbColor(PILL_BUTTON_SPEC.gradientNormal[2], PILL_BUTTON_SPEC.gradientHover[2], t)
    );
  }

  ctx.fillStyle = fillGrad;
  ctx.fill();

  // 3. Top inner specular rim (1px inset, 1.4px stroke, fading 0.0 -> 0.45 vertically)
  const specInset = 1.0;
  const specAlpha = state.pillPressed
    ? PILL_BUTTON_SPEC.specularPressedAlpha
    : PILL_BUTTON_SPEC.specularNormalAlpha;
  const specYStart = pillRect.y + specInset;
  const specYEnd = pillRect.y + pillRect.height * PILL_BUTTON_SPEC.specularFadeEnd;
  const specGrad = ctx.createLinearGradient(0, specYStart, 0, specYEnd);
  specGrad.addColorStop(0.0, rgba(255, 255, 255, specAlpha));
  specGrad.addColorStop(1.0, rgba(255, 255, 255, 0));

  traceRoundedRect(
    ctx,
    pillRect.x + specInset,
    pillRect.y + specInset,
    pillRect.width - specInset * 2,
    pillRect.height - specInset * 2,
    radius - specInset,
    radius - specInset
  );
  ctx.lineWidth = PILL_BUTTON_SPEC.specularStrokeWidth;
  ctx.strokeStyle = specGrad;
  ctx.stroke();

  // 4. Outer border (1.0px)
  traceRoundedRect(
    ctx,
    pillRect.x,
    pillRect.y,
    pillRect.width,
    pillRect.height,
    radius,
    radius
  );
  ctx.lineWidth = PILL_BUTTON_SPEC.borderWidth;
  ctx.strokeStyle = PILL_BUTTON_SPEC.borderColor;
  ctx.stroke();

  // 5. Centered label text
  ctx.font = PILL_BUTTON_SPEC.labelFont;
  ctx.fillStyle = PILL_BUTTON_SPEC.labelColor;
  ctx.textAlign = 'center';
  ctx.textBaseline = 'middle';
  ctx.fillText(
    state.pillLabel,
    pillRect.x + pillRect.width / 2,
    pillRect.y + pillRect.height / 2 + 0.5
  );

  ctx.restore();
}

/**
 * Full anti-aliased frame render pass for the transparent popup window.
 */
export function renderPopup(
  ctx: CanvasRenderingContext2D,
  dpr: number,
  state: PopupRenderState
): void {
  ctx.save();
  ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
  ctx.clearRect(0, 0, WINDOW_SIZE.width, WINDOW_SIZE.height);
  ctx.imageSmoothingEnabled = true;
  ctx.imageSmoothingQuality = 'high';

  paintCardShadow(ctx);
  paintCardBody(ctx);
  paintContent(ctx, CONTENT_RECT);
  paintRedHeader(ctx);
  paintBindingRings(ctx);
  paintCloseButton(ctx, state.closeHovered, state.closePressed);
  paintPillButton(ctx, state);

  ctx.restore();
}
