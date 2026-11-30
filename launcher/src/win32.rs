use std::collections::HashSet;
use std::mem::{size_of, zeroed};
use std::os::windows::io::AsRawHandle;
use std::path::Path;
use std::process::Child;

use windows_sys::Win32::Foundation::{CloseHandle, GetLastError, HANDLE, HWND, LPARAM, RECT};
use windows_sys::Win32::Graphics::Dwm::{DwmGetWindowAttribute, DWMWA_CLOAKED};
use windows_sys::Win32::System::Diagnostics::ToolHelp::{
    CreateToolhelp32Snapshot, Process32FirstW, Process32NextW, PROCESSENTRY32W, TH32CS_SNAPPROCESS,
};
use windows_sys::Win32::System::JobObjects::{
    AssignProcessToJobObject, CreateJobObjectW, JobObjectBasicProcessIdList,
    JobObjectExtendedLimitInformation, QueryInformationJobObject, SetInformationJobObject,
    TerminateJobObject, JOBOBJECT_BASIC_PROCESS_ID_LIST, JOBOBJECT_EXTENDED_LIMIT_INFORMATION,
    JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE,
};
use windows_sys::Win32::System::ProcessStatus::{GetProcessMemoryInfo, PROCESS_MEMORY_COUNTERS};
use windows_sys::Win32::System::Threading::{
    OpenProcess, PROCESS_QUERY_LIMITED_INFORMATION, PROCESS_TERMINATE, PROCESS_VM_READ,
};
use windows_sys::Win32::UI::WindowsAndMessaging::{
    EnumWindows, GetWindowRect, GetWindowThreadProcessId, IsIconic, IsWindowVisible, SetWindowPos,
    ShowWindow, SystemParametersInfoW, HWND_TOP, SPI_GETWORKAREA, SWP_NOACTIVATE, SWP_NOSIZE,
    SW_RESTORE,
};

/// RAII wrapper around a Windows Job Object configured with `JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE`.
pub struct JobObject {
    handle: HANDLE,
}

unsafe impl Send for JobObject {}
unsafe impl Sync for JobObject {}

impl JobObject {
    pub fn new() -> Result<Self, String> {
        unsafe {
            let handle = CreateJobObjectW(std::ptr::null(), std::ptr::null());
            if handle.is_null() {
                return Err(format!("CreateJobObjectW failed (err={})", GetLastError()));
            }

            let mut info: JOBOBJECT_EXTENDED_LIMIT_INFORMATION = zeroed();
            info.BasicLimitInformation.LimitFlags = JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE;

            let ok = SetInformationJobObject(
                handle,
                JobObjectExtendedLimitInformation,
                &info as *const _ as *const _,
                size_of::<JOBOBJECT_EXTENDED_LIMIT_INFORMATION>() as u32,
            );
            if ok == 0 {
                let err = GetLastError();
                CloseHandle(handle);
                return Err(format!("SetInformationJobObject failed (err={err})"));
            }

            Ok(Self { handle })
        }
    }

    pub fn assign_child(&self, child: &Child) -> Result<(), String> {
        unsafe {
            let proc_handle = child.as_raw_handle() as HANDLE;
            let ok = AssignProcessToJobObject(self.handle, proc_handle);
            if ok == 0 {
                return Err(format!(
                    "AssignProcessToJobObject failed (err={})",
                    GetLastError()
                ));
            }
            Ok(())
        }
    }

    pub fn pids(&self) -> Vec<u32> {
        unsafe {
            let cap = 128usize;
            let header_size = size_of::<JOBOBJECT_BASIC_PROCESS_ID_LIST>();
            let total_bytes = header_size + cap * size_of::<usize>();
            let mut buf = vec![0u8; total_bytes];
            let mut ret_len = 0u32;

            let ok = QueryInformationJobObject(
                self.handle,
                JobObjectBasicProcessIdList,
                buf.as_mut_ptr() as *mut _,
                total_bytes as u32,
                &mut ret_len,
            );
            if ok == 0 {
                return Vec::new();
            }

            let list = &*(buf.as_ptr() as *const JOBOBJECT_BASIC_PROCESS_ID_LIST);
            let count = list.NumberOfProcessIdsInList as usize;
            let base_ptr = list.ProcessIdList.as_ptr();
            let mut out = Vec::with_capacity(count);
            for i in 0..count {
                out.push(*base_ptr.add(i) as u32);
            }
            out
        }
    }

