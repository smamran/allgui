package gfx

import (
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
