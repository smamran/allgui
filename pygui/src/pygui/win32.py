"""Strict ctypes bindings for Win32 layered windows, DIB sections, and GDI+."""

from __future__ import annotations

import ctypes
import math
from ctypes import wintypes
from dataclasses import dataclass
from typing import Sequence

# ---------------------------------------------------------------------------
# Basic Win32 scalar aliases (64-bit safe)
# ---------------------------------------------------------------------------
LRESULT = ctypes.c_ssize_t
WPARAM = ctypes.c_size_t
LPARAM = ctypes.c_ssize_t
ULONG_PTR = ctypes.c_size_t
REAL = ctypes.c_float
ARGB = ctypes.c_uint32
GpStatus = ctypes.c_int

WNDPROC = ctypes.WINFUNCTYPE(LRESULT, wintypes.HWND, wintypes.UINT, WPARAM, LPARAM)

# ---------------------------------------------------------------------------
# Win32 constants
# ---------------------------------------------------------------------------
WS_POPUP = 0x80000000
WS_EX_TOPMOST = 0x00000008
WS_EX_APPWINDOW = 0x00040000
WS_EX_LAYERED = 0x00080000

CS_HREDRAW = 0x0002
CS_VREDRAW = 0x0001

SW_SHOWNORMAL = 1
SWP_NOSIZE = 0x0001
SWP_NOMOVE = 0x0002
SWP_NOZORDER = 0x0004
SWP_NOACTIVATE = 0x0010

ULW_ALPHA = 0x00000002
AC_SRC_OVER = 0x00
AC_SRC_ALPHA = 0x01
BI_RGB = 0
DIB_RGB_COLORS = 0

SM_CXSCREEN = 0
SM_CYSCREEN = 1

WM_DESTROY = 0x0002
WM_SETICON = 0x0080
WM_NCDESTROY = 0x0082
WM_ERASEBKGND = 0x0014
WM_SETCURSOR = 0x0020
WM_KEYDOWN = 0x0100
WM_SYSKEYDOWN = 0x0104
WM_TIMER = 0x0113
WM_MOUSEMOVE = 0x0200
WM_LBUTTONDOWN = 0x0201
WM_LBUTTONUP = 0x0202
WM_CAPTURECHANGED = 0x0215
WM_MOUSELEAVE = 0x02A3
WM_DPICHANGED = 0x02E0

MONITOR_DEFAULTTOPRIMARY = 0x00000001
MONITOR_DEFAULTTONEAREST = 0x00000002
LOGPIXELSX = 88

ICON_SMALL = 0
ICON_BIG = 1

VK_ESCAPE = 0x1B
VK_SPACE = 0x20
VK_HOME = 0x24
VK_LEFT = 0x25
VK_UP = 0x26
VK_RIGHT = 0x27
VK_DOWN = 0x28
TME_LEAVE = 0x00000002
HTCLIENT = 1
PM_NOREMOVE = 0x0000
PM_REMOVE = 0x0001

IDC_ARROW = 32512
IDC_HAND = 32649

DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 = ctypes.c_void_p(-4 & ((1 << (ctypes.sizeof(ctypes.c_void_p) * 8)) - 1))

# ---------------------------------------------------------------------------
# GDI+ constants
# ---------------------------------------------------------------------------
PixelFormat32bppARGB = 0x0026200A
PixelFormat32bppPARGB = 0x000E200B

SmoothingModeAntiAlias = 4
PixelOffsetModeHighQuality = 2
CompositingQualityDefault = 0
CompositingQualityHighQuality = 2
InterpolationModeBilinear = 3
InterpolationModeHighQualityBicubic = 7
TextRenderingHintAntiAliasGridFit = 3
TextRenderingHintAntiAlias = 4

UnitPixel = 2
FillModeWinding = 1
WrapModeTile = 0
WrapModeTileFlipX = 1
WrapModeTileFlipY = 2
WrapModeTileFlipXY = 3
WrapModeClamp = 4

LineCapRound = 2
LineJoinRound = 2
DashCapRound = 2
CombineModeReplace = 0

StringAlignmentNear = 0
StringAlignmentCenter = 1
StringAlignmentFar = 2
StringFormatFlagsNoWrap = 0x00001000
FontStyleRegular = 0
FontStyleBold = 1

ColorAdjustTypeDefault = 0
ColorMatrixFlagsDefault = 0
MatrixOrderPrepend = 0
MatrixOrderAppend = 1
FlushIntentionSync = 1


# ---------------------------------------------------------------------------
# Structures
# ---------------------------------------------------------------------------
class WNDCLASSEXW(ctypes.Structure):
    _fields_ = [
        ("cbSize", wintypes.UINT),
        ("style", wintypes.UINT),
        ("lpfnWndProc", WNDPROC),
        ("cbClsExtra", ctypes.c_int),
        ("cbWndExtra", ctypes.c_int),
        ("hInstance", wintypes.HINSTANCE),
        ("hIcon", wintypes.HICON),
        ("hCursor", wintypes.HICON),
        ("hbrBackground", wintypes.HBRUSH),
        ("lpszMenuName", wintypes.LPCWSTR),
        ("lpszClassName", wintypes.LPCWSTR),
        ("hIconSm", wintypes.HICON),
    ]


class BLENDFUNCTION(ctypes.Structure):
    _fields_ = [
        ("BlendOp", ctypes.c_ubyte),
        ("BlendFlags", ctypes.c_ubyte),
        ("SourceConstantAlpha", ctypes.c_ubyte),
        ("AlphaFormat", ctypes.c_ubyte),
    ]


class BITMAPINFOHEADER(ctypes.Structure):
    _fields_ = [
        ("biSize", wintypes.DWORD),
        ("biWidth", wintypes.LONG),
        ("biHeight", wintypes.LONG),
        ("biPlanes", wintypes.WORD),
        ("biBitCount", wintypes.WORD),
        ("biCompression", wintypes.DWORD),
        ("biSizeImage", wintypes.DWORD),
        ("biXPelsPerMeter", wintypes.LONG),
        ("biYPelsPerMeter", wintypes.LONG),
        ("biClrUsed", wintypes.DWORD),
        ("biClrImportant", wintypes.DWORD),
    ]


class BITMAPINFO(ctypes.Structure):
    _fields_ = [
        ("bmiHeader", BITMAPINFOHEADER),
        ("bmiColors", wintypes.DWORD * 3),
    ]


class TRACKMOUSEEVENT(ctypes.Structure):
    _fields_ = [
        ("cbSize", wintypes.DWORD),
        ("dwFlags", wintypes.DWORD),
        ("hwndTrack", wintypes.HWND),
        ("dwHoverTime", wintypes.DWORD),
    ]


class MONITORINFO(ctypes.Structure):
    _fields_ = [
        ("cbSize", wintypes.DWORD),
        ("rcMonitor", wintypes.RECT),
        ("rcWork", wintypes.RECT),
        ("dwFlags", wintypes.DWORD),
    ]


class GdiplusStartupInput(ctypes.Structure):
    _fields_ = [
        ("GdiplusVersion", wintypes.UINT),
        ("DebugEventCallback", ctypes.c_void_p),
        ("SuppressBackgroundThread", wintypes.BOOL),
        ("SuppressExternalCodecs", wintypes.BOOL),
    ]


class GpRectF(ctypes.Structure):
    _fields_ = [
        ("X", REAL),
        ("Y", REAL),
        ("Width", REAL),
        ("Height", REAL),
    ]


class GpPointF(ctypes.Structure):
    _fields_ = [
        ("X", REAL),
        ("Y", REAL),
    ]


class ColorMatrix(ctypes.Structure):
    _fields_ = [("m", (REAL * 5) * 5)]


class GUID(ctypes.Structure):
    _fields_ = [
        ("Data1", ctypes.c_uint32),
        ("Data2", ctypes.c_uint16),
        ("Data3", ctypes.c_uint16),
        ("Data4", ctypes.c_ubyte * 8),
    ]


PNG_ENCODER_CLSID = GUID(
    0x557CF406,
    0x1A04,
    0x11D3,
    (ctypes.c_ubyte * 8)(0x9A, 0x73, 0x00, 0x00, 0xF8, 0x1E, 0xF3, 0x2E),
)


# ---------------------------------------------------------------------------
# DLL bindings
# ---------------------------------------------------------------------------
kernel32 = ctypes.WinDLL("kernel32", use_last_error=True)
user32 = ctypes.WinDLL("user32", use_last_error=True)
gdi32 = ctypes.WinDLL("gdi32", use_last_error=True)
msimg32 = ctypes.WinDLL("msimg32", use_last_error=True)
gdiplus = ctypes.WinDLL("gdiplus", use_last_error=True)
shlwapi = ctypes.WinDLL("shlwapi", use_last_error=True)
winmm = ctypes.WinDLL("winmm", use_last_error=True)

winmm.timeBeginPeriod.argtypes = [wintypes.UINT]
winmm.timeBeginPeriod.restype = wintypes.UINT

