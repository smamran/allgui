package com.javagui.popup;

import javax.imageio.ImageIO;
import javax.swing.Timer;
import java.awt.AlphaComposite;
import java.awt.BasicStroke;
import java.awt.Color;
import java.awt.Composite;
import java.awt.Font;
import java.awt.Graphics2D;
import java.awt.GraphicsEnvironment;
import java.awt.LinearGradientPaint;
import java.awt.RadialGradientPaint;
import java.awt.RenderingHints;
import java.awt.Shape;
import java.awt.font.FontRenderContext;
import java.awt.font.GlyphVector;
import java.awt.geom.AffineTransform;
import java.awt.geom.Ellipse2D;
import java.awt.geom.Line2D;
import java.awt.geom.Path2D;
import java.awt.geom.Point2D;
import java.awt.geom.Rectangle2D;
import java.awt.geom.RoundRectangle2D;
import java.awt.image.BufferedImage;
import java.io.IOException;
import java.io.InputStream;
import java.time.LocalDate;
import java.time.Month;
import java.time.YearMonth;
import java.time.format.TextStyle;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.List;
import java.util.Locale;
import java.util.Objects;
import java.util.concurrent.ThreadLocalRandom;

/**
 * Self-contained state, layout, rendering, and golden glitter animation controller
 * for the unified interactive monthly calendar UI inside {@link FramelessPopupPanel}.
 */
public final class MonthlyCalendarController {

    private static final String[] WEEKDAY_LABELS = {"SUN", "MON", "TUE", "WED", "THU", "FRI", "SAT"};
    private static final String[] DAY_LABELS = new String[32];
    private static final String[] YEAR_TEXT_CACHE = new String[10000];
    private static final double STAR_INNER_RATIO = 0.24;
    private static final int SPARKLE_COUNT = 22;
    private static final int DUST_COUNT = 10;

    private static final BasicStroke STROKE_1_0 = new BasicStroke(1.0f);
    private static final BasicStroke STROKE_1_35 = new BasicStroke(1.35f);
    private static final BasicStroke STROKE_1_8 = new BasicStroke(1.8f);
    private static final BasicStroke STROKE_NAV_CHEVRON =
            new BasicStroke(1.9f, BasicStroke.CAP_ROUND, BasicStroke.JOIN_ROUND);
    private static final Color[] PALETTE_COLORS = {
            PopupSpec.TODAY_CORNSILK,
            PopupSpec.TODAY_AMBER_LIGHT,
            PopupSpec.TODAY_AMBER
    };
    private static final Color[][] PALETTE_ALPHA_LUT = new Color[PALETTE_COLORS.length][256];
    private static final Color[] HALO_ALPHA_LUT = new Color[256];
    private static final Path2D.Double STAR_UNIT_PATH = createUnitFourPointStarPath(STAR_INNER_RATIO);
    private static final BufferedImage GLOW_SPRITE = createGlowSprite();

    static {
        for (int d = 1; d < DAY_LABELS.length; d++) {
            DAY_LABELS[d] = Integer.toString(d);
        }
        for (int p = 0; p < PALETTE_COLORS.length; p++) {
            Color base = PALETTE_COLORS[p];
            for (int a = 0; a < 256; a++) {
                PALETTE_ALPHA_LUT[p][a] = new Color(base.getRed(), base.getGreen(), base.getBlue(), a);
            }
        }
        Color haloBase = PopupSpec.TODAY_AMBER_LIGHT;
        for (int a = 0; a < 256; a++) {
            HALO_ALPHA_LUT[a] = new Color(haloBase.getRed(), haloBase.getGreen(), haloBase.getBlue(), a);
        }
    }

    private static final class SparkleParticle {
        final double startOffsetX;
        final double startOffsetY;
        final double driftX;
        final double driftY;
        final double radius;
        final double rotation;
        final double rotationSpeed;
        final double twinklePhase;
        final double twinkleCycles;
        final double fadeExponent;
        final boolean star;
        final int paletteIdx;

        SparkleParticle(
                double startOffsetX,
                double startOffsetY,
                double driftX,
                double driftY,
                double radius,
                double rotation,
                double rotationSpeed,
                double twinklePhase,
                double twinkleCycles,
                double fadeExponent,
                boolean star,
                int paletteIdx) {
            this.startOffsetX = startOffsetX;
            this.startOffsetY = startOffsetY;
            this.driftX = driftX;
            this.driftY = driftY;
            this.radius = radius;
            this.rotation = rotation;
            this.rotationSpeed = rotationSpeed;
            this.twinklePhase = twinklePhase;
            this.twinkleCycles = twinkleCycles;
            this.fadeExponent = fadeExponent;
            this.star = star;
            this.paletteIdx = paletteIdx;
        }
    }

    private final Font monthFont;
    private final Font yearFont;
    private final Font weekdayFont;
    private final Font dayFont;

