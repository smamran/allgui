package com.appjcute.popup;

import java.awt.Graphics2D;
import java.awt.geom.Point2D;
import java.awt.geom.Rectangle2D;

/**
 * Modular hook for rendering and hit-testing custom content inside the main body area
 * ({@code x = 56, y = 140, w = 380, h = 385}) without altering the outer popup chrome.
 */
public interface PopupContentHook {

    /** Default empty content hook that leaves the middle body area clean. */
    PopupContentHook EMPTY = (g2, contentRect) -> {};

    /**
     * Paints custom content inside the provided {@code contentRect}.
     *
     * @param g2          anti-aliased graphics context
     * @param contentRect bounds of the content area ({@code 56, 140, 380, 385})
     */
    void paintContent(Graphics2D g2, Rectangle2D contentRect);

    /**
     * Hit-tests a pointer coordinate inside the content area for future interactive cells.
     *
     * @param pt pointer location in panel coordinates
     * @return {@code true} if an interactive content element occupies {@code pt}
     */
    default boolean hitTestContent(Point2D pt) {
        return false;
    }
}