winmm.timeEndPeriod.argtypes = [wintypes.UINT]
winmm.timeEndPeriod.restype = wintypes.UINT

shlwapi.SHCreateMemStream.argtypes = [ctypes.c_void_p, wintypes.UINT]
shlwapi.SHCreateMemStream.restype = ctypes.c_void_p

# kernel32
kernel32.GetModuleHandleW.argtypes = [wintypes.LPCWSTR]
kernel32.GetModuleHandleW.restype = wintypes.HMODULE

# user32
user32.RegisterClassExW.argtypes = [ctypes.POINTER(WNDCLASSEXW)]
user32.RegisterClassExW.restype = wintypes.ATOM

user32.UnregisterClassW.argtypes = [wintypes.LPCWSTR, wintypes.HINSTANCE]
user32.UnregisterClassW.restype = wintypes.BOOL

user32.CreateWindowExW.argtypes = [
    wintypes.DWORD,
    wintypes.LPCWSTR,
    wintypes.LPCWSTR,
    wintypes.DWORD,
    ctypes.c_int,
    ctypes.c_int,
    ctypes.c_int,
    ctypes.c_int,
    wintypes.HWND,
    wintypes.HMENU,
    wintypes.HINSTANCE,
    wintypes.LPVOID,
]
user32.CreateWindowExW.restype = wintypes.HWND

user32.DestroyWindow.argtypes = [wintypes.HWND]
user32.DestroyWindow.restype = wintypes.BOOL

user32.ShowWindow.argtypes = [wintypes.HWND, ctypes.c_int]
user32.ShowWindow.restype = wintypes.BOOL

user32.SetForegroundWindow.argtypes = [wintypes.HWND]
user32.SetForegroundWindow.restype = wintypes.BOOL

user32.SetFocus.argtypes = [wintypes.HWND]
user32.SetFocus.restype = wintypes.HWND

user32.DefWindowProcW.argtypes = [wintypes.HWND, wintypes.UINT, WPARAM, LPARAM]
user32.DefWindowProcW.restype = LRESULT

user32.GetMessageW.argtypes = [ctypes.POINTER(wintypes.MSG), wintypes.HWND, wintypes.UINT, wintypes.UINT]
user32.GetMessageW.restype = wintypes.BOOL

user32.PeekMessageW.argtypes = [
    ctypes.POINTER(wintypes.MSG),
    wintypes.HWND,
    wintypes.UINT,
    wintypes.UINT,
    wintypes.UINT,
]
user32.PeekMessageW.restype = wintypes.BOOL

user32.TranslateMessage.argtypes = [ctypes.POINTER(wintypes.MSG)]
user32.TranslateMessage.restype = wintypes.BOOL

user32.DispatchMessageW.argtypes = [ctypes.POINTER(wintypes.MSG)]
user32.DispatchMessageW.restype = LRESULT

user32.PostQuitMessage.argtypes = [ctypes.c_int]
user32.PostQuitMessage.restype = None

user32.SendMessageW.argtypes = [wintypes.HWND, wintypes.UINT, WPARAM, LPARAM]
user32.SendMessageW.restype = LRESULT

user32.GetSystemMetrics.argtypes = [ctypes.c_int]
user32.GetSystemMetrics.restype = ctypes.c_int

user32.GetWindowRect.argtypes = [wintypes.HWND, ctypes.POINTER(wintypes.RECT)]
user32.GetWindowRect.restype = wintypes.BOOL

user32.SetWindowPos.argtypes = [
    wintypes.HWND,
    wintypes.HWND,
    ctypes.c_int,
    ctypes.c_int,
    ctypes.c_int,
    ctypes.c_int,
    wintypes.UINT,
]
user32.SetWindowPos.restype = wintypes.BOOL

user32.UpdateLayeredWindow.argtypes = [
    wintypes.HWND,
    wintypes.HDC,
    ctypes.POINTER(wintypes.POINT),
    ctypes.POINTER(wintypes.SIZE),
    wintypes.HDC,
    ctypes.POINTER(wintypes.POINT),
    wintypes.COLORREF,
    ctypes.POINTER(BLENDFUNCTION),
    wintypes.DWORD,
]
user32.UpdateLayeredWindow.restype = wintypes.BOOL

user32.SetCapture.argtypes = [wintypes.HWND]
user32.SetCapture.restype = wintypes.HWND

user32.ReleaseCapture.argtypes = []
user32.ReleaseCapture.restype = wintypes.BOOL

user32.GetCursorPos.argtypes = [ctypes.POINTER(wintypes.POINT)]
user32.GetCursorPos.restype = wintypes.BOOL

user32.TrackMouseEvent.argtypes = [ctypes.POINTER(TRACKMOUSEEVENT)]
user32.TrackMouseEvent.restype = wintypes.BOOL

user32.LoadCursorW.argtypes = [wintypes.HINSTANCE, ctypes.c_void_p]
user32.LoadCursorW.restype = wintypes.HICON

user32.SetCursor.argtypes = [wintypes.HICON]
user32.SetCursor.restype = wintypes.HICON

user32.DestroyIcon.argtypes = [wintypes.HICON]
user32.DestroyIcon.restype = wintypes.BOOL

user32.SetTimer.argtypes = [wintypes.HWND, ULONG_PTR, wintypes.UINT, ctypes.c_void_p]
user32.SetTimer.restype = ULONG_PTR

user32.KillTimer.argtypes = [wintypes.HWND, ULONG_PTR]
user32.KillTimer.restype = wintypes.BOOL

user32.GetDC.argtypes = [wintypes.HWND]
user32.GetDC.restype = wintypes.HDC

user32.ReleaseDC.argtypes = [wintypes.HWND, wintypes.HDC]
user32.ReleaseDC.restype = ctypes.c_int

if hasattr(user32, "SetProcessDpiAwarenessContext"):
    user32.SetProcessDpiAwarenessContext.argtypes = [ctypes.c_void_p]
    user32.SetProcessDpiAwarenessContext.restype = wintypes.BOOL

if hasattr(user32, "SetProcessDPIAware"):
    user32.SetProcessDPIAware.argtypes = []
    user32.SetProcessDPIAware.restype = wintypes.BOOL

if hasattr(user32, "GetDpiForSystem"):
    user32.GetDpiForSystem.argtypes = []
    user32.GetDpiForSystem.restype = wintypes.UINT

if hasattr(user32, "GetDpiForWindow"):
    user32.GetDpiForWindow.argtypes = [wintypes.HWND]
    user32.GetDpiForWindow.restype = wintypes.UINT

user32.MonitorFromWindow.argtypes = [wintypes.HWND, wintypes.DWORD]
user32.MonitorFromWindow.restype = wintypes.HMONITOR

user32.MonitorFromPoint.argtypes = [wintypes.POINT, wintypes.DWORD]
user32.MonitorFromPoint.restype = wintypes.HMONITOR

user32.GetMonitorInfoW.argtypes = [wintypes.HMONITOR, ctypes.POINTER(MONITORINFO)]
user32.GetMonitorInfoW.restype = wintypes.BOOL

# gdi32
gdi32.GetDeviceCaps.argtypes = [wintypes.HDC, ctypes.c_int]
gdi32.GetDeviceCaps.restype = ctypes.c_int
gdi32.CreateCompatibleDC.argtypes = [wintypes.HDC]
gdi32.CreateCompatibleDC.restype = wintypes.HDC

gdi32.DeleteDC.argtypes = [wintypes.HDC]
gdi32.DeleteDC.restype = wintypes.BOOL

gdi32.SelectObject.argtypes = [wintypes.HDC, wintypes.HGDIOBJ]
gdi32.SelectObject.restype = wintypes.HGDIOBJ

gdi32.DeleteObject.argtypes = [wintypes.HGDIOBJ]
gdi32.DeleteObject.restype = wintypes.BOOL

gdi32.CreateDIBSection.argtypes = [
    wintypes.HDC,
    ctypes.POINTER(BITMAPINFO),
    wintypes.UINT,
    ctypes.POINTER(ctypes.c_void_p),
    wintypes.HANDLE,
    wintypes.DWORD,
]
gdi32.CreateDIBSection.restype = wintypes.HBITMAP

# msimg32
msimg32.AlphaBlend.argtypes = [
    wintypes.HDC,
    ctypes.c_int,
    ctypes.c_int,
    ctypes.c_int,
    ctypes.c_int,
    wintypes.HDC,
    ctypes.c_int,
    ctypes.c_int,
    ctypes.c_int,
    ctypes.c_int,
    BLENDFUNCTION,
]
msimg32.AlphaBlend.restype = wintypes.BOOL

# gdiplus
gdiplus.GdiplusStartup.argtypes = [
    ctypes.POINTER(ULONG_PTR),
    ctypes.POINTER(GdiplusStartupInput),
    ctypes.c_void_p,
]
gdiplus.GdiplusStartup.restype = GpStatus

gdiplus.GdiplusShutdown.argtypes = [ULONG_PTR]
gdiplus.GdiplusShutdown.restype = None