    private final Ellipse2D.Double prevButtonShape;
    private final Ellipse2D.Double nextButtonShape;
    private final double monthSlotX;
    private final double monthSlotWidth;

    private final BufferedImage watermarkImage;
    private final RoundRectangle2D.Double[] dayPillShapes = new RoundRectangle2D.Double[42];
    private final RoundRectangle2D.Double scratchHaloShape = new RoundRectangle2D.Double();
    private final Ellipse2D.Double scratchDustShape = new Ellipse2D.Double();
    private final Ellipse2D.Double scratchNavBorder = new Ellipse2D.Double();
    private final Path2D.Double scratchChevron = new Path2D.Double();

    private FontRenderContext cachedDayFrc;
    private final GlyphVector[] cachedDayGlyphs = new GlyphVector[32];
    private final float[] cachedDayOffsetX = new float[32];
    private final float[] cachedDayOffsetY = new float[32];

    private FontRenderContext cachedWeekdayFrc;
    private final GlyphVector[] cachedWeekdayGlyphs = new GlyphVector[7];
    private final float[] cachedWeekdayOffsetX = new float[7];
    private final float[] cachedWeekdayOffsetY = new float[7];

    private FontRenderContext cachedHeaderFrc;
    private final GlyphVector[] cachedMonthGlyphs = new GlyphVector[12];
    private final float[] cachedMonthX = new float[12];
    private final float[] cachedMonthY = new float[12];
    private int cachedYearValue = -1;
    private GlyphVector cachedYearGlyph;
    private float cachedYearX;
    private float cachedYearY;

    private YearMonth displayedMonth;
    private LocalDate focusedDate;
    private int hoveredDay = -1;

    // Golden glitter animation state
    private final List<SparkleParticle> particles = new ArrayList<>(SPARKLE_COUNT + DUST_COUNT);
    private final Timer glitterTimer;
    private final Runnable repaintCallback;
    private boolean useExternalTimer;
    private boolean glitterActive;
    private long glitterStartNanos;
    private double glitterProgress;

    /**
     * Creates a new calendar controller initialized to the system's current local date.
     *
     * @param repaintCallback callback invoked on each animation frame (~60 fps)
     */
    public MonthlyCalendarController(Runnable repaintCallback) {
        this.repaintCallback = Objects.requireNonNull(repaintCallback, "repaintCallback");

        String[] availableFamilies = GraphicsEnvironment
                .getLocalGraphicsEnvironment()
                .getAvailableFontFamilyNames();
        this.monthFont = resolveFont(availableFamilies, true, 17.5f);
        this.yearFont = resolveFont(availableFamilies, true, 22.0f);
        this.weekdayFont = resolveFont(availableFamilies, true, 11.2f);
        this.dayFont = resolveFont(availableFamilies, false, 15.0f);

        double maxMonthWidth = measureMaxMonthWidth(this.monthFont);
        double btnSize = PopupSpec.HEADER_NAV_BTN_SIZE;
        double btnTop = PopupSpec.HEADER_NAV_CENTER_Y - (btnSize / 2.0);
        this.prevButtonShape = new Ellipse2D.Double(
                PopupSpec.HEADER_PREV_X, btnTop, btnSize, btnSize);
        this.monthSlotX = PopupSpec.HEADER_PREV_X + btnSize + PopupSpec.HEADER_NAV_GAP;
        this.monthSlotWidth = maxMonthWidth + 10.0;
        this.nextButtonShape = new Ellipse2D.Double(
                this.monthSlotX + this.monthSlotWidth + PopupSpec.HEADER_NAV_GAP,
                btnTop,
                btnSize,
                btnSize);

        this.watermarkImage = bakeWatermarkImage(loadWatermarkImage());

        for (int row = 0; row < PopupSpec.CALENDAR_ROWS; row++) {
            for (int col = 0; col < PopupSpec.CALENDAR_COLS; col++) {
                dayPillShapes[row * PopupSpec.CALENDAR_COLS + col] = createDayPillShape(row, col);
            }
        }

        LocalDate today = LocalDate.now();
        this.displayedMonth = YearMonth.from(today);
        this.focusedDate = today;

        this.glitterTimer = new Timer(PopupSpec.GLITTER_FRAME_DELAY_MS, e -> stepGlitterAnimation());
        this.glitterTimer.setCoalesce(true);
    }

    public void setUseExternalTimer(boolean useExternalTimer) {
        this.useExternalTimer = useExternalTimer;
        if (useExternalTimer && glitterTimer.isRunning()) {
            glitterTimer.stop();
        }
    }

    public boolean isGlitterActive() {
        return glitterActive;
    }

    public boolean stepExternalGlitter(long nowNanos) {
        if (!glitterActive) {
            return false;
        }
        double elapsedMs = (nowNanos - glitterStartNanos) / 1_000_000.0;
        double progress = Math.min(1.0, elapsedMs / PopupSpec.GLITTER_DURATION_MS);
        glitterProgress = progress;
        if (progress >= 1.0) {
            stopGlitter();
            return false;
        }
        return true;
    }

