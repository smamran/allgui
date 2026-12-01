package com.javagui.popup;

import javax.swing.AbstractAction;
import javax.swing.ActionMap;
import javax.swing.InputMap;
import javax.swing.JComponent;
import javax.swing.JFrame;
import javax.swing.KeyStroke;
import java.awt.Color;
import java.awt.GraphicsDevice;
import java.awt.GraphicsEnvironment;
import java.awt.KeyEventDispatcher;
import java.awt.KeyboardFocusManager;
import java.awt.event.ActionEvent;
import java.awt.event.InputEvent;
import java.awt.event.KeyEvent;
import java.awt.event.WindowAdapter;
import java.awt.event.WindowEvent;

/**
 * Frameless, per-pixel translucent {@link JFrame} hosting {@link FramelessPopupPanel}.
 *
 * <p>Supports smooth header dragging, exact-shape hit-testing, keyboard navigation,
 * Escape-to-close key binding, and clean resource disposal.
 */
public class FramelessPopupWindow extends JFrame {

    private static final long serialVersionUID = 1L;
    private static final String CLOSE_ACTION_KEY = "closePopupOnEscape";
    private static final int KEYBOARD_MODIFIER_MASK =
            InputEvent.SHIFT_DOWN_MASK
                    | InputEvent.CTRL_DOWN_MASK
                    | InputEvent.ALT_DOWN_MASK
                    | InputEvent.META_DOWN_MASK
                    | InputEvent.ALT_GRAPH_DOWN_MASK;

    private final FramelessPopupPanel popupPanel;
    private final transient KeyEventDispatcher keyDispatcher;
    private boolean spaceKeyDown;
    private boolean homeKeyDown;

    /**
     * Creates a popup window with default {@code "Today"} pill label and empty content hook.
     */
    public FramelessPopupWindow() {
        this("Today", PopupContentHook.EMPTY, null);
    }

    /**
     * Creates a configurable frameless translucent popup window.
     *
     * @param pillLabel    label text inside the overlapping bottom pill button
     * @param contentHook  modular hook for painting/hit-testing custom body content
     * @param onPillAction action callback invoked when the bottom pill button is clicked
     */
    @SuppressWarnings("this-escape")
    public FramelessPopupWindow(String pillLabel, PopupContentHook contentHook, Runnable onPillAction) {
        setTitle("javagui");
        setUndecorated(true);
        setResizable(false);
        setDefaultCloseOperation(DISPOSE_ON_CLOSE);

        if (isPerPixelTranslucencySupported()) {
            setBackground(new Color(0, 0, 0, 0));
        }

        this.popupPanel = new FramelessPopupPanel(pillLabel, contentHook, this::dispose, onPillAction);
        setContentPane(popupPanel);
        setSize(PopupSpec.WINDOW_WIDTH, PopupSpec.WINDOW_HEIGHT);
        setLocationRelativeTo(null);

        installEscapeHandlers();

        // Handle popup-wide keyboard shortcuts immediately on open regardless of child focus
        this.keyDispatcher = this::dispatchWindowKeyEvent;
        KeyboardFocusManager.getCurrentKeyboardFocusManager().addKeyEventDispatcher(keyDispatcher);

        addWindowListener(new WindowAdapter() {
            @Override
            public void windowOpened(WindowEvent e) {
                popupPanel.requestFocusInWindow();
            }

            @Override
            public void windowDeactivated(WindowEvent e) {
                spaceKeyDown = false;
                homeKeyDown = false;
            }

            @Override
            public void windowLostFocus(WindowEvent e) {
                spaceKeyDown = false;
                homeKeyDown = false;
            }

            @Override
            public void windowClosed(WindowEvent e) {
                cleanup();
            }
        });
    }

    private boolean dispatchWindowKeyEvent(KeyEvent event) {
        if (!isActive()) {
            return false;
        }

        int id = event.getID();
        int keyCode = event.getKeyCode();

        if (id == KeyEvent.KEY_RELEASED) {
            if (keyCode == KeyEvent.VK_SPACE) {
                spaceKeyDown = false;
                return true;
            }
            if (keyCode == KeyEvent.VK_HOME) {
                homeKeyDown = false;
                return true;
            }
            return false;
        }

        int modifiers = event.getModifiersEx() & KEYBOARD_MODIFIER_MASK;
        if (id == KeyEvent.KEY_TYPED) {
            return modifiers == 0 && event.getKeyChar() == ' ';
        }

        if (id != KeyEvent.KEY_PRESSED) {
            return false;
        }

        if (keyCode == KeyEvent.VK_ESCAPE) {
            dispose();
            return true;
        }

        if (modifiers != 0) {
            return false;
        }

        switch (keyCode) {
            case KeyEvent.VK_SPACE:
                if (!spaceKeyDown) {
                    spaceKeyDown = true;
                    popupPanel.activatePillAction();
                }
                return true;

            case KeyEvent.VK_HOME:
                if (!homeKeyDown) {
                    homeKeyDown = true;
                    popupPanel.activatePillAction();
                }
                return true;

            case KeyEvent.VK_LEFT:
                if (popupPanel.isCalendarBodyEnabled()) {
                    popupPanel.getCalendarController().navigatePreviousMonth();
                    popupPanel.repaint();
                }
                return true;

            case KeyEvent.VK_RIGHT:
                if (popupPanel.isCalendarBodyEnabled()) {
                    popupPanel.getCalendarController().navigateNextMonth();
                    popupPanel.repaint();
                }
                return true;

            case KeyEvent.VK_UP:
                if (popupPanel.isCalendarBodyEnabled()) {
                    popupPanel.getCalendarController().navigateNextYear();
                    popupPanel.repaint();
                }
                return true;

            case KeyEvent.VK_DOWN:
                if (popupPanel.isCalendarBodyEnabled()) {
                    popupPanel.getCalendarController().navigatePreviousYear();
                    popupPanel.repaint();
                }
                return true;

            default:
                return false;
        }
    }

    public FramelessPopupPanel getPopupPanel() {
        return popupPanel;
    }

    @Override
    public void dispose() {
        cleanup();
        super.dispose();
    }

    private void cleanup() {
        KeyboardFocusManager.getCurrentKeyboardFocusManager().removeKeyEventDispatcher(keyDispatcher);
        popupPanel.disposeResources();
    }

    private void installEscapeHandlers() {
        InputMap inputMap = getRootPane().getInputMap(JComponent.WHEN_IN_FOCUSED_WINDOW);
        ActionMap actionMap = getRootPane().getActionMap();
        inputMap.put(KeyStroke.getKeyStroke(KeyEvent.VK_ESCAPE, 0), CLOSE_ACTION_KEY);
        actionMap.put(CLOSE_ACTION_KEY, new AbstractAction() {
            @Override
            public void actionPerformed(ActionEvent e) {
                dispose();
            }
        });
    }

    /**
     * Checks whether the current graphics device supports {@code PERPIXEL_TRANSLUCENT}.
     */
    public static boolean isPerPixelTranslucencySupported() {
        if (GraphicsEnvironment.isHeadless()) {
            return false;
        }
        GraphicsDevice gd = GraphicsEnvironment.getLocalGraphicsEnvironment().getDefaultScreenDevice();
        return gd.isWindowTranslucencySupported(GraphicsDevice.WindowTranslucency.PERPIXEL_TRANSLUCENT);
    }
}
