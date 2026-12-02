//go:build windows

package popup

import (
	"math"
	"runtime"
	"syscall"
	"time"
	"unsafe"

	"golang.org/x/sys/windows"

	"gogui/gfx"
)

var (
	user32   = windows.NewLazySystemDLL("user32.dll")
	gdi32    = windows.NewLazySystemDLL("gdi32.dll")
	kernel32 = windows.NewLazySystemDLL("kernel32.dll")
	winmm    = windows.NewLazySystemDLL("winmm.dll")

	procSetProcessDpiAwarenessContext = user32.NewProc("SetProcessDpiAwarenessContext")
	procSetProcessDPIAware            = user32.NewProc("SetProcessDPIAware")
	procGetDpiForWindow               = user32.NewProc("GetDpiForWindow")
	procGetDpiForSystem               = user32.NewProc("GetDpiForSystem")
	procMonitorFromWindow             = user32.NewProc("MonitorFromWindow")
	procGetMonitorInfoW               = user32.NewProc("GetMonitorInfoW")
	procRegisterClassExW              = user32.NewProc("RegisterClassExW")
	procCreateWindowExW               = user32.NewProc("CreateWindowExW")
	procDefWindowProcW                = user32.NewProc("DefWindowProcW")
	procDestroyWindow                 = user32.NewProc("DestroyWindow")
	procPostQuitMessage               = user32.NewProc("PostQuitMessage")
	procGetMessageW                   = user32.NewProc("GetMessageW")
	procPeekMessageW                  = user32.NewProc("PeekMessageW")
	procTranslateMessage              = user32.NewProc("TranslateMessage")
	procDispatchMessageW              = user32.NewProc("DispatchMessageW")
	procUpdateLayeredWindow           = user32.NewProc("UpdateLayeredWindow")
	procSetWindowPos                  = user32.NewProc("SetWindowPos")
	procGetWindowRect                 = user32.NewProc("GetWindowRect")
	procCopyRect                      = user32.NewProc("CopyRect")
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
	procSetForegroundWindow           = user32.NewProc("SetForegroundWindow")
	procSetFocus                      = user32.NewProc("SetFocus")

	procCreateCompatibleDC = gdi32.NewProc("CreateCompatibleDC")
	procDeleteDC           = gdi32.NewProc("DeleteDC")
	procCreateDIBSection   = gdi32.NewProc("CreateDIBSection")
	procSelectObject       = gdi32.NewProc("SelectObject")
	procDeleteObject       = gdi32.NewProc("DeleteObject")
	procGetDeviceCaps      = gdi32.NewProc("GetDeviceCaps")

	procGetModuleHandleW = kernel32.NewProc("GetModuleHandleW")

	procTimeBeginPeriod = winmm.NewProc("timeBeginPeriod")
	procTimeEndPeriod   = winmm.NewProc("timeEndPeriod")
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
	wmDpiChanged     = 0x02E0

	vkEscape = 0x1B
	vkSpace  = 0x20
	vkHome   = 0x24
	vkLeft   = 0x25
	vkUp     = 0x26
	vkRight  = 0x27
	vkDown   = 0x28

	htClient = 1

	swShow = 5

	swpNoSize     = 0x0001
	swpNoMove     = 0x0002
	swpNoZOrder   = 0x0004
	swpNoActivate = 0x0010

	monitorDefaultToNearest = 2
	logPixelsX              = 88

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

	pmNoRemove = 0x0000
	pmRemove   = 0x0001

	timerIDFrame    = 1
	frameIntervalMs = 15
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

type monitorInfo struct {
	CbSize    uint32
	RcMonitor rect
	RcWork    rect
	DwFlags   uint32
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
	Title        string
	PillLabel    string
	HeaderLabels func() (month, year string)
	OnPrevMonth  func()
	OnNextMonth  func()
	OnPrevYear   func()
	OnNextYear   func()
	OnPillClick  func()
	OnUpdate     func(now time.Time) bool
	Hooks        ContentHooks
}

// Window manages the native Win32 layered popup window and event loop.
type Window struct {
	cfg      Config
	hwnd     uintptr
	memDC    uintptr
	hBmp     uintptr
	oldBmp   uintptr
	dibBytes []byte

	canvas     *gfx.Canvas
	baseCanvas *gfx.Canvas
	fonts      Fonts

	dpi   uint32
	scale float64
	physW int
	physH int

	cursorArrow uintptr
	cursorHand  uintptr

	state RenderState

	dragging        bool
	dragStartCursor point
	dragStartWin    rect

	capturingClose bool
	capturingPrev  bool
	capturingNext  bool
	capturingPill  bool

	trackingLeave bool

	animActive       bool
	animStart        time.Time
	animFrom         float64
	animTo           float64
	animLoopActive   bool
	frameTimerActive bool
	periodActive     bool
}

var activeWindow *Window

// Run creates, displays, and runs the frameless layered popup window until closed.
func Run(cfg Config) error {
	runtime.LockOSThread()
	defer runtime.UnlockOSThread()

	enableDPIAwareness()

	if cfg.Title == "" {
		cfg.Title = "GoGUI"
	}
	if cfg.PillLabel == "" {
		cfg.PillLabel = "Today"
	}

	w := &Window{
		cfg:   cfg,
		scale: 1.0,
		state: RenderState{
			PillLabel: cfg.PillLabel,
		},
	}
	activeWindow = w
	defer func() {
		w.stopFrameTimer()
		activeWindow = nil
	}()
	defer func() { w.fonts.Close() }()
	defer w.freeDIB()

	w.cursorArrow, _, _ = procLoadCursorW.Call(0, uintptr(idcArrow))
	w.cursorHand, _, _ = procLoadCursorW.Call(0, uintptr(idcHand))

	hInst, _, _ := procGetModuleHandleW.Call(0)
	className, err := syscall.UTF16PtrFromString("GoGUILayeredPopup")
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

	initDPI := querySystemDPI()
	initW, initH := ScaledWindowSize(initDPI)
	startX, startY := centeredWorkAreaPos(0, int32(initW), int32(initH))
	hwnd, _, createErr := procCreateWindowExW.Call(
		uintptr(wsExLayered),
		uintptr(unsafe.Pointer(className)),
		uintptr(unsafe.Pointer(winTitle)),
		uintptr(wsPopup),
		uintptr(startX),
		uintptr(startY),
		uintptr(initW),
		uintptr(initH),
		0,
		0,
		hInst,
		0,
	)
	if hwnd == 0 {
		return createErr
	}
	w.hwnd = hwnd

	actualDPI := queryWindowDPI(hwnd)
	if err := w.applyDPI(actualDPI); err != nil {
		procDestroyWindow.Call(hwnd)
		return err
	}
	if w.physW != initW || w.physH != initH || actualDPI != initDPI {
		nx, ny := centeredWorkAreaPos(hwnd, int32(w.physW), int32(w.physH))
		procSetWindowPos.Call(
			hwnd,
			0,
			uintptr(nx),
			uintptr(ny),
			uintptr(w.physW),
			uintptr(w.physH),
			uintptr(swpNoZOrder|swpNoActivate),
		)
	}

	w.redraw()
	procShowWindow.Call(hwnd, swShow)
	procSetForegroundWindow.Call(hwnd)
	procSetFocus.Call(hwnd)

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

func querySystemDPI() uint32 {
	if err := procGetDpiForSystem.Find(); err == nil {
		r, _, _ := procGetDpiForSystem.Call()
		if r > 0 {
			return uint32(r)
		}
	}
	screenDC, _, _ := procGetDC.Call(0)
	if screenDC != 0 {
		dpi, _, _ := procGetDeviceCaps.Call(screenDC, logPixelsX)
		procReleaseDC.Call(0, screenDC)
		if dpi > 0 {
			return uint32(dpi)
		}
	}
	return 96
}

func queryWindowDPI(hwnd uintptr) uint32 {
	if hwnd != 0 {
		if err := procGetDpiForWindow.Find(); err == nil {
			r, _, _ := procGetDpiForWindow.Call(hwnd)
			if r > 0 {
				return uint32(r)
			}
		}
	}
	return querySystemDPI()
}

func centeredWorkAreaPos(hwnd uintptr, physW, physH int32) (int32, int32) {
	var wa rect
	gotWorkArea := false
	if hwnd != 0 && procMonitorFromWindow.Find() == nil && procGetMonitorInfoW.Find() == nil {
		hMon, _, _ := procMonitorFromWindow.Call(hwnd, monitorDefaultToNearest)
		if hMon != 0 {
			var mi monitorInfo
			mi.CbSize = uint32(unsafe.Sizeof(mi))
			ret, _, _ := procGetMonitorInfoW.Call(hMon, uintptr(unsafe.Pointer(&mi)))
			if ret != 0 {
				wa = mi.RcWork
				gotWorkArea = true
			}
		}
	}
	if !gotWorkArea {
		ret, _, _ := procSystemParametersInfoW.Call(spiGetWorkArea, 0, uintptr(unsafe.Pointer(&wa)), 0)
		if ret == 0 {
			return 160, 100
		}
	}
	x := wa.Left + (wa.Right-wa.Left-physW)/2
	y := wa.Top + (wa.Bottom-wa.Top-physH)/2
	return x, y
}

func createDIB(physW, physH int) (memDC, hBmp, oldBmp uintptr, dibBytes []byte, err error) {
	screenDC, _, _ := procGetDC.Call(0)
	memDC, _, dcErr := procCreateCompatibleDC.Call(screenDC)
	procReleaseDC.Call(0, screenDC)
	if memDC == 0 {
		return 0, 0, 0, nil, dcErr
	}

	bi := bitmapInfo{
		BmiHeader: bitmapInfoHeader{
			BiSize:        uint32(unsafe.Sizeof(bitmapInfoHeader{})),
			BiWidth:       int32(physW),
			BiHeight:      -int32(physH), // negative = top-down DIB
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
		return 0, 0, 0, nil, bmpErr
	}

	oldBmp, _, _ = procSelectObject.Call(memDC, hBmp)
	dibBytes = unsafe.Slice((*byte)(bits), physW*physH*4)
	return memDC, hBmp, oldBmp, dibBytes, nil
}

func (w *Window) applyDPI(dpi uint32) error {
	if dpi == 0 {
		dpi = 96
	}
	if w.dpi == dpi && w.canvas != nil && w.baseCanvas != nil && len(w.dibBytes) > 0 {
		return nil
	}

	scale := ScaleForDPI(dpi)
	physW, physH := ScaledWindowSize(dpi)

	fonts, err := LoadFontsForDPI(float64(dpi))
	if err != nil {
		return err
	}

	memDC, hBmp, oldBmp, dibBytes, err := createDIB(physW, physH)
	if err != nil {
		fonts.Close()
		return err
	}

	baseCanvas := gfx.NewScaledCanvas(physW, physH, scale)
	RenderBaseWithHooks(baseCanvas, w.cfg.Hooks)
	canvas := gfx.NewScaledCanvas(physW, physH, scale)

	w.freeDIB()
	w.fonts.Close()

	w.memDC = memDC
	w.hBmp = hBmp
	w.oldBmp = oldBmp
	w.dibBytes = dibBytes
	w.fonts = fonts
	w.baseCanvas = baseCanvas
	w.canvas = canvas
	w.dpi = dpi
	w.scale = scale
	w.physW = physW
	w.physH = physH

	if w.cfg.Hooks.OnDPIChanged != nil {
		w.cfg.Hooks.OnDPIChanged(dpi)
	}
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
	if w.hwnd == 0 || len(w.dibBytes) == 0 || w.physW <= 0 || w.physH <= 0 {
		return
	}
	w.state.Now = time.Now()
	if w.cfg.HeaderLabels != nil {
		w.state.HeaderMonth, w.state.HeaderYear = w.cfg.HeaderLabels()
	}
	RenderWithDynamicBase(w.canvas, w.baseCanvas, w.state, w.fonts, w.cfg.Hooks)
	w.canvas.ToPremulBGRA(w.dibBytes)

	sz := size{CX: int32(w.physW), CY: int32(w.physH)}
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

func (w *Window) setHighResTimer(active bool) {
	if active == w.periodActive {
		return
	}
	if active {
		_ = procTimeBeginPeriod.Find()
		if r, _, _ := procTimeBeginPeriod.Call(1); r == 0 {
			w.periodActive = true
		}
	} else {
		procTimeEndPeriod.Call(1)
		w.periodActive = false
	}
}

func (w *Window) stopFrameTimer() {
	if w.frameTimerActive && w.hwnd != 0 {
		procKillTimer.Call(w.hwnd, timerIDFrame)
	}
	w.frameTimerActive = false
	w.animActive = false
	w.animLoopActive = false
	w.setHighResTimer(false)
}

func (w *Window) syncAnimLoop() {
	if w.hwnd == 0 {
		return
	}
	needAnim := false
	if w.cfg.OnUpdate != nil {
		needAnim = w.cfg.OnUpdate(time.Now())
	}
	w.animLoopActive = needAnim
	needTimer := w.animActive || w.animLoopActive
	if needTimer && !w.frameTimerActive {
		w.frameTimerActive = true
		w.setHighResTimer(true)
		procSetTimer.Call(w.hwnd, timerIDFrame, frameIntervalMs, 0)
	} else if !needTimer && w.frameTimerActive {
		w.frameTimerActive = false
		procKillTimer.Call(w.hwnd, timerIDFrame)
		w.setHighResTimer(false)
	}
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
	w.syncAnimLoop()
}

func (w *Window) stepHoverState() bool {
	if !w.animActive {
		return false
	}
	elapsed := float64(time.Since(w.animStart).Milliseconds())
	p := gfx.Clamp01(elapsed / float64(HoverAnimDurationMs))
	eased := 1.0 - math.Pow(1.0-p, 3)
	w.state.PillHoverT = w.animFrom + (w.animTo-w.animFrom)*eased
	if p >= 1.0 {
		w.state.PillHoverT = w.animTo
		w.animActive = false
	}
	return true
}

func (w *Window) applyNavKey(vk uintptr) bool {
	switch vk {
	case vkLeft:
		if w.cfg.OnPrevMonth != nil {
			w.cfg.OnPrevMonth()
			return true
		}
	case vkRight:
		if w.cfg.OnNextMonth != nil {
			w.cfg.OnNextMonth()
			return true
		}
	case vkUp:
		if w.cfg.OnNextYear != nil {
			w.cfg.OnNextYear()
			return true
		}
	case vkDown:
		if w.cfg.OnPrevYear != nil {
			w.cfg.OnPrevYear()
			return true
		}
	}
	return false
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
	if HitTestClose(x, y) || HitTestPrevMonth(x, y) || HitTestNextMonth(x, y) || HitTestPill(x, y, w.state.PillPressed) {
		return true
	}
	if w.cfg.Hooks.HitTestContent != nil && w.cfg.Hooks.HitTestContent(x, y, ContentRect) {
		return true
	}
	return false
}

func updateCaptureState(inside bool, pressed, hovered *bool) bool {
	if inside == *pressed && inside == *hovered {
		return false
	}
	*pressed = inside
	*hovered = inside
	return true
}

func (w *Window) logicalClientCoords(lParam uintptr) (float64, float64) {
	x := float64(int16(lParam & 0xFFFF))
	y := float64(int16((lParam >> 16) & 0xFFFF))
	s := w.scale
	if s <= 0 {
		s = 1.0
	}
	return x / s, y / s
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

	case wmDpiChanged:
		newDPI := uint32(wParam & 0xFFFF)
		if newDPI == 0 {
			newDPI = queryWindowDPI(hwnd)
		}
		var suggested rect
		hasSuggested := false
		if lParam != 0 {
			if ret, _, _ := procCopyRect.Call(uintptr(unsafe.Pointer(&suggested)), lParam); ret != 0 {
				hasSuggested = true
			}
		}
		if err := w.applyDPI(newDPI); err == nil {
			if hasSuggested {
				procSetWindowPos.Call(
					hwnd,
					0,
					uintptr(suggested.Left),
					uintptr(suggested.Top),
					uintptr(w.physW),
					uintptr(w.physH),
					uintptr(swpNoZOrder|swpNoActivate),
				)
			} else {
				procSetWindowPos.Call(
					hwnd,
					0,
					0,
					0,
					uintptr(w.physW),
					uintptr(w.physH),
					uintptr(swpNoMove|swpNoZOrder|swpNoActivate),
				)
			}
			if w.dragging {
				procGetCursorPos.Call(uintptr(unsafe.Pointer(&w.dragStartCursor)))
				procGetWindowRect.Call(hwnd, uintptr(unsafe.Pointer(&w.dragStartWin)))
			}
			w.redraw()
		}
		return 0

	case wmSetCursor:
		if uint16(lParam&0xFFFF) == htClient {
			var pt point
			procGetCursorPos.Call(uintptr(unsafe.Pointer(&pt)))
			procScreenToClient.Call(hwnd, uintptr(unsafe.Pointer(&pt)))
			s := w.scale
			if s <= 0 {
				s = 1.0
			}
			if w.isInteractiveAt(float64(pt.X)/s, float64(pt.Y)/s) {
				procSetCursor.Call(w.cursorHand)
			} else {
				procSetCursor.Call(w.cursorArrow)
			}
			return 1
		}

	case wmKeyDown:
		isRepeat := (lParam & (1 << 30)) != 0
		switch wParam {
		case vkEscape:
			procDestroyWindow.Call(hwnd)
			return 0
		case vkSpace, vkHome:
			if !isRepeat && w.cfg.OnPillClick != nil {
				w.cfg.OnPillClick()
				w.syncAnimLoop()
				w.redraw()
			}
			return 0
		case vkLeft, vkRight, vkUp, vkDown:
			changed := w.applyNavKey(wParam)
			var nextMsg msgW
		keyCoalesceLoop:
			for {
				peeked, _, _ := procPeekMessageW.Call(uintptr(unsafe.Pointer(&nextMsg)), hwnd, 0, 0, pmNoRemove)
				if peeked == 0 || nextMsg.Message != wmKeyDown {
					break
				}
				switch nextMsg.WParam {
				case vkLeft, vkRight, vkUp, vkDown:
					rem, _, _ := procPeekMessageW.Call(uintptr(unsafe.Pointer(&nextMsg)), hwnd, 0, 0, pmRemove)
					if rem == 0 {
						break keyCoalesceLoop
					}
					if w.applyNavKey(nextMsg.WParam) {
						changed = true
					}
				default:
					break keyCoalesceLoop
				}
			}
			if changed {
				w.syncAnimLoop()
				w.redraw()
			}
			return 0
		}

	case wmTimer:
		if wParam == timerIDFrame {
			w.stepHoverState()
			w.syncAnimLoop()
			w.redraw()
			return 0
		}

	case wmLButtonDown:
		x, y := w.logicalClientCoords(lParam)
		if HitTestClose(x, y) {
			w.capturingClose = true
			w.state.ClosePressed = true
			w.state.CloseHovered = true
			procSetCapture.Call(hwnd)
			w.redraw()
			return 0
		}
		if HitTestPrevMonth(x, y) {
			w.capturingPrev = true
			w.state.PrevPressed = true
			w.state.PrevHovered = true
			procSetCapture.Call(hwnd)
			w.redraw()
			return 0
		}
		if HitTestNextMonth(x, y) {
			w.capturingNext = true
			w.state.NextPressed = true
			w.state.NextHovered = true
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
			w.syncAnimLoop()
			w.redraw()
			return 0
		}
		return 0

	case wmMouseMove:
		w.ensureTrackLeave()
		var nextMsg msgW
		for {
			peeked, _, _ := procPeekMessageW.Call(uintptr(unsafe.Pointer(&nextMsg)), hwnd, 0, 0, pmNoRemove)
			if peeked == 0 || nextMsg.Message != wmMouseMove {
				break
			}
			rem, _, _ := procPeekMessageW.Call(uintptr(unsafe.Pointer(&nextMsg)), hwnd, 0, 0, pmRemove)
			if rem == 0 {
				break
			}
			lParam = nextMsg.LParam
		}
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

		x, y := w.logicalClientCoords(lParam)
		needRedraw := false

		switch {
		case w.capturingClose:
			needRedraw = updateCaptureState(HitTestClose(x, y), &w.state.ClosePressed, &w.state.CloseHovered)
		case w.capturingPrev:
			needRedraw = updateCaptureState(HitTestPrevMonth(x, y), &w.state.PrevPressed, &w.state.PrevHovered)
		case w.capturingNext:
			needRedraw = updateCaptureState(HitTestNextMonth(x, y), &w.state.NextPressed, &w.state.NextHovered)
		case w.capturingPill:
			needRedraw = updateCaptureState(HitTestPill(x, y, false), &w.state.PillPressed, &w.state.PillHovered)
		default:
			if hov := HitTestClose(x, y); hov != w.state.CloseHovered {
				w.state.CloseHovered = hov
				needRedraw = true
			}
			if hov := HitTestPrevMonth(x, y); hov != w.state.PrevHovered {
				w.state.PrevHovered = hov
				needRedraw = true
			}
			if hov := HitTestNextMonth(x, y); hov != w.state.NextHovered {
				w.state.NextHovered = hov
				needRedraw = true
			}
			if pillHov := HitTestPill(x, y, false); pillHov != w.state.PillHovered {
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
		x, y := w.logicalClientCoords(lParam)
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
		if w.capturingPrev {
			clicked := HitTestPrevMonth(x, y)
			w.capturingPrev = false
			w.state.PrevPressed = false
			w.state.PrevHovered = clicked
			procReleaseCapture.Call()
			if clicked && w.cfg.OnPrevMonth != nil {
				w.cfg.OnPrevMonth()
			}
			w.syncAnimLoop()
			w.redraw()
			return 0
		}
		if w.capturingNext {
			clicked := HitTestNextMonth(x, y)
			w.capturingNext = false
			w.state.NextPressed = false
			w.state.NextHovered = clicked
			procReleaseCapture.Call()
			if clicked && w.cfg.OnNextMonth != nil {
				w.cfg.OnNextMonth()
			}
			w.syncAnimLoop()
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
			if clicked && w.cfg.OnPillClick != nil {
				w.cfg.OnPillClick()
			}
			w.syncAnimLoop()
			w.redraw()
			return 0
		}
		if w.cfg.Hooks.OnContentUp != nil && w.cfg.Hooks.OnContentUp(x, y, ContentRect) {
			w.syncAnimLoop()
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
		if !w.capturingPrev && w.state.PrevHovered {
			w.state.PrevHovered = false
			needRedraw = true
		}
		if !w.capturingNext && w.state.NextHovered {
			w.state.NextHovered = false
			needRedraw = true
		}
		if !w.capturingPill && w.state.PillHovered {
			w.state.PillHovered = false
			w.startHoverAnim(false)
		}
		if w.cfg.Hooks.OnContentLeave != nil && w.cfg.Hooks.OnContentLeave() {
			needRedraw = true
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
		if w.capturingPrev || w.state.PrevPressed {
			w.capturingPrev = false
			w.state.PrevPressed = false
			needRedraw = true
		}
		if w.capturingNext || w.state.NextPressed {
			w.capturingNext = false
			w.state.NextPressed = false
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
		w.stopFrameTimer()
		procPostQuitMessage.Call(0)
		return 0
	}

	r, _, _ := procDefWindowProcW.Call(hwnd, uintptr(msg), wParam, lParam)
	return r
}
