//! Presents the premultiplied RGBA `tiny_skia::Pixmap` onto the `winit` window.
//!
//! On Windows, uses `WS_EX_LAYERED` + `UpdateLayeredWindow` (`AC_SRC_ALPHA`) so
//! per-pixel transparency is hardware-composited and `alpha == 0` pixels pass clicks through.
//! On other platforms, falls back to `softbuffer`.

use std::sync::Arc;

use tiny_skia::Pixmap;
use winit::window::Window;

#[cfg(target_os = "windows")]
mod platform {
    use std::mem;
    use std::ptr;
    use std::slice;
    use std::sync::Arc;

    use tiny_skia::Pixmap;
    use windows_sys::Win32::Foundation::{HWND, POINT, SIZE};
    use windows_sys::Win32::Graphics::Gdi::{
        CreateCompatibleDC, CreateDIBSection, DeleteDC, DeleteObject, GetDC, ReleaseDC,
        SelectObject, AC_SRC_ALPHA, AC_SRC_OVER, BITMAPINFO, BITMAPINFOHEADER, BI_RGB,
        BLENDFUNCTION, DIB_RGB_COLORS, HBITMAP, HDC, HGDIOBJ,
    };
    use windows_sys::Win32::UI::WindowsAndMessaging::{
        GetWindowLongPtrW, SetWindowLongPtrW, UpdateLayeredWindow, GWL_EXSTYLE, ULW_ALPHA,
        WS_EX_LAYERED,
    };
    use winit::raw_window_handle::{HasWindowHandle, RawWindowHandle};
    use winit::window::Window;

    pub struct Presenter {
        hwnd: HWND,
        mem_dc: HDC,
        bitmap: HBITMAP,
        old_obj: HGDIOBJ,
        bits: *mut u8,
        width: u32,
        height: u32,
        _window: Arc<Window>,
    }

    impl Presenter {
        pub fn new(window: Arc<Window>) -> Result<Self, String> {
            let handle = window
                .window_handle()
                .map_err(|e| format!("failed to get window handle: {e}"))?;
            let RawWindowHandle::Win32(win32) = handle.as_raw() else {
                return Err("expected Win32 window handle".to_string());
            };
            let hwnd = win32.hwnd.get() as HWND;

            unsafe {
                // Enable WS_EX_LAYERED for per-pixel alpha compositing and alpha==0 click-through.
                let ex_style = GetWindowLongPtrW(hwnd, GWL_EXSTYLE);
                SetWindowLongPtrW(hwnd, GWL_EXSTYLE, ex_style | WS_EX_LAYERED as isize);

                let screen_dc = GetDC(ptr::null_mut());
                let mem_dc = CreateCompatibleDC(screen_dc);
                ReleaseDC(ptr::null_mut(), screen_dc);
                if mem_dc.is_null() {
                    return Err("CreateCompatibleDC failed".to_string());
                }

                Ok(Self {
                    hwnd,
                    mem_dc,
                    bitmap: ptr::null_mut(),
                    old_obj: ptr::null_mut(),
                    bits: ptr::null_mut(),
                    width: 0,
                    height: 0,
                    _window: window,
                })
            }
        }

        fn ensure_dib(&mut self, width: u32, height: u32) -> Result<(), String> {
            if self.width == width && self.height == height && !self.bitmap.is_null() {
                return Ok(());
            }

            unsafe {
                if !self.bitmap.is_null() {
                    if !self.old_obj.is_null() {
                        SelectObject(self.mem_dc, self.old_obj);
                        self.old_obj = ptr::null_mut();
                    }
                    DeleteObject(self.bitmap as HGDIOBJ);
                    self.bitmap = ptr::null_mut();
                    self.bits = ptr::null_mut();
                }

                let mut bmi: BITMAPINFO = mem::zeroed();
                bmi.bmiHeader = BITMAPINFOHEADER {
                    biSize: mem::size_of::<BITMAPINFOHEADER>() as u32,
                    biWidth: width as i32,
                    // Negative height selects top-down scanline order matching tiny_skia::Pixmap.
                    biHeight: -(height as i32),
                    biPlanes: 1,
                    biBitCount: 32,
                    biCompression: BI_RGB,
                    biSizeImage: 0,
                    biXPelsPerMeter: 0,
                    biYPelsPerMeter: 0,
                    biClrUsed: 0,
                    biClrImportant: 0,
                };

                let mut bits: *mut core::ffi::c_void = ptr::null_mut();
                let bitmap = CreateDIBSection(
                    self.mem_dc,
                    &bmi,
                    DIB_RGB_COLORS,
                    &mut bits,
                    ptr::null_mut(),
                    0,
                );
                if bitmap.is_null() || bits.is_null() {
                    return Err("CreateDIBSection failed".to_string());
                }

                self.old_obj = SelectObject(self.mem_dc, bitmap as HGDIOBJ);
                self.bitmap = bitmap;
                self.bits = bits.cast::<u8>();
                self.width = width;
                self.height = height;
            }
            Ok(())
        }