gdiplus.GdipCreateBitmapFromScan0.argtypes = [
    ctypes.c_int,
    ctypes.c_int,
    ctypes.c_int,
    ctypes.c_int,
    ctypes.c_void_p,
    ctypes.POINTER(ctypes.c_void_p),
]
gdiplus.GdipCreateBitmapFromScan0.restype = GpStatus

gdiplus.GdipCreateBitmapFromStream.argtypes = [ctypes.c_void_p, ctypes.POINTER(ctypes.c_void_p)]
gdiplus.GdipCreateBitmapFromStream.restype = GpStatus

gdiplus.GdipGetImageWidth.argtypes = [ctypes.c_void_p, ctypes.POINTER(wintypes.UINT)]
gdiplus.GdipGetImageWidth.restype = GpStatus

gdiplus.GdipGetImageHeight.argtypes = [ctypes.c_void_p, ctypes.POINTER(wintypes.UINT)]
gdiplus.GdipGetImageHeight.restype = GpStatus

gdiplus.GdipCreateImageAttributes.argtypes = [ctypes.POINTER(ctypes.c_void_p)]
gdiplus.GdipCreateImageAttributes.restype = GpStatus

gdiplus.GdipDisposeImageAttributes.argtypes = [ctypes.c_void_p]
gdiplus.GdipDisposeImageAttributes.restype = GpStatus

gdiplus.GdipSetImageAttributesColorMatrix.argtypes = [
    ctypes.c_void_p,
    ctypes.c_int,
    wintypes.BOOL,
    ctypes.POINTER(ColorMatrix),
    ctypes.c_void_p,
    ctypes.c_int,
]
gdiplus.GdipSetImageAttributesColorMatrix.restype = GpStatus

gdiplus.GdipDrawImageRectRect.argtypes = [
    ctypes.c_void_p,
    ctypes.c_void_p,
    REAL,
    REAL,
    REAL,
    REAL,
    REAL,
    REAL,
    REAL,
    REAL,
    ctypes.c_int,
    ctypes.c_void_p,
    ctypes.c_void_p,
    ctypes.c_void_p,
]
gdiplus.GdipDrawImageRectRect.restype = GpStatus

gdiplus.GdipDisposeImage.argtypes = [ctypes.c_void_p]
gdiplus.GdipDisposeImage.restype = GpStatus

gdiplus.GdipSaveImageToFile.argtypes = [
    ctypes.c_void_p,
    wintypes.LPCWSTR,
    ctypes.POINTER(GUID),
    ctypes.c_void_p,
]
gdiplus.GdipSaveImageToFile.restype = GpStatus

gdiplus.GdipCreateHICONFromBitmap.argtypes = [ctypes.c_void_p, ctypes.POINTER(wintypes.HICON)]
gdiplus.GdipCreateHICONFromBitmap.restype = GpStatus

gdiplus.GdipGetImageGraphicsContext.argtypes = [ctypes.c_void_p, ctypes.POINTER(ctypes.c_void_p)]
gdiplus.GdipGetImageGraphicsContext.restype = GpStatus

gdiplus.GdipDeleteGraphics.argtypes = [ctypes.c_void_p]
gdiplus.GdipDeleteGraphics.restype = GpStatus

gdiplus.GdipGraphicsClear.argtypes = [ctypes.c_void_p, ARGB]
gdiplus.GdipGraphicsClear.restype = GpStatus

gdiplus.GdipSetSmoothingMode.argtypes = [ctypes.c_void_p, ctypes.c_int]
gdiplus.GdipSetSmoothingMode.restype = GpStatus

gdiplus.GdipSetPixelOffsetMode.argtypes = [ctypes.c_void_p, ctypes.c_int]
gdiplus.GdipSetPixelOffsetMode.restype = GpStatus

gdiplus.GdipSetCompositingQuality.argtypes = [ctypes.c_void_p, ctypes.c_int]
gdiplus.GdipSetCompositingQuality.restype = GpStatus

gdiplus.GdipSetTextRenderingHint.argtypes = [ctypes.c_void_p, ctypes.c_int]
gdiplus.GdipSetTextRenderingHint.restype = GpStatus

gdiplus.GdipSetInterpolationMode.argtypes = [ctypes.c_void_p, ctypes.c_int]
gdiplus.GdipSetInterpolationMode.restype = GpStatus

gdiplus.GdipSetClipPath.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_int]
gdiplus.GdipSetClipPath.restype = GpStatus

gdiplus.GdipResetClip.argtypes = [ctypes.c_void_p]
gdiplus.GdipResetClip.restype = GpStatus

gdiplus.GdipScaleWorldTransform.argtypes = [ctypes.c_void_p, REAL, REAL, ctypes.c_int]
gdiplus.GdipScaleWorldTransform.restype = GpStatus

gdiplus.GdipRotateWorldTransform.argtypes = [ctypes.c_void_p, REAL, ctypes.c_int]
gdiplus.GdipRotateWorldTransform.restype = GpStatus

gdiplus.GdipTranslateWorldTransform.argtypes = [ctypes.c_void_p, REAL, REAL, ctypes.c_int]
gdiplus.GdipTranslateWorldTransform.restype = GpStatus

gdiplus.GdipResetWorldTransform.argtypes = [ctypes.c_void_p]
gdiplus.GdipResetWorldTransform.restype = GpStatus

gdiplus.GdipFlush.argtypes = [ctypes.c_void_p, ctypes.c_int]
gdiplus.GdipFlush.restype = GpStatus

# Paths
gdiplus.GdipCreatePath.argtypes = [ctypes.c_int, ctypes.POINTER(ctypes.c_void_p)]
gdiplus.GdipCreatePath.restype = GpStatus

gdiplus.GdipDeletePath.argtypes = [ctypes.c_void_p]
gdiplus.GdipDeletePath.restype = GpStatus

gdiplus.GdipStartPathFigure.argtypes = [ctypes.c_void_p]
gdiplus.GdipStartPathFigure.restype = GpStatus

gdiplus.GdipClosePathFigure.argtypes = [ctypes.c_void_p]
gdiplus.GdipClosePathFigure.restype = GpStatus

gdiplus.GdipAddPathLine.argtypes = [ctypes.c_void_p, REAL, REAL, REAL, REAL]
gdiplus.GdipAddPathLine.restype = GpStatus

gdiplus.GdipAddPathArc.argtypes = [ctypes.c_void_p, REAL, REAL, REAL, REAL, REAL, REAL]
gdiplus.GdipAddPathArc.restype = GpStatus

gdiplus.GdipAddPathEllipse.argtypes = [ctypes.c_void_p, REAL, REAL, REAL, REAL]
gdiplus.GdipAddPathEllipse.restype = GpStatus

gdiplus.GdipAddPathRectangle.argtypes = [ctypes.c_void_p, REAL, REAL, REAL, REAL]
gdiplus.GdipAddPathRectangle.restype = GpStatus

gdiplus.GdipAddPathPolygon.argtypes = [ctypes.c_void_p, ctypes.POINTER(GpPointF), ctypes.c_int]
gdiplus.GdipAddPathPolygon.restype = GpStatus

# Brushes
gdiplus.GdipCreateSolidFill.argtypes = [ARGB, ctypes.POINTER(ctypes.c_void_p)]
gdiplus.GdipCreateSolidFill.restype = GpStatus

gdiplus.GdipCreateLineBrush.argtypes = [
    ctypes.POINTER(GpPointF),
    ctypes.POINTER(GpPointF),
    ARGB,
    ARGB,
    ctypes.c_int,
    ctypes.POINTER(ctypes.c_void_p),
]
gdiplus.GdipCreateLineBrush.restype = GpStatus

gdiplus.GdipSetLinePresetBlend.argtypes = [
    ctypes.c_void_p,
    ctypes.POINTER(ARGB),
    ctypes.POINTER(REAL),
    ctypes.c_int,
]
gdiplus.GdipSetLinePresetBlend.restype = GpStatus

gdiplus.GdipCreatePathGradientFromPath.argtypes = [ctypes.c_void_p, ctypes.POINTER(ctypes.c_void_p)]
gdiplus.GdipCreatePathGradientFromPath.restype = GpStatus

gdiplus.GdipSetPathGradientCenterPoint.argtypes = [ctypes.c_void_p, ctypes.POINTER(GpPointF)]
gdiplus.GdipSetPathGradientCenterPoint.restype = GpStatus

gdiplus.GdipSetPathGradientPresetBlend.argtypes = [
    ctypes.c_void_p,
    ctypes.POINTER(ARGB),
    ctypes.POINTER(REAL),
    ctypes.c_int,
]
gdiplus.GdipSetPathGradientPresetBlend.restype = GpStatus

gdiplus.GdipSetPathGradientWrapMode.argtypes = [ctypes.c_void_p, ctypes.c_int]
gdiplus.GdipSetPathGradientWrapMode.restype = GpStatus

gdiplus.GdipDeleteBrush.argtypes = [ctypes.c_void_p]
gdiplus.GdipDeleteBrush.restype = GpStatus

