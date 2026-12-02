package com.javagui.popup;

import javax.swing.JPanel;
import javax.swing.SwingUtilities;
import javax.swing.Timer;
import java.awt.BasicStroke;
import java.awt.Color;
import java.awt.Cursor;
import java.awt.Dimension;
import java.awt.Font;
import java.awt.GradientPaint;
import java.awt.Graphics;
import java.awt.Graphics2D;
import java.awt.GraphicsEnvironment;
import java.awt.LinearGradientPaint;
import java.awt.Point;
import java.awt.RadialGradientPaint;
import java.awt.RenderingHints;
import java.awt.Shape;
import java.awt.Window;
import java.awt.event.MouseAdapter;
import java.awt.event.MouseEvent;
import java.awt.font.FontRenderContext;
import java.awt.font.GlyphVector;
import java.awt.geom.AffineTransform;
import java.awt.geom.Ellipse2D;
import java.awt.geom.Line2D;
import java.awt.geom.Point2D;
import java.awt.geom.Rectangle2D;
import java.awt.geom.RoundRectangle2D;
import java.awt.image.BufferedImage;
import java.util.Arrays;
import java.util.Objects;

/**
 * Custom transparent Swing surface rendering the layered card, shadow, red header,
 * metallic binding rings, close button, modular content area, and overlapping pill button.
 */
public class FramelessPopupPanel extends JPanel {

    private static final long serialVersionUID = 1L;

    private enum PressTarget {
        NONE,
        CLOSE,
        PREV_MONTH,
        NEXT_MONTH,
        PILL,
        HEADER_DRAG
    }

    private static final BasicStroke STROKE_0_9 = new BasicStroke(0.9f);
    private static final BasicStroke STROKE_1_0 = new BasicStroke(1.0f);
    private static final BasicStroke STROKE_1_2 = new BasicStroke(1.2f);
    private static final BasicStroke STROKE_1_3_ROUND =
            new BasicStroke(1.3f, BasicStroke.CAP_ROUND, BasicStroke.JOIN_ROUND);
    private static final BasicStroke STROKE_1_4 = new BasicStroke(1.4f);
    private static final BasicStroke STROKE_1_4_ROUND =
            new BasicStroke(1.4f, BasicStroke.CAP_ROUND, BasicStroke.JOIN_ROUND);
    private static final BasicStroke STROKE_CLOSE_ICON =
            new BasicStroke(PopupSpec.CLOSE_ICON_STROKE, BasicStroke.CAP_ROUND, BasicStroke.JOIN_ROUND);

    private final transient Shape headerShape = PopupSpec.createTopRoundedRect(
            PopupSpec.HEADER_RECT.x, PopupSpec.HEADER_RECT.y,
            PopupSpec.HEADER_RECT.width, PopupSpec.HEADER_RECT.height,
            PopupSpec.CARD_CORNER_RADIUS);
    private final transient Shape headerHighlightArc = PopupSpec.createTopRoundedHighlightArc(
            PopupSpec.HEADER_RECT.x, PopupSpec.HEADER_RECT.y,
            PopupSpec.HEADER_RECT.width, PopupSpec.CARD_CORNER_RADIUS, 0.75);
    private final transient Shape bodyShape = PopupSpec.createBottomRoundedRect(
            PopupSpec.BODY_RECT.x, PopupSpec.BODY_RECT.y,
            PopupSpec.BODY_RECT.width, PopupSpec.BODY_RECT.height,
            PopupSpec.CARD_CORNER_RADIUS);
    private final transient Shape bodyInnerBorderPath = PopupSpec.createBottomInnerBorderPath(
            PopupSpec.BODY_RECT.x, PopupSpec.BODY_RECT.y,
            PopupSpec.BODY_RECT.width, PopupSpec.BODY_RECT.height,
            PopupSpec.CARD_CORNER_RADIUS, 0.6);

    private final Ellipse2D.Double closeHitShape = PopupSpec.createCloseHitShape();
    private final RoundRectangle2D.Double pillRestShape = PopupSpec.createPillShape(0.0);
    private final RoundRectangle2D.Double pillPressedShape = PopupSpec.createPillShape(PopupSpec.PILL_PRESSED_OFFSET_Y);
    private final RoundRectangle2D.Double pillInnerRestShape = new RoundRectangle2D.Double(
            pillRestShape.x + 1.0, pillRestShape.y + 1.0,
            pillRestShape.width - 2.0, pillRestShape.height - 2.0,
            2.0 * (PopupSpec.PILL_RADIUS - 1.0), 2.0 * (PopupSpec.PILL_RADIUS - 1.0));
    private final RoundRectangle2D.Double pillInnerPressedShape = new RoundRectangle2D.Double(
            pillPressedShape.x + 1.0, pillPressedShape.y + 1.0,
            pillPressedShape.width - 2.0, pillPressedShape.height - 2.0,
            2.0 * (PopupSpec.PILL_RADIUS - 1.0), 2.0 * (PopupSpec.PILL_RADIUS - 1.0));
    private final LinearGradientPaint pillFillNormal = new LinearGradientPaint(
            (float) pillRestShape.x, (float) pillRestShape.y,
            (float) pillRestShape.x, (float) pillRestShape.getMaxY(),
            PopupSpec.PILL_GRADIENT_FRACTIONS, PopupSpec.PILL_COLORS_NORMAL);
    private final LinearGradientPaint pillFillHover = new LinearGradientPaint(
            (float) pillRestShape.x, (float) pillRestShape.y,
            (float) pillRestShape.x, (float) pillRestShape.getMaxY(),
            PopupSpec.PILL_GRADIENT_FRACTIONS, PopupSpec.PILL_COLORS_HOVER);
    private final LinearGradientPaint pillFillPressed = new LinearGradientPaint(
            (float) pillPressedShape.x, (float) pillPressedShape.y,
            (float) pillPressedShape.x, (float) pillPressedShape.getMaxY(),
            PopupSpec.PILL_GRADIENT_FRACTIONS, PopupSpec.PILL_COLORS_PRESSED);
    private final LinearGradientPaint pillSpecNormal = new LinearGradientPaint(
            (float) pillRestShape.x, (float) (pillRestShape.y + 1.0),
            (float) pillRestShape.x, (float) (pillRestShape.getMaxY() - 1.0),
            PopupSpec.PILL_SPECULAR_FRACTIONS,
            new Color[]{PopupSpec.PILL_SPECULAR_TOP_NORMAL, PopupSpec.PILL_SPECULAR_TRANSPARENT});
    private final LinearGradientPaint pillSpecPressed = new LinearGradientPaint(
            (float) pillPressedShape.x, (float) (pillPressedShape.y + 1.0),
            (float) pillPressedShape.x, (float) (pillPressedShape.getMaxY() - 1.0),
            PopupSpec.PILL_SPECULAR_FRACTIONS,
            new Color[]{PopupSpec.PILL_SPECULAR_TOP_PRESSED, PopupSpec.PILL_SPECULAR_TRANSPARENT});

