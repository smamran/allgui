package popup

import (
	"math"
	"testing"

	"appgocute/gfx"
)

func TestLayoutGeometry(t *testing.T) {
	if CardRect.X != 36 || CardRect.Y != 46 || CardRect.W != 420 || CardRect.H != 520 {
		t.Fatalf("unexpected CardRect: %+v", CardRect)
	}
	if CardRect.Right() != 456 || CardRect.Bottom() != 566 {
		t.Fatalf("unexpected CardRect edges: right=%v bottom=%v", CardRect.Right(), CardRect.Bottom())
	}
	if CloseRect.X != 414 || CloseRect.Y != 60 || CloseRect.W != 28 || CloseRect.H != 28 {
		t.Fatalf("unexpected CloseRect: %+v", CloseRect)
	}
	if PillBaseRect.X != 152 || PillBaseRect.Y != 543 || PillBaseRect.W != 188 || PillBaseRect.H != 46 {
		t.Fatalf("unexpected PillBaseRect: %+v", PillBaseRect)
	}

	centers := RingCentersX()
	wantRel := []float64{70.0, 163.333333, 256.666667, 350.0}
	for i, cx := range centers {
		rel := cx - CardRect.X
		if math.Abs(rel-wantRel[i]) > 1e-4 {
			t.Fatalf("ring %d relative cx = %v, want %v", i, rel, wantRel[i])
		}
	}
}

func TestHitTesting(t *testing.T) {
	// Close button exact circle hit-test (center 428, 74, radius 14).
	if !HitTestClose(428, 74) {
		t.Fatal("expected close button center to hit")
	}
	if HitTestClose(414.5, 60.5) {
		t.Fatal("expected corner outside circular close button to miss")
	}

	// Header drag excludes close button and stops at y=124.
	if !HitTestHeaderDrag(200, 80) {
		t.Fatal("expected middle of red header to hit drag area")
	}
	if HitTestHeaderDrag(428, 74) {
		t.Fatal("expected close button NOT to trigger header drag")
	}
	if HitTestHeaderDrag(36.5, 46.5) {
		t.Fatal("expected corner outside top-left 22px radius NOT to trigger header drag")
	}
	if HitTestHeaderDrag(200, 130) {
		t.Fatal("expected dark body below y=124 NOT to trigger header drag")
	}

	// Pill button exact capsule hit-test (152, 543, 188, 46, r=23), excluding shadow padding.
	if !HitTestPill(246, 566, false) {
		t.Fatal("expected pill center to hit")
	}
	if HitTestPill(246, 595, false) {
		t.Fatal("expected pill drop-shadow padding below pill to miss")
	}
	if HitTestPill(153, 544, false) {
		t.Fatal("expected corner outside pill rounded cap to miss")
	}
}

func TestRenderFrameTransparencyAndPremul(t *testing.T) {
	face, err := LoadPillFont()
	if err != nil {
		t.Fatalf("LoadPillFont failed: %v", err)
	}
	defer face.Close()

	canvas := gfx.NewCanvas(WindowWidth, WindowHeight)
	bgra := make([]byte, WindowWidth*WindowHeight*4)

	states := []RenderState{
		{PillLabel: "Today"},
		{CloseHovered: true, PillHovered: true, PillHoverT: 1.0, PillLabel: "Today"},
		{ClosePressed: true, PillPressed: true, PillLabel: "Today"},
	}

	for idx, st := range states {
		hookCalled := false
		RenderFrame(canvas, st, face, ContentHooks{
			PaintContent: func(_ *gfx.Canvas, r gfx.Rect, _ RenderState) {
				hookCalled = true
				if r != ContentRect {
					t.Fatalf("unexpected contentRect: %+v", r)
				}
			},
		})
		if !hookCalled {
			t.Fatalf("state %d: PaintContent hook was not called", idx)
		}

		canvas.ToPremulBGRA(bgra)

		// Verify outer corners remain alpha == 0 (completely transparent & click-through).
		corners := [][2]int{{0, 0}, {WindowWidth - 1, 0}, {0, WindowHeight - 1}, {WindowWidth - 1, WindowHeight - 1}}
		for _, pt := range corners {
			_, _, _, a := canvas.PixelPremulRGBA(pt[0], pt[1])
			if a != 0 {
				t.Fatalf("state %d: expected transparent outer corner %v, got alpha=%d", idx, pt, a)
			}
		}

		// Verify top ring protrusion above cardRect.top (y=20..46) is opaque/visible.
		_, _, _, ringAlpha := canvas.PixelPremulRGBA(106, 30)
		if ringAlpha != 255 {
			t.Fatalf("state %d: expected opaque ring pixel at (106,30), got alpha=%d", idx, ringAlpha)
		}

		// Verify every pixel satisfies premultiplied ARGB invariant.
		for i := 0; i < WindowWidth*WindowHeight; i++ {
			b := bgra[i*4+0]
			g := bgra[i*4+1]
			r := bgra[i*4+2]
			a := bgra[i*4+3]
			if r > a || g > a || b > a {
				t.Fatalf("state %d: pixel %d violates premul invariant BGRA=(%d,%d,%d,%d)", idx, i, b, g, r, a)
			}
		}
	}
}
