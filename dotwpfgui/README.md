# dotwpfgui

Frameless, per-pixel transparent desktop popup window built in modern C# targeting **.NET 11 (`net11.0-windows`)** using high-level **WPF** APIs (`AllowsTransparency="True"`, `FrameworkElement.OnRender`, `HitTestCore`, `DragMove()`, `Cursor`, and `DispatcherTimer` animation, with no third-party UI frameworks).

## Architecture

- [`dotwpfgui.csproj`](dotwpfgui.csproj): Targets `net11.0-windows` with `UseWPF`, nullable reference types, embedded `Assets\dotwpfgui.ico`, and stripped symbols in `Release` (`Optimize=true`, `DebugType=none`, `DebugSymbols=false`).
- [`CalendarPopupTheme.cs`](CalendarPopupTheme.cs): Central layout geometry (`492 x 622` DIP window, `420 x 520` inner card), color palette, gradient stops, and exact-shape hit-test helpers.
- [`CalendarCardSurface.cs`](CalendarCardSurface.cs): High-level WPF `FrameworkElement` that renders the anti-aliased drop shadows, dark body, red header, 4 metallic binding rings & grommets, close button, and animated `"Today"` pill button, while overriding `HitTestCore` so outer transparent padding and shadow halos remain click-through and setting `Cursor` (`Arrow` / `Hand`) cleanly.
- [`MainWindow.xaml`](MainWindow.xaml) / [`MainWindow.xaml.cs`](MainWindow.xaml.cs): Frameless `AllowsTransparency="True"` host window supporting `DragMove()`, `Key.Escape` / close button dismissal, `BitmapFrame` application icon, and `PaintContent` / `HitTestContent` / `ActionButtonText` / `ActionButtonClicked` extensibility hooks.
- [`Scripts/Generate-AppIcon.ps1`](Scripts/Generate-AppIcon.ps1) & [`Assets/dotwpfgui.ico`](Assets/dotwpfgui.ico): Multi-resolution (`16x16`, `32x32`, `48x48`, `256x256`) calendar-card application icon.

## Extensibility Hooks

Subclass `MainWindow` and override:

- `protected virtual void PaintContent(DrawingContext dc, Rect contentRect)` to draw inside the clean `380 x 385` content slot (`x=56, y=140`).
- `protected virtual bool HitTestContent(Point pt)` to intercept clicks inside custom content.
- `ActionButtonText` / `ActionButtonClicked` / `OnActionButtonClick()` to customize the bottom yellow pill button.

## Build & Publish Commands

### Regenerate Application Icon (optional)

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Scripts\Generate-AppIcon.ps1
```

### Release Build

```powershell
dotnet build -c Release
```

### Framework-Dependent Release Publish (`win-x64`)

```powershell
dotnet publish -c Release -r win-x64 --self-contained false
```

### Self-Contained Single-File Release Publish (`win-x64`)

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```
