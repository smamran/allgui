//go:build windows

package popup

import (
	"math"
	"runtime"
	"syscall"
	"time"
	"unsafe"

	"golang.org/x/image/font"
	"golang.org/x/sys/windows"

	"appgocute/gfx"
)

var (
	user32   = windows.NewLazySystemDLL("user32.dll")
	gdi32    = windows.NewLazySystemDLL("gdi32.dll")
	kernel32 = windows.NewLazySystemDLL("kernel32.dll")

	procSetProcessDpiAwarenessContext = user32.NewProc("SetProcessDpiAwarenessContext")
	procSetProcessDPIAware            = user32.NewProc("SetProcessDPIAware")
	procRegisterClassExW              = user32.NewProc("RegisterClassExW")
	procCreateWindowExW               = user32.NewProc("CreateWindowExW")
	procDefWindowProcW                = user32.NewProc("DefWindowProcW")
	procDestroyWindow                 = user32.NewProc("DestroyWindow")
	procPostQuitMessage               = user32.NewProc("PostQuitMessage")
	procGetMessageW                   = user32.NewProc("GetMessageW")
	procTranslateMessage              = user32.NewProc("TranslateMessage")
	procDispatchMessageW              = user32.NewProc("DispatchMessageW")
	procUpdateLayeredWindow           = user32.NewProc("UpdateLayeredWindow")
	procSetWindowPos                  = user32.NewProc("SetWindowPos")
	procGetWindowRect                 = user32.NewProc("GetWindowRect")
	procGetCursorPos                  = user32.NewProc("GetCursorPos")
	procScreenToClient                = user32.NewProc("ScreenToClient")
	procSetCapture                    = user32.NewProc("SetCapture")
	procReleaseCapture                = user32.NewProc("ReleaseCapture")
	procTrackMouseEvent               = user32.NewProc("TrackMouseEvent")
	procSetTimer                      = user32.NewProc("SetTimer")
	procKillTimer                     = user32.NewProc("KillTimer")
	procLoadCursorW                   = user32.NewProc("LoadCursorW")
	procLoadImageW                    = user32.NewProc("LoadImageW")
	procGetSystemMetrics              = user32.NewProc("GetSystemMetrics")
	procSetCursor                     = user32.NewProc("SetCursor")
	procGetDC                         = user32.NewProc("GetDC")
	procReleaseDC                     = user32.NewProc("ReleaseDC")
	procSystemParametersInfoW         = user32.NewProc("SystemParametersInfoW")
	procShowWindow                    = user32.NewProc("ShowWindow")

	procCreateCompatibleDC = gdi32.NewProc("CreateCompatibleDC")
	procDeleteDC           = gdi32.NewProc("DeleteDC")
	procCreateDIBSection   = gdi32.NewProc("CreateDIBSection")
	procSelectObject       = gdi32.NewProc("SelectObject")
	procDeleteObject       = gdi32.NewProc("DeleteObject")

	procGetModuleHandleW = kernel32.NewProc("GetModuleHandleW")
)

const (
	wsPopup   = 0x80000000
	wsVisible = 0x10000000

	wsExLayered = 0x00080000

	wmDestroy        = 0x0002
	wmSetCursor      = 0x0020
	wmEraseBkgnd     = 0x0014
	wmKeyDown        = 0x0100
	wmTimer          = 0x0113
	wmMouseMove      = 0x0200
	wmLButtonDown    = 0x0201
	wmLButtonUp      = 0x0202
	wmCaptureChanged = 0x0215
	wmMouseLeave     = 0x02A3

	vkEscape = 0x1B

	htClient = 1

	swShow = 5

	swpNoSize     = 0x0001
	swpNoZOrder   = 0x0004
	swpNoActivate = 0x0010

	tmeLeave = 0x00000002

	ulwAlpha   = 0x00000002
	acSrcOver  = 0x00
	acSrcAlpha = 0x01

	biRGB        = 0
	dibRGBColors = 0

	spiGetWorkArea = 0x0030

	idcArrow = 32512
	idcHand  = 32649

	imageIcon  = 1
	smCxIcon   = 11
	smCyIcon   = 12
	smCxSmIcon = 49
	smCySmIcon = 50

	timerIDHover = 1
)

type point struct {
	X, Y int32
}

type size struct {
	CX, CY int32
}

type rect struct {
	Left, Top, Right, Bottom int32
}