    private final Font pillFont;

    private String pillLabel;
    private transient PopupContentHook contentHook;
    private transient Runnable onCloseAction;
    private transient Runnable onPillAction;
    private final transient MonthlyCalendarController calendarController;
    private boolean calendarBodyEnabled;

    // Interactive state
    private boolean closeHovered;
    private boolean prevHovered;
    private boolean nextHovered;
    private boolean pillHovered;
    private PressTarget pressTarget = PressTarget.NONE;
    private boolean pointerInsidePressedButton;

    // Window drag tracking (cursor offset from window top-left in screen coordinates)
    private Point dragOffset;

    // Smooth ~140ms hover interpolation + coordinated glitter animation timer
    private boolean pillAnimActive;
    private float pillHoverProgress;
    private float pillHoverStart;
    private float pillHoverTarget;
    private long pillAnimStartNanos;
    private final Timer pillHoverTimer;

    // Offscreen caches keyed by graphics scale
    private transient BufferedImage staticBaseImage;
    private double cachedBaseScaleX = -1.0;
    private double cachedBaseScaleY = -1.0;
    private boolean cachedBaseCalendarMode;
    private transient BufferedImage pillShadowNormalImage;
    private transient BufferedImage pillShadowPressedImage;
    private int pillShadowOriginPxX;
    private int pillShadowOriginPxY;
    private int pillShadowPressedOriginPxX;
    private int pillShadowPressedOriginPxY;
    private double cachedPillShadowScaleX = -1.0;
    private double cachedPillShadowScaleY = -1.0;
    private FontRenderContext cachedPillLabelFrc;
    private String cachedPillLabelText;
    private GlyphVector cachedPillLabelGlyph;
    private float cachedPillLabelOffsetX;
    private float cachedPillLabelOffsetY;

    /**
     * Creates a popup panel with default {@code "Today"} pill label and empty content hook.
     */
    public FramelessPopupPanel() {
        this("Today", PopupContentHook.EMPTY, null, null);
    }

    /**
     * Creates a configurable popup panel.
     *
     * @param pillLabel     text shown inside the bottom pill button
     * @param contentHook   hook for rendering/hit-testing custom body content
     * @param onCloseAction action executed when the close button is clicked
     * @param onPillAction  action executed when the bottom pill button is clicked
     */
    @SuppressWarnings("this-escape")
    public FramelessPopupPanel(
            String pillLabel,
            PopupContentHook contentHook,
            Runnable onCloseAction,
            Runnable onPillAction) {
        this.pillLabel = (pillLabel == null || pillLabel.isBlank()) ? "Today" : pillLabel;
        this.contentHook = Objects.requireNonNullElse(contentHook, PopupContentHook.EMPTY);
        this.calendarBodyEnabled = (this.contentHook == PopupContentHook.EMPTY);
        this.onCloseAction = onCloseAction;
        this.onPillAction = onPillAction;
        this.pillFont = resolvePillFont();
        this.calendarController = new MonthlyCalendarController(this::repaint);
        this.calendarController.setUseExternalTimer(true);

        setOpaque(false);
        setBackground(new Color(0, 0, 0, 0));
        setFocusable(true);
        setPreferredSize(new Dimension(PopupSpec.WINDOW_WIDTH, PopupSpec.WINDOW_HEIGHT));

        this.pillHoverTimer = new Timer(PopupSpec.ANIM_FRAME_DELAY_MS, e -> stepAnimations());
        this.pillHoverTimer.setCoalesce(true);

        installMouseListeners();
    }

    public String getPillLabel() {
        return pillLabel;
    }

    public void setPillLabel(String pillLabel) {
        this.pillLabel = (pillLabel == null || pillLabel.isBlank()) ? "Today" : pillLabel;
        repaint();
    }

    public PopupContentHook getContentHook() {
        return contentHook;
    }

    public void setContentHook(PopupContentHook contentHook) {
        this.contentHook = Objects.requireNonNullElse(contentHook, PopupContentHook.EMPTY);
        this.calendarBodyEnabled = (this.contentHook == PopupContentHook.EMPTY);
        repaint();
    }

    public MonthlyCalendarController getCalendarController() {
        return calendarController;
    }

    public boolean isCalendarBodyEnabled() {
        return calendarBodyEnabled;
    }

    /**
     * Performs the same action as clicking the bottom {@code Today} pill button.
     */
    public void activatePillAction() {
        if (calendarBodyEnabled) {
            calendarController.jumpToTodayWithGlitter();
            syncUnifiedAnimTimer();
        }
        repaint();
        if (onPillAction != null) {
            onPillAction.run();
        }
    }

    public void setOnCloseAction(Runnable onCloseAction) {
        this.onCloseAction = onCloseAction;
    }

