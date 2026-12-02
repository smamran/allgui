package popup

import (
	"math"
	"testing"

	"golang.org/x/image/font"
	"golang.org/x/image/math/fixed"

	"gogui/gfx"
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

	// Header drag excludes close button, nav buttons, and stops at y=124.
	if !HitTestHeaderDrag(200, 80) {
		t.Fatal("expected middle of red header to hit drag area")
	}
	if HitTestHeaderDrag(428, 74) {
		t.Fatal("expected close button NOT to trigger header drag")
	}
	if !HitTestPrevMonth(PrevMonthRect.CenterX(), PrevMonthRect.CenterY()) {
		t.Fatal("expected prev month button center to hit")
	}
	if HitTestHeaderDrag(PrevMonthRect.CenterX(), PrevMonthRect.CenterY()) {
		t.Fatal("expected prev month button NOT to trigger header drag")
	}
	if !HitTestNextMonth(NextMonthRect.CenterX(), NextMonthRect.CenterY()) {
		t.Fatal("expected next month button center to hit")
	}
	if HitTestHeaderDrag(NextMonthRect.CenterX(), NextMonthRect.CenterY()) {
		t.Fatal("expected next month button NOT to trigger header drag")
	}
	if YearLabelRect.Right() > 404 {
		t.Fatalf("expected YearLabelRect right edge <= 404, got %v", YearLabelRect.Right())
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
	fonts, err := LoadFonts()
	if err != nil {
		t.Fatalf("LoadFonts failed: %v", err)
	}
	defer fonts.Close()

	base := gfx.NewCanvas(WindowWidth, WindowHeight)
	RenderBase(base)

	canvas := gfx.NewCanvas(WindowWidth, WindowHeight)
	bgra := make([]byte, WindowWidth*WindowHeight*4)

	states := []RenderState{
		{PillLabel: "Today", HeaderMonth: "DECEMBER", HeaderYear: "2026"},
		{CloseHovered: true, PrevHovered: true, PillHovered: true, PillHoverT: 1.0, PillLabel: "Today", HeaderMonth: "SEPTEMBER", HeaderYear: "2026"},
		{ClosePressed: true, NextPressed: true, PillPressed: true, PillLabel: "Today", HeaderMonth: "MAY", HeaderYear: "2027"},
	}

	for idx, st := range states {
		hookCalled := false
		RenderWithBase(canvas, base, st, fonts, ContentHooks{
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

	// Verify all 12 uppercase month names fit comfortably inside MonthLabelRect and year fits YearLabelRect.
	months := []string{
		"JANUARY", "FEBRUARY", "MARCH", "APRIL", "MAY", "JUNE",
		"JULY", "AUGUST", "SEPTEMBER", "OCTOBER", "NOVEMBER", "DECEMBER",
	}
	for _, m := range months {
		b, _ := font.BoundString(fonts.Month, m)
		w := float64(b.Max.X-b.Min.X) / 64.0
		if w > MonthLabelRect.W-4 {
			t.Fatalf("month %q width (%v) exceeds MonthLabelRect.W (%v)", m, w, MonthLabelRect.W)
		}
	}
	yb, _ := font.BoundString(fonts.Year, "2026")
	yw := float64(yb.Max.X-yb.Min.X) / 64.0
	if yw > YearLabelRect.W-4 {
		t.Fatalf("year width (%v) exceeds YearLabelRect.W (%v)", yw, YearLabelRect.W)
	}
}

func TestDPIScaledWindowSizeAndRender125(t *testing.T) {
	w96, h96 := ScaledWindowSize(96)
	if w96 != 492 || h96 != 622 {
		t.Fatalf("ScaledWindowSize(96) = (%d,%d), want (492,622)", w96, h96)
	}
	const dpi125 = 120
	w125, h125 := ScaledWindowSize(dpi125)
	if w125 != 615 || h125 != 778 {
		t.Fatalf("ScaledWindowSize(120) = (%d,%d), want (615,778)", w125, h125)
	}

	scale := ScaleForDPI(dpi125)
	fonts, err := LoadFontsForDPI(float64(dpi125))
	if err != nil {
		t.Fatalf("LoadFontsForDPI(120) failed: %v", err)
	}
	defer fonts.Close()

	base := gfx.NewScaledCanvas(w125, h125, scale)
	RenderBase(base)

	canvas := gfx.NewScaledCanvas(w125, h125, scale)
	st := RenderState{PillLabel: "Today", HeaderMonth: "DECEMBER", HeaderYear: "2026"}
	RenderWithBase(canvas, base, st, fonts, ContentHooks{})

	bgra := make([]byte, w125*h125*4)
	canvas.ToPremulBGRA(bgra)

	corners := [][2]int{{0, 0}, {w125 - 1, 0}, {0, h125 - 1}, {w125 - 1, h125 - 1}}
	for _, pt := range corners {
		_, _, _, a := canvas.PixelPremulRGBA(pt[0], pt[1])
		if a != 0 {
			t.Fatalf("expected transparent 125%% outer corner %v, got alpha=%d", pt, a)
		}
	}

	// Scaled binding ring protrusion (logical 106, 30 -> physical 133, 38) must be opaque.
	_, _, _, ringAlpha := canvas.PixelPremulRGBA(int(math.Round(106*scale)), int(math.Round(30*scale)))
	if ringAlpha != 255 {
		t.Fatalf("expected opaque scaled ring pixel, got alpha=%d", ringAlpha)
	}

	for i := 0; i < w125*h125; i++ {
		b, g, r, a := bgra[i*4+0], bgra[i*4+1], bgra[i*4+2], bgra[i*4+3]
		if r > a || g > a || b > a {
			t.Fatalf("125%% pixel %d violates premul invariant BGRA=(%d,%d,%d,%d)", i, b, g, r, a)
		}
	}

	// Verify 120 DPI month & year glyphs fit inside scaled label slots.
	for _, m := range []string{"SEPTEMBER", "DECEMBER", "FEBRUARY"} {
		b, _ := font.BoundString(fonts.Month, m)
		mw := float64(b.Max.X-b.Min.X) / 64.0
		if mw > (MonthLabelRect.W-4)*scale {
			t.Fatalf("120 DPI month %q width (%v) exceeds scaled slot (%v)", m, mw, (MonthLabelRect.W-4)*scale)
		}
	}
	yb, _ := font.BoundString(fonts.Year, "2026")
	yw := float64(yb.Max.X-yb.Min.X) / 64.0
	if yw > (YearLabelRect.W-4)*scale {
		t.Fatalf("120 DPI year width (%v) exceeds scaled slot (%v)", yw, (YearLabelRect.W-4)*scale)
	}

	// Verify physical-to-logical mouse coordinate conversion for 125% DPI.
	if !HitTestClose(535.0/scale, 92.5/scale) {
		t.Fatal("expected scaled close center (535, 92.5) / 1.25 to hit")
	}
	if !HitTestPill(307.5/scale, 707.5/scale, false) {
		t.Fatal("expected scaled pill center (307.5, 707.5) / 1.25 to hit")
	}
}

func TestDrawTextMultiCharMatchesUncachedReference(t *testing.T) {
	fonts, err := LoadFonts()
	if err != nil {
		t.Fatalf("LoadFonts failed: %v", err)
	}
	defer fonts.Close()

	drawUncachedRef := func(c *gfx.Canvas, r gfx.Rect, face font.Face, text string, col gfx.Color) {
		bounds, _ := font.BoundString(face, text)
		minX := float64(bounds.Min.X) / 64.0
		maxX := float64(bounds.Max.X) / 64.0
		minY := float64(bounds.Min.Y) / 64.0
		maxY := float64(bounds.Max.Y) / 64.0
		textW := maxX - minX
		dotX := r.X + (r.W-textW)*0.5 - minX
		capH := float64(face.Metrics().CapHeight) / 64.0
		dotY := r.CenterY() + capH*0.5
		if capH <= 0 {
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
				for py := dr.Min.Y; py < dr.Max.Y; py++ {
					my := maskp.Y + (py - dr.Min.Y)
					for px := dr.Min.X; px < dr.Max.X; px++ {
						mx := maskp.X + (px - dr.Min.X)
						_, _, _, ma := mask.At(mx, my).RGBA()
						if ma > 0 {
							c.BlendPixel(px, py, col, float64(ma>>8)/255.0)
						}
					}
				}
			}
			dot.X += advance
			prevC = ru
		}
	}

	samples := []struct {
		text string
		face font.Face
		rect gfx.Rect
	}{
		{"DECEMBER", fonts.Month, MonthLabelRect},
		{"2026", fonts.Year, YearLabelRect},
		{"Today", fonts.Pill, PillBaseRect},
		{"28", fonts.Pill, gfx.Rect{X: 100, Y: 200, W: 44, H: 44}},
	}

	col := gfx.RGBA(255, 255, 255, 255)
	for _, s := range samples {
		got := gfx.NewCanvas(WindowWidth, WindowHeight)
		want := gfx.NewCanvas(WindowWidth, WindowHeight)
		got.DrawTextCentered(s.rect, s.face, s.text, col)
		// Call twice to verify cache hit produces identical output too.
		got2 := gfx.NewCanvas(WindowWidth, WindowHeight)
		got2.DrawTextCentered(s.rect, s.face, s.text, col)
		drawUncachedRef(want, s.rect, s.face, s.text, col)

		for y := 0; y < WindowHeight; y++ {
			for x := 0; x < WindowWidth; x++ {
				gr, gg, gb, ga := got.PixelPremulRGBA(x, y)
				g2r, g2g, g2b, g2a := got2.PixelPremulRGBA(x, y)
				wr, wg, wb, wa := want.PixelPremulRGBA(x, y)
				if gr != wr || gg != wg || gb != wb || ga != wa {
					t.Fatalf("%q mismatch vs uncached at (%d,%d): got (%d,%d,%d,%d) want (%d,%d,%d,%d)", s.text, x, y, gr, gg, gb, ga, wr, wg, wb, wa)
				}
				if g2r != gr || g2g != gg || g2b != gb || g2a != ga {
					t.Fatalf("%q cache hit mismatch at (%d,%d)", s.text, x, y)
				}
			}
		}
	}
}
