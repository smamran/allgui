# dotwinformgui

A frameless, per-pixel transparent desktop calendar-popup shell built in C# on **.NET 11 (`net11.0-windows`)** using **Windows Forms** and modern `[LibraryImport]` Win32/GDI+ interop. Instead of standard WinForms rectangular painting, the window renders onto a 32-bit premultiplied ARGB DIB section and commits directly to the Desktop Window Manager via `UpdateLayeredWindow`.

## Features

- **Per-Pixel Alpha Transparency**: Frameless `WS_POPUP | WS_EX_LAYERED | WS_EX_APPWINDOW` window (`492 × 622` px surface, `420 × 520` px inner card) with multi-layered soft drop shadows and anti-aliased rounded geometry.
- **Skeuomorphic Calendar Card Chrome**:
  - Glossy crimson header with inner top specular highlight and bottom divider seam.
  - Four metallic cylindrical binding rings with recessed grommets and cast shadows.
  - Dark gradient card body with subtle inner border and reserved `380 × 385` px content area.
  - Interactive circular close (`×`) button with hover and pressed visual states.
  - Bottom overlapping golden-yellow `"Today"` pill button with smooth `~140 ms` hover color interpolation and pressed offset feedback.
- **Native Win32 Input Handling**: Header drag-to-move (`SetCapture` + `GetCursorPos` + `SetWindowPos`), client-area `TrackMouseEvent(TME_LEAVE)` hover tracking, hand cursor feedback on interactive controls, and `Esc` key dismissal.
- **High-DPI Ready**: Configured with `HighDpiMode.PerMonitorV2` in `Program.cs`.
- **Self-Contained Icon Pipeline**: Multi-resolution PNG-compressed `.ico` (`16×16`, `32×32`, `48×48`, `256×256`) embedded in `dotwinformgui.exe` and applied to the window handle via `WM_SETICON` (`ICON_SMALL` / `ICON_BIG`), with a CLI flag to regenerate the icon asset on demand.

## Prerequisites