    public Ellipse2D.Double getPrevButtonShape() {
        return prevButtonShape;
    }

    public Ellipse2D.Double getNextButtonShape() {
        return nextButtonShape;
    }

    public YearMonth getDisplayedMonth() {
        return displayedMonth;
    }

    public LocalDate getFocusedDate() {
        return focusedDate;
    }

    public int getHoveredDay() {
        return hoveredDay;
    }

    public boolean setHoveredDay(int day) {
        if (this.hoveredDay == day) {
            return false;
        }
        this.hoveredDay = day;
        return true;
    }

    public void navigatePreviousMonth() {
        navigateToMonth(displayedMonth.minusMonths(1));
    }

    public void navigateNextMonth() {
        navigateToMonth(displayedMonth.plusMonths(1));
    }

    public void navigatePreviousYear() {
        navigateToMonth(displayedMonth.minusYears(1));
    }

    public void navigateNextYear() {
        navigateToMonth(displayedMonth.plusYears(1));
    }

    private void navigateToMonth(YearMonth targetMonth) {
        if (targetMonth.getYear() < 1 || targetMonth.getYear() > 9999) {
            return;
        }
        if (focusedDate != null && YearMonth.from(focusedDate).equals(displayedMonth)) {
            int clampedDay = Math.min(focusedDate.getDayOfMonth(), targetMonth.lengthOfMonth());
            focusedDate = targetMonth.atDay(clampedDay);
        }
        displayedMonth = targetMonth;
        hoveredDay = -1;
        stopGlitter();
    }

    public void selectDay(int day) {
        if (day >= 1 && day <= displayedMonth.lengthOfMonth()) {
            focusedDate = displayedMonth.atDay(day);
        }
    }

    /**
     * Jumps back to the current local month/year, focuses today's cell,
     * and starts (or restarts) the ~1.8s golden glitter burst animation.
     */
    public void jumpToTodayWithGlitter() {
        LocalDate today = LocalDate.now();
        displayedMonth = YearMonth.from(today);
        focusedDate = today;
        hoveredDay = -1;
        startGlitterBurst();
    }

    /**
     * Stops any active Swing animation timers when the owning window is disposed.
     */
    public void dispose() {
        glitterTimer.stop();
        glitterActive = false;
    }

    /**
     * Returns the 1-based day of month under {@code pt}, or {@code -1} if none.
     */
    public int hitTestDay(Point2D pt) {
        if (!PopupSpec.CONTENT_RECT.contains(pt)) {
            return -1;
        }
        int startCol = getStartColumn(displayedMonth);
        int daysInMonth = displayedMonth.lengthOfMonth();
        for (int day = 1; day <= daysInMonth; day++) {
            int slot = startCol + (day - 1);
            if (dayPillShapes[slot].contains(pt)) {
                return day;
            }
        }
        return -1;
    }

    /**
     * Paints the centered faded project logo watermark behind all calendar text.
     */
    public void paintWatermark(Graphics2D g2, Shape bodyClip) {
        if (watermarkImage == null) {
            return;
        }
        Shape prevClip = g2.getClip();
        g2.clip(bodyClip);
        int x = (int) Math.round(PopupSpec.WATERMARK_CENTER_X - (watermarkImage.getWidth() / 2.0));
        int y = (int) Math.round(PopupSpec.WATERMARK_CENTER_Y - (watermarkImage.getHeight() / 2.0));
        g2.drawImage(watermarkImage, x, y, null);
        g2.setClip(prevClip);
    }

    /**
     * Paints the static weekday header labels and subtle divider line.
     */
    public void paintWeekdayHeaderAndDivider(Graphics2D g2, Rectangle2D contentRect) {
        paintWeekdayHeader(g2, contentRect);

        g2.setColor(PopupSpec.WEEKDAY_DIVIDER_COLOR);
        g2.setStroke(STROKE_1_0);
        g2.draw(new Line2D.Double(
                contentRect.getX() + 4.0,
                PopupSpec.WEEKDAY_DIVIDER_Y,
                contentRect.getMaxX() - 4.0,
                PopupSpec.WEEKDAY_DIVIDER_Y));
    }

    /**
     * Paints the monthly calendar grid (weekday row + 6x7 day cells) inside {@code contentRect}.
     */
    public void paintCalendarGrid(Graphics2D g2, Rectangle2D contentRect) {
        paintWeekdayHeaderAndDivider(g2, contentRect);
        paintCalendarDays(g2, contentRect);
    }

