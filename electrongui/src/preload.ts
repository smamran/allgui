import { contextBridge, ipcRenderer } from 'electron';

export interface WindowAPI {
  getWindowPosition: () => Promise<[number, number]>;
  setWindowPosition: (x: number, y: number) => Promise<void>;
  closeWindow: () => Promise<void>;
  setIgnoreMouseEvents: (ignore: boolean) => Promise<void>;
}

const windowAPI: WindowAPI = {
  getWindowPosition: () => ipcRenderer.invoke('window:get-position'),
  setWindowPosition: (x: number, y: number) =>
    ipcRenderer.invoke('window:set-position', x, y),
  closeWindow: () => ipcRenderer.invoke('window:close'),
  setIgnoreMouseEvents: (ignore: boolean) =>
    ipcRenderer.invoke('window:set-ignore-mouse', ignore),
};

contextBridge.exposeInMainWorld('windowAPI', windowAPI);
