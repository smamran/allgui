# appcs11win

Frameless, per-pixel transparent desktop popup window built in modern C# targeting **.NET 11 (`net11.0-windows`)** using **Windows Forms** and `[LibraryImport]` Win32/GDI+ interop (`UpdateLayeredWindow`, `CreateDIBSection`, `TrackMouseEvent`, `SetCapture`, `SetWindowPos`).

## Project Structure

- `appcs11win.csproj` — `.NET 11` WinExe project configuration with Release optimizations and embedded `.ico`.
- `NativeMethods.cs` — Modern `[LibraryImport]` P/Invoke declarations for layered windows, DIB sections, cursor/window geometry, capture, and mouse tracking.
- `LayeredRenderer.cs` — Manages the `492 x 622` 32-bit premultiplied ARGB (`Format32bppPArgb`) DIB section, validates premultiplied pixels (`B, G, R <= A`), and commits via `UpdateLayeredWindow(ULW_ALPHA)`.
- `CalendarPopupTheme.cs` — Geometry constants, colors, gradients, and exact rounded-shape hit-testing helpers.
- `CalendarPopupForm.cs` — Frameless `WS_POPUP | WS_EX_LAYERED` window with dragging, `TME_LEAVE` hover tracking, ~140ms pill hover animation, close button / `Escape` handling, and extensibility hooks (`PaintContent`, `HitTestContent`, `ActionButtonText`, `ActionButtonClicked`).
- `IconGenerator.cs` & `Assets/appcs11win.ico` — Multi-resolution (`16x16`, `32x32`, `48x48`, `256x256` PNG-compressed) application icon applied to the executable and window (`WM_SETICON`).
- `Program.cs` — Application entry point (`PerMonitorV2` DPI mode) and `--generate-icon` helper.

## Build & Publish

### Regenerate Application Icon (Optional)

```powershell
dotnet run -- --generate-icon Assets\appcs11win.ico
```

### Framework-Dependent Release Build & Publish (requires .NET 11 Desktop Runtime)

```powershell
dotnet build -c Release
dotnet publish -c Release -r win-x64 --self-contained false
```

### Self-Contained Single-File Release Publish (no pre-installed .NET 11 runtime required)

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```