    pub fn terminate(&self) {
        unsafe {
            TerminateJobObject(self.handle, 1);
        }
    }
}

impl Drop for JobObject {
    fn drop(&mut self) {
        unsafe {
            if !self.handle.is_null() {
                CloseHandle(self.handle);
                self.handle = std::ptr::null_mut();
            }
        }
    }
}

/// Collects all descendant PIDs of `root_pid` using a ToolHelp snapshot (fallback/supplement).
pub fn collect_process_tree_pids(root_pid: u32) -> HashSet<u32> {
    let mut result = HashSet::new();
    result.insert(root_pid);

    unsafe {
        let snap = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
        if snap == (-1isize as HANDLE) || snap.is_null() {
            return result;
        }

        let mut relations: Vec<(u32, u32)> = Vec::new();
        let mut entry: PROCESSENTRY32W = zeroed();
        entry.dwSize = size_of::<PROCESSENTRY32W>() as u32;

        if Process32FirstW(snap, &mut entry) != 0 {
            loop {
                relations.push((entry.th32ProcessID, entry.th32ParentProcessID));
                if Process32NextW(snap, &mut entry) == 0 {
                    break;
                }
            }
        }
        CloseHandle(snap);

        let mut added = true;
        while added {
            added = false;
            for &(pid, ppid) in &relations {
                if result.contains(&ppid) && result.insert(pid) {
                    added = true;
                }
            }
        }
    }

    result
}

/// Force-terminates every PID in `pids` as a fallback if Job Object assignment failed.
pub fn terminate_pids(pids: &HashSet<u32>) {
    unsafe {
        for &pid in pids {
            let h = OpenProcess(PROCESS_TERMINATE, 0, pid);
            if !h.is_null() {
                windows_sys::Win32::System::Threading::TerminateProcess(h, 1);
                CloseHandle(h);
            }
        }
    }
}

/// Returns total WorkingSetSize in bytes across all given PIDs.
pub fn sum_working_set_bytes(pids: &HashSet<u32>) -> u64 {
    let mut total = 0u64;
    unsafe {
        for &pid in pids {
            let h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION | PROCESS_VM_READ, 0, pid);
            if h.is_null() {
                continue;
            }
            let mut pmc: PROCESS_MEMORY_COUNTERS = zeroed();
            pmc.cb = size_of::<PROCESS_MEMORY_COUNTERS>() as u32;
            if GetProcessMemoryInfo(h, &mut pmc, pmc.cb) != 0 {
                total = total.saturating_add(pmc.WorkingSetSize as u64);
            }
            CloseHandle(h);
        }
    }
    total
}

struct EnumContext<'a> {
    pids: &'a HashSet<u32>,
    windows: Vec<isize>,
}

