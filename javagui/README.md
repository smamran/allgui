# javagui

A frameless, per-pixel translucent (`PERPIXEL_TRANSLUCENT`) desktop popup window built with standard Java Swing and Java 2D (`Graphics2D`), targeting **Java 25+** with zero third-party dependencies.

## Features

- **Per-Pixel Alpha Window Transparency**: Uses an undecorated `JFrame` with a fully transparent background (`new Color(0, 0, 0, 0)`) when `WindowTranslucency.PERPIXEL_TRANSLUCENT` is supported, allowing soft multi-layer drop shadows, protruding binding rings, and the overlapping bottom pill button to render without clipping.
- **Anti-Aliased Java 2D Rendering**:
  - **Window Canvas**: `492 × 622` px transparent surface with padding (`36, 46, 36, 56`) around a `420 × 520` px rounded card (`22` px corner radius) and an 18-layer outer drop shadow.
  - **Crimson Header Band**: `78` px top section with a 3-stop red gradient (`#E53935` → `#C92320` → `#9B1513`), glossy inner top-curve highlight, and subtle bottom divider seam.
  - **Metallic Binding Hardware**: 4 cylindrical rings with horizontal metallic sheen, vertical depth shading, clipped specular highlights, cast shadows, and recessed grommets.
  - **Dark Body Surface**: Vertical dark gradient (`#131418` → `#0B0C0F`) with a subtle `1` px top seam highlight and inner contour border.
  - **Animated Pill Action Button**: `188 × 46` px overlapping yellow pill button (`"Today"` by default) with a `~140` ms ease-out cubic hover color transition, `1.5` px pressed vertical offset, specular rim, and dynamic drop shadow.
- **Interactive Controls**:
  - **Drag**: Left-click and drag anywhere on the red header (outside the close button) using screen-space cursor tracking.
  - **Close**: Click the circular top-right `×` button (`28 × 28` px) or press `Esc` (handled via both `InputMap`/`ActionMap` and a window-scoped `KeyEventDispatcher`).
  - **Action**: Click the bottom pill button to invoke the configured `onPillAction` callback.
- **Modular Content Area**: Inject custom body graphics and hit-testing inside `PopupSpec.CONTENT_RECT` (`56, 140, 380, 385`) via `PopupContentHook` or by subclassing `FramelessPopupPanel`.

## Project Structure

```text
javagui/
├── pom.xml                                              # Maven configuration (com.javagui:javagui, builds target/javagui.jar)
├── README.md                                            # Project documentation
├── .gitignore                                           # Excludes target/, out/, build/, dist/, *.class, *.jar
└── src/
    └── main/
        └── java/
            └── com/
                └── javagui/
                    └── popup/
                        ├── Main.java                    # Application entry point launching the popup on the EDT
                        ├── FramelessPopupWindow.java    # Translucent JFrame, Escape key handling, resource disposal
                        ├── FramelessPopupPanel.java     # Java 2D renderer, hit-testing, header drag, hover animation
                        ├── PopupContentHook.java        # Interface for custom body rendering and pointer hit-testing
                        └── PopupSpec.java               # Layout coordinates, palette constants, and shape factories
```

## Requirements

- **JDK**: Java 25 or newer (compiled with `--release 25`).
- **Build Tool**: Apache Maven 3.x (optional—you can also compile and package directly with `javac` and `jar`).
- **Graphics Environment**: Desktop display supporting `GraphicsDevice.WindowTranslucency.PERPIXEL_TRANSLUCENT` for transparent edges and shadows.

## Building & Running

### Using Maven

Build `target/javagui.jar`:

```powershell
mvn package
```

Run the packaged JAR:

```powershell
java -jar target/javagui.jar
```

Or compile and launch directly via `exec-maven-plugin`:

```powershell
mvn compile exec:java
```

### Using `javac`, `jar`, and `java` Directly

Compile class files into `out/`:

```powershell
javac --release 25 -d out src/main/java/com/javagui/popup/*.java
```

Run directly from compiled classes:

```powershell
java -cp out com.javagui.popup.Main
```

Create and run the executable `dist/javagui.jar`:

```powershell
jar --create --file dist/javagui.jar --main-class com.javagui.popup.Main -C out .
java -jar dist/javagui.jar
```

