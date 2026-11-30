# taurigui

A frameless, per-pixel transparent **Tauri 2.0** desktop popup window (`taurigui.exe`) rendered on a DPI-aware HTML5 2D Canvas with TypeScript and Vite.

## Features

- **Per-Pixel Transparent Frameless Window**: Configured in `src-tauri/tauri.conf.json` (`492 × 622` logical pixels, `decorations: false`, `transparent: true`, `shadow: false`, centered, fixed size).
- **Custom Canvas 2D Card UI**:
  - Soft multi-layer drop shadow around a `420 × 520` rounded card (`22px` corner radius).
  - Glossy red header (`420 × 78`) with **4** metallic binding rings and recessed grommets.
  - Circular top-right close button (`28 × 28`) with hover and pressed states.
  - Dark gradient body (`420 × 442`) with a clipped `380 × 385` modular content region (`CONTENT_RECT`).
  - Bottom amber/yellow pill button (`188 × 46`, default label `"Today"`) with smooth `140ms` hover color interpolation and `1.5px` press feedback.
- **High-DPI Support**: Automatically tracks `window.devicePixelRatio` (including monitor DPI changes via `matchMedia`) to keep edges crisp.
- **Modular Content Hooks**: Extend `defaultContentHooks` (`paintContent` and `hitTestContent`) in `src/popup/content.ts` or pass custom `PopupOptions` to `mountPopup()` in `src/main.ts`.

## Interactions

| Input | Behavior |
| --- | --- |
| Drag on red header (outside close button) | Moves the window (`startDragging()`) |
| Click top-right `X` button | Closes the window (`close()`, fallback `destroy()`) |
| Press `Escape` | Closes the window |
| Click bottom `"Today"` pill button | Triggers `options.onPillClick` (if provided) |
| Right-click | Disabled context menu for a native popup feel |

## Project Structure

```text
taurigui/
├── index.html                  # Host HTML page with <canvas id="popup-canvas">
├── package.json                # Frontend & Tauri CLI scripts (package: "taurigui")
├── tsconfig.json               # Strict TypeScript configuration
├── vite.config.ts              # Vite dev server (port 1420) & build config
├── src/
│   ├── main.ts                 # mountPopup(), pointer/keyboard events, DPI & animation loop
│   ├── styles.css              # Transparent viewport & canvas layout rules
│   └── popup/
│       ├── content.ts          # Default empty ContentHooks implementation
│       ├── geometry.ts         # Color helpers, rounded paths, & strict hit-testing math
│       ├── renderer.ts         # Layout constants & Canvas 2D drawing routines
│       └── types.ts            # TypeScript interfaces (Rect, Point, ContentHooks, PopupOptions)
└── src-tauri/
    ├── Cargo.toml              # Rust crate ("taurigui" / lib "taurigui_lib")
    ├── build.rs                # Tauri build script
    ├── tauri.conf.json         # Tauri 2.0 config (productName/mainBinaryName: "taurigui")
    ├── capabilities/
    │   └── default.json        # Window drag, close, destroy, and position permissions
    ├── icons/                  # Desktop and mobile icon assets
    └── src/
        ├── lib.rs              # Tauri builder & entry point (run())
        └── main.rs             # Windows subsystem binary wrapper calling taurigui_lib::run()
```

## Prerequisites

- **Node.js** (with `npm`)
- **Rust** toolchain (`rustc`, `cargo`)
- **Tauri v2 system prerequisites**:
  - **Windows**: Microsoft Edge WebView2 Runtime and MSVC C++ Build Tools.

## Getting Started

1. **Install JavaScript dependencies**:

   ```bash
   npm install
   ```

2. **Run in development mode** (starts Vite on `http://localhost:1420` and launches the Tauri window):

   ```bash
   npm run tauri dev
   ```

3. **Build the production binary**:

   ```bash
   npm run tauri build
   ```

   > **Note:** Installer bundling is currently disabled in `src-tauri/tauri.conf.json` (`"bundle": { "active": false }`), so `npm run tauri build` compiles the frontend (`dist/`) and produces the standalone executable directly at:
   >
   > - Release: `src-tauri/target/release/taurigui.exe`
   > - Debug (from `tauri dev` or `cargo build`): `src-tauri/target/debug/taurigui.exe`

## Useful Scripts & Checks

| Command | Description |
| --- | --- |
| `npm run dev` | Start only the Vite frontend server on port `1420` |
| `npm run build` | Type-check with `tsc` and bundle frontend assets into `dist/` |
| `npm run tauri dev` | Run the full Tauri desktop app in debug mode |
| `npm run tauri build` | Build frontend assets and compile the release `taurigui.exe` binary |
| `cargo check` *(in `src-tauri/`)* | Verify Rust compilation without producing a full binary |

## Customizing the Content Area

`src/main.ts` exports `mountPopup(canvas, options)` so you can customize the pill button or draw inside `CONTENT_RECT` (`x: 56, y: 140, w: 380, h: 385`):

```ts
mountPopup(canvas, {
  pillLabel: "Today",
  onPillClick: () => {
    console.log("Today clicked");
  },
  contentHooks: {
    paintContent(ctx, rect) {
      // Custom Canvas 2D rendering clipped to rect
    },
    hitTestContent(pt, rect) {
      // Return true when pt hovers an interactive element inside rect
      return false;
    },
  },
});
```