    /**
     * Paints only the dynamic 6x7 day cells (for use when static weekday chrome is cached).
     */
    public void paintCalendarDays(Graphics2D g2, Rectangle2D contentRect) {
        LocalDate today = LocalDate.now();
        int startCol = getStartColumn(displayedMonth);
        int daysInMonth = displayedMonth.lengthOfMonth();
        boolean isCurrentMonth = displayedMonth.getYear() == today.getYear()
                && displayedMonth.getMonthValue() == today.getMonthValue();
        int todayDay = today.getDayOfMonth();
        boolean hasFocusedInDisplayed = focusedDate != null
                && focusedDate.getYear() == displayedMonth.getYear()
                && focusedDate.getMonthValue() == displayedMonth.getMonthValue();
        int focusedDay = hasFocusedInDisplayed ? focusedDate.getDayOfMonth() : -1;

        g2.setFont(dayFont);
        FontRenderContext frc = g2.getFontRenderContext();
        ensureDayGlyphCache(frc);

        for (int day = 1; day <= daysInMonth; day++) {
            int slot = startCol + (day - 1);
            int col = slot % PopupSpec.CALENDAR_COLS;
            RoundRectangle2D.Double cellPill = dayPillShapes[slot];

            boolean isToday = isCurrentMonth && day == todayDay;
            boolean isFocused = day == focusedDay;
            boolean isHovered = day == hoveredDay;
            boolean isSunday = col == 0;

            if (isToday) {
                g2.setColor(isHovered ? PopupSpec.TODAY_PILL_FILL_HOVER : PopupSpec.TODAY_PILL_FILL);
                g2.fill(cellPill);
                g2.setColor(PopupSpec.TODAY_PILL_BORDER);
                g2.setStroke(STROKE_1_8);
                g2.draw(cellPill);
            } else if (isFocused) {
                g2.setColor(PopupSpec.DAY_SELECTED_FILL);
                g2.fill(cellPill);
                g2.setColor(PopupSpec.DAY_SELECTED_BORDER);
                g2.setStroke(STROKE_1_35);
                g2.draw(cellPill);
            } else if (isHovered) {
                g2.setColor(PopupSpec.DAY_HOVER_FILL);
                g2.fill(cellPill);
                g2.setColor(PopupSpec.DAY_HOVER_BORDER);
                g2.setStroke(STROKE_1_0);
                g2.draw(cellPill);
            }

            Color textColor = isToday
                    ? PopupSpec.TODAY_AMBER_LIGHT
                    : (isSunday ? PopupSpec.DAY_SUNDAY_COLOR : PopupSpec.DAY_REGULAR_COLOR);
            g2.setColor(textColor);

            float tx = (float) cellPill.getCenterX() + cachedDayOffsetX[day];
            float ty = (float) cellPill.getCenterY() + cachedDayOffsetY[day];
            g2.drawGlyphVector(cachedDayGlyphs[day], tx, ty);
        }
    }

    /**
     * Paints the crimson header lower-band navigation ({@code <}, uppercase month, {@code >})
     * on the left and the 4-digit year on the right (clear of binding rings and close button).
     */
    public void paintHeaderControls(
            Graphics2D g2,
            boolean prevHovered,
            boolean prevPressed,
            boolean nextHovered,
            boolean nextPressed) {
        paintNavButton(g2, prevButtonShape, true, prevHovered, prevPressed);
        paintNavButton(g2, nextButtonShape, false, nextHovered, nextPressed);

        FontRenderContext frc = g2.getFontRenderContext();
        ensureHeaderGlyphCache(frc);

        int monthIdx = displayedMonth.getMonthValue() - 1;
        GlyphVector monthGv = cachedMonthGlyphs[monthIdx];
        float monthX = cachedMonthX[monthIdx];
        float monthY = cachedMonthY[monthIdx];

        g2.setColor(PopupSpec.HEADER_TEXT_SHADOW);
        g2.drawGlyphVector(monthGv, monthX, monthY + 1.0f);
        g2.setColor(PopupSpec.HEADER_TEXT_COLOR);
        g2.drawGlyphVector(monthGv, monthX, monthY);

        int year = displayedMonth.getYear();
        if (cachedYearValue != year || cachedYearGlyph == null) {
            String yearText = YEAR_TEXT_CACHE[year];
            if (yearText == null) {
                yearText = Integer.toString(year);
                YEAR_TEXT_CACHE[year] = yearText;
            }
            cachedYearGlyph = yearFont.createGlyphVector(frc, yearText);
            Rectangle2D yearBounds = cachedYearGlyph.getVisualBounds();
            cachedYearX = (float) (PopupSpec.HEADER_YEAR_RIGHT_X - yearBounds.getMaxX());
            cachedYearY = (float) (PopupSpec.HEADER_NAV_CENTER_Y - yearBounds.getCenterY());
            cachedYearValue = year;
        }

        g2.setColor(PopupSpec.HEADER_TEXT_SHADOW);
        g2.drawGlyphVector(cachedYearGlyph, cachedYearX, cachedYearY + 1.0f);
        g2.setColor(PopupSpec.HEADER_YEAR_COLOR);
        g2.drawGlyphVector(cachedYearGlyph, cachedYearX, cachedYearY);
    }

