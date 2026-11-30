package gfx

import (
	"image"
	"image/color"
	"math"
	"testing"
)

func TestPremultipliedBGRAInvariant(t *testing.T) {
	c := NewCanvas(32, 32)
	c.FillRoundedRect(
		Rect{X: 4, Y: 4, W: 24, H: 24},
		UniformRadii(6),
		Solid(RGBA(229, 57, 53, 180)),
	)
	c.StrokeCrossX(Rect{X: 10, Y: 10, W: 12, H: 12}, 1.85, RGBA(255, 255, 255, 200))

	bgra := make([]byte, 32*32*4)
	c.ToPremulBGRA(bgra)

	for i := 0; i < 32*32; i++ {
		b := bgra[i*4+0]
		g := bgra[i*4+1]
		r := bgra[i*4+2]
		a := bgra[i*4+3]
		if r > a || g > a || b > a {
			t.Fatalf("pixel %d violates premultiplied invariant: BGRA=(%d,%d,%d,%d)", i, b, g, r, a)
		}
	}

	// Outer pixel (0, 0) must remain completely transparent.
	if bgra[0] != 0 || bgra[1] != 0 || bgra[2] != 0 || bgra[3] != 0 {
		t.Fatalf("expected outer pixel (0,0) to be zeroed, got %v", bgra[:4])
	}
}

func TestStrokeCoverageExactBoxFilter(t *testing.T) {
	if got := StrokeCoverage(0, 1.0); math.Abs(got-1.0) > 1e-9 {
		t.Fatalf("expected 1.0 at d=0,w=1.0, got %v", got)
	}
	if got := StrokeCoverage(0, 0.9); math.Abs(got-0.9) > 1e-9 {
		t.Fatalf("expected 0.9 at d=0,w=0.9, got %v", got)
	}
	if got := StrokeCoverage(0.5, 1.0); math.Abs(got-0.5) > 1e-9 {
		t.Fatalf("expected 0.5 at d=0.5,w=1.0, got %v", got)
	}
	if got := StrokeCoverage(1.5, 1.0); got != 0 {
		t.Fatalf("expected 0 outside stroke, got %v", got)
	}
}

func TestNewPrimitivesPremulAndSprite(t *testing.T) {
	c := NewCanvas(40, 40)
	c.FillRoundedRect(
		Rect{X: 2, Y: 2, W: 36, H: 36},
		UniformRadii(6),
		LinearGradient(2, 2, 38, 38, []Stop{
			{Pos: 0, Color: RGBA(255, 248, 220, 140)},
			{Pos: 1, Color: RGBA(255, 193, 7, 180)},
		}),
	)
	c.StrokeChevron(12, 20, 4, 6, 2.0, -1, RGBA(255, 255, 255, 230))
	c.FillSparkleStar(28, 20, 8, 2, 0.25, RGBA(255, 226, 77, 255))

	src := image.NewNRGBA(image.Rect(0, 0, 4, 4))
	src.SetNRGBA(1, 1, color.NRGBA{R: 255, G: 200, B: 40, A: 200})
	src.SetNRGBA(2, 2, color.NRGBA{R: 20, G: 180, B: 255, A: 120})
	sp := NewSpriteScaled(src, 8, 8)
	if sp == nil || sp.Width != 8 || sp.Height != 8 {
		t.Fatalf("unexpected sprite: %+v", sp)
	}
	c.DrawSprite(16, 16, sp, 0.12)

	bgra := make([]byte, 40*40*4)
	c.ToPremulBGRA(bgra)
	for i := 0; i < 40*40; i++ {
		b, g, r, a := bgra[i*4+0], bgra[i*4+1], bgra[i*4+2], bgra[i*4+3]
		if r > a || g > a || b > a {
			t.Fatalf("pixel %d violates premul invariant BGRA=(%d,%d,%d,%d)", i, b, g, r, a)
		}
	}

	// Sparkle center should have bright opaque pixel.
	sr, sg, _, sa := c.PixelPremulRGBA(28, 20)
	if sa != 255 || sr < 250 || sg < 200 {
		t.Fatalf("unexpected sparkle center RGBA=(%d,%d,_,%d)", sr, sg, sa)
	}
}

func TestScaledCanvasSDFAndPremul(t *testing.T) {
	// 125% scale: logical 40x40 -> physical 50x50.
	c := NewScaledCanvas(50, 50, 1.25)
	c.FillRoundedRect(Rect{X: 8, Y: 8, W: 24, H: 24}, UniformRadii(4), Solid(RGBA(229, 57, 53, 255)))
	c.StrokeRoundedRect(Rect{X: 8, Y: 8, W: 24, H: 24}, UniformRadii(4), 1.0, nil, Solid(RGBA(255, 255, 255, 180)))

	// Logical center (20, 20) -> physical (25, 25) must be opaque.
	_, _, _, centerA := c.PixelPremulRGBA(25, 25)
	if centerA != 255 {
		t.Fatalf("expected opaque scaled rect center at (25,25), got alpha=%d", centerA)
	}

	// Logical (7, 7) -> physical (8, 8) is well outside logical [8, 32] -> transparent.
	_, _, _, outA := c.PixelPremulRGBA(8, 8)
	if outA != 0 {
		t.Fatalf("expected transparent outside scaled rect at (8,8), got alpha=%d", outA)
	}

	bgra := make([]byte, 50*50*4)
	c.ToPremulBGRA(bgra)
	for i := 0; i < 50*50; i++ {
		b, g, r, a := bgra[i*4+0], bgra[i*4+1], bgra[i*4+2], bgra[i*4+3]
		if r > a || g > a || b > a {
			t.Fatalf("pixel %d violates premul invariant BGRA=(%d,%d,%d,%d)", i, b, g, r, a)
		}
	}
}
