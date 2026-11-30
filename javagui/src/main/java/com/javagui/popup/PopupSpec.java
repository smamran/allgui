package com.javagui.popup;

import java.awt.Color;
import java.awt.Shape;
import java.awt.geom.Arc2D;
import java.awt.geom.Ellipse2D;
import java.awt.geom.Path2D;
import java.awt.geom.Rectangle2D;
import java.awt.geom.RoundRectangle2D;

/**
 * Exact geometry, color palette, and shape factory constants for the frameless translucent popup.
 *
 * <p>All coordinates are in logical user-space pixels inside the {@code 492 x 622} window.
 */
public final class PopupSpec {

    private PopupSpec() {}

    // Window & outer padding
    public static final int PAD_LEFT = 36;
    public static final int PAD_TOP = 46;
    public static final int PAD_RIGHT = 36;
    public static final int PAD_BOTTOM = 56;

    public static final int CARD_WIDTH = 420;
    public static final int CARD_HEIGHT = 520;

    public static final int WINDOW_WIDTH = PAD_LEFT + CARD_WIDTH + PAD_RIGHT;   // 492
    public static final int WINDOW_HEIGHT = PAD_TOP + CARD_HEIGHT + PAD_BOTTOM; // 622

    public static final double CARD_CORNER_RADIUS = 22.0;

    // Inner card bounds (36, 46, 420, 520) -> right = 456, bottom = 566
    public static final Rectangle2D.Double CARD_RECT = new Rectangle2D.Double(
            PAD_LEFT, PAD_TOP, CARD_WIDTH, CARD_HEIGHT);

    // Top red header band (36, 46, 420, 78) -> bottom = 124
    public static final double HEADER_HEIGHT = 78.0;
    public static final Rectangle2D.Double HEADER_RECT = new Rectangle2D.Double(
            CARD_RECT.x, CARD_RECT.y, CARD_RECT.width, HEADER_HEIGHT);

    // Main dark body (36, 124, 420, 442) -> bottom = 566
    public static final double BODY_Y = CARD_RECT.y + HEADER_HEIGHT; // 124
    public static final double BODY_HEIGHT = CARD_RECT.height - HEADER_HEIGHT; // 442
    public static final Rectangle2D.Double BODY_RECT = new Rectangle2D.Double(
            CARD_RECT.x, BODY_Y, CARD_RECT.width, BODY_HEIGHT);

    // Clean modular middle content area (56, 140, 380, 385)
    public static final Rectangle2D.Double CONTENT_RECT = new Rectangle2D.Double(
            56.0, 140.0, 380.0, 385.0);

    // Card outer drop shadow
    public static final int CARD_SHADOW_LAYERS = 18;
    public static final double CARD_SHADOW_MAX_SPREAD = 24.0;
    public static final double CARD_SHADOW_OFFSET_Y = 10.0;
    public static final double CARD_SHADOW_BASE_ALPHA = 26.0;

    // Metallic binding rings & grommets
    public static final int RING_COUNT = 4;
    public static final double RING_EDGE_INSET = 70.0;
    public static final double RING_WIDTH = 13.0;
    public static final double RING_PROTRUDE_TOP = 26.0;
    public static final double RING_PENETRATE = 19.0;
    public static final double GROMMET_RADIUS = 10.5;
    public static final double GROMMET_OUTER_RADIUS = 12.0;

    // Close ("X") button: 28x28 at 14px margin from top-right of headerBand -> (414, 60)
    public static final double CLOSE_SIZE = 28.0;
    public static final double CLOSE_MARGIN = 14.0;
    public static final Rectangle2D.Double CLOSE_RECT = new Rectangle2D.Double(
            HEADER_RECT.getMaxX() - CLOSE_MARGIN - CLOSE_SIZE,
            HEADER_RECT.y + CLOSE_MARGIN,
            CLOSE_SIZE,
            CLOSE_SIZE);
    public static final double CLOSE_ICON_INSET = 9.0;
    public static final float CLOSE_ICON_STROKE = 1.85f;

