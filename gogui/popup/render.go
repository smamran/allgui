package popup

import (
	"math"
	"os"
	"path/filepath"
	"sync"
	"time"

	"golang.org/x/image/font"
	"golang.org/x/image/font/opentype"

	"gogui/gfx"
)

// RenderState captures the dynamic interactive visual state for a single frame.
type RenderState struct {
	CloseHovered bool
	ClosePressed bool
	PrevHovered  bool
	PrevPressed  bool
	NextHovered  bool
	NextPressed  bool
	PillHovered  bool
	PillPressed  bool
	// PillHoverT animates smoothly in [0, 1] (~140ms) between normal and hover colors.
	PillHoverT  float64
	PillLabel   string
	HeaderMonth string
	HeaderYear  string
	Now         time.Time
}

// ContentHooks exposes modular hooks for rendering and hit-testing inside ContentRect (56, 140, 380, 385).
type ContentHooks struct {
	PaintContent        func(canvas *gfx.Canvas, contentRect gfx.Rect, state RenderState)
	PaintStaticContent  func(canvas *gfx.Canvas, contentRect gfx.Rect)
	PaintDynamicContent func(canvas *gfx.Canvas, contentRect gfx.Rect, state RenderState)
	HitTestContent      func(x, y float64, contentRect gfx.Rect) bool
	OnContentDown       func(x, y float64, contentRect gfx.Rect) bool
	OnContentMove       func(x, y float64, contentRect gfx.Rect) bool
	OnContentUp         func(x, y float64, contentRect gfx.Rect) bool
	OnContentLeave      func() bool
	OnDPIChanged        func(dpi uint32)
}

// Fonts holds the preloaded TrueType font faces used across the popup chrome.
type Fonts struct {
	Pill  font.Face
	Month font.Face
	Year  font.Face
}

// Close releases all loaded font faces.
func (f Fonts) Close() {
	for _, face := range []font.Face{f.Pill, f.Month, f.Year} {
		if face != nil {
			face.Close()
		}
	}
}

func loadFontTTF(bold bool) (*opentype.Font, error) {
	winDir := os.Getenv("WINDIR")
	if winDir == "" {
		winDir = `C:\Windows`
	}
	var candidates []string
	if bold {
		candidates = []string{
			filepath.Join(winDir, "Fonts", "segoeuib.ttf"),
			filepath.Join(winDir, "Fonts", "seguisb.ttf"),
			filepath.Join(winDir, "Fonts", "arialbd.ttf"),
			filepath.Join(winDir, "Fonts", "arial.ttf"),
		}
	} else {
		candidates = []string{
			filepath.Join(winDir, "Fonts", "seguisb.ttf"),
			filepath.Join(winDir, "Fonts", "segoeui.ttf"),
			filepath.Join(winDir, "Fonts", "arialbd.ttf"),
			filepath.Join(winDir, "Fonts", "arial.ttf"),
		}
	}
	var fontData []byte
	var err error
	for _, p := range candidates {
		fontData, err = os.ReadFile(p)
		if err == nil {
			break
		}
	}
	if err != nil {
		return nil, err
	}
	return opentype.Parse(fontData)
}

// LoadSystemFontDPI loads a Segoe UI font face (bold or semibold) at sizePt for the target DPI.
func LoadSystemFontDPI(bold bool, sizePt, dpi float64) (font.Face, error) {
	if dpi <= 0 {
		dpi = 96.0
	}
	ttf, err := loadFontTTF(bold)
	if err != nil {
		return nil, err
	}
	return opentype.NewFace(ttf, &opentype.FaceOptions{
		Size:    sizePt,
		DPI:     dpi,
		Hinting: font.HintingFull,
	})
}

// LoadSystemFont loads a Segoe UI font face (bold or semibold) at sizePt (96 DPI).
func LoadSystemFont(bold bool, sizePt float64) (font.Face, error) {
	return LoadSystemFontDPI(bold, sizePt, 96.0)
}

// LoadPillFont loads Segoe UI Semibold at 11pt (96 DPI, ~14.67px) from Windows system fonts.
func LoadPillFont() (font.Face, error) {
	return LoadSystemFont(false, 11.0)
}

// LoadFonts loads the popup pill, month, and year font faces at 96 DPI from Windows system fonts.
func LoadFonts() (Fonts, error) {
	return LoadFontsForDPI(96.0)
}

