# dotgui

Frameless, per-pixel transparent desktop popup window for Windows, built with **C# 7.3**, **Windows Forms**, **.NET Framework 4.8 (`net48`)**, antialiased **GDI+**, and native **Win32 P/Invoke** (`UpdateLayeredWindow` with `ULW_ALPHA`).

## Features

- **Per-Pixel Alpha Compositing**: Renders onto a 32-bit top-down premultiplied ARGB DIB section (`Format32bppPArgb`) via `CreateDIBSection` and commits frames using `UpdateLayeredWindow`, clamping RGB channels (`B, G, R <= A`) for clean edges and soft shadows.
- **Custom Vector-Style Card Chrome**:
  - `492x622` layered canvas hosting a `420x520` rounded card (`22px` radius) with an 18-layer soft drop shadow.
  - Dark gradient body (`#131418` to `#0B0C0F`) with subtle top seam highlight and inner border.
  - Crimson gradient header (`#E53935` -> `#C92320` -> `#9B1513`) with 4 metallic binding rings and recessed radial-gradient grommets.
  - Top-right circular close button (`28x28`) with hover and pressed feedback.
  - Overlapping bottom amber-yellow pill button (`188x46`, default label `"Today"`) with a `140ms` quadratic ease-out hover animation and dynamic press shadow.
- **Smooth Win32 Input Handling**:
  - Capture-based window dragging (`SetCapture`, `SetWindowPos`, `ReleaseCapture`) across the header band.
  - `TrackMouseEvent` (`TME_LEAVE`) hover state tracking.
  - `Esc` key (`ProcessCmdKey` / `WM_KEYDOWN` `VK_ESCAPE`) and close button dismissal.
- **Extensible Content Surface**: Clean middle region (`ContentBounds`: `56, 140, 380, 385`) ready for custom calendar grids, widgets, or interactive controls.

## Project Structure

| File | Description |
| --- | --- |
| [dotgui.csproj](dotgui.csproj) | SDK-style WinForms project (`WinExe`, `net48`, `LangVersion` 7.3, `AllowUnsafeBlocks`, `AssemblyName` `dotgui`, `RootNamespace` `DotGui`). |
| [dotgui.ico](dotgui.ico) | Application icon embedded via `<ApplicationIcon>dotgui.ico</ApplicationIcon>`. |
| [Program.cs](Program.cs) | `[STAThread]` entry point (`DotGui.Program`) initializing visual styles and running `CalendarPopupForm`. |
| [CalendarPopupForm.cs](CalendarPopupForm.cs) | Layered `WS_POPUP \| WS_EX_LAYERED` form handling rendering passes, hit-testing, dragging, hover animations, and extensibility hooks. |
| [CalendarPopupTheme.cs](CalendarPopupTheme.cs) | Central layout geometry, color palettes, gradient stops, shadow parameters, and rounded-rectangle / color-interpolation helpers. |
| [LayeredRenderer.cs](LayeredRenderer.cs) | Manages the 32-bit premultiplied ARGB DIB section, memory DC, high-quality GDI+ surface settings, snapshot export, and `UpdateLayeredWindow` commits. |
| [NativeMethods.cs](NativeMethods.cs) | Win32 P/Invoke declarations (`user32.dll`, `gdi32.dll`), window style constants, and native structs (`POINT`, `SIZE`, `RECT`, `BLENDFUNCTION`, `BITMAPINFO`, `TRACKMOUSEEVENT`). |

## Requirements

- **OS**: Windows
- **Toolchain**: .NET SDK (targeting `net48`) or Visual Studio / MSBuild 17+ with .NET Framework 4.8 targeting pack

## Build & Run

Using the .NET CLI:

```powershell
dotnet build dotgui.csproj -c Release
dotnet run --project dotgui.csproj -c Release
```

Or run the compiled binary directly after building:

```powershell
.\bin\Release\net48\dotgui.exe
```

Using `dotnet msbuild`:

```powershell
dotnet msbuild dotgui.csproj -restore -p:Configuration=Release
.\bin\Release\net48\dotgui.exe
```

## Controls & Interaction

- **Move Window**: Click and drag anywhere on the red header band (outside the close button).
- **Action Button**: Hover or click the bottom `"Today"` pill button (triggers `ActionButtonClicked` / `OnActionButtonClick()`).
- **Close Window**: Click the top-right `X` button or press `Esc`.

## Extending `dotgui`

All types live in the `DotGui` namespace. To add custom content inside the card body, subclass `CalendarPopupForm`:

```csharp
using System;
using System.Drawing;
using DotGui;

public class CustomCalendarPopup : CalendarPopupForm
{
    public CustomCalendarPopup()
    {
        ActionButtonText = "Jump to Today";
        ActionButtonClicked += (s, e) => Redraw();
    }

    protected override void PaintContent(Graphics g, RectangleF contentRect)
    {
        // Draw custom calendar grid, dates, or widgets inside contentRect (56, 140, 380, 385).
    }

    protected override bool HitTestContent(PointF pt)
    {
        // Return true if pt hits an interactive element inside ContentBounds.
        return false;
    }
}
```

### Key Extension Points (`CalendarPopupForm`)

- `ContentBounds`: Read-only `RectangleF` (`56, 140, 380, 385`) defining the inner body content area.
- `ActionButtonText`: Gets or sets the label on the bottom pill button and triggers a redraw.
- `ActionButtonClicked`: Event raised when the bottom pill button is clicked.
- `PaintContent(Graphics g, RectangleF contentRect)`: Virtual draw hook invoked after painting the dark body and before painting the header/rings.
- `HitTestContent(PointF pt)`: Virtual hit-test hook checked during `WM_LBUTTONDOWN` before header dragging.
- `Redraw()`: Re-renders the layered DIB surface and commits the updated frame to the window.
