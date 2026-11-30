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
import java.awt.event.KeyEvent;
import java.awt.event.WindowAdapter;
import java.awt.event.WindowEvent;

/**
 * Frameless, per-pixel translucent {@link JFrame} hosting {@link FramelessPopupPanel}.
 *
 * <p>Supports smooth header dragging, exact-shape hit-testing, Escape-to-close key binding,
 * and clean resource disposal.
 */
public class FramelessPopupWindow extends JFrame {

    private static final long serialVersionUID = 1L;
    private static final String CLOSE_ACTION_KEY = "closePopupOnEscape";

    private final FramelessPopupPanel popupPanel;
    private final transient KeyEventDispatcher escapeDispatcher;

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

        // Ensure Escape still works even if a child component inside contentHook takes focus
        this.escapeDispatcher = event -> {
            if (event.getID() == KeyEvent.KEY_PRESSED
                    && event.getKeyCode() == KeyEvent.VK_ESCAPE
                    && isActive()) {
                dispose();
                return true;
            }
            return false;
        };
        KeyboardFocusManager.getCurrentKeyboardFocusManager().addKeyEventDispatcher(escapeDispatcher);

        addWindowListener(new WindowAdapter() {
            @Override
            public void windowClosed(WindowEvent e) {
                cleanup();
            }
        });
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
        KeyboardFocusManager.getCurrentKeyboardFocusManager().removeKeyEventDispatcher(escapeDispatcher);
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