    /**
     * Paints the golden glitter burst, shimmer sweep, and pulsing amber glow centered on today's cell.
     */
    public void paintGlitterOverlay(Graphics2D g2, Shape bodyClip) {
        if (!glitterActive) {
            return;
        }
        LocalDate today = LocalDate.now();
        if (!displayedMonth.equals(YearMonth.from(today))) {
            return;
        }

        int startCol = getStartColumn(displayedMonth);
        int slot = startCol + (today.getDayOfMonth() - 1);
        RoundRectangle2D.Double todayPill = dayPillShapes[slot];
        double cx = todayPill.getCenterX();
        double cy = todayPill.getCenterY();

        double p = glitterProgress;
        double fadeOut = Math.pow(Math.max(0.0, 1.0 - p), 1.45);
        if (fadeOut <= 0.002) {
            return;
        }

        Graphics2D gg = (Graphics2D) g2.create();
        try {
            gg.clip(bodyClip);

            // 1. Soft pulsing amber radial glow behind/around today's cell (pre-baked sprite + AlphaComposite)
            double pulse = 0.78 + 0.22 * Math.sin(p * Math.PI * 5.0);
            float glowStrength = (float) Math.min(1.0, fadeOut * pulse);
            double glowRadius = 28.0 + 20.0 * easeOutCubic(p);
            int glowX = (int) Math.round(cx - glowRadius);
            int glowY = (int) Math.round(cy - glowRadius);
            int glowSize = (int) Math.round(2.0 * glowRadius);
            Composite prevComp = gg.getComposite();
            gg.setComposite(AlphaComposite.getInstance(AlphaComposite.SRC_OVER, glowStrength));
            gg.drawImage(GLOW_SPRITE, glowX, glowY, glowSize, glowSize, null);
            gg.setComposite(prevComp);

            // 2. Subtle golden shimmer sweep inside today's pill during early phase
            if (p < 0.58) {
                double sweepT = p / 0.58;
                double sweepEnvelope = Math.sin(sweepT * Math.PI);
                Shape prevClip = gg.getClip();
                gg.clip(todayPill);
                double bandOffset = -todayPill.width + (2.4 * todayPill.width * easeOutCubic(sweepT));
                float sx1 = (float) (todayPill.x + bandOffset);
                float sy1 = (float) todayPill.y;
                float sx2 = (float) (sx1 + 26.0);
                float sy2 = (float) (todayPill.getMaxY());
                int peakAlpha = (int) Math.round(150 * sweepEnvelope);
                gg.setPaint(new LinearGradientPaint(
                        sx1, sy1, sx2, sy2,
                        new float[]{0.0f, 0.45f, 0.55f, 1.0f},
                        new Color[]{
                                withAlpha(PopupSpec.TODAY_AMBER_LIGHT, 0),
                                withAlpha(PopupSpec.TODAY_CORNSILK, peakAlpha),
                                withAlpha(PopupSpec.TODAY_AMBER_LIGHT, Math.round(peakAlpha * 0.75f)),
                                withAlpha(PopupSpec.TODAY_AMBER, 0)
                        }));
                gg.fill(todayPill);
                gg.setClip(prevClip);
            }

            // 3. Soft pulsing outer amber ring halo
            double haloExpand = 2.5 * Math.sin(Math.min(1.0, p * 2.2) * Math.PI);
            double haloR = 2.0 * (PopupSpec.DAY_CELL_CORNER_RADIUS + haloExpand);
            int haloAlpha = Math.max(0, Math.min(255, Math.round(175 * glowStrength)));
            gg.setColor(HALO_ALPHA_LUT[haloAlpha]);
            gg.setStroke(STROKE_1_8);
            scratchHaloShape.setRoundRect(
                    todayPill.x - haloExpand,
                    todayPill.y - haloExpand,
                    todayPill.width + 2.0 * haloExpand,
                    todayPill.height + 2.0 * haloExpand,
                    haloR,
                    haloR);
            gg.draw(scratchHaloShape);

            // 4. Twinkling 4-point star sparkles and golden dust motes (reusing unit star path & transform)
            double travelEase = easeOutCubic(p);
            AffineTransform baseTx = gg.getTransform();
            for (int i = 0, n = particles.size(); i < n; i++) {
                SparkleParticle sp = particles.get(i);
                double px = cx + sp.startOffsetX + sp.driftX * travelEase;
                double py = cy + sp.startOffsetY + sp.driftY * travelEase;
                double twinkle = 0.28 + 0.72 * Math.abs(Math.sin(sp.twinklePhase + p * Math.PI * sp.twinkleCycles));
                double particleFade = Math.pow(Math.max(0.0, 1.0 - p), sp.fadeExponent);
                int alpha = (int) Math.round(255.0 * twinkle * particleFade);
                if (alpha <= 2) {
                    continue;
                }
                if (alpha > 255) {
                    alpha = 255;
                }

                gg.setColor(PALETTE_ALPHA_LUT[sp.paletteIdx][alpha]);
                if (sp.star) {
                    double scale = 0.65 + 0.45 * twinkle;
                    double starRadius = sp.radius * scale;
                    double angle = sp.rotation + sp.rotationSpeed * p;
                    gg.setTransform(baseTx);
                    gg.translate(px, py);
                    gg.rotate(angle);
                    gg.scale(starRadius, starRadius);
                    gg.fill(STAR_UNIT_PATH);
                } else {
                    gg.setTransform(baseTx);
                    double r = sp.radius * (0.7 + 0.3 * twinkle);
                    scratchDustShape.setFrame(px - r, py - r, 2.0 * r, 2.0 * r);
                    gg.fill(scratchDustShape);
                }
            }
            gg.setTransform(baseTx);
        } finally {
            gg.dispose();
        }
    }

