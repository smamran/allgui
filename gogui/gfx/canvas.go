package gfx

import (
	"image"
	"math"

	"golang.org/x/image/font"
	"golang.org/x/image/math/fixed"
)

// Color represents a straight-alpha sRGB color with components in [0, 1].
type Color struct {
	R, G, B, A float64
}

// RGB returns an opaque Color from 8-bit RGB channels.
func RGB(r, g, b uint8) Color {
	return Color{
		R: float64(r) / 255.0,
		G: float64(g) / 255.0,
		B: float64(b) / 255.0,
		A: 1.0,
	}
}

// RGBA returns a Color from 8-bit straight-alpha RGBA channels.
func RGBA(r, g, b, a uint8) Color {
	return Color{
		R: float64(r) / 255.0,
		G: float64(g) / 255.0,
		B: float64(b) / 255.0,
		A: float64(a) / 255.0,
	}
}

// Hex returns an opaque Color from a 24-bit 0xRRGGBB integer.
func Hex(hex uint32) Color {
	return RGB(uint8((hex>>16)&0xFF), uint8((hex>>8)&0xFF), uint8(hex&0xFF))
}

// LerpColor linearly interpolates between two straight-alpha colors.
func LerpColor(a, b Color, t float64) Color {
	t = Clamp01(t)
	return Color{
		R: a.R + (b.R-a.R)*t,
		G: a.G + (b.G-a.G)*t,
		B: a.B + (b.B-a.B)*t,
		A: a.A + (b.A-a.A)*t,
	}
}

// Stop defines a color stop at normalized position Pos in [0, 1].
type Stop struct {
	Pos   float64
	Color Color
}

// SampleGradient evaluates a sorted slice of gradient stops at t in [0, 1].
func SampleGradient(stops []Stop, t float64) Color {
	if len(stops) == 0 {
		return Color{}
	}
	if t <= stops[0].Pos {
		return stops[0].Color
	}
	last := stops[len(stops)-1]
	if t >= last.Pos {
		return last.Color
	}
	for i := 0; i < len(stops)-1; i++ {
		s0, s1 := stops[i], stops[i+1]
		if t >= s0.Pos && t <= s1.Pos {
			span := s1.Pos - s0.Pos
			if span <= 0 {
				return s1.Color
			}
			return LerpColor(s0.Color, s1.Color, (t-s0.Pos)/span)
		}
	}
	return last.Color
}

// Rect defines a floating-point rectangle.
type Rect struct {
	X, Y, W, H float64
}

func (r Rect) Right() float64   { return r.X + r.W }
func (r Rect) Bottom() float64  { return r.Y + r.H }
func (r Rect) CenterX() float64 { return r.X + r.W*0.5 }
func (r Rect) CenterY() float64 { return r.Y + r.H*0.5 }

// Expand offsets each edge independently: left (-dl), top (-dt), right (+dr), bottom (+db).
func (r Rect) Expand(dl, dt, dr, db float64) Rect {
	x := r.X + dl
	y := r.Y + dt
	right := r.Right() + dr
	bottom := r.Bottom() + db
	return Rect{X: x, Y: y, W: right - x, H: bottom - y}
}

// Inset shrinks the rectangle symmetrically on all sides by d.
func (r Rect) Inset(d float64) Rect {
	return Rect{X: r.X + d, Y: r.Y + d, W: r.W - 2*d, H: r.H - 2*d}
}

// Translate shifts the rectangle by (dx, dy).
func (r Rect) Translate(dx, dy float64) Rect {
	return Rect{X: r.X + dx, Y: r.Y + dy, W: r.W, H: r.H}
}

// Radii specifies per-corner radii in clockwise order starting at top-left.
type Radii struct {
	TL, TR, BR, BL float64
}

// UniformRadii returns Radii with the same radius on all four corners.
func UniformRadii(r float64) Radii {
	return Radii{TL: r, TR: r, BR: r, BL: r}
}

// Clamp01 clamps v to [0, 1].
func Clamp01(v float64) float64 {
	if v < 0 {
		return 0
	}
	if v > 1 {
		return 1
	}
	return v
}