// LoadFontsForDPI loads the popup pill, month, and year font faces scaled for the given DPI.
func LoadFontsForDPI(dpi float64) (Fonts, error) {
	if dpi <= 0 {
		dpi = 96.0
	}
	semiTTF, err := loadFontTTF(false)
	if err != nil {
		return Fonts{}, err
	}
	boldTTF, err := loadFontTTF(true)
	if err != nil {
		return Fonts{}, err
	}
	pill, err := opentype.NewFace(semiTTF, &opentype.FaceOptions{Size: 11.0, DPI: dpi, Hinting: font.HintingFull})
	if err != nil {
		return Fonts{}, err
	}
	month, err := opentype.NewFace(boldTTF, &opentype.FaceOptions{Size: 14.5, DPI: dpi, Hinting: font.HintingFull})
	if err != nil {
		pill.Close()
		return Fonts{}, err
	}
	year, err := opentype.NewFace(boldTTF, &opentype.FaceOptions{Size: 19.5, DPI: dpi, Hinting: font.HintingFull})
	if err != nil {
		pill.Close()
		month.Close()
		return Fonts{}, err
	}
	return Fonts{Pill: pill, Month: month, Year: year}, nil
}

// RenderBase renders the static popup card backdrop (shadow, dark body, crimson header, binding rings).
func RenderBase(canvas *gfx.Canvas) {
	canvas.Clear()
	paintCardShadow(canvas)
	paintMainBodyBase(canvas)
	paintRedHeader(canvas)
	paintBindingRings(canvas)
}

// RenderBaseWithHooks renders the static popup backdrop plus any static content layers hooks expose.
func RenderBaseWithHooks(canvas *gfx.Canvas, hooks ContentHooks) {
	RenderBase(canvas)
	if hooks.PaintStaticContent != nil {
		hooks.PaintStaticContent(canvas, ContentRect)
	}
}

// RenderFrame renders the complete layered popup card into canvas.
func RenderFrame(canvas *gfx.Canvas, state RenderState, pillFont font.Face, hooks ContentHooks) {
	RenderFrameWithFonts(canvas, state, Fonts{Pill: pillFont, Month: pillFont, Year: pillFont}, hooks)
}

// RenderFrameWithFonts renders the complete layered popup card using explicit header and pill fonts.
func RenderFrameWithFonts(canvas *gfx.Canvas, state RenderState, fonts Fonts, hooks ContentHooks) {
	RenderBase(canvas)
	renderOverlay(canvas, state, fonts, hooks, false)
}

// RenderWithBase copies a pre-rendered static base canvas and paints only dynamic layers on top.
func RenderWithBase(canvas, base *gfx.Canvas, state RenderState, fonts Fonts, hooks ContentHooks) {
	canvas.CopyFrom(base)
	renderOverlay(canvas, state, fonts, hooks, false)
}

// RenderWithDynamicBase copies a pre-rendered static base canvas (including PaintStaticContent) and paints dynamic layers.
func RenderWithDynamicBase(canvas, base *gfx.Canvas, state RenderState, fonts Fonts, hooks ContentHooks) {
	canvas.CopyFrom(base)
	renderOverlay(canvas, state, fonts, hooks, hooks.PaintDynamicContent != nil)
}

func renderOverlay(canvas *gfx.Canvas, state RenderState, fonts Fonts, hooks ContentHooks, useDynamicHook bool) {
	if useDynamicHook && hooks.PaintDynamicContent != nil {
		hooks.PaintDynamicContent(canvas, ContentRect, state)
	} else if hooks.PaintContent != nil {
		hooks.PaintContent(canvas, ContentRect, state)
	}
	paintHeaderControls(canvas, state, fonts)
	paintCloseButton(canvas, state)
	paintPillButton(canvas, state, fonts.Pill)
}

func paintCardShadow(canvas *gfx.Canvas) {
	const layers = 18
	const maxSpread = 24.0
	const offsetY = 10.0

	for i := layers; i >= 1; i-- {
		ratio := float64(i) / float64(layers)
		spread := maxSpread * ratio
		alpha := uint8(math.Round(math.Pow(1.0-ratio, 2) * 26.0))
		if alpha == 0 {
			continue
		}
		sr := CardRect.Expand(
			-0.85*spread,
			-0.45*spread+offsetY,
			+0.85*spread,
			+spread+offsetY,
		)
		rad := CardRadius + 0.45*spread
		canvas.FillRoundedRect(sr, gfx.UniformRadii(rad), gfx.Solid(gfx.RGBA(0, 0, 0, alpha)))
	}
}