    // Bottom overlapping yellow pill button: 188x46 centered on (246, 566) -> (152, 543)
    public static final double PILL_WIDTH = 188.0;
    public static final double PILL_HEIGHT = 46.0;
    public static final double PILL_RADIUS = 23.0;
    public static final double PILL_PRESSED_OFFSET_Y = 1.5;
    public static final Rectangle2D.Double PILL_RECT = new Rectangle2D.Double(
            CARD_RECT.getCenterX() - (PILL_WIDTH / 2.0),
            CARD_RECT.getMaxY() - (PILL_HEIGHT / 2.0),
            PILL_WIDTH,
            PILL_HEIGHT);

    // Pill shadow specs
    public static final int PILL_SHADOW_LAYERS_NORMAL = 13;
    public static final double PILL_SHADOW_SPREAD_NORMAL = 13.0;
    public static final double PILL_SHADOW_OFFSET_Y_NORMAL = 7.0;
    public static final double PILL_SHADOW_ALPHA_NORMAL = 28.0;

    public static final int PILL_SHADOW_LAYERS_PRESSED = 8;
    public static final double PILL_SHADOW_SPREAD_PRESSED = 7.0;
    public static final double PILL_SHADOW_OFFSET_Y_PRESSED = 3.0;
    public static final double PILL_SHADOW_ALPHA_PRESSED = 24.0;

    // Pill animation timing
    public static final int PILL_HOVER_ANIM_MS = 140;
    public static final int ANIM_FRAME_DELAY_MS = 15;

    // Crimson header lower-band controls (cleanly below grommets which end at y = 77)
    public static final double HEADER_NAV_CENTER_Y = 100.0;
    public static final double HEADER_NAV_BTN_SIZE = 26.0;
    public static final double HEADER_PREV_X = 54.0;
    public static final double HEADER_NAV_GAP = 6.0;
    public static final double HEADER_YEAR_RIGHT_X = 402.0;

    // Centered watermark inside dark body
    public static final String WATERMARK_RESOURCE = "/com/javagui/popup/javagui.png";
    public static final double WATERMARK_CENTER_X = CARD_RECT.getCenterX(); // 246.0
    public static final double WATERMARK_CENTER_Y = 335.0;
    public static final double WATERMARK_SIZE = 180.0;
    public static final float WATERMARK_ALPHA = 0.12f;

    // Calendar grid geometry inside CONTENT_RECT (56, 140, 380, 385)
    public static final int CALENDAR_COLS = 7;
    public static final int CALENDAR_ROWS = 6;
    public static final double WEEKDAY_ROW_TOP = 142.0;
    public static final double WEEKDAY_ROW_HEIGHT = 28.0;
    public static final double WEEKDAY_DIVIDER_Y = 176.5;
    public static final double GRID_TOP = 184.0;
    public static final double GRID_BOTTOM = 520.0; // Leaves 23px clear gap above pill at y = 543
    public static final double GRID_COL_WIDTH = CONTENT_RECT.width / CALENDAR_COLS;
    public static final double GRID_ROW_HEIGHT = (GRID_BOTTOM - GRID_TOP) / CALENDAR_ROWS; // 56.0
    public static final double DAY_CELL_PILL_WIDTH = 42.0;
    public static final double DAY_CELL_PILL_HEIGHT = 40.0;
    public static final double DAY_CELL_CORNER_RADIUS = 12.0;

    // Today glitter fade-out animation (~60 fps over 1.8s)
    public static final int GLITTER_FRAME_DELAY_MS = 16;
    public static final double GLITTER_DURATION_MS = 1800.0;

    // Body colors
    public static final Color BODY_GRADIENT_TOP = new Color(0x13, 0x14, 0x18);
    public static final Color BODY_GRADIENT_BOTTOM = new Color(0x0B, 0x0C, 0x0F);
    public static final Color BODY_TOP_SEAM_HIGHLIGHT = new Color(255, 255, 255, 14);
    public static final Color BODY_INNER_BORDER = new Color(255, 255, 255, 20);