    private void paintWeekdayHeader(Graphics2D g2, Rectangle2D contentRect) {
        g2.setFont(weekdayFont);
        FontRenderContext frc = g2.getFontRenderContext();
        ensureWeekdayGlyphCache(frc, contentRect);
        for (int col = 0; col < PopupSpec.CALENDAR_COLS; col++) {
            g2.setColor(col == 0 ? PopupSpec.WEEKDAY_SUNDAY_COLOR : PopupSpec.WEEKDAY_REGULAR_COLOR);
            g2.drawGlyphVector(cachedWeekdayGlyphs[col], cachedWeekdayOffsetX[col], cachedWeekdayOffsetY[col]);
        }
    }

    private void paintNavButton(
            Graphics2D g2,
            Ellipse2D.Double buttonShape,
            boolean leftArrow,
            boolean hovered,
            boolean pressed) {
        if (pressed) {
            g2.setColor(PopupSpec.NAV_PRESSED_FILL);
            g2.fill(buttonShape);
        } else if (hovered) {
            g2.setColor(PopupSpec.NAV_HOVER_FILL);
            g2.fill(buttonShape);
            g2.setColor(PopupSpec.NAV_HOVER_BORDER);
            g2.setStroke(STROKE_1_0);
            scratchNavBorder.setFrame(
                    buttonShape.x + 0.5,
                    buttonShape.y + 0.5,
                    buttonShape.width - 1.0,
                    buttonShape.height - 1.0);
            g2.draw(scratchNavBorder);
        }

        double cx = buttonShape.getCenterX();
        double cy = buttonShape.getCenterY() + (pressed ? 0.5 : 0.0);

        scratchChevron.reset();
        if (leftArrow) {
            scratchChevron.moveTo(cx + 2.4, cy - 4.8);
            scratchChevron.lineTo(cx - 2.6, cy);
            scratchChevron.lineTo(cx + 2.4, cy + 4.8);
        } else {
            scratchChevron.moveTo(cx - 2.4, cy - 4.8);
            scratchChevron.lineTo(cx + 2.6, cy);
            scratchChevron.lineTo(cx - 2.4, cy + 4.8);
        }

        g2.setColor((hovered || pressed) ? PopupSpec.NAV_ICON_HOVER : PopupSpec.NAV_ICON_NORMAL);
        g2.setStroke(STROKE_NAV_CHEVRON);
        g2.draw(scratchChevron);
    }

    private void ensureDayGlyphCache(FontRenderContext frc) {
        if (frc.equals(cachedDayFrc) && cachedDayGlyphs[1] != null) {
            return;
        }
        for (int day = 1; day <= 31; day++) {
            GlyphVector gv = dayFont.createGlyphVector(frc, DAY_LABELS[day]);
            Rectangle2D bounds = gv.getVisualBounds();
            cachedDayGlyphs[day] = gv;
            cachedDayOffsetX[day] = (float) -bounds.getCenterX();
            cachedDayOffsetY[day] = (float) -bounds.getCenterY();
        }
        cachedDayFrc = frc;
    }

    private void ensureWeekdayGlyphCache(FontRenderContext frc, Rectangle2D contentRect) {
        if (frc.equals(cachedWeekdayFrc) && cachedWeekdayGlyphs[0] != null) {
            return;
        }
        double rowCenterY = PopupSpec.WEEKDAY_ROW_TOP + (PopupSpec.WEEKDAY_ROW_HEIGHT / 2.0);
        for (int col = 0; col < PopupSpec.CALENDAR_COLS; col++) {
            GlyphVector gv = weekdayFont.createGlyphVector(frc, WEEKDAY_LABELS[col]);
            Rectangle2D bounds = gv.getVisualBounds();
            double colCenterX = contentRect.getX() + (col + 0.5) * PopupSpec.GRID_COL_WIDTH;
            cachedWeekdayGlyphs[col] = gv;
            cachedWeekdayOffsetX[col] = (float) (colCenterX - bounds.getCenterX());
            cachedWeekdayOffsetY[col] = (float) (rowCenterY - bounds.getCenterY());
        }
        cachedWeekdayFrc = frc;
    }