# Pens & Drawing
gdiplus.GdipCreatePen1.argtypes = [ARGB, REAL, ctypes.c_int, ctypes.POINTER(ctypes.c_void_p)]
gdiplus.GdipCreatePen1.restype = GpStatus

gdiplus.GdipCreatePen2.argtypes = [ctypes.c_void_p, REAL, ctypes.c_int, ctypes.POINTER(ctypes.c_void_p)]
gdiplus.GdipCreatePen2.restype = GpStatus

gdiplus.GdipSetPenLineCap197819.argtypes = [ctypes.c_void_p, ctypes.c_int, ctypes.c_int, ctypes.c_int]
gdiplus.GdipSetPenLineCap197819.restype = GpStatus

gdiplus.GdipSetPenLineJoin.argtypes = [ctypes.c_void_p, ctypes.c_int]
gdiplus.GdipSetPenLineJoin.restype = GpStatus

gdiplus.GdipDeletePen.argtypes = [ctypes.c_void_p]
gdiplus.GdipDeletePen.restype = GpStatus

gdiplus.GdipFillPath.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_void_p]
gdiplus.GdipFillPath.restype = GpStatus

gdiplus.GdipDrawPath.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_void_p]
gdiplus.GdipDrawPath.restype = GpStatus

gdiplus.GdipFillEllipse.argtypes = [ctypes.c_void_p, ctypes.c_void_p, REAL, REAL, REAL, REAL]
gdiplus.GdipFillEllipse.restype = GpStatus

gdiplus.GdipDrawEllipse.argtypes = [ctypes.c_void_p, ctypes.c_void_p, REAL, REAL, REAL, REAL]
gdiplus.GdipDrawEllipse.restype = GpStatus

gdiplus.GdipDrawLine.argtypes = [ctypes.c_void_p, ctypes.c_void_p, REAL, REAL, REAL, REAL]
gdiplus.GdipDrawLine.restype = GpStatus

# Text
gdiplus.GdipCreateFontFamilyFromName.argtypes = [
    wintypes.LPCWSTR,
    ctypes.c_void_p,
    ctypes.POINTER(ctypes.c_void_p),
]
gdiplus.GdipCreateFontFamilyFromName.restype = GpStatus

gdiplus.GdipDeleteFontFamily.argtypes = [ctypes.c_void_p]
gdiplus.GdipDeleteFontFamily.restype = GpStatus

gdiplus.GdipCreateFont.argtypes = [
    ctypes.c_void_p,
    REAL,
    ctypes.c_int,
    ctypes.c_int,
    ctypes.POINTER(ctypes.c_void_p),
]
gdiplus.GdipCreateFont.restype = GpStatus

gdiplus.GdipDeleteFont.argtypes = [ctypes.c_void_p]
gdiplus.GdipDeleteFont.restype = GpStatus

gdiplus.GdipCreateStringFormat.argtypes = [ctypes.c_int, wintypes.LANGID, ctypes.POINTER(ctypes.c_void_p)]
gdiplus.GdipCreateStringFormat.restype = GpStatus

gdiplus.GdipSetStringFormatAlign.argtypes = [ctypes.c_void_p, ctypes.c_int]
gdiplus.GdipSetStringFormatAlign.restype = GpStatus

gdiplus.GdipSetStringFormatLineAlign.argtypes = [ctypes.c_void_p, ctypes.c_int]
gdiplus.GdipSetStringFormatLineAlign.restype = GpStatus

gdiplus.GdipSetStringFormatFlags.argtypes = [ctypes.c_void_p, ctypes.c_int]
gdiplus.GdipSetStringFormatFlags.restype = GpStatus

gdiplus.GdipDeleteStringFormat.argtypes = [ctypes.c_void_p]
gdiplus.GdipDeleteStringFormat.restype = GpStatus

gdiplus.GdipDrawString.argtypes = [
    ctypes.c_void_p,
    wintypes.LPCWSTR,
    ctypes.c_int,
    ctypes.c_void_p,
    ctypes.POINTER(GpRectF),
    ctypes.c_void_p,
    ctypes.c_void_p,
]
gdiplus.GdipDrawString.restype = GpStatus


# ---------------------------------------------------------------------------
# Helpers & resource wrappers
# ---------------------------------------------------------------------------
def enable_dpi_awareness() -> None:
    """Enable Per-Monitor V2 DPI awareness so layered bitmaps render 1:1."""
    if hasattr(user32, "SetProcessDpiAwarenessContext"):
        if user32.SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2):
            return
    if hasattr(user32, "SetProcessDPIAware"):
        user32.SetProcessDPIAware()


def get_system_dpi() -> int:
    """Return the current system DPI (defaults to 96 if unavailable)."""
    if hasattr(user32, "GetDpiForSystem"):
        dpi = int(user32.GetDpiForSystem())
        if dpi > 0:
            return dpi
    hdc = user32.GetDC(None)
    if hdc:
        try:
            dpi = int(gdi32.GetDeviceCaps(hdc, LOGPIXELSX))
            if dpi > 0:
                return dpi
        finally:
            user32.ReleaseDC(None, hdc)
    return 96


def get_window_dpi(hwnd: wintypes.HWND | None) -> int:
    """Return the monitor DPI for hwnd via GetDpiForWindow, falling back to system DPI."""
    if hwnd and hasattr(user32, "GetDpiForWindow"):
        dpi = int(user32.GetDpiForWindow(hwnd))
        if dpi > 0:
            return dpi
    return get_system_dpi()


def get_monitor_work_area(hwnd: wintypes.HWND | None = None) -> tuple[int, int, int, int]:
    """Return (left, top, right, bottom) work area for hwnd's monitor or the primary monitor."""
    if hwnd:
        hmon = user32.MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST)
    else:
        hmon = user32.MonitorFromPoint(wintypes.POINT(0, 0), MONITOR_DEFAULTTOPRIMARY)
    if hmon:
        mi = MONITORINFO()
        mi.cbSize = ctypes.sizeof(MONITORINFO)
        if user32.GetMonitorInfoW(hmon, ctypes.byref(mi)):
            rc = mi.rcWork
            return (int(rc.left), int(rc.top), int(rc.right), int(rc.bottom))
    return (0, 0, int(user32.GetSystemMetrics(SM_CXSCREEN)), int(user32.GetSystemMetrics(SM_CYSCREEN)))


def check_gp(status: int, operation: str = "GDI+ call") -> None:
    """Raise RuntimeError if a GDI+ status code is non-zero (Ok == 0)."""
    if status != 0:
        raise RuntimeError(f"{operation} failed with GpStatus={status}")


def signed_loword(value: int) -> int:
    """Extract signed 16-bit X coordinate from LPARAM."""
    v = value & 0xFFFF
    return v - 0x10000 if v & 0x8000 else v


def signed_hiword(value: int) -> int:
    """Extract signed 16-bit Y coordinate from LPARAM."""
    v = (value >> 16) & 0xFFFF
    return v - 0x10000 if v & 0x8000 else v


_GDIPLUS_ACTIVE = False
_GDIPLUS_SESSION_GEN = 0
_ALPHA_BLEND_FUNC = BLENDFUNCTION(AC_SRC_OVER, 0, 255, AC_SRC_ALPHA)


def is_gdiplus_active() -> bool:
    """Return True while a GdiplusSession is currently initialized."""
    return _GDIPLUS_ACTIVE


def current_gdiplus_session_gen() -> int:
    """Return the monotonic generation id of the active GDI+ session."""
    return _GDIPLUS_SESSION_GEN


_FONT_FAMILY_CACHE: dict[tuple[str, str, int], tuple[ctypes.c_void_p, int]] = {}
_FONT_CACHE: dict[tuple[str, str, float, bool, int], ctypes.c_void_p] = {}
_FORMAT_CACHE: dict[tuple[int, int, bool, int], ctypes.c_void_p] = {}
_BRUSH_CACHE: dict[tuple[int, int], ctypes.c_void_p] = {}
_STAR_UNIT_PATH_CACHE: dict[tuple[float, int], ctypes.c_void_p] = {}
_IMAGE_ATTR_CACHE: dict[int, ctypes.c_void_p] = {}


def _dispose_gp_caches() -> None:
    if _GDIPLUS_ACTIVE:
        for attr in _IMAGE_ATTR_CACHE.values():
            if attr:
                gdiplus.GdipDisposeImageAttributes(attr)
        for path in _STAR_UNIT_PATH_CACHE.values():
            if path:
                gdiplus.GdipDeletePath(path)
        for brush in _BRUSH_CACHE.values():
            if brush:
                gdiplus.GdipDeleteBrush(brush)
        for fmt in _FORMAT_CACHE.values():
            if fmt:
                gdiplus.GdipDeleteStringFormat(fmt)
        for gp_font in _FONT_CACHE.values():
            if gp_font:
                gdiplus.GdipDeleteFont(gp_font)
        for fam, _ in _FONT_FAMILY_CACHE.values():
            if fam:
                gdiplus.GdipDeleteFontFamily(fam)
    _IMAGE_ATTR_CACHE.clear()
    _STAR_UNIT_PATH_CACHE.clear()
    _BRUSH_CACHE.clear()
    _FORMAT_CACHE.clear()
    _FONT_CACHE.clear()
    _FONT_FAMILY_CACHE.clear()


