# appcs11winui

A frameless, per-pixel transparent desktop popup window built in modern C# targeting **.NET 11** (`net11.0-windows10.0.19041.0`) and **WinUI 3** (`Microsoft.WindowsAppSDK`) as an unpackaged desktop application (`<WindowsPackageType>None</WindowsPackageType>`), using zero third-party UI widget frameworks.

## Architecture & Key Files

- `appcs11winui.csproj` — Unpackaged WinUI 3 (`x64`, `net11.0-windows10.0.19041.0`, `<WindowsPackageType>None</WindowsPackageType>`, `<WindowsAppSDKSelfContained>true</WindowsAppSDKSelfContained>`).
- `app.manifest` — `PerMonitorV2` DPI awareness and Windows 10/11 compatibility manifest.
- `App.xaml` / `App.xaml.cs` — Application lifecycle, WinUI resources, and explicit `[STAThread]` entry point (`DISABLE_XAML_GENERATED_MAIN`).
- `CalendarPopupTheme.cs` — Exact geometry constants (`492x622` outer canvas, `420x520` inner card at `(36, 46)`, `78px` red header, `442px` dark body, 4 metallic rings/grommets, `28x28` close button, `188x46` overlapping yellow pill), color stops, and strict geometric hit-testing helpers.
- `NativeWindowHelper.cs` — Custom `TransparentSystemBackdrop` (`Windows.UI.Composition` alpha-0 brush), `OverlappedPresenter` configuration (`SetBorderAndTitleBar(false, false)`), DWM frame extension (`DwmExtendFrameIntoClientArea`) with disabled OS corner rounding/borders, pointer-captured Win32 dragging, and outer-padding click-through toggling (`WS_EX_LAYERED | WS_EX_TRANSPARENT`).
- `MainWindow.xaml` / `MainWindow.xaml.cs` — Antialiased vector chrome (`18`-layer card shadow, dark body, red header, `4` metallic binding rings with clipped specular highlights, subtle close `"X"` button, animated `140ms` yellow pill button with `ActionButtonText` dependency property and `ActionButtonClicked` event) plus the clean `BodyContentArea` (`ContentPresenter`, `x = 56, y = 140, w = 380, h = 385`) slot.
- `IconGenerator.cs` / `Assets/appcs11winui.ico` — Multi-resolution (`16x16`, `32x32`, `48x48`, `256x256`) PNG-compressed Windows `.ico` depicting the dark card, red header, metallic top rings, and yellow bottom pill.

## Build & Publish

### Release Build (`x64`)

```powershell
dotnet build -c Release -p:Platform=x64
```

### Unpackaged Release Publish (`win-x64`)

```powershell
dotnet publish -c Release -r win-x64 -p:Platform=x64 -p:WindowsPackageType=None
```

### Self-Contained vs Framework-Dependent Deployment

`<WindowsAppSDKSelfContained>true</WindowsAppSDKSelfContained>` is enabled in `appcs11winui.csproj` so the unpackaged build runs standalone without requiring the Windows App Runtime MSIX package to be installed separately. To switch to framework-dependent deployment instead, pass `-p:WindowsAppSDKSelfContained=false` or change that property in `appcs11winui.csproj`.