    private void ensureHeaderGlyphCache(FontRenderContext frc) {
        if (frc.equals(cachedHeaderFrc) && cachedMonthGlyphs[0] != null) {
            return;
        }
        double monthCenterX = monthSlotX + (monthSlotWidth / 2.0);
        for (int i = 0; i < 12; i++) {
            String upper = Month.of(i + 1).getDisplayName(TextStyle.FULL, Locale.ENGLISH).toUpperCase(Locale.ROOT);
            GlyphVector gv = monthFont.createGlyphVector(frc, upper);
            Rectangle2D bounds = gv.getVisualBounds();
            cachedMonthGlyphs[i] = gv;
            cachedMonthX[i] = (float) (monthCenterX - bounds.getCenterX());
            cachedMonthY[i] = (float) (PopupSpec.HEADER_NAV_CENTER_Y - bounds.getCenterY());
        }
        cachedYearValue = -1;
        cachedYearGlyph = null;
        cachedHeaderFrc = frc;
    }

    private void startGlitterBurst() {
        particles.clear();
        ThreadLocalRandom rng = ThreadLocalRandom.current();

        for (int i = 0; i < SPARKLE_COUNT; i++) {
            double angle = (2.0 * Math.PI * i / SPARKLE_COUNT) + rng.nextDouble(-0.22, 0.22);
            double startDist = rng.nextDouble(6.0, 20.0);
            double travelDist = rng.nextDouble(16.0, 38.0);
            particles.add(new SparkleParticle(
                    Math.cos(angle) * startDist,
                    Math.sin(angle) * startDist * 0.88,
                    Math.cos(angle) * travelDist,
                    Math.sin(angle) * travelDist * 0.90,
                    rng.nextDouble(3.8, 8.2),
                    rng.nextDouble(0.0, Math.PI * 0.5),
                    rng.nextDouble(-1.2, 1.2),
                    rng.nextDouble(0.0, Math.PI * 2.0),
                    rng.nextDouble(3.5, 6.5),
                    rng.nextDouble(1.15, 1.85),
                    true,
                    i % PALETTE_COLORS.length));
        }

        for (int i = 0; i < DUST_COUNT; i++) {
            double angle = rng.nextDouble(0.0, Math.PI * 2.0);
            double startDist = rng.nextDouble(4.0, 16.0);
            double travelDist = rng.nextDouble(18.0, 44.0);
            particles.add(new SparkleParticle(
                    Math.cos(angle) * startDist,
                    Math.sin(angle) * startDist,
                    Math.cos(angle) * travelDist,
                    Math.sin(angle) * travelDist,
                    rng.nextDouble(1.3, 2.4),
                    0.0,
                    0.0,
                    rng.nextDouble(0.0, Math.PI * 2.0),
                    rng.nextDouble(2.5, 5.0),
                    rng.nextDouble(1.2, 1.9),
                    false,
                    (i + 1) % PALETTE_COLORS.length));
        }

        glitterStartNanos = System.nanoTime();
        glitterProgress = 0.0;
        glitterActive = true;
        if (!useExternalTimer) {
            if (!glitterTimer.isRunning()) {
                glitterTimer.start();
            }
            repaintCallback.run();
        }
    }

    private void stepGlitterAnimation() {
        double elapsedMs = (System.nanoTime() - glitterStartNanos) / 1_000_000.0;
        double progress = Math.min(1.0, elapsedMs / PopupSpec.GLITTER_DURATION_MS);
        glitterProgress = progress;

        if (progress >= 1.0) {
            stopGlitter();
        }
        repaintCallback.run();
    }

    private void stopGlitter() {
        glitterActive = false;
        glitterProgress = 0.0;
        if (glitterTimer.isRunning()) {
            glitterTimer.stop();
        }
    }

    private static int getStartColumn(YearMonth month) {
        // Sunday = 0, Monday = 1, ..., Saturday = 6
        return month.atDay(1).getDayOfWeek().getValue() % 7;
    }

    private static RoundRectangle2D.Double createDayPillShape(int row, int col) {
        double cellCenterX = PopupSpec.CONTENT_RECT.x + (col + 0.5) * PopupSpec.GRID_COL_WIDTH;
        double cellCenterY = PopupSpec.GRID_TOP + (row + 0.5) * PopupSpec.GRID_ROW_HEIGHT;
        double x = cellCenterX - (PopupSpec.DAY_CELL_PILL_WIDTH / 2.0);
        double y = cellCenterY - (PopupSpec.DAY_CELL_PILL_HEIGHT / 2.0);
        double arc = 2.0 * PopupSpec.DAY_CELL_CORNER_RADIUS;
        return new RoundRectangle2D.Double(
                x, y, PopupSpec.DAY_CELL_PILL_WIDTH, PopupSpec.DAY_CELL_PILL_HEIGHT, arc, arc);
    }