    public void setOnPillAction(Runnable onPillAction) {
        this.onPillAction = onPillAction;
    }

    /**
     * Stops active Swing animation timers when the owning window is disposed.
     */
    public void disposeResources() {
        pillHoverTimer.stop();
        calendarController.dispose();
    }

    /**
     * Modular content rendering hook invoked inside {@link PopupSpec#CONTENT_RECT}.
     * Subclasses may override this or supply a {@link PopupContentHook}.
     */
    protected void paintContent(Graphics2D g2, Rectangle2D contentRect) {
        if (calendarBodyEnabled) {
            calendarController.paintCalendarDays(g2, contentRect);
        } else {
            contentHook.paintContent(g2, contentRect);
        }
    }

    /**
     * Modular content hit-testing hook for interactive elements inside {@link PopupSpec#CONTENT_RECT}.
     * Subclasses may override this or supply a {@link PopupContentHook}.
     */
    protected boolean hitTestContent(Point2D pt) {
        if (calendarBodyEnabled) {
            return calendarController.hitTestDay(pt) > 0;
        }
        return PopupSpec.CONTENT_RECT.contains(pt) && contentHook.hitTestContent(pt);
    }

    @Override
    protected void paintComponent(Graphics g) {
        Graphics2D g2 = (Graphics2D) g.create();
        try {
            applyQualityHints(g2);

            AffineTransform tx = g2.getTransform();
            boolean axisAligned = tx.getShearX() == 0.0
                    && tx.getShearY() == 0.0
                    && tx.getScaleX() > 0.0
                    && tx.getScaleY() > 0.0;

            if (axisAligned) {
                double sx = tx.getScaleX();
                double sy = tx.getScaleY();
                BufferedImage base = ensureStaticBaseImage(sx, sy);
                AffineTransform physTx = AffineTransform.getTranslateInstance(
                        Math.round(tx.getTranslateX()),
                        Math.round(tx.getTranslateY()));
                g2.setTransform(physTx);
                g2.drawImage(base, 0, 0, null);
                g2.setTransform(tx);
            } else {
                paintCardShadow(g2);
                paintBody(g2);
                if (calendarBodyEnabled) {
                    calendarController.paintWatermark(g2, bodyShape);
                    calendarController.paintWeekdayHeaderAndDivider(g2, PopupSpec.CONTENT_RECT);
                }
                paintHeader(g2);
                paintBindingRings(g2);
            }

            paintContentLayer(g2);
            if (calendarBodyEnabled) {
                calendarController.paintGlitterOverlay(g2, bodyShape);
                calendarController.paintHeaderControls(
                        g2,
                        prevHovered,
                        pressTarget == PressTarget.PREV_MONTH && pointerInsidePressedButton,
                        nextHovered,
                        pressTarget == PressTarget.NEXT_MONTH && pointerInsidePressedButton);
            }
            paintCloseButton(g2);
            paintPillButton(g2);
        } finally {
            g2.dispose();
        }
    }

    private BufferedImage ensureStaticBaseImage(double scaleX, double scaleY) {
        if (staticBaseImage != null
                && cachedBaseScaleX == scaleX
                && cachedBaseScaleY == scaleY
                && cachedBaseCalendarMode == calendarBodyEnabled) {
            return staticBaseImage;
        }
        int w = Math.max(1, (int) Math.round(PopupSpec.WINDOW_WIDTH * scaleX));
        int h = Math.max(1, (int) Math.round(PopupSpec.WINDOW_HEIGHT * scaleY));
        BufferedImage img = new BufferedImage(w, h, BufferedImage.TYPE_INT_ARGB_PRE);
        Graphics2D bg = img.createGraphics();
        try {
            bg.scale(scaleX, scaleY);
            applyQualityHints(bg);
            paintCardShadow(bg);
            paintBody(bg);
            if (calendarBodyEnabled) {
                calendarController.paintWatermark(bg, bodyShape);
                calendarController.paintWeekdayHeaderAndDivider(bg, PopupSpec.CONTENT_RECT);
            }
            paintHeader(bg);
            paintBindingRings(bg);
        } finally {
            bg.dispose();
        }
        staticBaseImage = img;
        cachedBaseScaleX = scaleX;
        cachedBaseScaleY = scaleY;
        cachedBaseCalendarMode = calendarBodyEnabled;
        return img;
    }

    private static void applyQualityHints(Graphics2D g2) {
        g2.setRenderingHint(RenderingHints.KEY_ANTIALIASING, RenderingHints.VALUE_ANTIALIAS_ON);
        g2.setRenderingHint(RenderingHints.KEY_RENDERING, RenderingHints.VALUE_RENDER_QUALITY);
        g2.setRenderingHint(RenderingHints.KEY_STROKE_CONTROL, RenderingHints.VALUE_STROKE_PURE);
        g2.setRenderingHint(RenderingHints.KEY_TEXT_ANTIALIASING, RenderingHints.VALUE_TEXT_ANTIALIAS_ON);
    }

    private void paintCardShadow(Graphics2D g2) {
        for (int i = PopupSpec.CARD_SHADOW_LAYERS; i >= 1; i--) {
            double ratio = i / (double) PopupSpec.CARD_SHADOW_LAYERS;
            double spread = PopupSpec.CARD_SHADOW_MAX_SPREAD * ratio;
            double offsetY = PopupSpec.CARD_SHADOW_OFFSET_Y;
            int alpha = (int) Math.round((1.0 - ratio) * (1.0 - ratio) * PopupSpec.CARD_SHADOW_BASE_ALPHA);
            if (alpha <= 0) {
                continue;
            }

            double x = PopupSpec.CARD_RECT.x - 0.85 * spread;
            double y = PopupSpec.CARD_RECT.y - 0.45 * spread + offsetY;
            double w = PopupSpec.CARD_RECT.width + 1.70 * spread;
            double h = PopupSpec.CARD_RECT.height + 1.45 * spread;
            // Radius = 22.0 + 0.45 * spread -> Java2D arc diameter = 2 * radius
            double arcDiameter = 2.0 * (PopupSpec.CARD_CORNER_RADIUS + 0.45 * spread);

            g2.setColor(new Color(0, 0, 0, alpha));
            g2.fill(new RoundRectangle2D.Double(x, y, w, h, arcDiameter, arcDiameter));
        }
    }

