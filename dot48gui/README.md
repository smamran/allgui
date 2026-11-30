# appcs48win

Frameless, per-pixel transparent desktop popup window targeting **.NET Framework 4.8 (`net48`)** using **Windows Forms** and native Win32 P/Invoke (`UpdateLayeredWindow` with `ULW_ALPHA` and a 32-bit premultiplied ARGB DIB section).

## Files

- [appcs48win.csproj](appcs48win.csproj) — SDK-style WinForms project targeting `net48` with `<UseWindowsForms>true</UseWindowsForms>`, `<AllowUnsafeBlocks>true</AllowUnsafeBlocks>`, and `<ApplicationIcon>app.ico</ApplicationIcon>`.
- [app.ico](app.ico) — Multi-resolution Windows application icon (`16x16` through `256x256`) matching the popup's red header, metallic binding rings, dark body, and yellow pill accent.
- [NativeMethods.cs](NativeMethods.cs) — Win32 P/Invoke declarations, structs (`POINT`, `SIZE`, `RECT`, `BLENDFUNCTION`, `BITMAPINFO`, `TRACKMOUSEEVENT`), and window constants.
- [LayeredRenderer.cs](LayeredRenderer.cs) — 32-bit top-down premultiplied ARGB DIB section lifecycle (`CreateCompatibleDC`, `CreateDIBSection`, `SelectObject`, `DeleteObject`, `ReleaseDC`, `UpdateLayeredWindow`) and antialiased GDI+ surface setup.
- [CalendarPopupTheme.cs](CalendarPopupTheme.cs) — Exact geometry, padding, gradients, shadow parameters, and rounded-path helpers.
- [CalendarPopupForm.cs](CalendarPopupForm.cs) — Layered `WS_POPUP | WS_EX_LAYERED` window with capture-based header dragging (`SetCapture` / `SetWindowPos` / `ReleaseCapture`), `TrackMouseEvent` (`TME_LEAVE`) hover tracking, 140ms pill hover animation, `VK_ESCAPE` close handling, and extensible `PaintContent` / `HitTestContent` hooks.
- [Program.cs](Program.cs) — STA WinForms entry point.

## Build & Run

Using the .NET SDK CLI:

```powershell
dotnet build -c Release
dotnet run -c Release
```

Or using `dotnet msbuild` (or Visual Studio / MSBuild 17+):

```powershell
dotnet msbuild -restore -p:Configuration=Release
.\bin\Release\net48\appcs48win.exe
```

## Extending the Content Area

Subclass `CalendarPopupForm` and override `PaintContent(Graphics g, RectangleF contentRect)` and `HitTestContent(PointF pt)` to draw and hit-test custom calendar grids, dates, or interactive cells inside the `(56, 140, 380, 385)` body region. Configure the bottom pill via `ActionButtonText` and handle `ActionButtonClicked`.
