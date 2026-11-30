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

// LinearGradient returns a linear gradient PaintFunc along the vector (x0, y0) -> (x1, y1).
func LinearGradient(x0, y0, x1, y1 float64, stops []Stop) PaintFunc {
	vx := x1 - x0
	vy := y1 - y0
	lenSq := vx*vx + vy*vy
	return func(px, py float64) Color {
		if lenSq <= 0 {
			return SampleGradient(stops, 0)
		}
		return SampleGradient(stops, ((px-x0)*vx+(py-y0)*vy)/lenSq)
	}
}

// Canvas is a floating-point premultiplied RGBA surface for zero-banding anti-aliased rendering.
type Canvas struct {
	Width  int
	Height int
	Scale  float64   // Display scale factor (1.0 = 96 DPI); logical drawing coords are multiplied by Scale.
	buf    []float64 // Premultiplied RGBA floats, 4 per pixel.
}

// NewCanvas allocates a new Canvas of size width x height at 1.0x scale (96 DPI).
func NewCanvas(width, height int) *Canvas {
	return NewScaledCanvas(width, height, 1.0)
}

// NewScaledCanvas allocates a new Canvas of physical size width x height with logical-to-physical scale.
func NewScaledCanvas(width, height int, scale float64) *Canvas {
	if scale <= 0 {
		scale = 1.0
	}
	return &Canvas{
		Width:  width,
		Height: height,
		Scale:  scale,
		buf:    make([]float64, width*height*4),
	}
}

// EffectiveScale returns the active scale factor, defaulting to 1.0 if unset.
func (c *Canvas) EffectiveScale() float64 {
	if c == nil || c.Scale <= 0 {
		return 1.0
	}
	return c.Scale
}

// Clear resets all pixels to fully transparent black.
func (c *Canvas) Clear() {
	clear(c.buf)
}