func paintMainBodyBase(canvas *gfx.Canvas) {
	bodyRadii := gfx.Radii{BR: CardRadius, BL: CardRadius}
	bodyGrad := gfx.VerticalGradient(BodyRect.Y, BodyRect.Bottom(), []gfx.Stop{
		{Pos: 0.0, Color: gfx.Hex(0x131418)},
		{Pos: 1.0, Color: gfx.Hex(0x0B0C0F)},
	})
	canvas.FillRoundedRect(BodyRect, bodyRadii, bodyGrad)

	// 1px subtle top seam highlight at y = 124.5.
	canvas.StrokeHorizontalLine(
		BodyRect.X,
		BodyRect.Right(),
		BodyRect.Y+0.5,
		1.0,
		gfx.Solid(gfx.RGBA(255, 255, 255, 14)),
	)

	// 1px subtle inner border along left, bottom rounded arc, and right edges (0.6px inset).
	// Extend the virtual shape above BodyRect.Y so no top stroke appears, then clip to BodyRect.
	const extTop = 24.0
	insetBorderRect := gfx.Rect{
		X: BodyRect.X + 0.6,
		Y: BodyRect.Y - extTop,
		W: BodyRect.W - 1.2,
		H: BodyRect.H + extTop - 0.6,
	}
	insetRadii := gfx.Radii{BR: CardRadius - 0.6, BL: CardRadius - 0.6}
	bodyClip := gfx.RoundedRectSDF(BodyRect, bodyRadii)
	canvas.StrokeRoundedRect(
		insetBorderRect,
		insetRadii,
		1.0,
		bodyClip,
		gfx.Solid(gfx.RGBA(255, 255, 255, 20)),
	)
}

func paintRedHeader(canvas *gfx.Canvas) {
	headerRadii := gfx.Radii{TL: CardRadius, TR: CardRadius}
	headerGrad := gfx.VerticalGradient(HeaderRect.Y, HeaderRect.Bottom(), []gfx.Stop{
		{Pos: 0.00, Color: gfx.Hex(0xE53935)},
		{Pos: 0.55, Color: gfx.Hex(0xC92320)},
		{Pos: 1.00, Color: gfx.Hex(0x9B1513)},
	})
	canvas.FillRoundedRect(HeaderRect, headerRadii, headerGrad)

	// Glossy inner highlight along the top rounded curve (0.75px inset, 1.3px stroke).
	// Extend bottom below header so only the top rounded curve is stroked; taper at arc tangent y.
	const extBottom = 24.0
	glossRect := gfx.Rect{
		X: HeaderRect.X + 0.75,
		Y: HeaderRect.Y + 0.75,
		W: HeaderRect.W - 1.5,
		H: HeaderRect.H + extBottom,
	}
	glossRadii := gfx.Radii{TL: CardRadius - 0.75, TR: CardRadius - 0.75}
	headerSDF := gfx.RoundedRectSDF(HeaderRect, headerRadii)
	curveClip := func(px, py float64) float64 {
		// Clip to inside header and above the bottom of the top corner arc (with soft 1px edge).
		return math.Max(headerSDF(px, py), py-(HeaderRect.Y+CardRadius))
	}
	canvas.StrokeRoundedRect(
		glossRect,
		glossRadii,
		1.3,
		curveClip,
		gfx.Solid(gfx.RGBA(255, 255, 255, 62)),
	)

	// Bottom divider seam at y = 123.5 (1.2px stroke).
	canvas.StrokeHorizontalLine(
		HeaderRect.X,
		HeaderRect.Right(),
		HeaderRect.Bottom()-0.5,
		1.2,
		gfx.Solid(gfx.RGBA(0, 0, 0, 165)),
	)
}