    private void paintBody(Graphics2D g2) {
        GradientPaint bodyGradient = new GradientPaint(
                (float) PopupSpec.BODY_RECT.x, (float) PopupSpec.BODY_RECT.y, PopupSpec.BODY_GRADIENT_TOP,
                (float) PopupSpec.BODY_RECT.x, (float) PopupSpec.BODY_RECT.getMaxY(), PopupSpec.BODY_GRADIENT_BOTTOM);
        g2.setPaint(bodyGradient);
        g2.fill(bodyShape);

        // 1px subtle top seam highlight at y = 124.5
        g2.setColor(PopupSpec.BODY_TOP_SEAM_HIGHLIGHT);
        g2.setStroke(new BasicStroke(1.0f));
        g2.draw(new Line2D.Double(
                PopupSpec.BODY_RECT.x + 0.6,
                PopupSpec.BODY_RECT.y + 0.5,
                PopupSpec.BODY_RECT.getMaxX() - 0.6,
                PopupSpec.BODY_RECT.y + 0.5));

        // 1px subtle inner border along left, bottom arc, and right edges (0.6px inset)
        g2.setColor(PopupSpec.BODY_INNER_BORDER);
        g2.setStroke(new BasicStroke(1.0f));
        g2.draw(bodyInnerBorderPath);
    }

    private void paintContentLayer(Graphics2D g2) {
        Graphics2D contentG2 = (Graphics2D) g2.create();
        try {
            contentG2.clip(PopupSpec.CONTENT_RECT);
            paintContent(contentG2, new Rectangle2D.Double(
                    PopupSpec.CONTENT_RECT.x,
                    PopupSpec.CONTENT_RECT.y,
                    PopupSpec.CONTENT_RECT.width,
                    PopupSpec.CONTENT_RECT.height));
        } finally {
            contentG2.dispose();
        }
    }

    private void paintHeader(Graphics2D g2) {
        LinearGradientPaint headerGradient = new LinearGradientPaint(
                (float) PopupSpec.HEADER_RECT.x, (float) PopupSpec.HEADER_RECT.y,
                (float) PopupSpec.HEADER_RECT.x, (float) PopupSpec.HEADER_RECT.getMaxY(),
                PopupSpec.HEADER_FRACTIONS,
                PopupSpec.HEADER_COLORS);
        g2.setPaint(headerGradient);
        g2.fill(headerShape);

        // Glossy inner highlight along the top rounded curve (0.75px inset, 1.3px stroke)
        g2.setColor(PopupSpec.HEADER_TOP_HIGHLIGHT);
        g2.setStroke(new BasicStroke(1.3f, BasicStroke.CAP_ROUND, BasicStroke.JOIN_ROUND));
        g2.draw(headerHighlightArc);

        // Bottom divider seam at y = 123.5 (1.2px stroke)
        g2.setColor(PopupSpec.HEADER_BOTTOM_DIVIDER);
        g2.setStroke(new BasicStroke(1.2f));
        g2.draw(new Line2D.Double(
                PopupSpec.HEADER_RECT.x,
                PopupSpec.HEADER_RECT.getMaxY() - 0.5,
                PopupSpec.HEADER_RECT.getMaxX(),
                PopupSpec.HEADER_RECT.getMaxY() - 0.5));
    }