    private static Path2D.Double createUnitFourPointStarPath(double innerRatio) {
        Path2D.Double star = new Path2D.Double();
        for (int i = 0; i < 8; i++) {
            double r = (i % 2 == 0) ? 1.0 : innerRatio;
            double theta = i * (Math.PI / 4.0);
            double x = Math.cos(theta) * r;
            double y = Math.sin(theta) * r;
            if (i == 0) {
                star.moveTo(x, y);
            } else {
                star.lineTo(x, y);
            }
        }
        star.closePath();
        return star;
    }

    private static BufferedImage createGlowSprite() {
        final int size = 128;
        final float half = size * 0.5f;
        BufferedImage img = new BufferedImage(size, size, BufferedImage.TYPE_INT_ARGB_PRE);
        Graphics2D g = img.createGraphics();
        try {
            g.setRenderingHint(RenderingHints.KEY_ANTIALIASING, RenderingHints.VALUE_ANTIALIAS_ON);
            g.setRenderingHint(RenderingHints.KEY_RENDERING, RenderingHints.VALUE_RENDER_QUALITY);
            g.setPaint(new RadialGradientPaint(
                    new Point2D.Float(half, half),
                    half - 2.0f,
                    new float[]{0.0f, 0.42f, 0.74f, 1.0f},
                    new Color[]{
                            withAlpha(PopupSpec.TODAY_CORNSILK, 135),
                            withAlpha(PopupSpec.TODAY_AMBER_LIGHT, 95),
                            withAlpha(PopupSpec.TODAY_AMBER, 45),
                            withAlpha(PopupSpec.TODAY_AMBER, 0)
                    }));
            g.fill(new Ellipse2D.Double(0, 0, size, size));
        } finally {
            g.dispose();
        }
        return img;
    }

    private static BufferedImage bakeWatermarkImage(BufferedImage raw) {
        if (raw == null) {
            return null;
        }
        int size = (int) Math.round(PopupSpec.WATERMARK_SIZE);
        BufferedImage baked = new BufferedImage(size, size, BufferedImage.TYPE_INT_ARGB_PRE);
        Graphics2D wg = baked.createGraphics();
        try {
            wg.setRenderingHint(RenderingHints.KEY_INTERPOLATION, RenderingHints.VALUE_INTERPOLATION_BICUBIC);
            wg.setRenderingHint(RenderingHints.KEY_RENDERING, RenderingHints.VALUE_RENDER_QUALITY);
            wg.setComposite(AlphaComposite.getInstance(AlphaComposite.SRC_OVER, PopupSpec.WATERMARK_ALPHA));
            wg.drawImage(raw, 0, 0, size, size, null);
        } finally {
            wg.dispose();
        }
        return baked;
    }

    private static double easeOutCubic(double t) {
        double inv = 1.0 - Math.max(0.0, Math.min(1.0, t));
        return 1.0 - (inv * inv * inv);
    }

    private static Color withAlpha(Color base, int alpha) {
        int clamped = Math.max(0, Math.min(255, alpha));
        return new Color(base.getRed(), base.getGreen(), base.getBlue(), clamped);
    }

    private static double measureMaxMonthWidth(Font font) {
        FontRenderContext frc = new FontRenderContext(null, true, true);
        double maxWidth = 0.0;
        for (Month month : Month.values()) {
            String upper = month.getDisplayName(TextStyle.FULL, Locale.ENGLISH).toUpperCase(Locale.ROOT);
            Rectangle2D bounds = font.createGlyphVector(frc, upper).getVisualBounds();
            if (bounds.getWidth() > maxWidth) {
                maxWidth = bounds.getWidth();
            }
        }
        return maxWidth;
    }

    private static BufferedImage loadWatermarkImage() {
        try (InputStream in = MonthlyCalendarController.class.getResourceAsStream(PopupSpec.WATERMARK_RESOURCE)) {
            if (in == null) {
                return null;
            }
            return ImageIO.read(in);
        } catch (IOException e) {
            return null;
        }
    }

    private static Font resolveFont(String[] availableFamilies, boolean bold, float sizePx) {
        if (!bold) {
            for (String family : availableFamilies) {
                if ("Segoe UI Semibold".equalsIgnoreCase(family)) {
                    return new Font(family, Font.PLAIN, Math.round(sizePx)).deriveFont(sizePx);
                }
            }
        }
        String fallback = Arrays.stream(availableFamilies)
                .filter("Segoe UI"::equalsIgnoreCase)
                .findFirst()
                .orElse(Font.SANS_SERIF);
        return new Font(fallback, Font.BOLD, Math.round(sizePx)).deriveFont(sizePx);
    }
}