func paintBindingRings(canvas *gfx.Canvas) {
	ringTop := CardRect.Y - RingProtrudeTop
	grommetY := CardRect.Y + RingPenetrate
	ringBottom := grommetY + 2.5
	ringH := ringBottom - ringTop
	ringRadii := gfx.UniformRadii(RingWidth * 0.5)

	headerClip := gfx.RoundedRectSDF(HeaderRect, gfx.Radii{TL: CardRadius, TR: CardRadius})

	for _, cx := range RingCentersX() {
		// 1. Cast shadow onto header.
		shadowRect := gfx.Rect{X: cx - 8.5, Y: CardRect.Y + 1.0, W: 18.0, H: 24.0}
		canvas.FillRoundedRectClipped(
			shadowRect,
			gfx.UniformRadii(9.0),
			headerClip,
			gfx.Solid(gfx.RGBA(0, 0, 0, 55)),
		)

		// 2. Grommet outer recessed rim (radius 12.0).
		rimRadius := 12.0
		rimGrad := gfx.VerticalGradient(grommetY-rimRadius, grommetY+rimRadius, []gfx.Stop{
			{Pos: 0.0, Color: gfx.RGBA(0, 0, 0, 110)},
			{Pos: 1.0, Color: gfx.RGBA(255, 140, 140, 42)},
		})
		canvas.FillCircle(cx, grommetY, rimRadius, rimGrad)

		// 3. Dark hole interior (radius 10.5, radial center shifted y + 1.5).
		holeGrad := gfx.RadialGradient(cx, grommetY+1.5, GrommetRadius, []gfx.Stop{
			{Pos: 0.00, Color: gfx.Hex(0x070203)},
			{Pos: 0.75, Color: gfx.Hex(0x100506)},
			{Pos: 1.00, Color: gfx.Hex(0x290708)},
		})
		canvas.FillCircle(cx, grommetY, GrommetRadius, holeGrad)

		// 4. Vertical metallic ring capsule.
		ringLeft := cx - RingWidth*0.5
		ringRect := gfx.Rect{X: ringLeft, Y: ringTop, W: RingWidth, H: ringH}
		ringClip := gfx.RoundedRectSDF(ringRect, ringRadii)

		cylGrad := gfx.HorizontalGradient(ringLeft, ringLeft+RingWidth, []gfx.Stop{
			{Pos: 0.00, Color: gfx.Hex(0x575D66)},
			{Pos: 0.18, Color: gfx.Hex(0xBDC5CE)},
			{Pos: 0.36, Color: gfx.Hex(0xF4F7FA)},
			{Pos: 0.56, Color: gfx.Hex(0x9AA2AC)},
			{Pos: 0.82, Color: gfx.Hex(0x676E78)},
			{Pos: 1.00, Color: gfx.Hex(0x3B4048)},
		})
		canvas.FillRoundedRect(ringRect, ringRadii, cylGrad)

		depthGrad := gfx.VerticalGradient(ringTop, ringBottom, []gfx.Stop{
			{Pos: 0.00, Color: gfx.RGBA(255, 255, 255, 65)},
			{Pos: 0.22, Color: gfx.RGBA(255, 255, 255, 10)},
			{Pos: 0.72, Color: gfx.RGBA(0, 0, 0, 10)},
			{Pos: 1.00, Color: gfx.RGBA(0, 0, 0, 125)},
		})
		canvas.FillRoundedRectClipped(ringRect, ringRadii, ringClip, depthGrad)

		// Specular highlight line clipped inside capsule.
		specX := ringLeft + RingWidth*0.34
		specY0 := ringTop + 3.5
		specY1 := ringBottom - 4.0
		specGrad := gfx.VerticalGradient(specY0, specY1, []gfx.Stop{
			{Pos: 0.0, Color: gfx.RGBA(255, 255, 255, 200)},
			{Pos: 0.5, Color: gfx.RGBA(255, 255, 255, 130)},
			{Pos: 1.0, Color: gfx.RGBA(255, 255, 255, 20)},
		})
		canvas.StrokeRoundCapSegment(specX, specY0, specX, specY1, 1.4, ringClip, specGrad)

		// Outer contour.
		canvas.StrokeRoundedRect(
			ringRect,
			ringRadii,
			0.9,
			nil,
			gfx.Solid(gfx.RGBA(18, 20, 24, 150)),
		)
	}
}

func paintHeaderControls(canvas *gfx.Canvas, state RenderState, fonts Fonts) {
	paintHeaderNavButton(canvas, PrevMonthRect, -1, state.PrevHovered, state.PrevPressed)
	paintHeaderNavButton(canvas, NextMonthRect, +1, state.NextHovered, state.NextPressed)

	monthFace := fonts.Month
	if monthFace == nil {
		monthFace = fonts.Pill
	}
	if state.HeaderMonth != "" && monthFace != nil {
		canvas.DrawTextCentered(MonthLabelRect.Translate(0, 1.0), monthFace, state.HeaderMonth, gfx.RGBA(0, 0, 0, 75))
		canvas.DrawTextCentered(MonthLabelRect, monthFace, state.HeaderMonth, gfx.RGBA(255, 255, 255, 248))
	}

	yearFace := fonts.Year
	if yearFace == nil {
		yearFace = monthFace
	}
	if state.HeaderYear != "" && yearFace != nil {
		canvas.DrawTextRight(YearLabelRect.Translate(0, 1.0), yearFace, state.HeaderYear, gfx.RGBA(0, 0, 0, 75))
		canvas.DrawTextRight(YearLabelRect, yearFace, state.HeaderYear, gfx.RGBA(255, 255, 255, 248))
	}
}