        pub fn present(&mut self, pixmap: &Pixmap) -> Result<(), String> {
            let width = pixmap.width();
            let height = pixmap.height();
            if width == 0 || height == 0 {
                return Ok(());
            }

            self.ensure_dib(width, height)?;

            let byte_len = (width as usize) * (height as usize) * 4;
            let src = pixmap.data();
            let dst = unsafe { slice::from_raw_parts_mut(self.bits, byte_len) };

            // Convert premultiplied RGBA (tiny-skia) -> premultiplied BGRA (Win32 DIB).
            for (s, d) in src.chunks_exact(4).zip(dst.chunks_exact_mut(4)) {
                d[0] = s[2]; // B
                d[1] = s[1]; // G
                d[2] = s[0]; // R
                d[3] = s[3]; // A
            }

            let size = SIZE {
                cx: width as i32,
                cy: height as i32,
            };
            let src_pt = POINT { x: 0, y: 0 };
            let blend = BLENDFUNCTION {
                BlendOp: AC_SRC_OVER as u8,
                BlendFlags: 0,
                SourceConstantAlpha: 255,
                AlphaFormat: AC_SRC_ALPHA as u8,
            };

            let ok = unsafe {
                UpdateLayeredWindow(
                    self.hwnd,
                    ptr::null_mut(),
                    ptr::null(),
                    &size,
                    self.mem_dc,
                    &src_pt,
                    0,
                    &blend,
                    ULW_ALPHA,
                )
            };

            if ok == 0 {
                return Err(format!(
                    "UpdateLayeredWindow failed: {}",
                    std::io::Error::last_os_error()
                ));
            }
            Ok(())
        }
    }

    impl Drop for Presenter {
        fn drop(&mut self) {
            unsafe {
                if !self.bitmap.is_null() {
                    if !self.old_obj.is_null() {
                        SelectObject(self.mem_dc, self.old_obj);
                    }
                    DeleteObject(self.bitmap as HGDIOBJ);
                }
                if !self.mem_dc.is_null() {
                    DeleteDC(self.mem_dc);
                }
            }
        }
    }
}

#[cfg(not(target_os = "windows"))]
mod platform {
    use std::num::NonZeroU32;
    use std::sync::Arc;

    use softbuffer::{Context, Surface};
    use tiny_skia::Pixmap;
    use winit::window::Window;

    pub struct Presenter {
        _context: Context<Arc<Window>>,
        surface: Surface<Arc<Window>, Arc<Window>>,
    }

    impl Presenter {
        pub fn new(window: Arc<Window>) -> Result<Self, String> {
            let context =
                Context::new(window.clone()).map_err(|e| format!("softbuffer context: {e}"))?;
            let surface = Surface::new(&context, window)
                .map_err(|e| format!("softbuffer surface: {e}"))?;
            Ok(Self {
                _context: context,
                surface,
            })
        }

        pub fn present(&mut self, pixmap: &Pixmap) -> Result<(), String> {
            let (Some(w), Some(h)) = (
                NonZeroU32::new(pixmap.width()),
                NonZeroU32::new(pixmap.height()),
            ) else {
                return Ok(());
            };
            self.surface
                .resize(w, h)
                .map_err(|e| format!("softbuffer resize: {e}"))?;

            let mut buffer = self
                .surface
                .buffer_mut()
                .map_err(|e| format!("softbuffer buffer_mut: {e}"))?;
            for (src, dst) in pixmap.data().chunks_exact(4).zip(buffer.iter_mut()) {
                let r = src[0] as u32;
                let g = src[1] as u32;
                let b = src[2] as u32;
                let a = src[3] as u32;
                *dst = (a << 24) | (r << 16) | (g << 8) | b;
            }
            buffer
                .present()
                .map_err(|e| format!("softbuffer present: {e}"))?;
            Ok(())
        }
    }
}

/// Cross-platform pixel buffer presenter wrapping the OS-specific backend.
pub struct Presenter(platform::Presenter);

impl Presenter {
    pub fn new(window: Arc<Window>) -> Result<Self, String> {
        Ok(Self(platform::Presenter::new(window)?))
    }

    pub fn present(&mut self, pixmap: &Pixmap) -> Result<(), String> {
        self.0.present(pixmap)
    }
}