type blendFunction struct {
	BlendOp             byte
	BlendFlags          byte
	SourceConstantAlpha byte
	AlphaFormat         byte
}

type bitmapInfoHeader struct {
	BiSize          uint32
	BiWidth         int32
	BiHeight        int32
	BiPlanes        uint16
	BiBitCount      uint16
	BiCompression   uint32
	BiSizeImage     uint32
	BiXPelsPerMeter int32
	BiYPelsPerMeter int32
	BiClrUsed       uint32
	BiClrImportant  uint32
}

type bitmapInfo struct {
	BmiHeader bitmapInfoHeader
	BmiColors [1]uint32
}

type wndClassExW struct {
	CbSize        uint32
	Style         uint32
	LpfnWndProc   uintptr
	CbClsExtra    int32
	CbWndExtra    int32
	HInstance     uintptr
	HIcon         uintptr
	HCursor       uintptr
	HbrBackground uintptr
	LpszMenuName  *uint16
	LpszClassName *uint16
	HIconSm       uintptr
}

type msgW struct {
	Hwnd     uintptr
	Message  uint32
	WParam   uintptr
	LParam   uintptr
	Time     uint32
	Pt       point
	LPrivate uint32
}

type trackMouseEvent struct {
	CbSize      uint32
	DwFlags     uint32
	HwndTrack   uintptr
	DwHoverTime uint32
}

// Config configures the layered desktop popup window.
type Config struct {
	Title       string
	PillLabel   string
	OnPillClick func()
	Hooks       ContentHooks
}

// Window manages the native Win32 layered popup window and event loop.
type Window struct {
	cfg      Config
	hwnd     uintptr
	memDC    uintptr
	hBmp     uintptr
	oldBmp   uintptr
	dibBytes []byte

	canvas   *gfx.Canvas
	pillFont font.Face

	cursorArrow uintptr
	cursorHand  uintptr

	state RenderState

	dragging        bool
	dragStartCursor point
	dragStartWin    rect

	capturingClose bool
	capturingPill  bool

	trackingLeave bool

	animActive bool
	animStart  time.Time
	animFrom   float64
	animTo     float64
}

var activeWindow *Window

// Run creates, displays, and runs the frameless layered popup window until closed.
func Run(cfg Config) error {
	runtime.LockOSThread()
	defer runtime.UnlockOSThread()

	enableDPIAwareness()

	pillFont, err := LoadPillFont()
	if err != nil {
		return err
	}
	defer pillFont.Close()

	if cfg.Title == "" {
		cfg.Title = "AppGoCute"
	}
	if cfg.PillLabel == "" {
		cfg.PillLabel = "Today"
	}

	w := &Window{
		cfg:      cfg,
		canvas:   gfx.NewCanvas(WindowWidth, WindowHeight),
		pillFont: pillFont,
		state: RenderState{
			PillLabel: cfg.PillLabel,
		},
	}
	activeWindow = w
	defer func() { activeWindow = nil }()

	if err := w.initDIB(); err != nil {
		return err
	}
	defer w.freeDIB()

	w.cursorArrow, _, _ = procLoadCursorW.Call(0, uintptr(idcArrow))
	w.cursorHand, _, _ = procLoadCursorW.Call(0, uintptr(idcHand))

	hInst, _, _ := procGetModuleHandleW.Call(0)
	className, err := syscall.UTF16PtrFromString("AppGoCuteLayeredPopup")
	if err != nil {
		return err
	}
	winTitle, err := syscall.UTF16PtrFromString(cfg.Title)
	if err != nil {
		return err
	}

	hIcon := loadEmbeddedIcon(hInst, smCxIcon, smCyIcon)
	hIconSm := loadEmbeddedIcon(hInst, smCxSmIcon, smCySmIcon)

	wc := wndClassExW{
		CbSize:        uint32(unsafe.Sizeof(wndClassExW{})),
		LpfnWndProc:   windows.NewCallback(wndProc),
		HInstance:     hInst,
		HIcon:         hIcon,
		HIconSm:       hIconSm,
		HCursor:       w.cursorArrow,
		LpszClassName: className,
	}
	atom, _, regErr := procRegisterClassExW.Call(uintptr(unsafe.Pointer(&wc)))
	if atom == 0 {
		return regErr
	}

	startX, startY := centeredWindowPos()
	hwnd, _, createErr := procCreateWindowExW.Call(
		uintptr(wsExLayered),
		uintptr(unsafe.Pointer(className)),
		uintptr(unsafe.Pointer(winTitle)),
		uintptr(wsPopup|wsVisible),
		uintptr(startX),
		uintptr(startY),
		uintptr(WindowWidth),
		uintptr(WindowHeight),
		0,
		0,
		hInst,
		0,
	)
	if hwnd == 0 {
		return createErr
	}
	w.hwnd = hwnd

	w.redraw()
	procShowWindow.Call(hwnd, swShow)

	var msg msgW
	for {
		ret, _, _ := procGetMessageW.Call(uintptr(unsafe.Pointer(&msg)), 0, 0, 0)
		if int32(ret) <= 0 {
			break
		}
		procTranslateMessage.Call(uintptr(unsafe.Pointer(&msg)))
		procDispatchMessageW.Call(uintptr(unsafe.Pointer(&msg)))
	}
	return nil
}