    private void paintBindingRings(Graphics2D g2) {
        double firstCx = PopupSpec.CARD_RECT.x + PopupSpec.RING_EDGE_INSET;
        double span = PopupSpec.CARD_RECT.width - 2.0 * PopupSpec.RING_EDGE_INSET;
        double step = span / (PopupSpec.RING_COUNT - 1);

        double ringTop = PopupSpec.CARD_RECT.y - PopupSpec.RING_PROTRUDE_TOP;       // 20.0
        double grommetY = PopupSpec.CARD_RECT.y + PopupSpec.RING_PENETRATE;         // 65.0
        double ringBottom = grommetY + 2.5;                                         // 67.5
        double ringHeight = ringBottom - ringTop;                                   // 47.5

        for (int i = 0; i < PopupSpec.RING_COUNT; i++) {
            double cx = firstCx + i * step;

            // 1. Cast shadow onto header
            g2.setColor(PopupSpec.RING_CAST_SHADOW);
            g2.fill(new RoundRectangle2D.Double(
                    cx - 8.5, PopupSpec.CARD_RECT.y + 1.0, 18.0, 24.0, 18.0, 18.0));

            // 2. Grommet outer recessed rim (r = 12.0)
            double rimR = PopupSpec.GROMMET_OUTER_RADIUS;
            Ellipse2D.Double rimCircle = new Ellipse2D.Double(
                    cx - rimR, grommetY - rimR, 2.0 * rimR, 2.0 * rimR);
            g2.setPaint(new GradientPaint(
                    (float) cx, (float) (grommetY - rimR), PopupSpec.GROMMET_RIM_TOP,
                    (float) cx, (float) (grommetY + rimR), PopupSpec.GROMMET_RIM_BOTTOM));
            g2.fill(rimCircle);

            // 3. Dark hole interior (r = 10.5, radial center shifted y + 1.5)
            double holeR = PopupSpec.GROMMET_RADIUS;
            Ellipse2D.Double holeCircle = new Ellipse2D.Double(
                    cx - holeR, grommetY - holeR, 2.0 * holeR, 2.0 * holeR);
            g2.setPaint(new RadialGradientPaint(
                    new Point2D.Double(cx, grommetY + 1.5),
                    (float) holeR,
                    PopupSpec.GROMMET_HOLE_FRACTIONS,
                    PopupSpec.GROMMET_HOLE_COLORS));
            g2.fill(holeCircle);

            // 4. Vertical metallic ring capsule (cx - 6.5, ringTop, 13.0, ringHeight, r = 6.5)
            double ringLeft = cx - (PopupSpec.RING_WIDTH / 2.0);
            RoundRectangle2D.Double ringCapsule = new RoundRectangle2D.Double(
                    ringLeft, ringTop, PopupSpec.RING_WIDTH, ringHeight,
                    PopupSpec.RING_WIDTH, PopupSpec.RING_WIDTH);

            // Horizontal cylindrical sheen
            g2.setPaint(new LinearGradientPaint(
                    (float) ringLeft, (float) ringTop,
                    (float) (ringLeft + PopupSpec.RING_WIDTH), (float) ringTop,
                    PopupSpec.RING_CYLINDER_FRACTIONS,
                    PopupSpec.RING_CYLINDER_COLORS));
            g2.fill(ringCapsule);

            // Vertical depth overlay
            g2.setPaint(new LinearGradientPaint(
                    (float) ringLeft, (float) ringTop,
                    (float) ringLeft, (float) ringBottom,
                    PopupSpec.RING_DEPTH_FRACTIONS,
                    PopupSpec.RING_DEPTH_COLORS));
            g2.fill(ringCapsule);

            // Specular highlight line clipped inside capsule
            Shape previousClip = g2.getClip();
            g2.clip(ringCapsule);
            double specX = ringLeft + PopupSpec.RING_WIDTH * 0.34;
            double specY1 = ringTop + 3.5;
            double specY2 = ringBottom - 4.0;
            g2.setPaint(new LinearGradientPaint(
                    (float) specX, (float) specY1,
                    (float) specX, (float) specY2,
                    PopupSpec.RING_SPECULAR_FRACTIONS,
                    PopupSpec.RING_SPECULAR_COLORS));
            g2.setStroke(new BasicStroke(1.4f, BasicStroke.CAP_ROUND, BasicStroke.JOIN_ROUND));
            g2.draw(new Line2D.Double(specX, specY1, specX, specY2));
            g2.setClip(previousClip);

            // Outer contour
            g2.setColor(PopupSpec.RING_OUTER_CONTOUR);
            g2.setStroke(new BasicStroke(0.9f));
            g2.draw(ringCapsule);
        }
    }

    private void paintCloseButton(Graphics2D g2) {
        boolean isPressed = isClosePhysicallyPressed();

        if (isPressed) {
            g2.setColor(PopupSpec.CLOSE_PRESSED_FILL);
            g2.fill(closeHitShape);
        } else if (closeHovered) {
            g2.setColor(PopupSpec.CLOSE_HOVER_FILL);
            g2.fill(closeHitShape);
            g2.setColor(PopupSpec.CLOSE_HOVER_BORDER);
            g2.setStroke(new BasicStroke(1.0f));
            g2.draw(new Ellipse2D.Double(
                    PopupSpec.CLOSE_RECT.x + 0.5,
                    PopupSpec.CLOSE_RECT.y + 0.5,
                    PopupSpec.CLOSE_RECT.width - 1.0,
                    PopupSpec.CLOSE_RECT.height - 1.0));
        }

        double yShift = isPressed ? 0.5 : 0.0;
        double x1 = PopupSpec.CLOSE_RECT.x + PopupSpec.CLOSE_ICON_INSET;
        double x2 = PopupSpec.CLOSE_RECT.getMaxX() - PopupSpec.CLOSE_ICON_INSET;
        double y1 = PopupSpec.CLOSE_RECT.y + PopupSpec.CLOSE_ICON_INSET + yShift;
        double y2 = PopupSpec.CLOSE_RECT.getMaxY() - PopupSpec.CLOSE_ICON_INSET + yShift;

        Color iconColor = isPressed
                ? PopupSpec.CLOSE_ICON_PRESSED
                : (closeHovered ? PopupSpec.CLOSE_ICON_HOVER : PopupSpec.CLOSE_ICON_NORMAL);

        g2.setColor(iconColor);
        g2.setStroke(new BasicStroke(
                PopupSpec.CLOSE_ICON_STROKE, BasicStroke.CAP_ROUND, BasicStroke.JOIN_ROUND));
        g2.draw(new Line2D.Double(x1, y1, x2, y2));
        g2.draw(new Line2D.Double(x2, y1, x1, y2));
    }

