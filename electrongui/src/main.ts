import { app, BrowserWindow, ipcMain } from 'electron';
import * as path from 'path';

const WINDOW_WIDTH = 492;
const WINDOW_HEIGHT = 622;

let mainWindow: BrowserWindow | null = null;

function resolveIconPath(): string {
  const fileName = process.platform === 'win32' ? 'icon.ico' : 'icon.png';
  return path.join(__dirname, '..', 'assets', fileName);
}

function createPopupWindow(): BrowserWindow {
  const win = new BrowserWindow({
    width: WINDOW_WIDTH,
    height: WINDOW_HEIGHT,
    useContentSize: true,
    transparent: true,
    frame: false,
    resizable: false,
    hasShadow: false,
    backgroundColor: '#00000000',
    maximizable: false,
    minimizable: true,
    fullscreenable: false,
    show: false,
    icon: resolveIconPath(),
    webPreferences: {
      preload: path.join(__dirname, 'preload.js'),
      contextIsolation: true,
      nodeIntegration: false,
      sandbox: true,
      backgroundThrottling: false,
    },
  });

  win.setMenuBarVisibility(false);

  // Close cleanly on Escape even if canvas focus shifts.
  win.webContents.on('before-input-event', (event, input) => {
    if (input.type === 'keyDown' && input.key === 'Escape') {
      event.preventDefault();
      if (!win.isDestroyed()) {
        win.close();
      }
    }
  });

  win.once('ready-to-show', () => {
    if (!win.isDestroyed()) {
      win.show();
      win.focus();
    }
  });

  win.on('closed', () => {
    if (mainWindow === win) {
      mainWindow = null;
    }
  });

  void win.loadFile(path.join(__dirname, 'renderer', 'index.html'));
  return win;
}

function registerIpcHandlers(): void {
  ipcMain.handle('window:get-position', (event): [number, number] => {
    const win = BrowserWindow.fromWebContents(event.sender);
    if (!win || win.isDestroyed()) {
      return [0, 0];
    }
    const [x, y] = win.getPosition();
    return [x, y];
  });

  ipcMain.handle(
    'window:set-position',
    (event, x: number, y: number): void => {
      const win = BrowserWindow.fromWebContents(event.sender);
      if (!win || win.isDestroyed()) {
        return;
      }
      if (!Number.isFinite(x) || !Number.isFinite(y)) {
        return;
      }
      win.setPosition(Math.round(x), Math.round(y));
    }
  );

  ipcMain.handle('window:close', (event): void => {
    const win = BrowserWindow.fromWebContents(event.sender);
    if (win && !win.isDestroyed()) {
      win.close();
    }
  });

  ipcMain.handle(
    'window:set-ignore-mouse',
    (event, ignore: boolean): void => {
      const win = BrowserWindow.fromWebContents(event.sender);
      if (!win || win.isDestroyed()) {
        return;
      }
      if (ignore) {
        win.setIgnoreMouseEvents(true, { forward: true });
      } else {
        win.setIgnoreMouseEvents(false);
      }
    }
  );
}

app.whenReady().then(() => {
  registerIpcHandlers();
  mainWindow = createPopupWindow();

  app.on('activate', () => {
    if (BrowserWindow.getAllWindows().length === 0) {
      mainWindow = createPopupWindow();
    }
  });
});

app.on('window-all-closed', () => {
  app.quit();
});