func loadEmbeddedIcon(hInst uintptr, smW, smH int32) uintptr {
	cx, _, _ := procGetSystemMetrics.Call(uintptr(smW))
	cy, _, _ := procGetSystemMetrics.Call(uintptr(smH))
	h, _, _ := procLoadImageW.Call(hInst, 1, imageIcon, cx, cy, 0)
	return h
}

func enableDPIAwareness() {
	// DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 = (DPI_AWARENESS_CONTEXT)-4
	const perMonitorV2 = ^uintptr(3)
	if err := procSetProcessDpiAwarenessContext.Find(); err == nil {
		r, _, _ := procSetProcessDpiAwarenessContext.Call(perMonitorV2)
		if r != 0 {
			return
		}
	}
	if err := procSetProcessDPIAware.Find(); err == nil {
		procSetProcessDPIAware.Call()
	}
}

func centeredWindowPos() (int32, int32) {
	var wa rect
	ret, _, _ := procSystemParametersInfoW.Call(spiGetWorkArea, 0, uintptr(unsafe.Pointer(&wa)), 0)
	if ret == 0 {
		return 160, 100
	}
	x := wa.Left + (wa.Right-wa.Left-WindowWidth)/2
	y := wa.Top + (wa.Bottom-wa.Top-WindowHeight)/2
	return x, y
}

func (w *Window) initDIB() error {
	screenDC, _, _ := procGetDC.Call(0)
	memDC, _, dcErr := procCreateCompatibleDC.Call(screenDC)
	procReleaseDC.Call(0, screenDC)
	if memDC == 0 {
		return dcErr
	}

	bi := bitmapInfo{
		BmiHeader: bitmapInfoHeader{
			BiSize:        uint32(unsafe.Sizeof(bitmapInfoHeader{})),
			BiWidth:       WindowWidth,
			BiHeight:      -WindowHeight, // negative = top-down DIB
			BiPlanes:      1,
			BiBitCount:    32,
			BiCompression: biRGB,
		},
	}

	var bits unsafe.Pointer
	hBmp, _, bmpErr := procCreateDIBSection.Call(
		memDC,
		uintptr(unsafe.Pointer(&bi)),
		uintptr(dibRGBColors),
		uintptr(unsafe.Pointer(&bits)),
		0,
		0,
	)
	if hBmp == 0 || bits == nil {
		procDeleteDC.Call(memDC)
		return bmpErr
	}

	oldBmp, _, _ := procSelectObject.Call(memDC, hBmp)
	w.memDC = memDC
	w.hBmp = hBmp
	w.oldBmp = oldBmp
	w.dibBytes = unsafe.Slice((*byte)(bits), WindowWidth*WindowHeight*4)
	return nil
}

func (w *Window) freeDIB() {
	if w.memDC != 0 {
		if w.oldBmp != 0 {
			procSelectObject.Call(w.memDC, w.oldBmp)
			w.oldBmp = 0
		}
		if w.hBmp != 0 {
			procDeleteObject.Call(w.hBmp)
			w.hBmp = 0
		}
		procDeleteDC.Call(w.memDC)
		w.memDC = 0
	}
	w.dibBytes = nil
}