    private void paintPillButton(Graphics2D g2) {
        boolean isPressed = isPillPhysicallyPressed();
        RoundRectangle2D.Double pillShape = isPressed ? pillPressedShape : pillRestShape;

        // 1. Multi-layer drop shadow underneath pill (cached per scale & pressed state)
        AffineTransform tx = g2.getTransform();
        boolean axisAligned = tx.getShearX() == 0.0
                && tx.getShearY() == 0.0
                && tx.getScaleX() > 0.0
                && tx.getScaleY() > 0.0;
        if (axisAligned) {
            double sx = tx.getScaleX();
            double sy = tx.getScaleY();
            ensurePillShadowCaches(sx, sy);
            BufferedImage shadowImg = isPressed ? pillShadowPressedImage : pillShadowNormalImage;
            int px = (isPressed ? pillShadowPressedOriginPxX : pillShadowOriginPxX)
                    + (int) Math.round(tx.getTranslateX());
            int py = (isPressed ? pillShadowPressedOriginPxY : pillShadowOriginPxY)
                    + (int) Math.round(tx.getTranslateY());
            g2.setTransform(AffineTransform.getTranslateInstance(px, py));
            g2.drawImage(shadowImg, 0, 0, null);
            g2.setTransform(tx);
        } else {
            paintPillShadowDirect(g2, pillShape, isPressed);
        }

        // 2. Vertical fill gradient (interpolated smoothly during hover)
        if (isPressed) {
            g2.setPaint(pillFillPressed);
        } else if (pillHoverProgress <= 0.001f) {
            g2.setPaint(pillFillNormal);
        } else if (pillHoverProgress >= 0.999f) {
            g2.setPaint(pillFillHover);
        } else {
            Color[] fillColors = resolvePillFillColors(false);
            g2.setPaint(new LinearGradientPaint(
                    (float) pillShape.x, (float) pillShape.y,
                    (float) pillShape.x, (float) pillShape.getMaxY(),
                    PopupSpec.PILL_GRADIENT_FRACTIONS,
                    fillColors));
        }
        g2.fill(pillShape);

        // 3. Top inner specular rim (1px inset, 1.4px stroke)
        g2.setPaint(isPressed ? pillSpecPressed : pillSpecNormal);
        g2.setStroke(STROKE_1_4);
        g2.draw(isPressed ? pillInnerPressedShape : pillInnerRestShape);

        // 4. Outer border (1.0px)
        g2.setColor(PopupSpec.PILL_OUTER_BORDER);
        g2.setStroke(STROKE_1_0);
        g2.draw(pillShape);

        // 5. Centered label text (cached GlyphVector + offset)
        g2.setFont(pillFont);
        g2.setColor(PopupSpec.PILL_TEXT_COLOR);
        FontRenderContext frc = g2.getFontRenderContext();
        if (cachedPillLabelGlyph == null
                || !frc.equals(cachedPillLabelFrc)
                || !pillLabel.equals(cachedPillLabelText)) {
            cachedPillLabelGlyph = pillFont.createGlyphVector(frc, pillLabel);
            Rectangle2D visualBounds = cachedPillLabelGlyph.getVisualBounds();
            cachedPillLabelOffsetX = (float) -visualBounds.getCenterX();
            cachedPillLabelOffsetY = (float) -visualBounds.getCenterY();
            cachedPillLabelFrc = frc;
            cachedPillLabelText = pillLabel;
        }
        float textX = (float) pillShape.getCenterX() + cachedPillLabelOffsetX;
        float textY = (float) pillShape.getCenterY() + cachedPillLabelOffsetY;
        g2.drawGlyphVector(cachedPillLabelGlyph, textX, textY);
    }

    private void ensurePillShadowCaches(double scaleX, double scaleY) {
        if (pillShadowNormalImage != null
                && pillShadowPressedImage != null
                && cachedPillShadowScaleX == scaleX
                && cachedPillShadowScaleY == scaleY) {
            return;
        }
        int[] normalOrigin = new int[2];
        pillShadowNormalImage = bakePillShadowSprite(pillRestShape, false, scaleX, scaleY, normalOrigin);
        pillShadowOriginPxX = normalOrigin[0];
        pillShadowOriginPxY = normalOrigin[1];

        int[] pressedOrigin = new int[2];
        pillShadowPressedImage = bakePillShadowSprite(pillPressedShape, true, scaleX, scaleY, pressedOrigin);
        pillShadowPressedOriginPxX = pressedOrigin[0];
        pillShadowPressedOriginPxY = pressedOrigin[1];

        cachedPillShadowScaleX = scaleX;
        cachedPillShadowScaleY = scaleY;
    }

    private static BufferedImage bakePillShadowSprite(
            RoundRectangle2D.Double pillShape,
            boolean isPressed,
            double scaleX,
            double scaleY,
            int[] outOriginPx) {
        double maxSpread = isPressed
                ? PopupSpec.PILL_SHADOW_SPREAD_PRESSED
                : PopupSpec.PILL_SHADOW_SPREAD_NORMAL;
        double offsetY = isPressed
                ? PopupSpec.PILL_SHADOW_OFFSET_Y_PRESSED
                : PopupSpec.PILL_SHADOW_OFFSET_Y_NORMAL;

        double minLogX = pillShape.x - 0.75 * maxSpread - 2.0;
        double minLogY = Math.min(pillShape.y - 2.0, pillShape.y - 0.35 * maxSpread + offsetY - 2.0);
        double maxLogX = pillShape.getMaxX() + 0.75 * maxSpread + 2.0;
        double maxLogY = pillShape.getMaxY() + maxSpread + offsetY + 2.0;

        int px0 = (int) Math.floor(minLogX * scaleX);
        int py0 = (int) Math.floor(minLogY * scaleY);
        int px1 = (int) Math.ceil(maxLogX * scaleX);
        int py1 = (int) Math.ceil(maxLogY * scaleY);
        outOriginPx[0] = px0;
        outOriginPx[1] = py0;

        BufferedImage img = new BufferedImage(Math.max(1, px1 - px0), Math.max(1, py1 - py0), BufferedImage.TYPE_INT_ARGB_PRE);
        Graphics2D sg = img.createGraphics();
        try {
            sg.translate(-px0, -py0);
            sg.scale(scaleX, scaleY);
            applyQualityHints(sg);
            paintPillShadowDirect(sg, pillShape, isPressed);
        } finally {
            sg.dispose();
        }
        return img;
    }