def _get_cached_solid_brush(color: int) -> ctypes.c_void_p:
    key = (int(color) & 0xFFFFFFFF, _GDIPLUS_SESSION_GEN)
    brush = _BRUSH_CACHE.get(key)
    if brush:
        return brush
    if len(_BRUSH_CACHE) >= 512:
        if _GDIPLUS_ACTIVE:
            for b in _BRUSH_CACHE.values():
                if b:
                    gdiplus.GdipDeleteBrush(b)
        _BRUSH_CACHE.clear()
    brush = ctypes.c_void_p()
    check_gp(gdiplus.GdipCreateSolidFill(key[0], ctypes.byref(brush)), "GdipCreateSolidFill")
    _BRUSH_CACHE[key] = brush
    return brush


def _get_cached_font(family_name: str, fallback_family: str, size_px: float, bold: bool) -> ctypes.c_void_p:
    gen = _GDIPLUS_SESSION_GEN
    fkey = (family_name, fallback_family, float(size_px), bool(bold), gen)
    cached = _FONT_CACHE.get(fkey)
    if cached:
        return cached

    fam_key = (family_name, fallback_family, gen)
    fam_entry = _FONT_FAMILY_CACHE.get(fam_key)
    if fam_entry is None:
        family = ctypes.c_void_p()
        style = FontStyleBold if bold else FontStyleRegular
        fallback_style = FontStyleBold if (bold or "semibold" in family_name.lower()) else FontStyleRegular
        status = gdiplus.GdipCreateFontFamilyFromName(family_name, None, ctypes.byref(family))
        if status != 0:
            status = gdiplus.GdipCreateFontFamilyFromName(fallback_family, None, ctypes.byref(family))
            style = fallback_style
        if status != 0:
            check_gp(gdiplus.GdipCreateFontFamilyFromName("Arial", None, ctypes.byref(family)), "FontFamilyFallback")
            style = fallback_style
        fam_entry = (family, style)
        _FONT_FAMILY_CACHE[fam_key] = fam_entry
    else:
        family, style = fam_entry

    gp_font = ctypes.c_void_p()
    check_gp(gdiplus.GdipCreateFont(family, size_px, style, UnitPixel, ctypes.byref(gp_font)), "GdipCreateFont")
    _FONT_CACHE[fkey] = gp_font
    return gp_font


def _get_cached_string_format(align: int, line_align: int, no_wrap: bool) -> ctypes.c_void_p:
    key = (int(align), int(line_align), bool(no_wrap), _GDIPLUS_SESSION_GEN)
    fmt = _FORMAT_CACHE.get(key)
    if fmt:
        return fmt
    fmt = ctypes.c_void_p()
    check_gp(gdiplus.GdipCreateStringFormat(0, 0, ctypes.byref(fmt)), "GdipCreateStringFormat")
    gdiplus.GdipSetStringFormatAlign(fmt, align)
    gdiplus.GdipSetStringFormatLineAlign(fmt, line_align)
    if no_wrap:
        gdiplus.GdipSetStringFormatFlags(fmt, StringFormatFlagsNoWrap)
    _FORMAT_CACHE[key] = fmt
    return fmt


def _get_cached_star_unit_path(inner_ratio: float) -> ctypes.c_void_p:
    key = (round(float(inner_ratio), 4), _GDIPLUS_SESSION_GEN)
    path = _STAR_UNIT_PATH_CACHE.get(key)
    if path:
        return path
    pts = (GpPointF * 8)()
    ir = key[0]
    for i in range(8):
        theta = i * (math.pi / 4.0)
        r = 1.0 if (i % 2 == 0) else ir
        pts[i] = GpPointF(math.cos(theta) * r, math.sin(theta) * r)
    path = ctypes.c_void_p()
    check_gp(gdiplus.GdipCreatePath(FillModeWinding, ctypes.byref(path)), "GdipCreatePath")
    gdiplus.GdipStartPathFigure(path)
    gdiplus.GdipAddPathPolygon(path, pts, 8)
    gdiplus.GdipClosePathFigure(path)
    _STAR_UNIT_PATH_CACHE[key] = path
    return path


class GdiplusSession:
    """Reference-counted GDI+ runtime session."""

    def __init__(self) -> None:
        global _GDIPLUS_ACTIVE, _GDIPLUS_SESSION_GEN
        self._token = ULONG_PTR()
        startup_input = GdiplusStartupInput(1, None, False, False)
        check_gp(
            gdiplus.GdiplusStartup(ctypes.byref(self._token), ctypes.byref(startup_input), None),
            "GdiplusStartup",
        )
        _GDIPLUS_SESSION_GEN += 1
        _GDIPLUS_ACTIVE = True
        self._active = True

    def close(self) -> None:
        global _GDIPLUS_ACTIVE
        if self._active:
            _dispose_gp_caches()
            _GDIPLUS_ACTIVE = False
            gdiplus.GdiplusShutdown(self._token)
            self._active = False

    def __enter__(self) -> GdiplusSession:
        return self

    def __exit__(self, *_: object) -> None:
        self.close()


@dataclass
class PremultipliedDIBSurface:
    """32-bit top-down premultiplied ARGB DIB section backed by a GDI+ Bitmap/Graphics."""

    width: int
    height: int
    hdc: wintypes.HDC
    hbitmap: wintypes.HBITMAP
    old_bitmap: wintypes.HGDIOBJ
    bits_ptr: ctypes.c_void_p
    gp_bitmap: ctypes.c_void_p
    gp_graphics: ctypes.c_void_p
    session_gen: int = 0

    @classmethod
    def create(cls, width: int, height: int) -> PremultipliedDIBSurface:
        mem_dc = gdi32.CreateCompatibleDC(None)
        if not mem_dc:
            raise ctypes.WinError(ctypes.get_last_error())

        bmi = BITMAPINFO()
        bmi.bmiHeader.biSize = ctypes.sizeof(BITMAPINFOHEADER)
        bmi.bmiHeader.biWidth = width
        bmi.bmiHeader.biHeight = -height  # top-down DIB
        bmi.bmiHeader.biPlanes = 1
        bmi.bmiHeader.biBitCount = 32
        bmi.bmiHeader.biCompression = BI_RGB

        bits_ptr = ctypes.c_void_p()
        hbitmap = gdi32.CreateDIBSection(mem_dc, ctypes.byref(bmi), DIB_RGB_COLORS, ctypes.byref(bits_ptr), None, 0)
        if not hbitmap:
            gdi32.DeleteDC(mem_dc)
            raise ctypes.WinError(ctypes.get_last_error())

        old_bitmap = gdi32.SelectObject(mem_dc, hbitmap)
        gp_bitmap = ctypes.c_void_p()
        gp_graphics = ctypes.c_void_p()
        try:
            check_gp(
                gdiplus.GdipCreateBitmapFromScan0(
                    width,
                    height,
                    width * 4,
                    PixelFormat32bppPARGB,
                    bits_ptr,
                    ctypes.byref(gp_bitmap),
                ),
                "GdipCreateBitmapFromScan0",
            )
            check_gp(
                gdiplus.GdipGetImageGraphicsContext(gp_bitmap, ctypes.byref(gp_graphics)),
                "GdipGetImageGraphicsContext",
            )
            gdiplus.GdipSetSmoothingMode(gp_graphics, SmoothingModeAntiAlias)
            gdiplus.GdipSetPixelOffsetMode(gp_graphics, PixelOffsetModeHighQuality)
            gdiplus.GdipSetCompositingQuality(gp_graphics, CompositingQualityDefault)
            gdiplus.GdipSetTextRenderingHint(gp_graphics, TextRenderingHintAntiAlias)
            gdiplus.GdipSetInterpolationMode(gp_graphics, InterpolationModeBilinear)
        except Exception:
            if gp_graphics:
                gdiplus.GdipDeleteGraphics(gp_graphics)
            if gp_bitmap:
                gdiplus.GdipDisposeImage(gp_bitmap)
            gdi32.SelectObject(mem_dc, old_bitmap)
            gdi32.DeleteObject(hbitmap)
            gdi32.DeleteDC(mem_dc)
            raise

        return cls(
            width=width,
            height=height,
            hdc=mem_dc,
            hbitmap=hbitmap,
            old_bitmap=old_bitmap,
            bits_ptr=bits_ptr,
            gp_bitmap=gp_bitmap,
            gp_graphics=gp_graphics,
            session_gen=_GDIPLUS_SESSION_GEN,
        )

    def clear(self, argb_color: int = 0) -> None:
        gdiplus.GdipGraphicsClear(self.gp_graphics, argb_color)

    def flush(self) -> None:
        """Flush queued GDI+ commands into the backing DIB pixel buffer."""
        if self.gp_graphics:
            gdiplus.GdipFlush(self.gp_graphics, FlushIntentionSync)

    def copy_from(self, src: PremultipliedDIBSurface) -> None:
        """Overwrite this surface's pixel buffer from an identically sized surface."""
        if src.width != self.width or src.height != self.height:
            raise ValueError(
                f"Surface size mismatch: dst=({self.width}x{self.height}), src=({src.width}x{src.height})"
            )
        if not self.bits_ptr or not src.bits_ptr:
            raise RuntimeError("Cannot copy between disposed DIB surfaces")
        ctypes.memmove(self.bits_ptr.value, src.bits_ptr.value, self.width * self.height * 4)

    def composite_over(self, dst: PremultipliedDIBSurface, dst_x: int = 0, dst_y: int = 0) -> None:
        """Alpha-blend this premultiplied surface over dst at physical coordinates (dst_x, dst_y)."""
        if not self.hdc or not dst.hdc:
            raise RuntimeError("Cannot composite disposed DIB surfaces")
        ok = msimg32.AlphaBlend(
            dst.hdc,
            dst_x,
            dst_y,
            self.width,
            self.height,
            self.hdc,
            0,
            0,
            self.width,
            self.height,
            _ALPHA_BLEND_FUNC,
        )
        if not ok:
            raise ctypes.WinError(ctypes.get_last_error())

    def read_bgra_bytes(self) -> bytes:
        """Read the raw premultiplied BGRA pixel buffer (width * height * 4 bytes)."""
        byte_count = self.width * self.height * 4
        return ctypes.string_at(self.bits_ptr.value, byte_count)

    def pixel_bgra(self, x: int, y: int) -> tuple[int, int, int, int]:
        """Return raw premultiplied (B, G, R, A) at pixel (x, y)."""
        if not (0 <= x < self.width and 0 <= y < self.height):
            raise IndexError(f"Pixel ({x}, {y}) out of bounds ({self.width}x{self.height})")
        offset = (y * self.width + x) * 4
        raw = ctypes.string_at(self.bits_ptr.value + offset, 4)
        return raw[0], raw[1], raw[2], raw[3]

    def save_png(self, path: str) -> None:
        """Save the surface bitmap to a PNG file with full alpha channel."""
        check_gp(
            gdiplus.GdipSaveImageToFile(self.gp_bitmap, path, ctypes.byref(PNG_ENCODER_CLSID), None),
            "GdipSaveImageToFile",
        )

    def create_hicon(self) -> wintypes.HICON:
        """Create a Win32 HICON from the surface bitmap (caller owns and must DestroyIcon)."""
        hicon = wintypes.HICON()
        check_gp(gdiplus.GdipCreateHICONFromBitmap(self.gp_bitmap, ctypes.byref(hicon)), "GdipCreateHICONFromBitmap")
        return hicon

    def dispose(self) -> None:
        can_dispose_gp = _GDIPLUS_ACTIVE and self.session_gen == _GDIPLUS_SESSION_GEN
        if self.gp_graphics:
            if can_dispose_gp:
                gdiplus.GdipDeleteGraphics(self.gp_graphics)
            self.gp_graphics = ctypes.c_void_p()
        if self.gp_bitmap:
            if can_dispose_gp:
                gdiplus.GdipDisposeImage(self.gp_bitmap)
            self.gp_bitmap = ctypes.c_void_p()
        if self.hdc:
            if self.old_bitmap:
                gdi32.SelectObject(self.hdc, self.old_bitmap)
                self.old_bitmap = wintypes.HGDIOBJ()
            if self.hbitmap:
                gdi32.DeleteObject(self.hbitmap)
                self.hbitmap = wintypes.HBITMAP()
            gdi32.DeleteDC(self.hdc)
            self.hdc = wintypes.HDC()