// CopyFrom copies pixel contents and scale from src into c when dimensions match.
func (c *Canvas) CopyFrom(src *Canvas) {
	if src == nil || src.Width != c.Width || src.Height != c.Height {
		return
	}
	copy(c.buf, src.buf)
	c.Scale = src.Scale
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
	s := c.EffectiveScale()
	pm := margin*s + 1.0
	x0 = int(math.Floor(r.X*s - pm))
	y0 = int(math.Floor(r.Y*s - pm))
	x1 = int(math.Ceil(r.Right()*s + pm))
	y1 = int(math.Ceil(r.Bottom()*s + pm))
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

// FillSDF fills any SDF within logical bounds using paint and optional clip SDF.
func (c *Canvas) FillSDF(bounds Rect, sdf SDF, clip SDF, paint PaintFunc) {
	s := c.EffectiveScale()
	invS := 1.0 / s
	x0, y0, x1, y1 := c.pixelBounds(bounds, 2.0)
	for y := y0; y <= y1; y++ {
		py := (float64(y) + 0.5) * invS
		for x := x0; x <= x1; x++ {
			px := (float64(x) + 0.5) * invS
			cov := FillCoverage(sdf(px, py) * s)
			if cov <= 0 {
				continue
			}
			if clip != nil {
				clipCov := FillCoverage(clip(px, py) * s)
				if clipCov <= 0 {
					continue
				}
				cov *= clipCov
			}
			c.BlendPixel(x, y, paint(px, py), cov)
		}
	}
}

// StrokeSDF strokes any SDF boundary within logical bounds using stroke width, paint, and optional clip SDF.
func (c *Canvas) StrokeSDF(bounds Rect, sdf SDF, width float64, clip SDF, paint PaintFunc) {
	s := c.EffectiveScale()
	invS := 1.0 / s
	physW := width * s
	x0, y0, x1, y1 := c.pixelBounds(bounds, width*0.5+2.0)
	for y := y0; y <= y1; y++ {
		py := (float64(y) + 0.5) * invS
		for x := x0; x <= x1; x++ {
			px := (float64(x) + 0.5) * invS
			cov := StrokeCoverage(sdf(px, py)*s, physW)
			if cov <= 0 {
				continue
			}
			if clip != nil {
				clipCov := FillCoverage(clip(px, py) * s)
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

// StrokeChevron draws an anti-aliased left (dir < 0) or right (dir >= 0) chevron centered at (cx, cy) in a single SDF pass.
func (c *Canvas) StrokeChevron(cx, cy, halfW, halfH, strokeWidth float64, dir int, col Color) {
	tipX := cx + halfW
	endX := cx - halfW
	if dir < 0 {
		tipX = cx - halfW
		endX = cx + halfW
	}
	hw := strokeWidth * 0.5
	sdf := func(px, py float64) float64 {
		d1 := SegmentDist(px, py, endX, cy-halfH, tipX, cy)
		d2 := SegmentDist(px, py, tipX, cy, endX, cy+halfH)
		return math.Min(d1, d2) - hw
	}
	bounds := Rect{X: cx - halfW - hw, Y: cy - halfH - hw, W: (halfW + hw) * 2, H: (halfH + hw) * 2}
	c.FillSDF(bounds, sdf, nil, Solid(col))
}

// FillSparkleStar draws an anti-aliased 4-point star sparkle centered at (cx, cy) rotated by angleRad.
func (c *Canvas) FillSparkleStar(cx, cy, outerR, innerR, angleRad float64, col Color) {
	if outerR <= 0 || col.A <= 0 {
		return
	}
	w := ClampRange(innerR, 0.05, outerR*0.49)
	cosA := math.Cos(-angleRad)
	sinA := math.Sin(-angleRad)
	sdf := func(px, py float64) float64 {
		dx := px - cx
		dy := py - cy
		lx := dx*cosA - dy*sinA
		ly := dx*sinA + dy*cosA
		ax := math.Abs(lx)
		ay := math.Abs(ly)
		d := math.Min(
			SegmentDist(ax, ay, outerR, 0, w, w),
			SegmentDist(ax, ay, w, w, 0, outerR),
		)
		if w*ax+(outerR-w)*ay < outerR*w || (outerR-w)*ax+w*ay < outerR*w {
			return -d
		}
		return d
	}
	bounds := Rect{X: cx - outerR, Y: cy - outerR, W: outerR * 2, H: outerR * 2}
	c.FillSDF(bounds, sdf, nil, Solid(col))
}

// Sprite holds a pre-scaled premultiplied RGBA image for fast repeated compositing.
type Sprite struct {
	Width  int
	Height int
	buf    []float64 // Premultiplied RGBA floats, 4 per pixel.
}

// NewSpriteScaled bilinearly resamples src into a premultiplied Sprite of size dstW x dstH.
func NewSpriteScaled(src image.Image, dstW, dstH int) *Sprite {
	if src == nil || dstW <= 0 || dstH <= 0 {
		return nil
	}
	b := src.Bounds()
	sw, sh := b.Dx(), b.Dy()
	if sw <= 0 || sh <= 0 {
		return nil
	}
	srcBuf := make([]float64, sw*sh*4)
	for sy := 0; sy < sh; sy++ {
		for sx := 0; sx < sw; sx++ {
			r, g, bl, a := src.At(b.Min.X+sx, b.Min.Y+sy).RGBA()
			i := (sy*sw + sx) * 4
			srcBuf[i+0] = float64(r) / 65535.0
			srcBuf[i+1] = float64(g) / 65535.0
			srcBuf[i+2] = float64(bl) / 65535.0
			srcBuf[i+3] = float64(a) / 65535.0
		}
	}

	dstBuf := make([]float64, dstW*dstH*4)
	sample := func(x, y int) (r, g, bl, a float64) {
		i := (y*sw + x) * 4
		return srcBuf[i+0], srcBuf[i+1], srcBuf[i+2], srcBuf[i+3]
	}

	for dy := 0; dy < dstH; dy++ {
		fy := (float64(dy)+0.5)*float64(sh)/float64(dstH) - 0.5
		y0 := int(math.Floor(fy))
		ty := fy - float64(y0)
		if y0 < 0 {
			y0, ty = 0, 0
		} else if y0 >= sh-1 {
			y0, ty = sh-1, 0
		}
		y1 := y0 + 1
		if y1 >= sh {
			y1 = sh - 1
		}

		for dx := 0; dx < dstW; dx++ {
			fx := (float64(dx)+0.5)*float64(sw)/float64(dstW) - 0.5
			x0 := int(math.Floor(fx))
			tx := fx - float64(x0)
			if x0 < 0 {
				x0, tx = 0, 0
			} else if x0 >= sw-1 {
				x0, tx = sw-1, 0
			}
			x1 := x0 + 1
			if x1 >= sw {
				x1 = sw - 1
			}

			r00, g00, b00, a00 := sample(x0, y0)
			r10, g10, b10, a10 := sample(x1, y0)
			r01, g01, b01, a01 := sample(x0, y1)
			r11, g11, b11, a11 := sample(x1, y1)

			w00 := (1 - tx) * (1 - ty)
			w10 := tx * (1 - ty)
			w01 := (1 - tx) * ty
			w11 := tx * ty

			di := (dy*dstW + dx) * 4
			dstBuf[di+0] = r00*w00 + r10*w10 + r01*w01 + r11*w11
			dstBuf[di+1] = g00*w00 + g10*w10 + g01*w01 + g11*w11
			dstBuf[di+2] = b00*w00 + b10*w10 + b01*w01 + b11*w11
			dstBuf[di+3] = a00*w00 + a10*w10 + a01*w01 + a11*w11
		}
	}
	return &Sprite{Width: dstW, Height: dstH, buf: dstBuf}
}

// DrawSprite composites s at top-left (dx, dy) scaled by opacity alpha in [0, 1].
func (c *Canvas) DrawSprite(dx, dy int, s *Sprite, alpha float64) {
	if s == nil {
		return
	}
	alpha = Clamp01(alpha)
	if alpha <= 0 {
		return
	}
	for sy := 0; sy < s.Height; sy++ {
		py := dy + sy
		if py < 0 || py >= c.Height {
			continue
		}
		for sx := 0; sx < s.Width; sx++ {
			px := dx + sx
			if px < 0 || px >= c.Width {
				continue
			}
			si := (sy*s.Width + sx) * 4
			sa := s.buf[si+3] * alpha
			if sa <= 0 {
				continue
			}
			sr := s.buf[si+0] * alpha
			sg := s.buf[si+1] * alpha
			sb := s.buf[si+2] * alpha
			inv := 1.0 - sa
			di := (py*c.Width + px) * 4
			c.buf[di+0] = sr + c.buf[di+0]*inv
			c.buf[di+1] = sg + c.buf[di+1]*inv
			c.buf[di+2] = sb + c.buf[di+2]*inv
			c.buf[di+3] = sa + c.buf[di+3]*inv
		}
	}
}

// DrawTextCentered renders text centered inside rect r using face and straight-alpha color col.
func (c *Canvas) DrawTextCentered(r Rect, face font.Face, text string, col Color) {
	c.drawTextAligned(r, face, text, col, 0.5)
}

// DrawTextLeft renders text left-aligned (vertically centered) inside rect r.
func (c *Canvas) DrawTextLeft(r Rect, face font.Face, text string, col Color) {
	c.drawTextAligned(r, face, text, col, 0.0)
}

// DrawTextRight renders text right-aligned (vertically centered) inside rect r.
func (c *Canvas) DrawTextRight(r Rect, face font.Face, text string, col Color) {
	c.drawTextAligned(r, face, text, col, 1.0)
}

func (c *Canvas) drawTextAligned(r Rect, face font.Face, text string, col Color, alignX float64) {
	if face == nil || text == "" {
		return
	}
	s := c.EffectiveScale()
	physR := Rect{X: r.X * s, Y: r.Y * s, W: r.W * s, H: r.H * s}

	bounds, _ := font.BoundString(face, text)
	minX := float64(bounds.Min.X) / 64.0
	maxX := float64(bounds.Max.X) / 64.0
	minY := float64(bounds.Min.Y) / 64.0
	maxY := float64(bounds.Max.Y) / 64.0
	textW := maxX - minX

	// Align horizontally by inked glyph bounds; vertically center using cap height when available
	// so mixed-case labels with descenders (like "Today") appear optically centered.
	dotX := physR.X + (physR.W-textW)*Clamp01(alignX) - minX
	metrics := face.Metrics()
	capH := float64(metrics.CapHeight) / 64.0
	var dotY float64
	if capH > 0 {
		dotY = physR.CenterY() + capH*0.5
	} else {
		dotY = physR.CenterY() - (minY+maxY)*0.5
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