func paintHeaderNavButton(canvas *gfx.Canvas, r gfx.Rect, dir int, hovered, pressed bool) {
	rad := gfx.UniformRadii(HeaderNavRadius)
	if pressed {
		canvas.FillRoundedRect(r, rad, gfx.Solid(gfx.RGBA(0, 0, 0, 105)))
	} else if hovered {
		canvas.FillRoundedRect(r, rad, gfx.Solid(gfx.RGBA(0, 0, 0, 60)))
		canvas.StrokeRoundedRect(r.Inset(0.5), gfx.UniformRadii(HeaderNavRadius-0.5), 1.0, nil, gfx.Solid(gfx.RGBA(255, 255, 255, 50)))
	} else {
		canvas.FillRoundedRect(r, rad, gfx.Solid(gfx.RGBA(0, 0, 0, 28)))
		canvas.StrokeRoundedRect(r.Inset(0.5), gfx.UniformRadii(HeaderNavRadius-0.5), 1.0, nil, gfx.Solid(gfx.RGBA(255, 255, 255, 24)))
	}

	cx := r.CenterX()
	cy := r.CenterY()
	var alpha uint8 = 225
	if pressed {
		cy += 0.5
		alpha = 255
	} else if hovered {
		alpha = 255
	}
	canvas.StrokeChevron(cx, cy, 3.2, 5.4, 1.9, dir, gfx.RGBA(255, 255, 255, alpha))
}

func paintCloseButton(canvas *gfx.Canvas, state RenderState) {
	cx := CloseRect.CenterX()
	cy := CloseRect.CenterY()
	r := CloseSize * 0.5

	if state.ClosePressed {
		canvas.FillCircle(cx, cy, r, gfx.Solid(gfx.RGBA(0, 0, 0, 95)))
	} else if state.CloseHovered {
		canvas.FillCircle(cx, cy, r, gfx.Solid(gfx.RGBA(0, 0, 0, 55)))
		canvas.StrokeCircle(cx, cy, r-0.5, 1.0, gfx.Solid(gfx.RGBA(255, 255, 255, 45)))
	}

	xRect := CloseRect.Inset(CloseInset)
	var xAlpha uint8 = 170
	if state.ClosePressed {
		xAlpha = 245
		xRect = xRect.Translate(0, 0.5)
	} else if state.CloseHovered {
		xAlpha = 235
	}
	canvas.StrokeCrossX(xRect, 1.85, gfx.RGBA(255, 255, 255, xAlpha))
}

type pillShadowKey struct {
	scaleBits uint64
	pressed   bool
}

type cachedPillShadow struct {
	dx, dy int
	sprite *gfx.Sprite
}

var (
	pillShadowMu    sync.Mutex
	pillShadowCache = make(map[pillShadowKey]cachedPillShadow, 4)
)

