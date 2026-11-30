# Calendar Popup (Electron + TypeScript)

A frameless, per-pixel transparent desktop popup window (`492 x 622` px) built with **Electron** and **TypeScript**, rendered on a DPI-aware anti-aliased HTML5 `<canvas>` with zero third-party UI widget libraries.

## Features

- **Per-Pixel Transparency & Hit Pass-Through:** Fixed `492 x 622` px transparent `BrowserWindow` (`frame: false`, `hasShadow: false`, `resizable: false`) wrapping a `420 x 520` px card with generous transparent margins (`Left = 36`, `Top = 46`, `Right = 36`, `Bottom = 56`). Pure transparent padding passes pointer hits through via `setIgnoreMouseEvents(true, { forward: true })`.
- **Smooth Header Dragging:** Left-click and drag anywhere in the red header band (excluding the `"X"` close button) using pointer capture (`setPointerCapture` / `releasePointerCapture`) and typed IPC (`preload.ts` `contextBridge`).
- **Exact Hit-Testing & States:** Circular close button (`"X"`) and bottom overlapping golden-yellow pill button (`"Today"`) use exact geometric hit-testing and ~140ms `requestAnimationFrame` hover interpolation. Pressing `Escape` or clicking `"X"` closes the popup cleanly.
- **Anti-Aliased Canvas Rendering:** `devicePixelRatio`-scaled 2D canvas drawing 18-layer outer drop shadows, dark gradient body with subtle top/edge highlights, red glossy header, four cylindrical metallic binding rings with recessed grommets, and a layered golden-yellow pill button.
- **Extensible Content Area:** Middle area (`x = 56, y = 140, w = 380, h = 385`) is intentionally clean and wired to `paintContent(ctx, contentRect)` and `hitTestContent(pt)` hooks in `src/renderer/renderer.ts`.
- **Cute Multi-Size App Icon:** Includes `scripts/generate-icon.ts` to produce supersampled `assets/icon.ico` (`16x16`, `32x32`, `48x48`, `256x256`) and `assets/icon.png` (`256x256`).

## Project Structure

- `src/main.ts` — Electron main process, transparent `BrowserWindow`, and IPC handlers
- `src/preload.ts` — Typed `contextBridge` API (`window.windowAPI`)
- `src/renderer/index.html` — Transparent host page and canvas element
- `src/renderer/theme.ts` — Exact dimensions, colors, gradients, and shadow specs
- `src/renderer/renderer.ts` — Anti-aliased `<canvas>` drawing and exact hit-test functions
- `src/renderer/main.ts` — Pointer capture dragging, hover/press state machine, and DPR scaling
- `scripts/generate-icon.ts` — Supersampled multi-size `.ico` and `.png` generator
- `scripts/copy-assets.js` — Copies `src/renderer/index.html` into `dist/renderer/`

## Prerequisites

- Node.js 20+ and npm

## Setup & Commands

Install dependencies:

```bash
npm install
```

Regenerate the multi-size application icons (`assets/icon.ico` and `assets/icon.png`):

```bash
npm run generate:icon
```

Compile TypeScript and bundle renderer into `dist/`:

```bash
npm run build
```

Type-check only:

```bash
npm run typecheck
```

Run in development / local preview:

```bash
npm start
```

Build the Windows Release package (`release/` portable `.exe` and NSIS installer via `electron-builder`):

```bash
npm run dist
```