func (w *Window) redraw() {
	if w.hwnd == 0 || len(w.dibBytes) == 0 {
		return
	}
	RenderFrame(w.canvas, w.state, w.pillFont, w.cfg.Hooks)
	w.canvas.ToPremulBGRA(w.dibBytes)

	sz := size{CX: WindowWidth, CY: WindowHeight}
	srcPt := point{X: 0, Y: 0}
	blend := blendFunction{
		BlendOp:             acSrcOver,
		BlendFlags:          0,
		SourceConstantAlpha: 255,
		AlphaFormat:         acSrcAlpha,
	}
	procUpdateLayeredWindow.Call(
		w.hwnd,
		0,
		0,
		uintptr(unsafe.Pointer(&sz)),
		w.memDC,
		uintptr(unsafe.Pointer(&srcPt)),
		0,
		uintptr(unsafe.Pointer(&blend)),
		uintptr(ulwAlpha),
	)
}

func (w *Window) startHoverAnim(hovered bool) {
	target := 0.0
	if hovered {
		target = 1.0
	}
	if w.state.PillHoverT == target && !w.animActive {
		return
	}
	w.animFrom = w.state.PillHoverT
	w.animTo = target
	w.animStart = time.Now()
	w.animActive = true
	procSetTimer.Call(w.hwnd, timerIDHover, 16, 0)
}

func (w *Window) stepHoverAnim() {
	if !w.animActive {
		procKillTimer.Call(w.hwnd, timerIDHover)
		return
	}
	elapsed := float64(time.Since(w.animStart).Milliseconds())
	p := gfx.Clamp01(elapsed / float64(HoverAnimDurationMs))
	eased := 1.0 - math.Pow(1.0-p, 3)
	w.state.PillHoverT = w.animFrom + (w.animTo-w.animFrom)*eased
	if p >= 1.0 {
		w.state.PillHoverT = w.animTo
		w.animActive = false
		procKillTimer.Call(w.hwnd, timerIDHover)
	}
	w.redraw()
}

func (w *Window) ensureTrackLeave() {
	if w.trackingLeave {
		return
	}
	tme := trackMouseEvent{
		CbSize:    uint32(unsafe.Sizeof(trackMouseEvent{})),
		DwFlags:   tmeLeave,
		HwndTrack: w.hwnd,
	}
	ret, _, _ := procTrackMouseEvent.Call(uintptr(unsafe.Pointer(&tme)))
	if ret != 0 {
		w.trackingLeave = true
	}
}

func (w *Window) isInteractiveAt(x, y float64) bool {
	if HitTestClose(x, y) || HitTestPill(x, y, w.state.PillPressed) {
		return true
	}
	if w.cfg.Hooks.HitTestContent != nil && w.cfg.Hooks.HitTestContent(x, y, ContentRect) {
		return true
	}
	return false
}

func clientCoords(lParam uintptr) (float64, float64) {
	x := float64(int16(lParam & 0xFFFF))
	y := float64(int16((lParam >> 16) & 0xFFFF))
	return x, y
}

