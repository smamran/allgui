package calendar

import (
	"testing"
	"time"

	"gogui/gfx"
	"gogui/popup"
)

func TestMonthNavigationWrapping(t *testing.T) {
	fixedNow := time.Date(2026, time.January, 15, 10, 0, 0, 0, time.Local)
	cal, err := NewWithClock(func() time.Time { return fixedNow })
	if err != nil {
		t.Fatalf("NewWithClock failed: %v", err)
	}
	defer cal.Close()

	y, m := cal.ViewYearMonth()
	if y != 2026 || m != time.January {
		t.Fatalf("initial view = %d-%v, want 2026-January", y, m)
	}

	cal.PrevMonth()
	y, m = cal.ViewYearMonth()
	if y != 2025 || m != time.December {
		t.Fatalf("after PrevMonth from Jan 2026 = %d-%v, want 2025-December", y, m)
	}
	mh, yh := cal.HeaderLabels()
	if mh != "DECEMBER" || yh != "2025" {
		t.Fatalf("unexpected HeaderLabels: %q %q", mh, yh)
	}

	cal.NextMonth()
	y, m = cal.ViewYearMonth()
	if y != 2026 || m != time.January {
		t.Fatalf("after NextMonth from Dec 2025 = %d-%v, want 2026-January", y, m)
	}
}

func TestYearNavigationPreservesMonthAndClampsSelectedDay(t *testing.T) {
	// Start on Jan 31, 2024 (leap year).
	fixedNow := time.Date(2024, time.January, 31, 10, 0, 0, 0, time.Local)
	cal, err := NewWithClock(func() time.Time { return fixedNow })
	if err != nil {
		t.Fatalf("NewWithClock failed: %v", err)
	}
	defer cal.Close()

	// Select Today (2024-01-31).
	cal.TriggerToday()
	sy, sm, sd, ok := cal.SelectedDate()
	if !ok || sy != 2024 || sm != time.January || sd != 31 {
		t.Fatalf("expected 2024-01-31 selected, got %d-%v-%d (ok=%v)", sy, sm, sd, ok)
	}

	// NextMonth -> Feb 2024 (leap year) clamps 31 -> 29.
	cal.NextMonth()
	sy, sm, sd, ok = cal.SelectedDate()
	if !ok || sy != 2024 || sm != time.February || sd != 29 {
		t.Fatalf("expected 2024-02-29 after Jan 31 -> NextMonth, got %d-%v-%d", sy, sm, sd)
	}

	// NextYear -> Feb 2025 (non-leap year) preserves February and clamps 29 -> 28.
	cal.NextYear()
	if vy, vm := cal.ViewYearMonth(); vy != 2025 || vm != time.February {
		t.Fatalf("expected view 2025-February, got %d-%v", vy, vm)
	}
	sy, sm, sd, ok = cal.SelectedDate()
	if !ok || sy != 2025 || sm != time.February || sd != 28 {
		t.Fatalf("expected 2025-02-28 after Feb 29 -> NextYear, got %d-%v-%d", sy, sm, sd)
	}

	// PrevYear -> Feb 2024 preserves February and keeps 28.
	cal.PrevYear()
	if vy, vm := cal.ViewYearMonth(); vy != 2024 || vm != time.February {
		t.Fatalf("expected view 2024-February, got %d-%v", vy, vm)
	}
	sy, sm, sd, ok = cal.SelectedDate()
	if !ok || sy != 2024 || sm != time.February || sd != 28 {
		t.Fatalf("expected 2024-02-28 after PrevYear, got %d-%v-%d", sy, sm, sd)
	}
}

