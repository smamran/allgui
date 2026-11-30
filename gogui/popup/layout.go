package popup

import (
	"math"

	"gogui/gfx"
)

const (
	// Window and card dimensions in logical pixels (96 DPI reference).
	WindowWidth  = 492
	WindowHeight = 622

	PadLeft   = 36.0
	PadTop    = 46.0
	PadRight  = 36.0
	PadBottom = 56.0

	CardWidth  = 420.0
	CardHeight = 520.0
	CardRadius = 22.0

	HeaderHeight = 78.0
	BodyHeight   = 442.0

	RingCount       = 4
	RingInsetX      = 70.0
	RingWidth       = 13.0
	RingProtrudeTop = 26.0
	RingPenetrate   = 19.0
	GrommetRadius   = 10.5

	CloseMargin = 14.0
	CloseSize   = 28.0
	CloseInset  = 9.0

	HeaderNavSize    = 28.0
	HeaderNavRadius  = 9.0
	HeaderControlY   = 85.0
	HeaderLabelY     = 83.0
	HeaderLabelH     = 32.0
	HeaderYearRightX = 404.0

	PillWidth          = 188.0
	PillHeight         = 46.0
	PillRadius         = 23.0
	PillPressedOffsetY = 1.5

	HoverAnimDurationMs = 140
)

var (
	// CardRect is the inner popup card rectangle (36, 46, 420, 520).
	CardRect = gfx.Rect{X: PadLeft, Y: PadTop, W: CardWidth, H: CardHeight}

	// HeaderRect is the top red gradient header band (36, 46, 420, 78).
	HeaderRect = gfx.Rect{X: PadLeft, Y: PadTop, W: CardWidth, H: HeaderHeight}

	// BodyRect is the main dark card body (36, 124, 420, 442).
	BodyRect = gfx.Rect{X: PadLeft, Y: PadTop + HeaderHeight, W: CardWidth, H: BodyHeight}

	// ContentRect is the clean middle area (56, 140, 380, 385) reserved for custom content.
	ContentRect = gfx.Rect{X: 56.0, Y: 140.0, W: 380.0, H: 385.0}

	// CloseRect is the top-right 28x28 close button bounds (414, 60, 28, 28).
	CloseRect = gfx.Rect{
		X: HeaderRect.Right() - CloseMargin - CloseSize,
		Y: HeaderRect.Y + CloseMargin,
		W: CloseSize,
		H: CloseSize,
	}

	// PrevMonthRect is the "<" navigation button in the lower header band (54, 85, 28, 28).
	PrevMonthRect = gfx.Rect{X: 54.0, Y: HeaderControlY, W: HeaderNavSize, H: HeaderNavSize}

	// MonthLabelRect is the centered uppercase month label slot between "<" and ">" (84, 83, 150, 32).
	MonthLabelRect = gfx.Rect{X: 84.0, Y: HeaderLabelY, W: 150.0, H: HeaderLabelH}

	// NextMonthRect is the ">" navigation button in the lower header band (236, 85, 28, 28).
	NextMonthRect = gfx.Rect{X: 236.0, Y: HeaderControlY, W: HeaderNavSize, H: HeaderNavSize}

	// YearLabelRect is the right-aligned 4-digit year slot clear of the close button (290, 83, 114, 32).
	YearLabelRect = gfx.Rect{X: 290.0, Y: HeaderLabelY, W: HeaderYearRightX - 290.0, H: HeaderLabelH}

	// PillBaseRect is the unpressed bottom overlapping pill button (152, 543, 188, 46).
	PillBaseRect = gfx.Rect{
		X: CardRect.CenterX() - PillWidth*0.5,
		Y: CardRect.Bottom() - PillHeight*0.5,
		W: PillWidth,
		H: PillHeight,
	}
)

// ScaleForDPI returns the display scale factor relative to the 96 DPI baseline.
func ScaleForDPI(dpi uint32) float64 {
	if dpi == 0 {
		return 1.0
	}
	return float64(dpi) / 96.0
}

// ScaledWindowSize returns the physical window dimensions in pixels for the given DPI.
func ScaledWindowSize(dpi uint32) (width, height int) {
	scale := ScaleForDPI(dpi)
	return int(math.Round(float64(WindowWidth) * scale)), int(math.Round(float64(WindowHeight) * scale))
}

// RingCentersX returns the 4 evenly spaced binding ring X centers in window coordinates.
func RingCentersX() [RingCount]float64 {
	var xs [RingCount]float64
	span := CardRect.W - 2.0*RingInsetX
	step := span / float64(RingCount-1)
	for i := 0; i < RingCount; i++ {
		xs[i] = CardRect.X + RingInsetX + float64(i)*step
	}
	return xs
}

// PillRect returns the pill button rectangle, shifted downward when pressed.
func PillRect(pressed bool) gfx.Rect {
	if pressed {
		return PillBaseRect.Translate(0, PillPressedOffsetY)
	}
	return PillBaseRect
}

// HitTestClose reports whether (x, y) lies inside the visible circular close button.
func HitTestClose(x, y float64) bool {
	r := CloseSize * 0.5
	return math.Hypot(x-CloseRect.CenterX(), y-CloseRect.CenterY()) <= r
}

// HitTestPrevMonth reports whether (x, y) lies inside the previous-month header button.
func HitTestPrevMonth(x, y float64) bool {
	sdf := gfx.RoundedRectSDF(PrevMonthRect, gfx.UniformRadii(HeaderNavRadius))
	return sdf(x, y) <= 0
}

// HitTestNextMonth reports whether (x, y) lies inside the next-month header button.
func HitTestNextMonth(x, y float64) bool {
	sdf := gfx.RoundedRectSDF(NextMonthRect, gfx.UniformRadii(HeaderNavRadius))
	return sdf(x, y) <= 0
}

// HitTestPill reports whether (x, y) lies inside the rounded pill button shape (excluding shadow).
func HitTestPill(x, y float64, pressed bool) bool {
	sdf := gfx.RoundedRectSDF(PillRect(pressed), gfx.UniformRadii(PillRadius))
	return sdf(x, y) <= 0
}

// HitTestHeaderDrag reports whether (x, y) lies in the draggable red header band (excluding header buttons).
func HitTestHeaderDrag(x, y float64) bool {
	if HitTestClose(x, y) || HitTestPrevMonth(x, y) || HitTestNextMonth(x, y) {
		return false
	}
	sdf := gfx.RoundedRectSDF(HeaderRect, gfx.Radii{TL: CardRadius, TR: CardRadius})
	return sdf(x, y) <= 0
}

// HitTestCard reports whether (x, y) lies inside the card body or header.
func HitTestCard(x, y float64) bool {
	sdf := gfx.RoundedRectSDF(CardRect, gfx.UniformRadii(CardRadius))
	return sdf(x, y) <= 0
}