    private static void paintPillShadowDirect(
            Graphics2D g2,
            RoundRectangle2D.Double pillShape,
            boolean isPressed) {
        int shadowLayers = isPressed
                ? PopupSpec.PILL_SHADOW_LAYERS_PRESSED
                : PopupSpec.PILL_SHADOW_LAYERS_NORMAL;
        double maxSpread = isPressed
                ? PopupSpec.PILL_SHADOW_SPREAD_PRESSED
                : PopupSpec.PILL_SHADOW_SPREAD_NORMAL;
        double offsetY = isPressed
                ? PopupSpec.PILL_SHADOW_OFFSET_Y_PRESSED
                : PopupSpec.PILL_SHADOW_OFFSET_Y_NORMAL;
        double baseAlpha = isPressed
                ? PopupSpec.PILL_SHADOW_ALPHA_PRESSED
                : PopupSpec.PILL_SHADOW_ALPHA_NORMAL;

        RoundRectangle2D.Double shadowRect = new RoundRectangle2D.Double();
        for (int i = shadowLayers; i >= 1; i--) {
            double ratio = i / (double) shadowLayers;
            double spread = maxSpread * ratio;
            int alpha = (int) Math.round((1.0 - ratio) * (1.0 - ratio) * baseAlpha);
            if (alpha <= 0) {
                continue;
            }

            double sx = pillShape.x - 0.75 * spread;
            double sy = pillShape.y - 0.35 * spread + offsetY;
            double sw = pillShape.width + 1.50 * spread;
            double sh = pillShape.height + 1.35 * spread;
            double arcDiameter = 2.0 * (PopupSpec.PILL_RADIUS + 0.5 * spread);

            g2.setColor(new Color(0, 0, 0, alpha));
            shadowRect.setRoundRect(sx, sy, sw, sh, arcDiameter, arcDiameter);
            g2.fill(shadowRect);
        }
    }

    private Color[] resolvePillFillColors(boolean isPressed) {
        if (isPressed) {
            return PopupSpec.PILL_COLORS_PRESSED;
        }
        if (pillHoverProgress <= 0.001f) {
            return PopupSpec.PILL_COLORS_NORMAL;
        }
        if (pillHoverProgress >= 0.999f) {
            return PopupSpec.PILL_COLORS_HOVER;
        }
        return new Color[]{
                PopupSpec.lerpColor(PopupSpec.PILL_COLORS_NORMAL[0], PopupSpec.PILL_COLORS_HOVER[0], pillHoverProgress),
                PopupSpec.lerpColor(PopupSpec.PILL_COLORS_NORMAL[1], PopupSpec.PILL_COLORS_HOVER[1], pillHoverProgress),
                PopupSpec.lerpColor(PopupSpec.PILL_COLORS_NORMAL[2], PopupSpec.PILL_COLORS_HOVER[2], pillHoverProgress)
        };
    }

    private boolean isClosePhysicallyPressed() {
        return pressTarget == PressTarget.CLOSE && pointerInsidePressedButton;
    }

    private boolean isPillPhysicallyPressed() {
        return pressTarget == PressTarget.PILL && pointerInsidePressedButton;
    }

    private void installMouseListeners() {
        MouseAdapter handler = new MouseAdapter() {
            @Override
            public void mouseMoved(MouseEvent e) {
                updateHoverState(e.getPoint());
            }

            @Override
            public void mouseExited(MouseEvent e) {
                if (pressTarget == PressTarget.NONE) {
                    setHoverStates(false, false, false, false, -1);
                } else {
                    pointerInsidePressedButton = false;
                    repaint();
                }
            }

            @Override
            public void mousePressed(MouseEvent e) {
                if (!SwingUtilities.isLeftMouseButton(e)) {
                    return;
                }
                Point pt = e.getPoint();

                if (closeHitShape.contains(pt)) {
                    pressTarget = PressTarget.CLOSE;
                    pointerInsidePressedButton = true;
                    repaint();
                } else if (calendarBodyEnabled && calendarController.getPrevButtonShape().contains(pt)) {
                    pressTarget = PressTarget.PREV_MONTH;
                    pointerInsidePressedButton = true;
                    repaint();
                } else if (calendarBodyEnabled && calendarController.getNextButtonShape().contains(pt)) {
                    pressTarget = PressTarget.NEXT_MONTH;
                    pointerInsidePressedButton = true;
                    repaint();
                } else if (pillRestShape.contains(pt)) {
                    pressTarget = PressTarget.PILL;
                    pointerInsidePressedButton = true;
                    repaint();
                } else if (headerShape.contains(pt)) {
                    Window window = SwingUtilities.getWindowAncestor(FramelessPopupPanel.this);
                    if (window != null) {
                        Point screenPt = e.getLocationOnScreen();
                        dragOffset = new Point(screenPt.x - window.getX(), screenPt.y - window.getY());
                        pressTarget = PressTarget.HEADER_DRAG;
                    }
                } else if (calendarBodyEnabled) {
                    int day = calendarController.hitTestDay(pt);
                    if (day > 0) {
                        calendarController.selectDay(day);
                        repaint();
                    }
                } else {
                    hitTestContent(pt);
                }
            }

            @Override
            public void mouseDragged(MouseEvent e) {
                if (pressTarget == PressTarget.HEADER_DRAG && dragOffset != null) {
                    Window window = SwingUtilities.getWindowAncestor(FramelessPopupPanel.this);
                    if (window != null) {
                        Point screenPt = e.getLocationOnScreen();
                        window.setLocation(screenPt.x - dragOffset.x, screenPt.y - dragOffset.y);
                    }
                } else if (pressTarget == PressTarget.CLOSE) {
                    updatePressedPointerInside(closeHitShape.contains(e.getPoint()));
                } else if (pressTarget == PressTarget.PREV_MONTH) {
                    updatePressedPointerInside(calendarController.getPrevButtonShape().contains(e.getPoint()));
                } else if (pressTarget == PressTarget.NEXT_MONTH) {
                    updatePressedPointerInside(calendarController.getNextButtonShape().contains(e.getPoint()));
                } else if (pressTarget == PressTarget.PILL) {
                    boolean inside = pillRestShape.contains(e.getPoint()) || pillPressedShape.contains(e.getPoint());
                    updatePressedPointerInside(inside);
                }
            }

            @Override
            public void mouseReleased(MouseEvent e) {
                if (!SwingUtilities.isLeftMouseButton(e)) {
                    return;
                }
                Point pt = e.getPoint();
                PressTarget releasedTarget = pressTarget;
                pressTarget = PressTarget.NONE;
                pointerInsidePressedButton = false;
                dragOffset = null;

                if (releasedTarget == PressTarget.CLOSE && closeHitShape.contains(pt)) {
                    repaint();
                    if (onCloseAction != null) {
                        onCloseAction.run();
                    }
                    return;
                }

                if (releasedTarget == PressTarget.PREV_MONTH
                        && calendarBodyEnabled
                        && calendarController.getPrevButtonShape().contains(pt)) {
                    calendarController.navigatePreviousMonth();
                    updateHoverState(pt);
                    repaint();
                    return;
                }

                if (releasedTarget == PressTarget.NEXT_MONTH
                        && calendarBodyEnabled
                        && calendarController.getNextButtonShape().contains(pt)) {
                    calendarController.navigateNextMonth();
                    updateHoverState(pt);
                    repaint();
                    return;
                }

                if (releasedTarget == PressTarget.PILL
                        && (pillRestShape.contains(pt) || pillPressedShape.contains(pt))) {
                    updateHoverState(pt);
                    activatePillAction();
                    return;
                }

                updateHoverState(pt);
                repaint();
            }
        };

        addMouseListener(handler);
        addMouseMotionListener(handler);
    }