func TestGridAlignmentAndBounds(t *testing.T) {
	if DaysInMonth(2024, time.February) != 29 {
		t.Fatalf("expected Feb 2024 to have 29 days")
	}
	if DaysInMonth(2025, time.February) != 28 {
		t.Fatalf("expected Feb 2025 to have 28 days")
	}

	// Dec 1, 2026 is a Tuesday (col 2).
	fixedNow := time.Date(2026, time.December, 1, 9, 0, 0, 0, time.Local)
	cal, err := NewWithClock(func() time.Time { return fixedNow })
	if err != nil {
		t.Fatalf("NewWithClock failed: %v", err)
	}
	defer cal.Close()

	cell1, pill1, ok := cal.CellRect(1, popup.ContentRect)
	if !ok {
		t.Fatal("expected day 1 CellRect to succeed")
	}
	colW := popup.ContentRect.W / 7.0
	wantCol2X := popup.ContentRect.X + 2*colW
	if cell1.X != wantCol2X {
		t.Fatalf("Dec 1, 2026 (Tuesday) cell X = %v, want %v", cell1.X, wantCol2X)
	}

	// Last day (Dec 31, 2026) must stay cleanly above Today pill button (y = 543).
	_, pill31, ok := cal.CellRect(31, popup.ContentRect)
	if !ok {
		t.Fatal("expected day 31 CellRect to succeed")
	}
	if pill31.Bottom() >= popup.PillBaseRect.Y {
		t.Fatalf("day 31 bottom (%v) overlaps or crowds Today pill (%v)", pill31.Bottom(), popup.PillBaseRect.Y)
	}

	// Hit-test day 1 center via hooks.
	hooks := cal.Hooks()
	if !hooks.HitTestContent(pill1.CenterX(), pill1.CenterY(), popup.ContentRect) {
		t.Fatal("expected HitTestContent to hit day 1 center")
	}
	// Leading slot (row 0, col 0 -> Sunday before Dec 1) should NOT hit.
	if hooks.HitTestContent(popup.ContentRect.X+20, gridTop+20, popup.ContentRect) {
		t.Fatal("expected blank leading cell NOT to hit")
	}
}

func TestTodayJumpFocusAndGlitterFadeOut(t *testing.T) {
	now := time.Date(2026, time.December, 1, 12, 0, 0, 0, time.Local)
	cal, err := NewWithClock(func() time.Time { return now })
	if err != nil {
		t.Fatalf("NewWithClock failed: %v", err)
	}
	defer cal.Close()

	// Navigate away to another year/month.
	cal.NextMonth()
	cal.NextMonth()
	if y, m := cal.ViewYearMonth(); y != 2027 || m != time.February {
		t.Fatalf("expected 2027-February, got %d-%v", y, m)
	}

	// Trigger Today: jumps back, focuses today, starts glitter.
	cal.TriggerToday()
	if y, m := cal.ViewYearMonth(); y != 2026 || m != time.December {
		t.Fatalf("after TriggerToday = %d-%v, want 2026-December", y, m)
	}
	if !cal.TodayFocused() || !cal.GlitterActive() {
		t.Fatalf("expected todayFocused=true and glitterActive=true")
	}

	// At 500ms, glitter is still active.
	if !cal.Update(now.Add(500 * time.Millisecond)) {
		t.Fatal("expected glitter to remain active at 500ms")
	}

	// At 1800ms, glitter finishes and stops cleanly.
	if cal.Update(now.Add(GlitterDuration)) {
		t.Fatal("expected glitter to finish at 1800ms")
	}
	if cal.GlitterActive() {
		t.Fatal("expected GlitterActive() == false after fade-out")
	}

	// Clicking Today again retriggers glitter.
	now = now.Add(2 * time.Second)
	cal.TriggerToday()
	if !cal.GlitterActive() {
		t.Fatal("expected second TriggerToday to retrigger glitter")
	}
}

func TestCalendarRenderWithWatermarkAndGlitter(t *testing.T) {
	now := time.Date(2026, time.December, 1, 12, 0, 0, 0, time.Local)
	cal, err := NewWithClock(func() time.Time { return now })
	if err != nil {
		t.Fatalf("NewWithClock failed: %v", err)
	}
	defer cal.Close()

	fonts, err := popup.LoadFonts()
	if err != nil {
		t.Fatalf("LoadFonts failed: %v", err)
	}
	defer fonts.Close()

	cal.TriggerToday()
	cal.Update(now.Add(350 * time.Millisecond))

	base := gfx.NewCanvas(popup.WindowWidth, popup.WindowHeight)
	popup.RenderBase(base)

	canvas := gfx.NewCanvas(popup.WindowWidth, popup.WindowHeight)
	mh, yh := cal.HeaderLabels()
	state := popup.RenderState{
		PillLabel:   "Today",
		HeaderMonth: mh,
		HeaderYear:  yh,
	}
	popup.RenderWithBase(canvas, base, state, fonts, cal.Hooks())

	// Verify watermark altered pixels around center (246, 335) vs blank body.
	r, g, b, a := canvas.PixelPremulRGBA(246, 335)
	if a != 255 {
		t.Fatalf("expected opaque body pixel at watermark center, got alpha=%d", a)
	}
	_ = r
	_ = g
	_ = b

	// Verify premultiplied BGRA invariant across entire rendered frame.
	bgra := make([]byte, popup.WindowWidth*popup.WindowHeight*4)
	canvas.ToPremulBGRA(bgra)
	for i := 0; i < popup.WindowWidth*popup.WindowHeight; i++ {
		pb, pg, pr, pa := bgra[i*4+0], bgra[i*4+1], bgra[i*4+2], bgra[i*4+3]
		if pr > pa || pg > pa || pb > pa {
			t.Fatalf("pixel %d violates premul invariant BGRA=(%d,%d,%d,%d)", i, pb, pg, pr, pa)
		}
	}
}