// ClampRange clamps v to [lo, hi].
func ClampRange(v, lo, hi float64) float64 {
	if v < lo {
		return lo
	}
	if v > hi {
		return hi
	}
	return v
}

// SDF is a signed distance function (negative inside, positive outside).
type SDF func(px, py float64) float64

// RoundedRectSDF returns an SDF for a rectangle with independent corner radii.
func RoundedRectSDF(r Rect, rad Radii) SDF {
	cx := r.CenterX()
	cy := r.CenterY()
	bx := r.W * 0.5
	by := r.H * 0.5
	maxR := math.Min(bx, by)
	rTL := math.Min(math.Max(rad.TL, 0), maxR)
	rTR := math.Min(math.Max(rad.TR, 0), maxR)
	rBR := math.Min(math.Max(rad.BR, 0), maxR)
	rBL := math.Min(math.Max(rad.BL, 0), maxR)

	return func(px, py float64) float64 {
		qx := px - cx
		qy := py - cy
		var cr float64
		if qx >= 0 {
			if qy >= 0 {
				cr = rBR
			} else {
				cr = rTR
			}
		} else {
			if qy >= 0 {
				cr = rBL
			} else {
				cr = rTL
			}
		}
		dx := math.Abs(qx) - bx + cr
		dy := math.Abs(qy) - by + cr
		out := math.Hypot(math.Max(dx, 0), math.Max(dy, 0))
		in := math.Min(math.Max(dx, dy), 0)
		return out + in - cr
	}
}

// CircleSDF returns an SDF for a circle centered at (cx, cy) with radius r.
func CircleSDF(cx, cy, radius float64) SDF {
	return func(px, py float64) float64 {
		return math.Hypot(px-cx, py-cy) - radius
	}
}

// SegmentDist returns the Euclidean distance from (px, py) to segment (x1, y1)-(x2, y2).
func SegmentDist(px, py, x1, y1, x2, y2 float64) float64 {
	vx := x2 - x1
	vy := y2 - y1
	wx := px - x1
	wy := py - y1
	lenSq := vx*vx + vy*vy
	if lenSq <= 0 {
		return math.Hypot(wx, wy)
	}
	t := Clamp01((wx*vx + wy*vy) / lenSq)
	projX := x1 + t*vx
	projY := y1 + t*vy
	return math.Hypot(px-projX, py-projY)
}

// FillCoverage converts a signed distance d to anti-aliased pixel coverage in [0, 1].
func FillCoverage(d float64) float64 {
	return Clamp01(0.5 - d)
}

// StrokeCoverage converts a signed distance d and stroke width w to exact 1D box-filtered coverage.
func StrokeCoverage(d, width float64) float64 {
	if width <= 0 {
		return 0
	}
	hw := width * 0.5
	lo := math.Max(d-0.5, -hw)
	hi := math.Min(d+0.5, hw)
	if hi <= lo {
		return 0
	}
	return Clamp01(hi - lo)
}

// PaintFunc evaluates a straight-alpha Color at pixel center (px, py).
type PaintFunc func(px, py float64) Color

// Solid returns a constant PaintFunc.
func Solid(c Color) PaintFunc {
	return func(_, _ float64) Color { return c }
}

// VerticalGradient returns a linear gradient PaintFunc from y0 to y1.
func VerticalGradient(y0, y1 float64, stops []Stop) PaintFunc {
	span := y1 - y0
	return func(_, py float64) Color {
		if span <= 0 {
			return SampleGradient(stops, 0)
		}
		return SampleGradient(stops, (py-y0)/span)
	}
}

// HorizontalGradient returns a linear gradient PaintFunc from x0 to x1.
func HorizontalGradient(x0, x1 float64, stops []Stop) PaintFunc {
	span := x1 - x0
	return func(px, _ float64) Color {
		if span <= 0 {
			return SampleGradient(stops, 0)
		}
		return SampleGradient(stops, (px-x0)/span)
	}
}

// RadialGradient returns a radial gradient PaintFunc centered at (cx, cy) with radius r.
func RadialGradient(cx, cy, radius float64, stops []Stop) PaintFunc {
	return func(px, py float64) Color {
		if radius <= 0 {
			return SampleGradient(stops, 1)
		}
		return SampleGradient(stops, math.Hypot(px-cx, py-cy)/radius)
	}
}