    // Header gradient colors
    public static final float[] HEADER_FRACTIONS = {0.00f, 0.55f, 1.00f};
    public static final Color[] HEADER_COLORS = {
            new Color(0xE5, 0x39, 0x35),
            new Color(0xC9, 0x23, 0x20),
            new Color(0x9B, 0x15, 0x13)
    };
    public static final Color HEADER_TOP_HIGHLIGHT = new Color(255, 255, 255, 62);
    public static final Color HEADER_BOTTOM_DIVIDER = new Color(0, 0, 0, 165);

    // Ring & grommet colors
    public static final Color RING_CAST_SHADOW = new Color(0, 0, 0, 55);
    public static final Color GROMMET_RIM_TOP = new Color(0, 0, 0, 110);
    public static final Color GROMMET_RIM_BOTTOM = new Color(255, 140, 140, 42);
    public static final float[] GROMMET_HOLE_FRACTIONS = {0.00f, 0.75f, 1.00f};
    public static final Color[] GROMMET_HOLE_COLORS = {
            new Color(0x07, 0x02, 0x03),
            new Color(0x10, 0x05, 0x06),
            new Color(0x29, 0x07, 0x08)
    };

    public static final float[] RING_CYLINDER_FRACTIONS = {0.00f, 0.18f, 0.36f, 0.56f, 0.82f, 1.00f};
    public static final Color[] RING_CYLINDER_COLORS = {
            new Color(0x57, 0x5D, 0x66),
            new Color(0xBD, 0xC5, 0xCE),
            new Color(0xF4, 0xF7, 0xFA),
            new Color(0x9A, 0xA2, 0xAC),
            new Color(0x67, 0x6E, 0x78),
            new Color(0x3B, 0x40, 0x48)
    };

    public static final float[] RING_DEPTH_FRACTIONS = {0.00f, 0.22f, 0.72f, 1.00f};
    public static final Color[] RING_DEPTH_COLORS = {
            new Color(255, 255, 255, 65),
            new Color(255, 255, 255, 10),
            new Color(0, 0, 0, 10),
            new Color(0, 0, 0, 125)
    };

    public static final float[] RING_SPECULAR_FRACTIONS = {0.00f, 0.50f, 1.00f};
    public static final Color[] RING_SPECULAR_COLORS = {
            new Color(255, 255, 255, 200),
            new Color(255, 255, 255, 130),
            new Color(255, 255, 255, 20)
    };
    public static final Color RING_OUTER_CONTOUR = new Color(18, 20, 24, 150);

    // Close button colors
    public static final Color CLOSE_HOVER_FILL = new Color(0, 0, 0, 55);
    public static final Color CLOSE_HOVER_BORDER = new Color(255, 255, 255, 45);
    public static final Color CLOSE_PRESSED_FILL = new Color(0, 0, 0, 95);
    public static final Color CLOSE_ICON_NORMAL = new Color(255, 255, 255, 170);
    public static final Color CLOSE_ICON_HOVER = new Color(255, 255, 255, 235);
    public static final Color CLOSE_ICON_PRESSED = new Color(255, 255, 255, 245);

    // Pill button gradient colors
    public static final float[] PILL_GRADIENT_FRACTIONS = {0.00f, 0.48f, 1.00f};
    public static final Color[] PILL_COLORS_NORMAL = {
            new Color(0xFF, 0xE2, 0x4D),
            new Color(0xFF, 0xC2, 0x0E),
            new Color(0xF5, 0x9A, 0x00)
    };
    public static final Color[] PILL_COLORS_HOVER = {
            new Color(0xFF, 0xEC, 0x75),
            new Color(0xFF, 0xD0, 0x2E),
            new Color(0xFF, 0xAA, 0x00)
    };
    public static final Color[] PILL_COLORS_PRESSED = {
            new Color(0xF2, 0xAF, 0x00),
            new Color(0xE2, 0x93, 0x00),
            new Color(0xCC, 0x7A, 0x00)
    };

