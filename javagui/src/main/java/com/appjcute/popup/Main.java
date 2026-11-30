package com.appjcute.popup;

import javax.swing.SwingUtilities;

/**
 * Application entry point launching the frameless per-pixel translucent popup window on the EDT.
 */
public final class Main {

    private Main() {}

    public static void main(String[] args) {
        SwingUtilities.invokeLater(() -> {
            FramelessPopupWindow window = new FramelessPopupWindow(
                    "Today",
                    PopupContentHook.EMPTY,
                    () -> System.out.println("Pill button clicked: Today"));
            window.setVisible(true);
        });
    }
}