    private void updatePressedPointerInside(boolean inside) {
        if (inside != pointerInsidePressedButton) {
            pointerInsidePressedButton = inside;
            repaint();
        }
    }

    private void updateHoverState(Point pt) {
        boolean overClose = closeHitShape.contains(pt);
        boolean overPrev = !overClose && calendarBodyEnabled && calendarController.getPrevButtonShape().contains(pt);
        boolean overNext = !overClose && !overPrev && calendarBodyEnabled && calendarController.getNextButtonShape().contains(pt);
        boolean overPill = !overClose && !overPrev && !overNext && pillRestShape.contains(pt);
        int hoveredDay = (!overClose && !overPrev && !overNext && !overPill && calendarBodyEnabled)
                ? calendarController.hitTestDay(pt)
                : -1;
        setHoverStates(overClose, overPrev, overNext, overPill, hoveredDay);
    }

    private void setHoverStates(
            boolean overClose,
            boolean overPrev,
            boolean overNext,
            boolean overPill,
            int hoveredDay) {
        boolean dayChanged = calendarController.setHoveredDay(hoveredDay);
        boolean pillChanged = (overPill != pillHovered);
        boolean changed = (overClose != closeHovered)
                || (overPrev != prevHovered)
                || (overNext != nextHovered)
                || pillChanged
                || dayChanged;
        if (!changed) {
            return;
        }
        closeHovered = overClose;
        prevHovered = overPrev;
        nextHovered = overNext;
        pillHovered = overPill;

        boolean interactive = overClose || overPrev || overNext || overPill || (hoveredDay > 0);
        setCursor(interactive
                ? Cursor.getPredefinedCursor(Cursor.HAND_CURSOR)
                : Cursor.getDefaultCursor());

        if (pillChanged) {
            startPillHoverAnimation(overPill ? 1.0f : 0.0f);
        }
        repaint();
    }

    private void syncUnifiedAnimTimer() {
        boolean need = pillAnimActive || (calendarBodyEnabled && calendarController.isGlitterActive());
        if (need && !pillHoverTimer.isRunning()) {
            pillHoverTimer.start();
        } else if (!need && pillHoverTimer.isRunning()) {
            pillHoverTimer.stop();
        }
    }

    private void startPillHoverAnimation(float target) {
        if (pillAnimActive && Math.abs(pillHoverTarget - target) < 0.001f) {
            return;
        }
        pillHoverStart = pillHoverProgress;
        pillHoverTarget = target;
        pillAnimStartNanos = System.nanoTime();
        pillAnimActive = true;
        syncUnifiedAnimTimer();
    }

    private void stepAnimations() {
        long now = System.nanoTime();
        if (pillAnimActive) {
            double elapsedMs = (now - pillAnimStartNanos) / 1_000_000.0;
            double t = Math.min(1.0, elapsedMs / PopupSpec.PILL_HOVER_ANIM_MS);
            // Smooth ease-out cubic interpolation
            double eased = 1.0 - Math.pow(1.0 - t, 3.0);
            pillHoverProgress = (float) (pillHoverStart + (pillHoverTarget - pillHoverStart) * eased);

            if (t >= 1.0) {
                pillHoverProgress = pillHoverTarget;
                pillAnimActive = false;
            }
        }
        if (calendarBodyEnabled && calendarController.isGlitterActive()) {
            calendarController.stepExternalGlitter(now);
        }
        syncUnifiedAnimTimer();
        repaint();
    }

    /**
     * Resolves {@code Segoe UI Semibold} (600 weight) at 11pt Windows scale
     * ({@code 11 * 96 / 72 ≈ 14.67px} in Java2D 72dpi user space), falling back to bold
     * {@code Segoe UI} or {@code SansSerif} when unavailable.
     */
    private static Font resolvePillFont() {
        String[] families = GraphicsEnvironment.getLocalGraphicsEnvironment().getAvailableFontFamilyNames();
        float sizePx = 11.0f * (96.0f / 72.0f);

        for (String family : families) {
            if ("Segoe UI Semibold".equalsIgnoreCase(family)) {
                return new Font(family, Font.PLAIN, Math.round(sizePx)).deriveFont(sizePx);
            }
        }
        String fallback = Arrays.stream(families)
                .filter("Segoe UI"::equalsIgnoreCase)
                .findFirst()
                .orElse(Font.SANS_SERIF);
        return new Font(fallback, Font.BOLD, Math.round(sizePx)).deriveFont(sizePx);
    }
}
