# dotwinuigui

A frameless, per-pixel transparent desktop popup window built in C# targeting **.NET 11** (`net11.0-windows10.0.19041.0`) and **WinUI 3** (`Microsoft.WindowsAppSDK`), packaged as an unpackaged desktop executable (`dotwinuigui.exe`) with zero third-party UI widget frameworks.

## Overview & Visual Design

`dotwinuigui` renders a floating calendar-style popup card with custom antialiased vector chrome over a fully transparent composition backdrop:

- **Outer Canvas & Card**: `492 × 622` DIP transparent window hosting a `420 × 520` DIP rounded card (`22` DIP corner radius) offset at `(36, 46)` with an `18`-layer soft drop shadow (`24` DIP max spread, `10` DIP vertical offset).
- **Red Header & Dark Body**: A `78` DIP red vertical gradient header (`#E53935` → `#C92320` → `#9B1513`) with a top glossy highlight curve and divider seam, paired with a `442` DIP dark gradient body (`#131418` → `#0B0C0F`) and subtle inner border.
- **Metallic Binding Rings**: `4` top binding capsules (`13` DIP wide, protruding `26` DIP above the card) seated in recessed radial-gradient grommets (`10.5` DIP hole radius), complete with horizontal cylindrical silver gradients, clipped specular highlights, and cast header shadows.
- **Interactive Controls**:
  - **Close Button**: `28 × 28` DIP circular `"X"` hit target in the top-right header corner (`Esc` key also closes the window).
  - **Action Pill Button**: `188 × 46` DIP golden-yellow pill overlapping the bottom edge of the card (`y = 543`), featuring multi-layer dynamic shadows and a `140ms` cubic ease-out hover transition.
  - **Draggable Header**: Smooth Win32 pointer-captured dragging across the red header band (excluding the close button).
  - **Click-Through Padding**: Dynamic `WS_EX_LAYERED | WS_EX_TRANSPARENT` toggling ensures mouse clicks on the outer transparent shadow padding pass cleanly to underlying windows.

## Prerequisites

- **OS**: Windows 10 (build `17763` or later) or Windows 11 (`x64`)
- **SDK**: [.NET 11 SDK](https://dotnet.microsoft.com/) (`11.0` targeting `net11.0-windows10.0.19041.0`)
- **NuGet Dependencies** (restored automatically by `dotnet`):
  - `Microsoft.WindowsAppSDK` (`2.7.0`)
  - `Microsoft.Windows.SDK.BuildTools` (`10.0.28000.2957`)

## Project Structure

| File | Purpose |
| --- | --- |
| `dotwinuigui.csproj` | Unpackaged WinUI 3 project (`OutputType=WinExe`, `AssemblyName=dotwinuigui`, `RootNamespace=dotwinuigui`, `x64`, `win-x64`, `<WindowsPackageType>None</WindowsPackageType>`, `<WindowsAppSDKSelfContained>true</WindowsAppSDKSelfContained>`). |
| `app.manifest` | Application identity (`dotwinuigui.app`), `PerMonitorV2` DPI awareness, and Windows 10/11 compatibility manifest. |
| `App.xaml` / `App.xaml.cs` | WinUI 3 application resources (`XamlControlsResources`), startup icon check, and explicit `[STAThread]` COM entry point (`DISABLE_XAML_GENERATED_MAIN`). |
| `CalendarPopupTheme.cs` | Centralized geometry constants, color palette stops, interpolation helper (`LerpColor`), and strict geometric hit-testing (`HitTestRoundedRect`, `HitTestCloseButton`, `HitTestPillButton`, `HitTestHeaderDragArea`, `IsInsidePopupChrome`). |
| `NativeWindowHelper.cs` | Custom `TransparentSystemBackdrop` (`Windows.UI.Composition` alpha-0 brush), `OverlappedPresenter` configuration (`SetBorderAndTitleBar(false, false)`), DWM frame extension (`DwmExtendFrameIntoClientArea`), disabled OS corners/borders, DPI scaling, window positioning, and `WS_EX_LAYERED \| WS_EX_TRANSPARENT` click-through toggling. |
| `MainWindow.xaml` / `MainWindow.xaml.cs` | Vector chrome composition, hover/press animations, pointer-captured header dragging, `BodyContentArea` slot, `ActionButtonText` dependency property, and `ActionButtonClicked` event. |
| `IconGenerator.cs` | Procedural `4×4` supersampled multi-resolution (`16×16`, `32×32`, `48×48`, `256×256`) PNG-compressed `.ico` generator used if `Assets\dotwinuigui.ico` is missing at runtime. |
| `Assets/dotwinuigui.ico` | Application and taskbar/switcher icon matching the popup card aesthetic. |

## Customization & Embedding Content

`MainWindow` exposes clean extension points for hosting custom WinUI 3 content inside the popup frame:

- **`BodyContentArea`** (`ContentPresenter`, `x:FieldModifier="public"`): Positioned at `x = 56, y = 140` with size `380 × 385` DIP inside the dark card body for embedding calendar grids, lists, or custom controls.
- **`ActionButtonText`** (`string` dependency property, default `"Today"`): Sets the centered label and accessibility name of the bottom yellow pill button.
- **`ActionButtonClicked`** (`event EventHandler?`): Raised when the user clicks the bottom yellow pill button.

## Build, Run & Publish

### Release Build (`x64`)

```powershell
dotnet build -c Release -p:Platform=x64
```

This outputs `dotwinuigui.exe` under `bin\x64\Release\net11.0-windows10.0.19041.0\`.

### Run the Application

```powershell
dotnet run -c Release -p:Platform=x64
```

Or launch the built executable directly:

```powershell
.\bin\x64\Release\net11.0-windows10.0.19041.0\dotwinuigui.exe
```

### Unpackaged Release Publish (`win-x64`)

```powershell
dotnet publish -c Release -r win-x64 -p:Platform=x64 -p:WindowsPackageType=None
```

### Self-Contained vs Framework-Dependent Deployment

`<WindowsAppSDKSelfContained>true</WindowsAppSDKSelfContained>` is enabled in `dotwinuigui.csproj` so `dotwinuigui.exe` runs standalone as an unpackaged app without requiring the Windows App Runtime MSIX package to be installed separately. To switch to framework-dependent deployment instead, pass `-p:WindowsAppSDKSelfContained=false` or update that property in `dotwinuigui.csproj`.
