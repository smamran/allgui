# Frameless Translucent Desktop Popup (Swing + Java 2D)

A frameless, per-pixel transparent (`PERPIXEL_TRANSLUCENT`) desktop popup window built with standard Swing and Java 2D (`Graphics2D`), targeting **Java 25 LTS / Java 26 / Java 27** with zero third-party UI frameworks.

## Features
- **Window & Transparency:** `492 x 622` undecorated `JFrame` (`new Color(0, 0, 0, 0)`) wrapping a `420 x 520` inner card with transparent padding (`36, 46, 36, 56`) so drop shadows, top metallic binding rings, and the overlapping bottom pill button render unclipped.
- **Anti-Aliased Java 2D Chrome:** 18-layer outer card shadow, dark gradient body with subtle seam/border highlights, top red gradient header with glossy inner curve, 4 cylindrical metallic binding rings with recessed grommets, circular top-right `"X"` close button, and an overlapping animated yellow pill button (`~140ms` hover transition).
- **Interaction:** Header dragging via screen-space cursor tracking, exact `Shape` hit-testing (`Ellipse2D` / `RoundRectangle2D`) for hover/press states, and `VK_ESCAPE` + `"X"` button disposal.
- **Modular Content Hook:** Clean `PopupContentHook` / `paintContent(Graphics2D, Rectangle2D)` & `hitTestContent(Point2D)` extension points for `contentRect` (`56, 140, 380, 385`).

## Build & Run

### Using `javac` and `java` (JDK 25+)
```powershell
javac --release 25 -d out src/main/java/com/appjcute/popup/*.java
java -cp out com.appjcute.popup.Main
```

### Building and Running the Executable JAR
```powershell
javac --release 25 -d out src/main/java/com/appjcute/popup/*.java
jar --create --file dist/frameless-popup.jar --main-class com.appjcute.popup.Main -C out .
java -jar dist/frameless-popup.jar
```

### Using Maven
```powershell
mvn package
java -jar target/frameless-popup-1.0.0.jar
```
