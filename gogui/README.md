# GoGUI (`gogui`)

A lightweight, pure-Go Windows desktop popup framework built directly on Win32 layered windows (`UpdateLayeredWindow`) and a custom floating-point Signed Distance Field (SDF) 2D graphics engine—with no CGO, webviews, or heavy GUI toolkit dependencies.

## Features

- **Per-Pixel Alpha Layered Window**: Frameless transparent popup window (`WS_EX_LAYERED`, `WS_POPUP`) rendered into a 32-bit premultiplied BGRA top-down DIB section and composited with `UpdateLayeredWindow`.
- **Anti-Aliased SDF Graphics Engine (`gfx`)**: Floating-point premultiplied RGBA canvas (`Canvas`) with exact box-filtered stroke coverage, smooth SDF fill coverage, linear/radial gradients, clipping SDFs, and TrueType text centering (`golang.org/x/image`).
- **Interactive Desktop Chrome (`popup`)**:
  - Draggable glossy red header with top-right circular close button (`X`) and `Esc` key dismissal.
  - Metallic 4-ring calendar-style binding hardware and multi-layer drop shadows.
  - Overlapping primary pill button with 140ms cubic-eased hover animation and pressed state offset.
  - Per-Monitor V2 DPI awareness (`SetProcessDpiAwarenessContext` with `SetProcessDPIAware` fallback).
- **Modular Content Hooks**: Inject custom rendering and pointer hit-testing/interaction inside `ContentRect` `(56, 140, 380, 385)` via `popup.ContentHooks`.
- **Custom Windows Application Icon (`tools/genicon`)**: Procedural icon generator that renders multi-size icons (`16`, `24`, `32`, `48`, `64`, `256` px) and outputs `assets/app.ico`, `assets/app_256.png`, and a COFF Windows resource object (`rsrc_windows_amd64.syso`).

## Project Structure

```text
gogui/
├── main.go                   # Application entry point configuring popup.Run
├── go.mod                    # Go module definition (module gogui)
├── go.sum                    # Dependency checksums
├── rsrc_windows_amd64.syso   # Compiled Win32 icon resource linked into gogui.exe
├── assets/
│   ├── app.ico               # Multi-resolution Windows icon
│   └── app_256.png           # 256x256 PNG reference icon
├── gfx/
│   ├── canvas.go             # Float64 premultiplied Canvas, SDF shapes, gradients, text
│   └── canvas_test.go        # Premultiplied BGRA & stroke coverage unit tests
├── popup/
│   ├── layout.go             # Window/card geometry constants and hit-test helpers
│   ├── render.go             # Layered frame painter and Windows font loader
│   ├── window_windows.go     # Win32 window creation, DIB management, and event loop
│   └── popup_test.go         # Layout, hit-testing, and frame rendering tests
└── tools/
    └── genicon/
        └── main.go           # Procedural icon + COFF .syso resource generator
```

## Requirements

- **OS**: Windows (uses `user32.dll`, `gdi32.dll`, `kernel32.dll`, and Windows system fonts such as Segoe UI).
- **Go**: Go `1.26.0` or compatible toolchain.

## Building & Running

Build the GUI binary (`gogui.exe`) without a console window:

```powershell
go build -ldflags "-H=windowsgui" -o gogui.exe .
```

Run the application:

```powershell
.\gogui.exe
```

Or run directly during development:

```powershell
go run .
```

## Testing & Verification

Run all unit tests across `gfx` and `popup`:

```powershell
go test -v ./...
```

Run Go static analysis:

```powershell
go vet ./...
```

## Regenerating the Application Icon

`rsrc_windows_amd64.syso` is automatically linked by `go build` on `windows/amd64`. To regenerate `assets/app.ico`, `assets/app_256.png`, and `rsrc_windows_amd64.syso` after modifying `tools/genicon/main.go`:

```powershell
go run ./tools/genicon
go build -ldflags "-H=windowsgui" -o gogui.exe .
```

## Customizing the Popup

Configure the window title, primary pill button, and custom body content in `main.go` using `popup.Config` and `popup.ContentHooks`:

```go
err := popup.Run(popup.Config{
	Title:     "Calendar Popup", // Defaults to "GoGUI" if empty
	PillLabel: "Today",          // Defaults to "Today" if empty
	OnPillClick: func() {
		// Handle primary pill button click
	},
	Hooks: popup.ContentHooks{
		PaintContent: func(canvas *gfx.Canvas, contentRect gfx.Rect, state popup.RenderState) {
			// Draw custom UI inside contentRect (56, 140, 380, 385)
		},
		HitTestContent: func(x, y float64, contentRect gfx.Rect) bool {
			// Return true where cursor should switch to hand pointer
			return false
		},
		OnContentDown: func(x, y float64, contentRect gfx.Rect) bool { return false },
		OnContentMove: func(x, y float64, contentRect gfx.Rect) bool { return false },
		OnContentUp:   func(x, y float64, contentRect gfx.Rect) bool { return false },
	},
})
```

### Layout Reference (`popup/layout.go`)

| Region | Bounds `(X, Y, W, H)` | Notes |
| --- | --- | --- |
| Window | `492 × 622` | Transparent canvas padding around card and shadows |
| `CardRect` | `(36, 46, 420, 520)` | Corner radius `22` |
| `HeaderRect` | `(36, 46, 420, 78)` | Draggable top red band |
| `BodyRect` | `(36, 124, 420, 442)` | Dark card body |
| `ContentRect` | `(56, 140, 380, 385)` | Safe area passed to `ContentHooks` |
| `CloseRect` | `(414, 60, 28, 28)` | Circular close hit-test (`radius = 14`) |
| `PillBaseRect` | `(152, 543, 188, 46)` | Overlapping pill button (`radius = 23`, pressed offset `+1.5` px Y) |