// Canvas is a floating-point premultiplied RGBA surface for zero-banding anti-aliased rendering.
type Canvas struct {
	Width  int
	Height int
	buf    []float64 // Premultiplied RGBA floats, 4 per pixel.
}

// NewCanvas allocates a new Canvas of size width x height.
func NewCanvas(width, height int) *Canvas {
	return &Canvas{
		Width:  width,
		Height: height,
		buf:    make([]float64, width*height*4),
	}
}

// Clear resets all pixels to fully transparent black.
func (c *Canvas) Clear() {
	clear(c.buf)
}

// BlendPixel composites straight-alpha color col with coverage cov over pixel (x, y) using Porter-Duff Over.
func (c *Canvas) BlendPixel(x, y int, col Color, cov float64) {
	if cov <= 0 || col.A <= 0 {
		return
	}
	if x < 0 || y < 0 || x >= c.Width || y >= c.Height {
		return
	}
	sa := Clamp01(col.A * cov)
	if sa <= 0 {
		return
	}
	sr := col.R * sa
	sg := col.G * sa
	sb := col.B * sa
	inv := 1.0 - sa

	i := (y*c.Width + x) * 4
	c.buf[i+0] = sr + c.buf[i+0]*inv
	c.buf[i+1] = sg + c.buf[i+1]*inv
	c.buf[i+2] = sb + c.buf[i+2]*inv
	c.buf[i+3] = sa + c.buf[i+3]*inv
}

func (c *Canvas) pixelBounds(r Rect, margin float64) (x0, y0, x1, y1 int) {
	x0 = int(math.Floor(r.X - margin))
	y0 = int(math.Floor(r.Y - margin))
	x1 = int(math.Ceil(r.Right() + margin))
	y1 = int(math.Ceil(r.Bottom() + margin))
	if x0 < 0 {
		x0 = 0
	}
	if y0 < 0 {
		y0 = 0
	}
	if x1 >= c.Width {
		x1 = c.Width - 1
	}
	if y1 >= c.Height {
		y1 = c.Height - 1
	}
	return x0, y0, x1, y1
}

// FillSDF fills any SDF within bounds r using paint and optional clip SDF.
func (c *Canvas) FillSDF(bounds Rect, sdf SDF, clip SDF, paint PaintFunc) {
	x0, y0, x1, y1 := c.pixelBounds(bounds, 2.0)
	for y := y0; y <= y1; y++ {
		py := float64(y) + 0.5
		for x := x0; x <= x1; x++ {
			px := float64(x) + 0.5
			cov := FillCoverage(sdf(px, py))
			if cov <= 0 {
				continue
			}
			if clip != nil {
				clipCov := FillCoverage(clip(px, py))
				if clipCov <= 0 {
					continue
				}
				cov *= clipCov
			}
			c.BlendPixel(x, y, paint(px, py), cov)
		}
	}
}

// StrokeSDF strokes any SDF boundary within bounds r using stroke width, paint, and optional clip SDF.
func (c *Canvas) StrokeSDF(bounds Rect, sdf SDF, width float64, clip SDF, paint PaintFunc) {
	x0, y0, x1, y1 := c.pixelBounds(bounds, width*0.5+2.0)
	for y := y0; y <= y1; y++ {
		py := float64(y) + 0.5
		for x := x0; x <= x1; x++ {
			px := float64(x) + 0.5
			cov := StrokeCoverage(sdf(px, py), width)
			if cov <= 0 {
				continue
			}
			if clip != nil {
				clipCov := FillCoverage(clip(px, py))
				if clipCov <= 0 {
					continue
				}
				cov *= clipCov
			}
			c.BlendPixel(x, y, paint(px, py), cov)
		}
	}
}

// FillRoundedRect fills a rounded rectangle with per-corner radii.
func (c *Canvas) FillRoundedRect(r Rect, rad Radii, paint PaintFunc) {
	c.FillSDF(r, RoundedRectSDF(r, rad), nil, paint)
}