class GdipCanvas:
    """Ergonomic, resource-safe GDI+ drawing wrapper over a GpGraphics handle."""

    def __init__(self, graphics: ctypes.c_void_p) -> None:
        self.g = graphics

    @staticmethod
    def rounded_rect_path(
        x: float,
        y: float,
        w: float,
        h: float,
        r_tl: float,
        r_tr: float,
        r_br: float,
        r_bl: float,
    ) -> ctypes.c_void_p:
        """Build a closed GpPath with independent corner radii."""
        path = ctypes.c_void_p()
        check_gp(gdiplus.GdipCreatePath(FillModeWinding, ctypes.byref(path)), "GdipCreatePath")
        r_tl = max(0.0, min(r_tl, w * 0.5, h * 0.5))
        r_tr = max(0.0, min(r_tr, w * 0.5, h * 0.5))
        r_br = max(0.0, min(r_br, w * 0.5, h * 0.5))
        r_bl = max(0.0, min(r_bl, w * 0.5, h * 0.5))

        gdiplus.GdipStartPathFigure(path)
        if r_tl > 0.0:
            gdiplus.GdipAddPathArc(path, x, y, r_tl * 2.0, r_tl * 2.0, 180.0, 90.0)
        else:
            gdiplus.GdipAddPathLine(path, x, y, x, y)

        gdiplus.GdipAddPathLine(path, x + r_tl, y, x + w - r_tr, y)
        if r_tr > 0.0:
            gdiplus.GdipAddPathArc(path, x + w - r_tr * 2.0, y, r_tr * 2.0, r_tr * 2.0, 270.0, 90.0)

        gdiplus.GdipAddPathLine(path, x + w, y + r_tr, x + w, y + h - r_br)
        if r_br > 0.0:
            gdiplus.GdipAddPathArc(path, x + w - r_br * 2.0, y + h - r_br * 2.0, r_br * 2.0, r_br * 2.0, 0.0, 90.0)

        gdiplus.GdipAddPathLine(path, x + w - r_br, y + h, x + r_bl, y + h)
        if r_bl > 0.0:
            gdiplus.GdipAddPathArc(path, x, y + h - r_bl * 2.0, r_bl * 2.0, r_bl * 2.0, 90.0, 90.0)

        gdiplus.GdipAddPathLine(path, x, y + h - r_bl, x, y + r_tl)
        gdiplus.GdipClosePathFigure(path)
        return path

    @staticmethod
    def _make_linear_brush(
        x1: float,
        y1: float,
        x2: float,
        y2: float,
        stops: Sequence[tuple[float, int]],
    ) -> ctypes.c_void_p:
        brush = ctypes.c_void_p()
        p1 = GpPointF(x1, y1)
        p2 = GpPointF(x2, y2)
        c0 = stops[0][1]
        c1 = stops[-1][1]
        check_gp(
            gdiplus.GdipCreateLineBrush(ctypes.byref(p1), ctypes.byref(p2), c0, c1, WrapModeTileFlipXY, ctypes.byref(brush)),
            "GdipCreateLineBrush",
        )
        if len(stops) > 2 or stops[0][0] != 0.0 or stops[-1][0] != 1.0:
            n = len(stops)
            colors = (ARGB * n)(*(c for _, c in stops))
            positions = (REAL * n)(*(p for p, _ in stops))
            check_gp(gdiplus.GdipSetLinePresetBlend(brush, colors, positions, n), "GdipSetLinePresetBlend")
        return brush

    def fill_rounded_rect_solid(
        self,
        x: float,
        y: float,
        w: float,
        h: float,
        r_tl: float,
        r_tr: float,
        r_br: float,
        r_bl: float,
        color: int,
    ) -> None:
        path = self.rounded_rect_path(x, y, w, h, r_tl, r_tr, r_br, r_bl)
        try:
            brush = _get_cached_solid_brush(color)
            gdiplus.GdipFillPath(self.g, brush, path)
        finally:
            gdiplus.GdipDeletePath(path)

    def fill_rounded_rect_linear(
        self,
        x: float,
        y: float,
        w: float,
        h: float,
        r_tl: float,
        r_tr: float,
        r_br: float,
        r_bl: float,
        grad_x1: float,
        grad_y1: float,
        grad_x2: float,
        grad_y2: float,
        stops: Sequence[tuple[float, int]],
    ) -> None:
        path = self.rounded_rect_path(x, y, w, h, r_tl, r_tr, r_br, r_bl)
        brush = ctypes.c_void_p()
        try:
            brush = self._make_linear_brush(grad_x1, grad_y1, grad_x2, grad_y2, stops)
            gdiplus.GdipFillPath(self.g, brush, path)
        finally:
            if brush:
                gdiplus.GdipDeleteBrush(brush)
            gdiplus.GdipDeletePath(path)

    def stroke_rounded_rect(
        self,
        x: float,
        y: float,
        w: float,
        h: float,
        r_tl: float,
        r_tr: float,
        r_br: float,
        r_bl: float,
        color: int,
        width: float = 1.0,
    ) -> None:
        path = self.rounded_rect_path(x, y, w, h, r_tl, r_tr, r_br, r_bl)
        pen = ctypes.c_void_p()
        try:
            check_gp(gdiplus.GdipCreatePen1(color, width, UnitPixel, ctypes.byref(pen)), "GdipCreatePen1")
            gdiplus.GdipDrawPath(self.g, pen, path)
        finally:
            if pen:
                gdiplus.GdipDeletePen(pen)
            gdiplus.GdipDeletePath(path)

    def stroke_rounded_rect_linear(
        self,
        x: float,
        y: float,
        w: float,
        h: float,
        r_tl: float,
        r_tr: float,
        r_br: float,
        r_bl: float,
        grad_x1: float,
        grad_y1: float,
        grad_x2: float,
        grad_y2: float,
        stops: Sequence[tuple[float, int]],
        width: float = 1.0,
    ) -> None:
        path = self.rounded_rect_path(x, y, w, h, r_tl, r_tr, r_br, r_bl)
        brush = ctypes.c_void_p()
        pen = ctypes.c_void_p()
        try:
            brush = self._make_linear_brush(grad_x1, grad_y1, grad_x2, grad_y2, stops)
            check_gp(gdiplus.GdipCreatePen2(brush, width, UnitPixel, ctypes.byref(pen)), "GdipCreatePen2")
            gdiplus.GdipDrawPath(self.g, pen, path)
        finally:
            if pen:
                gdiplus.GdipDeletePen(pen)
            if brush:
                gdiplus.GdipDeleteBrush(brush)
            gdiplus.GdipDeletePath(path)

    def stroke_path(self, path: ctypes.c_void_p, color: int, width: float = 1.0, round_cap: bool = False) -> None:
        pen = ctypes.c_void_p()
        try:
            check_gp(gdiplus.GdipCreatePen1(color, width, UnitPixel, ctypes.byref(pen)), "GdipCreatePen1")
            if round_cap:
                gdiplus.GdipSetPenLineCap197819(pen, LineCapRound, LineCapRound, DashCapRound)
            gdiplus.GdipDrawPath(self.g, pen, path)
        finally:
            if pen:
                gdiplus.GdipDeletePen(pen)

    def draw_line(
        self,
        x1: float,
        y1: float,
        x2: float,
        y2: float,
        color: int,
        width: float = 1.0,
        round_cap: bool = False,
    ) -> None:
        pen = ctypes.c_void_p()
        try:
            check_gp(gdiplus.GdipCreatePen1(color, width, UnitPixel, ctypes.byref(pen)), "GdipCreatePen1")
            if round_cap:
                gdiplus.GdipSetPenLineCap197819(pen, LineCapRound, LineCapRound, DashCapRound)
            gdiplus.GdipDrawLine(self.g, pen, x1, y1, x2, y2)
        finally:
            if pen:
                gdiplus.GdipDeletePen(pen)

    def draw_line_linear(
        self,
        x1: float,
        y1: float,
        x2: float,
        y2: float,
        stops: Sequence[tuple[float, int]],
        width: float = 1.0,
        round_cap: bool = False,
    ) -> None:
        brush = ctypes.c_void_p()
        pen = ctypes.c_void_p()
        try:
            brush = self._make_linear_brush(x1, y1, x2, y2, stops)
            check_gp(gdiplus.GdipCreatePen2(brush, width, UnitPixel, ctypes.byref(pen)), "GdipCreatePen2")
            if round_cap:
                gdiplus.GdipSetPenLineCap197819(pen, LineCapRound, LineCapRound, DashCapRound)
            gdiplus.GdipDrawLine(self.g, pen, x1, y1, x2, y2)
        finally:
            if pen:
                gdiplus.GdipDeletePen(pen)
            if brush:
                gdiplus.GdipDeleteBrush(brush)

    def fill_ellipse_solid(self, cx: float, cy: float, rx: float, ry: float, color: int) -> None:
        brush = _get_cached_solid_brush(color)
        gdiplus.GdipFillEllipse(self.g, brush, cx - rx, cy - ry, rx * 2.0, ry * 2.0)

    def stroke_ellipse(self, cx: float, cy: float, rx: float, ry: float, color: int, width: float = 1.0) -> None:
        pen = ctypes.c_void_p()
        try:
            check_gp(gdiplus.GdipCreatePen1(color, width, UnitPixel, ctypes.byref(pen)), "GdipCreatePen1")
            gdiplus.GdipDrawEllipse(self.g, pen, cx - rx, cy - ry, rx * 2.0, ry * 2.0)
        finally:
            if pen:
                gdiplus.GdipDeletePen(pen)

    def fill_ellipse_linear(
        self,
        cx: float,
        cy: float,
        rx: float,
        ry: float,
        x1: float,
        y1: float,
        x2: float,
        y2: float,
        stops: Sequence[tuple[float, int]],
    ) -> None:
        brush = ctypes.c_void_p()
        try:
            brush = self._make_linear_brush(x1, y1, x2, y2, stops)
            gdiplus.GdipFillEllipse(self.g, brush, cx - rx, cy - ry, rx * 2.0, ry * 2.0)
        finally:
            if brush:
                gdiplus.GdipDeleteBrush(brush)

    def fill_ellipse_radial(
        self,
        cx: float,
        cy: float,
        rx: float,
        ry: float,
        focal_x: float,
        focal_y: float,
        stops_from_center: Sequence[tuple[float, int]],
    ) -> None:
        """Fill an ellipse with a radial gradient (stops ordered 0.0=center .. 1.0=rim)."""
        path = ctypes.c_void_p()
        brush = ctypes.c_void_p()
        try:
            check_gp(gdiplus.GdipCreatePath(FillModeWinding, ctypes.byref(path)), "GdipCreatePath")
            gdiplus.GdipAddPathEllipse(path, cx - rx, cy - ry, rx * 2.0, ry * 2.0)
            check_gp(gdiplus.GdipCreatePathGradientFromPath(path, ctypes.byref(brush)), "GdipCreatePathGradientFromPath")

            center_pt = GpPointF(focal_x, focal_y)
            gdiplus.GdipSetPathGradientCenterPoint(brush, ctypes.byref(center_pt))
            gdiplus.GdipSetPathGradientWrapMode(brush, WrapModeClamp)

            # GDI+ PathGradient preset blend maps position 0.0 -> boundary, 1.0 -> center.
            reversed_stops = sorted((1.0 - pos, col) for pos, col in stops_from_center)
            n = len(reversed_stops)
            colors = (ARGB * n)(*(c for _, c in reversed_stops))
            positions = (REAL * n)(*(p for p, _ in reversed_stops))
            check_gp(
                gdiplus.GdipSetPathGradientPresetBlend(brush, colors, positions, n),
                "GdipSetPathGradientPresetBlend",
            )
            gdiplus.GdipFillPath(self.g, brush, path)
        finally:
            if brush:
                gdiplus.GdipDeleteBrush(brush)
            if path:
                gdiplus.GdipDeletePath(path)

    def set_clip_path(self, path: ctypes.c_void_p) -> None:
        gdiplus.GdipSetClipPath(self.g, path, CombineModeReplace)

    def reset_clip(self) -> None:
        gdiplus.GdipResetClip(self.g)

    def draw_polyline(
        self,
        points: Sequence[tuple[float, float]],
        color: int,
        width: float = 1.8,
        round_cap: bool = True,
    ) -> None:
        """Stroke a multi-point open polyline with optional round caps and joins."""
        if len(points) < 2:
            return
        path = ctypes.c_void_p()
        pen = ctypes.c_void_p()
        try:
            check_gp(gdiplus.GdipCreatePath(FillModeWinding, ctypes.byref(path)), "GdipCreatePath")
            gdiplus.GdipStartPathFigure(path)
            for (x1, y1), (x2, y2) in zip(points, points[1:]):
                gdiplus.GdipAddPathLine(path, x1, y1, x2, y2)
            check_gp(gdiplus.GdipCreatePen1(color, width, UnitPixel, ctypes.byref(pen)), "GdipCreatePen1")
            if round_cap:
                gdiplus.GdipSetPenLineCap197819(pen, LineCapRound, LineCapRound, DashCapRound)
                gdiplus.GdipSetPenLineJoin(pen, LineJoinRound)
            gdiplus.GdipDrawPath(self.g, pen, path)
        finally:
            if pen:
                gdiplus.GdipDeletePen(pen)
            if path:
                gdiplus.GdipDeletePath(path)

    def fill_star_4pt(
        self,
        cx: float,
        cy: float,
        outer_r: float,
        inner_r: float,
        angle_rad: float,
        color: int,
    ) -> None:
        """Fill a crisp 4-point sparkle star centered at (cx, cy)."""
        pts = (GpPointF * 8)()
        for i in range(8):
            theta = angle_rad + i * (math.pi / 4.0)
            r = outer_r if (i % 2 == 0) else inner_r
            pts[i] = GpPointF(cx + math.cos(theta) * r, cy + math.sin(theta) * r)

        path = ctypes.c_void_p()
        try:
            check_gp(gdiplus.GdipCreatePath(FillModeWinding, ctypes.byref(path)), "GdipCreatePath")
            gdiplus.GdipStartPathFigure(path)
            gdiplus.GdipAddPathPolygon(path, pts, 8)
            gdiplus.GdipClosePathFigure(path)
            brush = _get_cached_solid_brush(color)
            gdiplus.GdipFillPath(self.g, brush, path)
        finally:
            if path:
                gdiplus.GdipDeletePath(path)

    def fill_unit_star_4pt(
        self,
        cx: float,
        cy: float,
        outer_r: float,
        inner_ratio: float,
        angle_rad: float,
        color: int,
        base_scale: float = 1.0,
    ) -> None:
        """Fill a cached unit 4-point star path via GDI+ world transform without path allocation."""
        if outer_r <= 0.0:
            return
        unit_path = _get_cached_star_unit_path(inner_ratio)
        brush = _get_cached_solid_brush(color)
        gdiplus.GdipResetWorldTransform(self.g)
        if base_scale != 1.0:
            gdiplus.GdipScaleWorldTransform(self.g, REAL(base_scale), REAL(base_scale), MatrixOrderPrepend)
        gdiplus.GdipTranslateWorldTransform(self.g, REAL(cx), REAL(cy), MatrixOrderPrepend)
        if angle_rad != 0.0:
            gdiplus.GdipRotateWorldTransform(self.g, REAL(math.degrees(angle_rad)), MatrixOrderPrepend)
        gdiplus.GdipScaleWorldTransform(self.g, REAL(outer_r), REAL(outer_r), MatrixOrderPrepend)
        gdiplus.GdipFillPath(self.g, brush, unit_path)

    def draw_surface_alpha(
        self,
        src_surface: PremultipliedDIBSurface,
        dst_x: float,
        dst_y: float,
        dst_w: float,
        dst_h: float,
        alpha: float = 1.0,
    ) -> None:
        """Draw a cached PremultipliedDIBSurface scaled into (dst_x, dst_y, dst_w, dst_h) with global alpha."""
        if not src_surface.gp_bitmap or alpha <= 0.0:
            return
        alpha = max(0.0, min(1.0, alpha))
        gen = _GDIPLUS_SESSION_GEN
        attr = _IMAGE_ATTR_CACHE.get(gen)
        if not attr:
            attr = ctypes.c_void_p()
            check_gp(gdiplus.GdipCreateImageAttributes(ctypes.byref(attr)), "GdipCreateImageAttributes")
            _IMAGE_ATTR_CACHE[gen] = attr
        cm = ColorMatrix()
        cm.m[0][0] = 1.0
        cm.m[1][1] = 1.0
        cm.m[2][2] = 1.0
        cm.m[3][3] = float(alpha)
        cm.m[4][4] = 1.0
        check_gp(
            gdiplus.GdipSetImageAttributesColorMatrix(
                attr,
                ColorAdjustTypeDefault,
                True,
                ctypes.byref(cm),
                None,
                ColorMatrixFlagsDefault,
            ),
            "GdipSetImageAttributesColorMatrix",
        )
        check_gp(
            gdiplus.GdipDrawImageRectRect(
                self.g,
                src_surface.gp_bitmap,
                REAL(dst_x),
                REAL(dst_y),
                REAL(dst_w),
                REAL(dst_h),
                0.0,
                0.0,
                REAL(src_surface.width),
                REAL(src_surface.height),
                UnitPixel,
                attr,
                None,
                None,
            ),
            "GdipDrawImageRectRect",
        )

    def draw_image_alpha(
        self,
        image: GdipLoadedImage,
        dst_x: float,
        dst_y: float,
        dst_w: float,
        dst_h: float,
        alpha: float = 1.0,
    ) -> None:
        """Draw a loaded GDI+ image scaled into (dst_x, dst_y, dst_w, dst_h) with global alpha."""
        if not image.gp_image or alpha <= 0.0:
            return
        alpha = max(0.0, min(1.0, alpha))
        attr = ctypes.c_void_p()
        gdiplus.GdipSetCompositingQuality(self.g, CompositingQualityDefault)
        gdiplus.GdipSetInterpolationMode(self.g, InterpolationModeHighQualityBicubic)
        try:
            check_gp(gdiplus.GdipCreateImageAttributes(ctypes.byref(attr)), "GdipCreateImageAttributes")
            cm = ColorMatrix()
            cm.m[0][0] = 1.0
            cm.m[1][1] = 1.0
            cm.m[2][2] = 1.0
            cm.m[3][3] = float(alpha)
            cm.m[4][4] = 1.0
            check_gp(
                gdiplus.GdipSetImageAttributesColorMatrix(
                    attr,
                    ColorAdjustTypeDefault,
                    True,
                    ctypes.byref(cm),
                    None,
                    ColorMatrixFlagsDefault,
                ),
                "GdipSetImageAttributesColorMatrix",
            )
            check_gp(
                gdiplus.GdipDrawImageRectRect(
                    self.g,
                    image.gp_image,
                    dst_x,
                    dst_y,
                    dst_w,
                    dst_h,
                    0.0,
                    0.0,
                    float(image.width),
                    float(image.height),
                    UnitPixel,
                    attr,
                    None,
                    None,
                ),
                "GdipDrawImageRectRect",
            )
        finally:
            if attr:
                gdiplus.GdipDisposeImageAttributes(attr)
            gdiplus.GdipSetInterpolationMode(self.g, InterpolationModeBilinear)
            gdiplus.GdipSetCompositingQuality(self.g, CompositingQualityDefault)

    def draw_text(
        self,
        text: str,
        rect_x: float,
        rect_y: float,
        rect_w: float,
        rect_h: float,
        family_name: str,
        fallback_family: str,
        size_px: float,
        color: int,
        bold: bool = False,
        align: int = StringAlignmentCenter,
        line_align: int = StringAlignmentCenter,
        no_wrap: bool = True,
    ) -> None:
        """Draw anti-aliased text inside a rect with cached GDI+ Font, StringFormat, and Brush."""
        gp_font = _get_cached_font(family_name, fallback_family, size_px, bold)
        fmt = _get_cached_string_format(align, line_align, no_wrap)
        brush = _get_cached_solid_brush(color)
        layout_rect = GpRectF(rect_x, rect_y, rect_w, rect_h)
        gdiplus.GdipDrawString(self.g, text, -1, gp_font, ctypes.byref(layout_rect), fmt, brush)

    def draw_centered_text(
        self,
        text: str,
        rect_x: float,
        rect_y: float,
        rect_w: float,
        rect_h: float,
        family_name: str,
        fallback_family: str,
        size_px: float,
        color: int,
        bold: bool = False,
    ) -> None:
        """Draw vertically & horizontally centered anti-aliased text inside a rect."""
        self.draw_text(
            text=text,
            rect_x=rect_x,
            rect_y=rect_y,
            rect_w=rect_w,
            rect_h=rect_h,
            family_name=family_name,
            fallback_family=fallback_family,
            size_px=size_px,
            color=color,
            bold=bold,
            align=StringAlignmentCenter,
            line_align=StringAlignmentCenter,
            no_wrap=False,
        )


