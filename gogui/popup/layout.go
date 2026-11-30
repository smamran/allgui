package popup

import (
	"math"

	"appgocute/gfx"
)

const (
	// Window and card dimensions in physical pixels (96 DPI reference).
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

	// PillBaseRect is the unpressed bottom overlapping pill button (152, 543, 188, 46).
	PillBaseRect = gfx.Rect{
		X: CardRect.CenterX() - PillWidth*0.5,
		Y: CardRect.Bottom() - PillHeight*0.5,
		W: PillWidth,
		H: PillHeight,
	}
)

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

// HitTestPill reports whether (x, y) lies inside the rounded pill button shape (excluding shadow).
func HitTestPill(x, y float64, pressed bool) bool {
	sdf := gfx.RoundedRectSDF(PillRect(pressed), gfx.UniformRadii(PillRadius))
	return sdf(x, y) <= 0
}

// HitTestHeaderDrag reports whether (x, y) lies in the draggable red header band (excluding the close button).
func HitTestHeaderDrag(x, y float64) bool {
	if HitTestClose(x, y) {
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