    public static final float[] PILL_SPECULAR_FRACTIONS = {0.00f, 0.45f};
    public static final Color PILL_SPECULAR_TOP_NORMAL = new Color(255, 255, 255, 145);
    public static final Color PILL_SPECULAR_TOP_PRESSED = new Color(255, 255, 255, 80);
    public static final Color PILL_SPECULAR_TRANSPARENT = new Color(255, 255, 255, 0);
    public static final Color PILL_OUTER_BORDER = new Color(130, 78, 0, 110);
    public static final Color PILL_TEXT_COLOR = new Color(0x1F, 0x15, 0x00);

    // Header navigation & typography colors
    public static final Color HEADER_TEXT_COLOR = new Color(255, 255, 255, 245);
    public static final Color HEADER_YEAR_COLOR = new Color(255, 255, 255, 232);
    public static final Color HEADER_TEXT_SHADOW = new Color(0, 0, 0, 70);
    public static final Color NAV_HOVER_FILL = new Color(0, 0, 0, 55);
    public static final Color NAV_HOVER_BORDER = new Color(255, 255, 255, 45);
    public static final Color NAV_PRESSED_FILL = new Color(0, 0, 0, 95);
    public static final Color NAV_ICON_NORMAL = new Color(255, 255, 255, 210);
    public static final Color NAV_ICON_HOVER = new Color(255, 255, 255, 250);

    // Calendar grid & Today glitter colors
    public static final Color WEEKDAY_SUNDAY_COLOR = new Color(0xF8, 0x71, 0x71);
    public static final Color WEEKDAY_REGULAR_COLOR = new Color(0x98, 0xA0, 0xB3);
    public static final Color WEEKDAY_DIVIDER_COLOR = new Color(255, 255, 255, 16);
    public static final Color DAY_SUNDAY_COLOR = new Color(0xF8, 0x71, 0x71);
    public static final Color DAY_REGULAR_COLOR = new Color(0xF1, 0xF4, 0xF9);
    public static final Color DAY_HOVER_FILL = new Color(255, 255, 255, 18);
    public static final Color DAY_HOVER_BORDER = new Color(255, 255, 255, 38);
    public static final Color DAY_SELECTED_FILL = new Color(255, 255, 255, 24);
    public static final Color DAY_SELECTED_BORDER = new Color(255, 255, 255, 115);

    public static final Color TODAY_AMBER = new Color(0xFF, 0xC1, 0x07);
    public static final Color TODAY_AMBER_LIGHT = new Color(0xFF, 0xE2, 0x4D);
    public static final Color TODAY_CORNSILK = new Color(0xFF, 0xF8, 0xDC);
    public static final Color TODAY_PILL_FILL = new Color(0xFF, 0xC1, 0x07, 42);
    public static final Color TODAY_PILL_FILL_HOVER = new Color(0xFF, 0xC1, 0x07, 60);
    public static final Color TODAY_PILL_BORDER = new Color(0xFF, 0xC1, 0x07, 235);

    /**
     * Creates a closed shape with rounded top corners and square bottom corners.
     */
    public static Shape createTopRoundedRect(double x, double y, double w, double h, double radius) {
        double r = Math.min(radius, Math.min(w / 2.0, h));
        double d = 2.0 * r;
        Path2D.Double path = new Path2D.Double();
        path.moveTo(x, y + h);
        path.lineTo(x, y + r);
        path.append(new Arc2D.Double(x, y, d, d, 180.0, -90.0, Arc2D.OPEN), true);
        path.lineTo(x + w - r, y);
        path.append(new Arc2D.Double(x + w - d, y, d, d, 90.0, -90.0, Arc2D.OPEN), true);
        path.lineTo(x + w, y + h);
        path.closePath();
        return path;
    }