- **OS**: Windows 10 / Windows 11
- **SDK (to build)**: [.NET 11 SDK](https://dotnet.microsoft.com/) targeting `net11.0-windows`
- **Runtime (for framework-dependent `dotwinformgui.exe`)**: .NET 11 Desktop Runtime (Windows)

## Project Structure

| File | Purpose |
| :--- | :--- |
| [`dotwinformgui.csproj`](dotwinformgui.csproj) | `.NET 11` `WinExe` project file (`RootNamespace`: `DotWinFormGui`, `AssemblyName`: `dotwinformgui`), enabling unsafe blocks, embedding `Assets\dotwinformgui.ico`, and stripping debug symbols in `Release` (`Optimize=true`, `DebugType=none`). |
| [`Program.cs`](Program.cs) | Application entry point (`STAThread`). Handles the `--generate-icon <output-path>` CLI utility mode, enables visual styles and `HighDpiMode.PerMonitorV2`, and launches `CalendarPopupForm`. |
| [`CalendarPopupForm.cs`](CalendarPopupForm.cs) | Main layered `Form` (`WS_POPUP` + `WS_EX_LAYERED`). Implements GDI+ card painting, mouse hit-testing, window dragging, `TME_LEAVE` tracking, `~140 ms` timer-driven pill hover animation, `Esc` / close dismissal, and subclass extensibility hooks. |
| [`CalendarPopupTheme.cs`](CalendarPopupTheme.cs) | Centralizes layout constants (`492 × 622` window, `420 × 520` card, `380 × 385` content slot at `(56, 140)`), color palettes, multi-stop gradients, and exact rounded-rectangle/circle hit-test helpers. |
| [`LayeredRenderer.cs`](LayeredRenderer.cs) | Allocates a top-down 32-bit `Format32bppPArgb` DIB section via `CreateDIBSection`, configures high-quality GDI+ smoothing/text hints, clamps premultiplied channels (`B, G, R <= A`), and commits frames with `UpdateLayeredWindow(ULW_ALPHA)`. Also exposes `CreateSnapshotBitmap()` for diagnostics. |
| [`NativeMethods.cs`](NativeMethods.cs) | Source-generated `[LibraryImport]` P/Invoke declarations for `user32.dll` and `gdi32.dll` (`UpdateLayeredWindow`, `CreateDIBSection`, `SetWindowPos`, `SetCapture`, `ReleaseCapture`, `TrackMouseEvent`, `SendMessageW`, etc.). |
| [`IconGenerator.cs`](IconGenerator.cs) | Programmatically renders the `16`, `32`, `48`, and `256` px PNG-encoded icon frames, writes `.ico` files, and loads `SmallIcon` (`16×16`) and `BigIcon` (`48×48`) from the embedded manifest resource (`Assets\dotwinformgui.ico`), disk fallback, or live generation. |
| [`Assets/dotwinformgui.ico`](Assets/dotwinformgui.ico) | Embedded multi-resolution Windows application icon. |

## Architecture & Rendering Pipeline

1. **Off-screen 32-bit DIB Surface**: `LayeredRenderer` acquires a screen DC, creates a compatible memory DC, and allocates a `492 × 622` top-down 32-bit DIB section (`CreateDIBSection`).
2. **GDI+ Composition**: Before each draw pass, the buffer is zeroed via `NativeMemory.Clear` and wrapped in a `Bitmap` (`PixelFormat.Format32bppPArgb`) with `SmoothingMode.AntiAlias`, `PixelOffsetMode.HighQuality`, `CompositingQuality.HighQuality`, and `TextRenderingHint.AntiAliasGridFit`.
3. **Premultiplied Alpha Validation**: `ValidatePremultipliedArgb()` iterates every pixel to ensure `B, G, R` never exceed `A` (and zeros RGB when `A == 0`), preventing halo artifacts during alpha blending.
4. **DWM Commit**: `CommitToWindow()` calls `UpdateLayeredWindow` with `AC_SRC_OVER`, `SourceConstantAlpha = 255`, `AC_SRC_ALPHA`, and `ULW_ALPHA`.
5. **Input & Hit-Testing**: `CalendarPopupForm.WndProc` intercepts `WM_MOUSEMOVE`, `WM_LBUTTONDOWN`, `WM_LBUTTONUP`, `WM_MOUSELEAVE`, and `WM_CAPTURECHANGED` so only the red header (excluding the close button), close circle, and bottom pill button respond to pointer actions.

## Controls & Interactions

- **Move Window**: Click and drag anywhere on the red header area (outside the close button).
- **Close Window**: Click the top-right `×` button or press `Esc`.
- **Action Button**: Hover or click the bottom `"Today"` pill button (`ActionButtonClicked` event).

## Extensibility Hooks

Subclass `CalendarPopupForm` to populate the `380 × 385` px interior slot (`CalendarPopupTheme.ContentRect` at `x = 56, y = 140`):

```csharp
using System.Drawing;
using DotWinFormGui;

public sealed class MyCalendarPopup : CalendarPopupForm
{
    public MyCalendarPopup()
    {
        ActionButtonText = "Jump to Today";
        ActionButtonClicked += (_, _) => InvalidateLayered();
    }

    protected override void PaintContent(Graphics g, RectangleF contentRect)
    {
        // Draw custom calendar grid, headers, or widgets inside contentRect
    }

    protected override bool HitTestContent(PointF pt)
    {
        // Handle clicks inside contentRect when needed
        return false;
    }
}
```

- `PaintContent(Graphics g, RectangleF contentRect)` — Called after the dark card body is drawn and before the header/rings/pill overlay.
- `HitTestContent(PointF pt)` — Invoked on `WM_LBUTTONDOWN` when the pointer is not on the close button, pill button, or drag header.
- `InvalidateLayered()` — Re-renders the layered DIB surface and commits the updated frame.
- `ActionButtonText` / `ActionButtonClicked` / `OnActionButtonClicked(EventArgs)` — Customize the bottom pill button label and click behavior.

## Build, Run & Publish

### Build & Run (Release)

```powershell
dotnet build -c Release
.\bin\Release\net11.0-windows\dotwinformgui.exe
```

Or run directly via the .NET CLI:

```powershell
dotnet run -c Release
```

### Regenerate Application Icon (Optional)

```powershell
dotnet run -- --generate-icon Assets\dotwinformgui.ico
```

### Framework-Dependent Publish (`win-x64`)

Produces `dotwinformgui.exe` requiring the .NET 11 Desktop Runtime on the target machine:

```powershell
dotnet publish -c Release -r win-x64 --self-contained false
```

### Self-Contained Single-File Publish (`win-x64`)

Produces a standalone `dotwinformgui.exe` with no pre-installed .NET runtime required:

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```