// FillRoundedRectClipped fills a rounded rectangle clipped by another SDF.
func (c *Canvas) FillRoundedRectClipped(r Rect, rad Radii, clip SDF, paint PaintFunc) {
	c.FillSDF(r, RoundedRectSDF(r, rad), clip, paint)
}

// StrokeRoundedRect strokes a rounded rectangle outline.
func (c *Canvas) StrokeRoundedRect(r Rect, rad Radii, width float64, clip SDF, paint PaintFunc) {
	c.StrokeSDF(r, RoundedRectSDF(r, rad), width, clip, paint)
}

// FillCircle fills a circle centered at (cx, cy).
func (c *Canvas) FillCircle(cx, cy, radius float64, paint PaintFunc) {
	bounds := Rect{X: cx - radius, Y: cy - radius, W: radius * 2, H: radius * 2}
	c.FillSDF(bounds, CircleSDF(cx, cy, radius), nil, paint)
}

// StrokeCircle strokes a circle centered at (cx, cy).
func (c *Canvas) StrokeCircle(cx, cy, radius, width float64, paint PaintFunc) {
	bounds := Rect{X: cx - radius, Y: cy - radius, W: radius * 2, H: radius * 2}
	c.StrokeSDF(bounds, CircleSDF(cx, cy, radius), width, nil, paint)
}

// StrokeRoundCapSegment draws an anti-aliased round-cap line segment, optionally clipped by clip.
func (c *Canvas) StrokeRoundCapSegment(x1, y1, x2, y2, width float64, clip SDF, paint PaintFunc) {
	minX := math.Min(x1, x2)
	minY := math.Min(y1, y2)
	maxX := math.Max(x1, x2)
	maxY := math.Max(y1, y2)
	bounds := Rect{X: minX, Y: minY, W: maxX - minX, H: maxY - minY}
	hw := width * 0.5
	sdf := func(px, py float64) float64 {
		return SegmentDist(px, py, x1, y1, x2, y2) - hw
	}
	c.FillSDF(bounds, sdf, clip, paint)
}

// StrokeFlatLine draws a horizontal or vertical segment (or arbitrary line clipped by rect) using flat ends.
func (c *Canvas) StrokeHorizontalLine(x1, x2, y, width float64, paint PaintFunc) {
	if x2 < x1 {
		x1, x2 = x2, x1
	}
	r := Rect{X: x1, Y: y - width*0.5, W: x2 - x1, H: width}
	c.FillRoundedRect(r, Radii{}, paint)
}

// StrokeCrossX draws an anti-aliased round-cap "X" across rect r in a single SDF pass (no double-blend at center).
func (c *Canvas) StrokeCrossX(r Rect, strokeWidth float64, col Color) {
	x1, y1 := r.X, r.Y
	x2, y2 := r.Right(), r.Bottom()
	hw := strokeWidth * 0.5
	sdf := func(px, py float64) float64 {
		d1 := SegmentDist(px, py, x1, y1, x2, y2)
		d2 := SegmentDist(px, py, x2, y1, x1, y2)
		return math.Min(d1, d2) - hw
	}
	c.FillSDF(r.Expand(-hw, -hw, hw, hw), sdf, nil, Solid(col))
}

// DrawTextCentered renders text centered inside rect r using face and straight-alpha color col.
func (c *Canvas) DrawTextCentered(r Rect, face font.Face, text string, col Color) {
	if face == nil || text == "" {
		return
	}
	bounds, _ := font.BoundString(face, text)
	minX := float64(bounds.Min.X) / 64.0
	maxX := float64(bounds.Max.X) / 64.0
	minY := float64(bounds.Min.Y) / 64.0
	maxY := float64(bounds.Max.Y) / 64.0

	// Horizontally center by inked glyph bounds; vertically center using cap height when available
	// so mixed-case labels with descenders (like "Today") appear optically centered.
	dotX := r.CenterX() - (minX+maxX)*0.5
	metrics := face.Metrics()
	capH := float64(metrics.CapHeight) / 64.0
	var dotY float64
	if capH > 0 {
		dotY = r.CenterY() + capH*0.5
	} else {
		dotY = r.CenterY() - (minY+maxY)*0.5
	}

	dot := fixed.Point26_6{
		X: fixed.Int26_6(math.Round(dotX * 64.0)),
		Y: fixed.Int26_6(math.Round(dotY * 64.0)),
	}

	prevC := rune(-1)
	for _, ru := range text {
		if prevC >= 0 {
			dot.X += face.Kern(prevC, ru)
		}
		dr, mask, maskp, advance, ok := face.Glyph(dot, ru)
		if ok && mask != nil {
			c.blendGlyphMask(dr, mask, maskp, col)
		}
		dot.X += advance
		prevC = ru
	}
}