> **Tip (Windows):** Use `javaw -jar target/javagui.jar` (or `javaw -jar dist/javagui.jar`) to launch the GUI without opening a console window.

## Window Controls

| Input | Target Region | Behavior |
| :--- | :--- | :--- |
| Left-click + drag | Red header band (excluding `×`) | Repositions the window in screen coordinates |
| Hover / Left-click | Top-right `×` circle | Shows circular hover/press feedback and disposes the window on release |
| Hover / Left-click | Bottom yellow pill button | Smooth `~140` ms hover gradient transition, `1.5` px press offset, invokes `onPillAction` |
| `Esc` key | Anywhere while window is active | Disposes the window and stops active Swing timers |

## Architecture & Customization

All classes live in the `com.javagui.popup` package.

### Core Classes

- **`Main`**: Launches `FramelessPopupWindow` on the Swing Event Dispatch Thread (`SwingUtilities.invokeLater`).
- **`FramelessPopupWindow`**: Extends `JFrame` with `setTitle("javagui")`, `setUndecorated(true)`, `PERPIXEL_TRANSLUCENT` support check, `Escape` key bindings, and `disposeResources()` cleanup on window close/disposal.
- **`FramelessPopupPanel`**: Renders every chrome layer in `paintComponent(Graphics)`, manages exact `Shape` hit-testing (`closeHitShape`, `pillRestShape`, `pillPressedShape`, `headerShape`), drives the pill hover `javax.swing.Timer`, and resolves `Segoe UI Semibold` (with `Segoe UI` / `SansSerif` fallbacks).
- **`PopupContentHook`**: Functional interface providing `paintContent(Graphics2D, Rectangle2D)` and default `hitTestContent(Point2D)` inside the clipped content region.
- **`PopupSpec`**: Holds all layout dimensions, shadow layer parameters, gradient color stops, and `Shape` factory helpers.

### Customizing the Popup

Pass a custom pill label, `PopupContentHook`, and click callback to `FramelessPopupWindow`:

```java
package com.javagui.popup;

import javax.swing.SwingUtilities;
import java.awt.Color;
import java.awt.Graphics2D;
import java.awt.geom.Point2D;
import java.awt.geom.Rectangle2D;

public final class CustomExample {
    public static void main(String[] args) {
        SwingUtilities.invokeLater(() -> {
            PopupContentHook hook = new PopupContentHook() {
                @Override
                public void paintContent(Graphics2D g2, Rectangle2D contentRect) {
                    g2.setColor(new Color(255, 255, 255, 180));
                    g2.drawString("Custom content area",
                            (float) contentRect.getX() + 16f,
                            (float) contentRect.getY() + 28f);
                }

                @Override
                public boolean hitTestContent(Point2D pt) {
                    return false;
                }
            };

            FramelessPopupWindow window = new FramelessPopupWindow(
                    "Today",
                    hook,
                    () -> System.out.println("Pill button clicked")
            );
            window.setVisible(true);
        });
    }
}
```

Alternatively, subclass `FramelessPopupPanel` and override `paintContent(Graphics2D, Rectangle2D)` and `hitTestContent(Point2D)`.

### Layout Reference (`PopupSpec`)

| Constant | Bounds `(X, Y, W, H)` | Notes |
| :--- | :--- | :--- |
| `WINDOW_WIDTH` × `WINDOW_HEIGHT` | `492 × 622` | Total transparent window canvas including padding (`36, 46, 36, 56`) |
| `CARD_RECT` | `(36, 46, 420, 520)` | Main card bounds (`CARD_CORNER_RADIUS = 22.0`) |
| `HEADER_RECT` | `(36, 46, 420, 78)` | Draggable top red header band |
| `BODY_RECT` | `(36, 124, 420, 442)` | Dark card body below the header seam |
| `CONTENT_RECT` | `(56, 140, 380, 385)` | Clipped safe area passed to `PopupContentHook` |
| `CLOSE_RECT` | `(414, 60, 28, 28)` | Circular `×` close button hit-test bounds |
| `PILL_RECT` | `(152, 543, 188, 46)` | Bottom overlapping pill button (`PILL_RADIUS = 23.0`, pressed offset `+1.5` px Y) |