def _release_com_stream(stream_ptr: ctypes.c_void_p) -> None:
    """Invoke IUnknown::Release on a COM IStream pointer."""
    if not stream_ptr:
        return
    vtable = ctypes.cast(stream_ptr, ctypes.POINTER(ctypes.POINTER(ctypes.c_void_p))).contents
    release_fn = ctypes.WINFUNCTYPE(ctypes.c_ulong, ctypes.c_void_p)(vtable[2])
    release_fn(stream_ptr)


@dataclass
class GdipLoadedImage:
    """In-memory GDI+ bitmap decoded from PNG/image bytes."""

    gp_image: ctypes.c_void_p
    width: int
    height: int
    session_gen: int = 0

    @classmethod
    def from_bytes(cls, data: bytes) -> GdipLoadedImage:
        buf = (ctypes.c_ubyte * len(data)).from_buffer_copy(data)
        stream = shlwapi.SHCreateMemStream(ctypes.byref(buf), len(data))
        if not stream:
            raise RuntimeError("SHCreateMemStream failed to allocate memory stream")

        gp_image = ctypes.c_void_p()
        try:
            check_gp(
                gdiplus.GdipCreateBitmapFromStream(ctypes.c_void_p(stream), ctypes.byref(gp_image)),
                "GdipCreateBitmapFromStream",
            )
            w = wintypes.UINT()
            h = wintypes.UINT()
            check_gp(gdiplus.GdipGetImageWidth(gp_image, ctypes.byref(w)), "GdipGetImageWidth")
            check_gp(gdiplus.GdipGetImageHeight(gp_image, ctypes.byref(h)), "GdipGetImageHeight")
            return cls(
                gp_image=gp_image,
                width=int(w.value),
                height=int(h.value),
                session_gen=_GDIPLUS_SESSION_GEN,
            )
        except Exception:
            if gp_image:
                gdiplus.GdipDisposeImage(gp_image)
            raise
        finally:
            _release_com_stream(ctypes.c_void_p(stream))

    def dispose(self) -> None:
        if self.gp_image:
            if _GDIPLUS_ACTIVE and self.session_gen == _GDIPLUS_SESSION_GEN:
                gdiplus.GdipDisposeImage(self.gp_image)
            self.gp_image = ctypes.c_void_p()