func (c *Canvas) blendGlyphMask(dr image.Rectangle, mask image.Image, maskp image.Point, col Color) {
	alphaMask, isAlpha := mask.(*image.Alpha)
	for py := dr.Min.Y; py < dr.Max.Y; py++ {
		if py < 0 || py >= c.Height {
			continue
		}
		my := maskp.Y + (py - dr.Min.Y)
		for px := dr.Min.X; px < dr.Max.X; px++ {
			if px < 0 || px >= c.Width {
				continue
			}
			mx := maskp.X + (px - dr.Min.X)
			var a uint8
			if isAlpha {
				a = alphaMask.AlphaAt(mx, my).A
			} else {
				_, _, _, ma := mask.At(mx, my).RGBA()
				a = uint8(ma >> 8)
			}
			if a > 0 {
				c.BlendPixel(px, py, col, float64(a)/255.0)
			}
		}
	}
}

func quantizePremul(v float64, a uint8) uint8 {
	q := int(math.Round(Clamp01(v) * 255.0))
	if q < 0 {
		return 0
	}
	if q > int(a) {
		return a
	}
	return uint8(q)
}

// ToPremulBGRA converts the floating-point premultiplied RGBA buffer into a premultiplied 32-bit BGRA slice (for Win32 DIB).
func (c *Canvas) ToPremulBGRA(dst []byte) {
	n := c.Width * c.Height
	if len(dst) < n*4 {
		return
	}
	for i := 0; i < n; i++ {
		si := i * 4
		a := uint8(math.Round(Clamp01(c.buf[si+3]) * 255.0))
		if a == 0 {
			dst[si+0] = 0
			dst[si+1] = 0
			dst[si+2] = 0
			dst[si+3] = 0
			continue
		}
		r := quantizePremul(c.buf[si+0], a)
		g := quantizePremul(c.buf[si+1], a)
		b := quantizePremul(c.buf[si+2], a)
		dst[si+0] = b
		dst[si+1] = g
		dst[si+2] = r
		dst[si+3] = a
	}
}

// ToRGBA returns a premultiplied *image.RGBA copy of the canvas (useful for testing and PNG export).
func (c *Canvas) ToRGBA() *image.RGBA {
	img := image.NewRGBA(image.Rect(0, 0, c.Width, c.Height))
	n := c.Width * c.Height
	for i := 0; i < n; i++ {
		si := i * 4
		a := uint8(math.Round(Clamp01(c.buf[si+3]) * 255.0))
		if a == 0 {
			continue
		}
		img.Pix[si+0] = quantizePremul(c.buf[si+0], a)
		img.Pix[si+1] = quantizePremul(c.buf[si+1], a)
		img.Pix[si+2] = quantizePremul(c.buf[si+2], a)
		img.Pix[si+3] = a
	}
	return img
}

// PixelPremulRGBA returns the quantized premultiplied RGBA components at (x, y).
func (c *Canvas) PixelPremulRGBA(x, y int) (r, g, b, a uint8) {
	if x < 0 || y < 0 || x >= c.Width || y >= c.Height {
		return 0, 0, 0, 0
	}
	si := (y*c.Width + x) * 4
	a = uint8(math.Round(Clamp01(c.buf[si+3]) * 255.0))
	if a == 0 {
		return 0, 0, 0, 0
	}
	return quantizePremul(c.buf[si+0], a),
		quantizePremul(c.buf[si+1], a),
		quantizePremul(c.buf[si+2], a),
		a
}