func wndProc(hwnd uintptr, msg uint32, wParam, lParam uintptr) uintptr {
	w := activeWindow
	if w == nil || (w.hwnd != 0 && w.hwnd != hwnd) {
		r, _, _ := procDefWindowProcW.Call(hwnd, uintptr(msg), wParam, lParam)
		return r
	}

	switch msg {
	case wmEraseBkgnd:
		return 1

	case wmSetCursor:
		if uint16(lParam&0xFFFF) == htClient {
			var pt point
			procGetCursorPos.Call(uintptr(unsafe.Pointer(&pt)))
			procScreenToClient.Call(hwnd, uintptr(unsafe.Pointer(&pt)))
			if w.isInteractiveAt(float64(pt.X), float64(pt.Y)) {
				procSetCursor.Call(w.cursorHand)
			} else {
				procSetCursor.Call(w.cursorArrow)
			}
			return 1
		}

	case wmKeyDown:
		if wParam == vkEscape {
			procDestroyWindow.Call(hwnd)
			return 0
		}

	case wmTimer:
		if wParam == timerIDHover {
			w.stepHoverAnim()
			return 0
		}

	case wmLButtonDown:
		x, y := clientCoords(lParam)
		if HitTestClose(x, y) {
			w.capturingClose = true
			w.state.ClosePressed = true
			w.state.CloseHovered = true
			procSetCapture.Call(hwnd)
			w.redraw()
			return 0
		}
		if HitTestHeaderDrag(x, y) {
			w.dragging = true
			procGetCursorPos.Call(uintptr(unsafe.Pointer(&w.dragStartCursor)))
			procGetWindowRect.Call(hwnd, uintptr(unsafe.Pointer(&w.dragStartWin)))
			procSetCapture.Call(hwnd)
			return 0
		}
		if HitTestPill(x, y, false) {
			w.capturingPill = true
			w.state.PillPressed = true
			w.state.PillHovered = true
			procSetCapture.Call(hwnd)
			w.redraw()
			return 0
		}
		if w.cfg.Hooks.OnContentDown != nil && w.cfg.Hooks.OnContentDown(x, y, ContentRect) {
			w.redraw()
			return 0
		}
		return 0

	case wmMouseMove:
		w.ensureTrackLeave()
		if w.dragging {
			var cur point
			procGetCursorPos.Call(uintptr(unsafe.Pointer(&cur)))
			nx := w.dragStartWin.Left + (cur.X - w.dragStartCursor.X)
			ny := w.dragStartWin.Top + (cur.Y - w.dragStartCursor.Y)
			procSetWindowPos.Call(
				hwnd,
				0,
				uintptr(nx),
				uintptr(ny),
				0,
				0,
				uintptr(swpNoSize|swpNoZOrder|swpNoActivate),
			)
			return 0
		}

		x, y := clientCoords(lParam)
		needRedraw := false

		if w.capturingClose {
			inside := HitTestClose(x, y)
			if inside != w.state.ClosePressed || inside != w.state.CloseHovered {
				w.state.ClosePressed = inside
				w.state.CloseHovered = inside
				needRedraw = true
			}
		} else if w.capturingPill {
			inside := HitTestPill(x, y, false)
			if inside != w.state.PillPressed || inside != w.state.PillHovered {
				w.state.PillPressed = inside
				w.state.PillHovered = inside
				needRedraw = true
			}
		} else {
			closeHov := HitTestClose(x, y)
			pillHov := HitTestPill(x, y, false)
			if closeHov != w.state.CloseHovered {
				w.state.CloseHovered = closeHov
				needRedraw = true
			}
			if pillHov != w.state.PillHovered {
				w.state.PillHovered = pillHov
				w.startHoverAnim(pillHov)
			}
			if w.cfg.Hooks.OnContentMove != nil && w.cfg.Hooks.OnContentMove(x, y, ContentRect) {
				needRedraw = true
			}
		}

		if needRedraw {
			w.redraw()
		}
		return 0

	case wmLButtonUp:
		x, y := clientCoords(lParam)
		if w.dragging {
			w.dragging = false
			procReleaseCapture.Call()
			return 0
		}
		if w.capturingClose {
			shouldClose := HitTestClose(x, y)
			w.capturingClose = false
			w.state.ClosePressed = false
			w.state.CloseHovered = shouldClose
			procReleaseCapture.Call()
			if shouldClose {
				procDestroyWindow.Call(hwnd)
				return 0
			}
			w.redraw()
			return 0
		}
		if w.capturingPill {
			clicked := HitTestPill(x, y, false)
			w.capturingPill = false
			w.state.PillPressed = false
			w.state.PillHovered = clicked
			w.startHoverAnim(clicked)
			procReleaseCapture.Call()
			w.redraw()
			if clicked && w.cfg.OnPillClick != nil {
				w.cfg.OnPillClick()
			}
			return 0
		}
		if w.cfg.Hooks.OnContentUp != nil && w.cfg.Hooks.OnContentUp(x, y, ContentRect) {
			w.redraw()
			return 0
		}
		return 0

	case wmMouseLeave:
		w.trackingLeave = false
		needRedraw := false
		if !w.capturingClose && w.state.CloseHovered {
			w.state.CloseHovered = false
			needRedraw = true
		}
		if !w.capturingPill && w.state.PillHovered {
			w.state.PillHovered = false
			w.startHoverAnim(false)
		}
		if needRedraw {
			w.redraw()
		}
		return 0

	case wmCaptureChanged:
		needRedraw := false
		w.dragging = false
		if w.capturingClose || w.state.ClosePressed {
			w.capturingClose = false
			w.state.ClosePressed = false
			needRedraw = true
		}
		if w.capturingPill || w.state.PillPressed {
			w.capturingPill = false
			w.state.PillPressed = false
			needRedraw = true
		}
		if needRedraw {
			w.redraw()
		}
		return 0

	case wmDestroy:
		if w.animActive {
			w.animActive = false
			procKillTimer.Call(hwnd, timerIDHover)
		}
		procPostQuitMessage.Call(0)
		return 0
	}

	r, _, _ := procDefWindowProcW.Call(hwnd, uintptr(msg), wParam, lParam)
	return r
}