func getPillShadowSprite(scale float64, pressed bool) cachedPillShadow {
	key := pillShadowKey{
		scaleBits: math.Float64bits(scale),
		pressed:   pressed,
	}
	pillShadowMu.Lock()
	if ent, ok := pillShadowCache[key]; ok {
		pillShadowMu.Unlock()
		return ent
	}
	pillShadowMu.Unlock()

	pillRect := PillRect(pressed)
	layers := 13
	maxSpread := 13.0
	offsetY := 7.0
	baseAlpha := 28.0
	if pressed {
		layers = 8
		maxSpread = 7.0
		offsetY = 3.0
		baseAlpha = 24.0
	}

	minLogX := pillRect.X - 0.75*maxSpread - 2.0
	minLogY := pillRect.Y - 0.35*maxSpread + offsetY - 2.0
	if minLogY > pillRect.Y-2.0 {
		minLogY = pillRect.Y - 2.0
	}
	maxLogX := pillRect.Right() + 0.75*maxSpread + 2.0
	maxLogY := pillRect.Bottom() + maxSpread + offsetY + 2.0

	px0 := int(math.Floor(minLogX * scale))
	py0 := int(math.Floor(minLogY * scale))
	px1 := int(math.Ceil(maxLogX * scale))
	py1 := int(math.Ceil(maxLogY * scale))

	offX := float64(px0) / scale
	offY := float64(py0) / scale
	localCanvas := gfx.NewScaledCanvas(px1-px0, py1-py0, scale)

	for i := layers; i >= 1; i-- {
		ratio := float64(i) / float64(layers)
		spread := maxSpread * ratio
		alpha := uint8(math.Round(math.Pow(1.0-ratio, 2) * baseAlpha))
		if alpha == 0 {
			continue
		}
		sr := pillRect.Expand(
			-0.75*spread,
			-0.35*spread+offsetY,
			+0.75*spread,
			+spread+offsetY,
		).Translate(-offX, -offY)
		localCanvas.FillRoundedRect(sr, gfx.UniformRadii(PillRadius+0.5*spread), gfx.Solid(gfx.RGBA(0, 0, 0, alpha)))
	}

	ent := cachedPillShadow{
		dx:     px0,
		dy:     py0,
		sprite: gfx.NewSpriteFromCanvas(localCanvas),
	}

	pillShadowMu.Lock()
	if len(pillShadowCache) >= 16 {
		clear(pillShadowCache)
	}
	pillShadowCache[key] = ent
	pillShadowMu.Unlock()
	return ent
}

func paintPillButton(canvas *gfx.Canvas, state RenderState, pillFont font.Face) {
	pillRect := PillRect(state.PillPressed)
	pillRadii := gfx.UniformRadii(PillRadius)

	// Multi-layer drop shadow underneath (cached sprite per scale/pressed state).
	shadow := getPillShadowSprite(canvas.EffectiveScale(), state.PillPressed)
	canvas.DrawSprite(shadow.dx, shadow.dy, shadow.sprite, 1.0)

	// Vertical fill gradient (smoothly interpolated on hover).
	var topCol, midCol, botCol gfx.Color
	if state.PillPressed {
		topCol = gfx.Hex(0xF2AF00)
		midCol = gfx.Hex(0xE29300)
		botCol = gfx.Hex(0xCC7A00)
	} else {
		t := gfx.Clamp01(state.PillHoverT)
		topCol = gfx.LerpColor(gfx.Hex(0xFFE24D), gfx.Hex(0xFFEC75), t)
		midCol = gfx.LerpColor(gfx.Hex(0xFFC20E), gfx.Hex(0xFFD02E), t)
		botCol = gfx.LerpColor(gfx.Hex(0xF59A00), gfx.Hex(0xFFAA00), t)
	}
	fillGrad := gfx.VerticalGradient(pillRect.Y, pillRect.Bottom(), []gfx.Stop{
		{Pos: 0.00, Color: topCol},
		{Pos: 0.48, Color: midCol},
		{Pos: 1.00, Color: botCol},
	})
	canvas.FillRoundedRect(pillRect, pillRadii, fillGrad)

	// Top inner specular rim (1px inset, 1.4px stroke), fading from 0.0 to 0.45.
	rimAlpha := uint8(145)
	if state.PillPressed {
		rimAlpha = 80
	}
	insetRect := pillRect.Inset(1.0)
	insetRadii := gfx.UniformRadii(PillRadius - 1.0)
	rimGrad := gfx.VerticalGradient(insetRect.Y, insetRect.Bottom(), []gfx.Stop{
		{Pos: 0.00, Color: gfx.RGBA(255, 255, 255, rimAlpha)},
		{Pos: 0.45, Color: gfx.RGBA(255, 255, 255, 0)},
		{Pos: 1.00, Color: gfx.RGBA(255, 255, 255, 0)},
	})
	pillClip := gfx.RoundedRectSDF(pillRect, pillRadii)
	canvas.StrokeRoundedRect(insetRect, insetRadii, 1.4, pillClip, rimGrad)

	// Outer border: 1.0px RGBA(130, 78, 0, 110).
	canvas.StrokeRoundedRect(
		pillRect.Inset(0.5),
		gfx.UniformRadii(PillRadius-0.5),
		1.0,
		nil,
		gfx.Solid(gfx.RGBA(130, 78, 0, 110)),
	)

	// Centered label text.
	label := state.PillLabel
	if label == "" {
		label = "Today"
	}
	canvas.DrawTextCentered(pillRect, pillFont, label, gfx.Hex(0x1F1500))
}