    /**
     * Creates an open top-curve stroke path inset from the header edges for glossy highlight rendering.
     */
    public static Shape createTopRoundedHighlightArc(double x, double y, double w, double radius, double inset) {
        double ix = x + inset;
        double iy = y + inset;
        double iw = w - 2.0 * inset;
        double r = Math.max(1.0, radius - inset);
        double d = 2.0 * r;
        Path2D.Double path = new Path2D.Double();
        path.moveTo(ix, iy + r);
        path.append(new Arc2D.Double(ix, iy, d, d, 180.0, -90.0, Arc2D.OPEN), true);
        path.lineTo(ix + iw - r, iy);
        path.append(new Arc2D.Double(ix + iw - d, iy, d, d, 90.0, -90.0, Arc2D.OPEN), true);
        return path;
    }

    /**
     * Creates a closed shape with square top corners and rounded bottom corners.
     */
    public static Shape createBottomRoundedRect(double x, double y, double w, double h, double radius) {
        double r = Math.min(radius, Math.min(w / 2.0, h));
        double d = 2.0 * r;
        Path2D.Double path = new Path2D.Double();
        path.moveTo(x, y);
        path.lineTo(x + w, y);
        path.lineTo(x + w, y + h - r);
        path.append(new Arc2D.Double(x + w - d, y + h - d, d, d, 0.0, -90.0, Arc2D.OPEN), true);
        path.lineTo(x + r, y + h);
        path.append(new Arc2D.Double(x, y + h - d, d, d, -90.0, -90.0, Arc2D.OPEN), true);
        path.closePath();
        return path;
    }

    /**
     * Creates an open path along the left, bottom rounded arc, and right edges inset by {@code inset}.
     */
    public static Shape createBottomInnerBorderPath(double x, double y, double w, double h, double radius, double inset) {
        double ix = x + inset;
        double iw = w - 2.0 * inset;
        double ih = h - inset;
        double r = Math.max(1.0, radius - inset);
        double d = 2.0 * r;
        Path2D.Double path = new Path2D.Double();
        path.moveTo(ix, y);
        path.lineTo(ix, y + ih - r);
        // Trace counter-clockwise from 180° (9 o'clock) down to 270° (6 o'clock)
        path.append(new Arc2D.Double(ix, y + ih - d, d, d, 180.0, 90.0, Arc2D.OPEN), true);
        path.lineTo(ix + iw - r, y + ih);
        // Trace counter-clockwise from 270° (6 o'clock) up to 360° (3 o'clock)
        path.append(new Arc2D.Double(ix + iw - d, y + ih - d, d, d, 270.0, 90.0, Arc2D.OPEN), true);
        path.lineTo(ix + iw, y);
        return path;
    }

    /**
     * Returns the exact circular hit-test shape for the top-right close button.
     */
    public static Ellipse2D.Double createCloseHitShape() {
        return new Ellipse2D.Double(CLOSE_RECT.x, CLOSE_RECT.y, CLOSE_RECT.width, CLOSE_RECT.height);
    }

    /**
     * Returns the exact rounded pill shape, optionally shifted vertically when pressed.
     */
    public static RoundRectangle2D.Double createPillShape(double yOffset) {
        double d = 2.0 * PILL_RADIUS;
        return new RoundRectangle2D.Double(
                PILL_RECT.x, PILL_RECT.y + yOffset, PILL_WIDTH, PILL_HEIGHT, d, d);
    }

    /**
     * Linearly interpolates between two colors component-by-component.
     */
    public static Color lerpColor(Color a, Color b, float t) {
        float clamped = Math.max(0.0f, Math.min(1.0f, t));
        int r = Math.round(a.getRed() + (b.getRed() - a.getRed()) * clamped);
        int g = Math.round(a.getGreen() + (b.getGreen() - a.getGreen()) * clamped);
        int bl = Math.round(a.getBlue() + (b.getBlue() - a.getBlue()) * clamped);
        int al = Math.round(a.getAlpha() + (b.getAlpha() - a.getAlpha()) * clamped);
        return new Color(r, g, bl, al);
    }
}