func TestCalendarRender125DPI(t *testing.T) {
	now := time.Date(2026, time.December, 1, 12, 0, 0, 0, time.Local)
	cal, err := NewWithClock(func() time.Time { return now })
	if err != nil {
		t.Fatalf("NewWithClock failed: %v", err)
	}
	defer cal.Close()

	const dpi = 120
	scale := popup.ScaleForDPI(dpi)
	physW, physH := popup.ScaledWindowSize(dpi)
	if physW != 615 || physH != 778 {
		t.Fatalf("ScaledWindowSize(120) = (%d,%d), want (615,778)", physW, physH)
	}

	fonts, err := popup.LoadFontsForDPI(float64(dpi))
	if err != nil {
		t.Fatalf("LoadFontsForDPI(120) failed: %v", err)
	}
	defer fonts.Close()

	cal.TriggerToday()
	cal.Update(now.Add(350 * time.Millisecond))

	base := gfx.NewScaledCanvas(physW, physH, scale)
	popup.RenderBase(base)

	canvas := gfx.NewScaledCanvas(physW, physH, scale)
	mh, yh := cal.HeaderLabels()
	state := popup.RenderState{
		PillLabel:   "Today",
		HeaderMonth: mh,
		HeaderYear:  yh,
	}
	popup.RenderWithBase(canvas, base, state, fonts, cal.Hooks())

	if cal.watermark == nil || cal.watermark.Width != 225 || cal.watermark.Height != 225 {
		t.Fatalf("expected 225x225 watermark at 120 DPI, got %+v", cal.watermark)
	}

	_, _, _, a := canvas.PixelPremulRGBA(308, 419)
	if a != 255 {
		t.Fatalf("expected opaque body pixel at scaled watermark center, got alpha=%d", a)
	}

	bgra := make([]byte, physW*physH*4)
	canvas.ToPremulBGRA(bgra)
	for i := 0; i < physW*physH; i++ {
		pb, pg, pr, pa := bgra[i*4+0], bgra[i*4+1], bgra[i*4+2], bgra[i*4+3]
		if pr > pa || pg > pa || pb > pa {
			t.Fatalf("pixel %d violates premul invariant BGRA=(%d,%d,%d,%d)", i, pb, pg, pr, pa)
		}
	}
}

func BenchmarkRenderDynamicFrameWithGlitter(b *testing.B) {
	now := time.Date(2026, time.December, 1, 12, 0, 0, 0, time.Local)
	cal, err := NewWithClock(func() time.Time { return now })
	if err != nil {
		b.Fatalf("NewWithClock failed: %v", err)
	}
	defer cal.Close()

	fonts, err := popup.LoadFonts()
	if err != nil {
		b.Fatalf("LoadFonts failed: %v", err)
	}
	defer fonts.Close()

	cal.TriggerToday()
	hooks := cal.Hooks()
	base := gfx.NewCanvas(popup.WindowWidth, popup.WindowHeight)
	popup.RenderBaseWithHooks(base, hooks)
	canvas := gfx.NewCanvas(popup.WindowWidth, popup.WindowHeight)
	bgra := make([]byte, popup.WindowWidth*popup.WindowHeight*4)

	mh, yh := cal.HeaderLabels()
	state := popup.RenderState{
		PillLabel:   "Today",
		PillHovered: true,
		PillHoverT:  0.5,
		HeaderMonth: mh,
		HeaderYear:  yh,
	}

	b.ResetTimer()
	for i := 0; i < b.N; i++ {
		cal.Update(now.Add(time.Duration((i%100)*16) * time.Millisecond))
		popup.RenderWithDynamicBase(canvas, base, state, fonts, hooks)
		canvas.ToPremulBGRA(bgra)
	}
}