unsafe extern "system" fn enum_windows_proc(hwnd: HWND, lparam: LPARAM) -> i32 {
    let ctx = &mut *(lparam as *mut EnumContext<'_>);
    let mut pid: u32 = 0;
    GetWindowThreadProcessId(hwnd, &mut pid);
    if pid == 0 || !ctx.pids.contains(&pid) {
        return 1;
    }

    if IsWindowVisible(hwnd) == 0 {
        return 1;
    }

    let mut cloaked: u32 = 0;
    let hr = DwmGetWindowAttribute(
        hwnd,
        DWMWA_CLOAKED as u32,
        &mut cloaked as *mut u32 as *mut _,
        size_of::<u32>() as u32,
    );
    if hr == 0 && cloaked != 0 {
        return 1;
    }

    let mut rect: RECT = zeroed();
    if GetWindowRect(hwnd, &mut rect) == 0 {
        return 1;
    }
    let width = rect.right - rect.left;
    let height = rect.bottom - rect.top;
    // All 13 allgui popups are ~492x622; filter out 0x0 / tiny hidden helper windows.
    if width < 200 || height < 200 {
        return 1;
    }

    ctx.windows.push(hwnd as isize);
    1
}

/// Finds visible, non-cloaked top-level popup windows belonging to `pids`.
pub fn find_visible_windows(pids: &HashSet<u32>) -> Vec<isize> {
    if pids.is_empty() {
        return Vec::new();
    }
    let mut ctx = EnumContext {
        pids,
        windows: Vec::new(),
    };
    unsafe {
        EnumWindows(
            Some(enum_windows_proc),
            &mut ctx as *mut EnumContext<'_> as LPARAM,
        );
    }
    ctx.windows
}

/// Arranges `hwnds` in a non-overlapping grid (or tidy cascade if > screen capacity)
/// inside the primary monitor work area, preserving each window's native size.
pub fn tile_windows(hwnds: &[isize]) -> Result<usize, String> {
    if hwnds.is_empty() {
        return Ok(0);
    }

    let mut work: RECT = unsafe { zeroed() };
    let ok = unsafe { SystemParametersInfoW(SPI_GETWORKAREA, 0, &mut work as *mut _ as *mut _, 0) };
    if ok == 0 {
        return Err("Failed to query primary monitor work area".to_string());
    }

    let work_w = (work.right - work.left).max(520);
    let work_h = (work.bottom - work.top).max(640);

    // Measure window dimensions (fall back to standard 492x622 popup size).
    let mut sizes: Vec<(isize, i32, i32)> = Vec::with_capacity(hwnds.len());
    for &raw_hwnd in hwnds {
        let hwnd = raw_hwnd as HWND;
        let mut rect: RECT = unsafe { zeroed() };
        let (w, h) = if unsafe { GetWindowRect(hwnd, &mut rect) } != 0 {
            ((rect.right - rect.left).max(100), (rect.bottom - rect.top).max(100))
        } else {
            (492, 622)
        };
        sizes.push((raw_hwnd, w, h));
    }

    let cell_w = sizes.iter().map(|&(_, w, _)| w).max().unwrap_or(492);
    let cell_h = sizes.iter().map(|&(_, _, h)| h).max().unwrap_or(622);
    let gap = 12i32;

    let n = sizes.len();
    let max_cols_fit = ((work_w + gap) / (cell_w + gap)).max(1) as usize;
    let cols = n.min(max_cols_fit).max(1);
    let rows = (n + cols - 1) / cols;

    let total_grid_w = (cols as i32) * cell_w + ((cols as i32 - 1) * gap).max(0);
    let start_x = work.left + ((work_w - total_grid_w).max(0) / 2);

    let step_x = if cols <= 1 {
        0
    } else if total_grid_w <= work_w {
        cell_w + gap
    } else {
        ((work_w - cell_w).max(0)) / (cols as i32 - 1)
    };

    let total_grid_h = (rows as i32) * cell_h + ((rows as i32 - 1) * gap).max(0);
    let start_y = if total_grid_h <= work_h {
        work.top + ((work_h - total_grid_h) / 2)
    } else {
        work.top + 8
    };
    let step_y = if rows <= 1 {
        0
    } else if total_grid_h <= work_h {
        cell_h + gap
    } else {
        ((work_h - cell_h - 16).max(24)) / (rows as i32 - 1)
    };

    let mut moved = 0usize;
    for (idx, (raw_hwnd, w, h)) in sizes.into_iter().enumerate() {
        let col = (idx % cols) as i32;
        let row = (idx / cols) as i32;
        let x = (start_x + col * step_x).clamp(work.left, (work.right - w).max(work.left));
        let y = (start_y + row * step_y).clamp(work.top, (work.bottom - h).max(work.top));

        let hwnd = raw_hwnd as HWND;
        unsafe {
            if IsIconic(hwnd) != 0 {
                ShowWindow(hwnd, SW_RESTORE);
            }
            if SetWindowPos(hwnd, HWND_TOP, x, y, 0, 0, SWP_NOSIZE | SWP_NOACTIVATE) != 0 {
                moved += 1;
            }
        }
    }

    Ok(moved)
}

pub fn open_folder(path: &Path) -> Result<(), String> {
    std::process::Command::new("explorer.exe")
        .arg(path)
        .spawn()
        .map(|_| ())
        .map_err(|e| format!("Failed to open Explorer: {e}"))
}

#[repr(C)]
struct GdiplusStartupInput {
    gdiplus_version: u32,
    debug_event_callback: usize,
    suppress_background_thread: i32,
    suppress_external_codecs: i32,
}

#[repr(C)]
struct GpRect {
    x: i32,
    y: i32,
    width: i32,
    height: i32,
}

#[repr(C)]
struct GpBitmapData {
    width: u32,
    height: u32,
    stride: i32,
    pixel_format: i32,
    scan0: *const u8,
    reserved: usize,
}

#[link(name = "gdiplus")]
extern "system" {
    fn GdiplusStartup(
        token: *mut usize,
        input: *const GdiplusStartupInput,
        output: *mut core::ffi::c_void,
    ) -> i32;
    fn GdiplusShutdown(token: usize);
    fn GdipCreateBitmapFromFile(
        filename: *const u16,
        bitmap: *mut *mut core::ffi::c_void,
    ) -> i32;
    fn GdipGetImageWidth(image: *mut core::ffi::c_void, width: *mut u32) -> i32;
    fn GdipGetImageHeight(image: *mut core::ffi::c_void, height: *mut u32) -> i32;
    fn GdipBitmapLockBits(
        bitmap: *mut core::ffi::c_void,
        rect: *const GpRect,
        flags: u32,
        format: i32,
        locked_bitmap_data: *mut GpBitmapData,
    ) -> i32;
    fn GdipBitmapUnlockBits(
        bitmap: *mut core::ffi::c_void,
        locked_bitmap_data: *mut GpBitmapData,
    ) -> i32;
    fn GdipDisposeImage(image: *mut core::ffi::c_void) -> i32;
}

/// Decodes a PNG (or other GDI+-supported image) from disk into unmultiplied RGBA bytes.
pub fn load_png_rgba(path: &Path) -> Option<(u32, u32, Vec<u8>)> {
    use std::os::windows::ffi::OsStrExt;

    if !path.is_file() {
        return None;
    }

    let wide: Vec<u16> = path
        .as_os_str()
        .encode_wide()
        .chain(std::iter::once(0))
        .collect();

    unsafe {
        let mut token: usize = 0;
        let input = GdiplusStartupInput {
            gdiplus_version: 1,
            debug_event_callback: 0,
            suppress_background_thread: 0,
            suppress_external_codecs: 0,
        };
        if GdiplusStartup(&mut token, &input, std::ptr::null_mut()) != 0 {
            return None;
        }

        let mut result = None;
        let mut bitmap: *mut core::ffi::c_void = std::ptr::null_mut();
        if GdipCreateBitmapFromFile(wide.as_ptr(), &mut bitmap) == 0 && !bitmap.is_null() {
            let mut w: u32 = 0;
            let mut h: u32 = 0;
            if GdipGetImageWidth(bitmap, &mut w) == 0
                && GdipGetImageHeight(bitmap, &mut h) == 0
                && w > 0
                && h > 0
            {
                let rect = GpRect {
                    x: 0,
                    y: 0,
                    width: w as i32,
                    height: h as i32,
                };
                let mut data = GpBitmapData {
                    width: 0,
                    height: 0,
                    stride: 0,
                    pixel_format: 0,
                    scan0: std::ptr::null(),
                    reserved: 0,
                };
                const IMAGE_LOCK_MODE_READ: u32 = 1;
                const PIXEL_FORMAT_32BPP_ARGB: i32 = 0x0026_200A;
                if GdipBitmapLockBits(
                    bitmap,
                    &rect,
                    IMAGE_LOCK_MODE_READ,
                    PIXEL_FORMAT_32BPP_ARGB,
                    &mut data,
                ) == 0
                {
                    let mut rgba = Vec::with_capacity((w * h * 4) as usize);
                    for y in 0..h {
                        let row = data.scan0.offset((y as isize) * (data.stride as isize));
                        let slice = std::slice::from_raw_parts(row, (w * 4) as usize);
                        for px in slice.chunks_exact(4) {
                            rgba.extend_from_slice(&[px[2], px[1], px[0], px[3]]);
                        }
                    }
                    GdipBitmapUnlockBits(bitmap, &mut data);
                    result = Some((w, h, rgba));
                }
            }
            GdipDisposeImage(bitmap);
        }

        GdiplusShutdown(token);
        result
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn load_png_rgba_decodes_logo_file() {
        let logo_path = Path::new("assets/logo/cgui.png");
        let (w, h, rgba) = load_png_rgba(logo_path).expect("cgui.png should decode");
        assert_eq!((w, h), (128, 128));
        assert_eq!(rgba.len(), 128 * 128 * 4);
        assert!(rgba.chunks_exact(4).any(|px| px[3] > 0));
    }
}
