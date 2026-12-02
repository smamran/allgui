package calendar

import (
	"bytes"
	"fmt"
	"image"
	"image/png"
	"math"
	"strings"
	"time"

	"golang.org/x/image/font"

	"gogui/assets"
	"gogui/gfx"
	"gogui/popup"
)

const (
	// GlitterDuration is the total fade-out duration of the Today glitter burst.
	GlitterDuration = 1800 * time.Millisecond

	watermarkSizePx  = 180
	watermarkCenterX = 246
	watermarkCenterY = 335
	watermarkAlpha   = 0.12

	weekdayRowTop    = 144.0
	weekdayRowHeight = 28.0
	dividerY         = 179.0
	gridTop          = 186.0
	gridBottom       = 516.0
	gridCols         = 7
	gridRows         = 6

	cellPillSize   = 44.0
	cellPillRadius = 13.0
)

var weekdayNames = [gridCols]string{"SUN", "MON", "TUE", "WED", "THU", "FRI", "SAT"}

var dayLabels = [32]string{
	"", "1", "2", "3", "4", "5", "6", "7", "8", "9", "10",
	"11", "12", "13", "14", "15", "16", "17", "18", "19", "20",
	"21", "22", "23", "24", "25", "26", "27", "28", "29", "30", "31",
}

var (
	colorSunday   = gfx.Hex(0xF87171)
	colorWeekday  = gfx.Hex(0x98A0B3)
	colorDayText  = gfx.Hex(0xF1F4F9)
	colorAmber    = gfx.Hex(0xFFC107)
	colorGold     = gfx.Hex(0xFFE24D)
	colorCornsilk = gfx.Hex(0xFFF8DC)
)

type sparkleParticle struct {
	angle        float64
	r0           float64
	r1           float64
	riseY        float64
	delay        float64
	life         float64
	maxSize      float64
	rot0         float64
	rotSpeed     float64
	twinkleFreq  float64
	twinklePhase float64
	color        gfx.Color
	isStar       bool
}

// Calendar manages monthly calendar state, hit-testing, watermark rendering, and the Today glitter burst.
type Calendar struct {
	nowFunc func() time.Time

	viewYear  int
	viewMonth time.Month

	hoveredDay    int
	selectedYear  int
	selectedMonth time.Month
	selectedDay   int
	todayFocused  bool

	dpi         uint32
	scale       float64
	logoImg     image.Image
	watermark   *gfx.Sprite
	weekdayFont font.Face
	dayFont     font.Face

	glitterActive   bool
	glitterStart    time.Time
	glitterProgress float64
	sparkles        []sparkleParticle
}

// New initializes a Calendar set to the current local year and month, loading embedded watermark and fonts.
func New() (*Calendar, error) {
	c, err := NewWithClock(time.Now)
	if err != nil {
		return nil, err
	}
	return c, nil
}

// NewWithClock initializes a Calendar using a custom clock function (useful for deterministic tests).
func NewWithClock(nowFn func() time.Time) (*Calendar, error) {
	if nowFn == nil {
		nowFn = time.Now
	}

	var logoImg image.Image
	if img, decErr := png.Decode(bytes.NewReader(assets.LogoPNG)); decErr == nil {
		logoImg = img
	}

	now := nowFn().Local()
	c := &Calendar{
		nowFunc:   nowFn,
		viewYear:  now.Year(),
		viewMonth: now.Month(),
		logoImg:   logoImg,
		sparkles:  buildSparkles(),
	}
	if err := c.SetDPI(96); err != nil {
		return nil, err
	}
	return c, nil
}

// SetDPI updates the calendar's fonts and watermark sprite to render crisply at the given DPI.
func (c *Calendar) SetDPI(dpi uint32) error {
	if dpi == 0 {
		dpi = 96
	}
	if c.dpi == dpi && c.weekdayFont != nil && c.dayFont != nil {
		return nil
	}

	weekdayFont, err := popup.LoadSystemFontDPI(true, 9.5, float64(dpi))
	if err != nil {
		return err
	}
	dayFont, err := popup.LoadSystemFontDPI(false, 12.0, float64(dpi))
	if err != nil {
		weekdayFont.Close()
		return err
	}

	scale := popup.ScaleForDPI(dpi)
	var watermark *gfx.Sprite
	if c.logoImg != nil {
		physSize := int(math.Round(float64(watermarkSizePx) * scale))
		if physSize < 1 {
			physSize = 1
		}
		watermark = gfx.NewSpriteScaled(c.logoImg, physSize, physSize)
	}

	if c.weekdayFont != nil {
		c.weekdayFont.Close()
	}
	if c.dayFont != nil {
		c.dayFont.Close()
	}
	c.weekdayFont = weekdayFont
	c.dayFont = dayFont
	c.watermark = watermark
	c.dpi = dpi
	c.scale = scale
	return nil
}

// Close releases font faces owned by Calendar.
func (c *Calendar) Close() {
	if c.weekdayFont != nil {
		c.weekdayFont.Close()
		c.weekdayFont = nil
	}
	if c.dayFont != nil {
		c.dayFont.Close()
		c.dayFont = nil
	}
}

// ViewYearMonth returns the currently displayed year and month.
func (c *Calendar) ViewYearMonth() (int, time.Month) {
	return c.viewYear, c.viewMonth
}

// HeaderLabels returns the uppercase month name and 4-digit year string for the crimson header.
func (c *Calendar) HeaderLabels() (month, year string) {
	return strings.ToUpper(c.viewMonth.String()), fmt.Sprintf("%04d", c.viewYear)
}

// SelectedDate returns the currently selected/focused date, if any.
func (c *Calendar) SelectedDate() (year int, month time.Month, day int, ok bool) {
	if c.selectedDay <= 0 {
		return 0, 0, 0, false
	}
	return c.selectedYear, c.selectedMonth, c.selectedDay, true
}

func (c *Calendar) syncSelectionAfterViewChange(oldYear int, oldMonth time.Month) {
	if c.selectedDay > 0 && c.selectedYear == oldYear && c.selectedMonth == oldMonth {
		maxDay := DaysInMonth(c.viewYear, c.viewMonth)
		if c.selectedDay > maxDay {
			c.selectedDay = maxDay
		}
		c.selectedYear = c.viewYear
		c.selectedMonth = c.viewMonth
		now := c.nowFunc().Local()
		c.todayFocused = c.selectedYear == now.Year() && c.selectedMonth == now.Month() && c.selectedDay == now.Day()
	}
	c.glitterActive = false
	c.glitterProgress = 0
	c.hoveredDay = 0
}

// PrevMonth navigates to the previous month, wrapping from January to December of the previous year.
func (c *Calendar) PrevMonth() {
	oldYear, oldMonth := c.viewYear, c.viewMonth
	if c.viewMonth == time.January {
		if c.viewYear > 1 {
			c.viewMonth = time.December
			c.viewYear--
		}
	} else {
		c.viewMonth--
	}
	c.syncSelectionAfterViewChange(oldYear, oldMonth)
}

// NextMonth navigates to the next month, wrapping from December to January of the next year.
func (c *Calendar) NextMonth() {
	oldYear, oldMonth := c.viewYear, c.viewMonth
	if c.viewMonth == time.December {
		if c.viewYear < 9999 {
			c.viewMonth = time.January
			c.viewYear++
		}
	} else {
		c.viewMonth++
	}
	c.syncSelectionAfterViewChange(oldYear, oldMonth)
}

// PrevYear navigates backward by one year while keeping the displayed month unchanged.
func (c *Calendar) PrevYear() {
	c.StepYear(-1)
}

// NextYear navigates forward by one year while keeping the displayed month unchanged.
func (c *Calendar) NextYear() {
	c.StepYear(1)
}

// StepYear shifts the displayed year by delta while keeping the displayed month unchanged.
func (c *Calendar) StepYear(delta int) {
	if delta == 0 {
		return
	}
	oldYear, oldMonth := c.viewYear, c.viewMonth
	newYear := c.viewYear + delta
	if newYear < 1 {
		newYear = 1
	} else if newYear > 9999 {
		newYear = 9999
	}
	c.viewYear = newYear
	c.syncSelectionAfterViewChange(oldYear, oldMonth)
}

// TriggerToday jumps back to the system's local month/year, focuses today's cell, and starts the glitter burst.
func (c *Calendar) TriggerToday() {
	now := c.nowFunc().Local()
	c.viewYear = now.Year()
	c.viewMonth = now.Month()
	c.selectedYear = now.Year()
	c.selectedMonth = now.Month()
	c.selectedDay = now.Day()
	c.todayFocused = true
	c.hoveredDay = 0
	c.glitterActive = true
	c.glitterStart = now
	c.glitterProgress = 0
}

// Update advances the golden glitter animation. It returns true while the animation remains active.
func (c *Calendar) Update(now time.Time) bool {
	if !c.glitterActive {
		return false
	}
	elapsed := now.Sub(c.glitterStart)
	if elapsed <= 0 {
		c.glitterProgress = 0
		return true
	}
	p := float64(elapsed) / float64(GlitterDuration)
	if p >= 1.0 {
		c.glitterProgress = 1.0
		c.glitterActive = false
		return false
	}
	c.glitterProgress = p
	return true
}

// GlitterActive reports whether the golden glitter burst is currently running.
func (c *Calendar) GlitterActive() bool {
	return c.glitterActive
}

// TodayFocused reports whether today's cell is currently focused via the Today action.
func (c *Calendar) TodayFocused() bool {
	return c.todayFocused
}

// DaysInMonth returns the number of days in the given year and month.
func DaysInMonth(year int, month time.Month) int {
	return time.Date(year, month+1, 0, 0, 0, 0, 0, time.Local).Day()
}

// CellRect returns the outer grid cell and centered pill rectangle for day (1-based) inside contentRect.
func (c *Calendar) CellRect(day int, contentRect gfx.Rect) (cellRect, pillRect gfx.Rect, ok bool) {
	days := DaysInMonth(c.viewYear, c.viewMonth)
	if day < 1 || day > days {
		return gfx.Rect{}, gfx.Rect{}, false
	}
	firstWeekday := int(time.Date(c.viewYear, c.viewMonth, 1, 0, 0, 0, 0, time.Local).Weekday())
	slot := firstWeekday + (day - 1)
	row := slot / gridCols
	col := slot % gridCols

	colW := contentRect.W / float64(gridCols)
	rowH := (gridBottom - gridTop) / float64(gridRows)
	cellRect = gfx.Rect{
		X: contentRect.X + float64(col)*colW,
		Y: gridTop + float64(row)*rowH,
		W: colW,
		H: rowH,
	}
	pillRect = gfx.Rect{
		X: cellRect.CenterX() - cellPillSize*0.5,
		Y: cellRect.CenterY() - cellPillSize*0.5,
		W: cellPillSize,
		H: cellPillSize,
	}
	return cellRect, pillRect, true
}

func (c *Calendar) dayAt(x, y float64, contentRect gfx.Rect) int {
	if y < gridTop || y >= gridBottom || x < contentRect.X || x >= contentRect.Right() {
		return 0
	}
	colW := contentRect.W / float64(gridCols)
	rowH := (gridBottom - gridTop) / float64(gridRows)
	col := int((x - contentRect.X) / colW)
	row := int((y - gridTop) / rowH)
	if col < 0 || col >= gridCols || row < 0 || row >= gridRows {
		return 0
	}
	firstWeekday := int(time.Date(c.viewYear, c.viewMonth, 1, 0, 0, 0, 0, time.Local).Weekday())
	day := row*gridCols + col - firstWeekday + 1
	days := DaysInMonth(c.viewYear, c.viewMonth)
	if day < 1 || day > days {
		return 0
	}
	_, pill, ok := c.CellRect(day, contentRect)
	if !ok {
		return 0
	}
	hitPill := pill.Expand(-2, -2, 2, 2)
	if x >= hitPill.X && x <= hitPill.Right() && y >= hitPill.Y && y <= hitPill.Bottom() {
		return day
	}
	return 0
}

// Hooks returns popup.ContentHooks wired to this Calendar instance.
func (c *Calendar) Hooks() popup.ContentHooks {
	return popup.ContentHooks{
		PaintContent: func(canvas *gfx.Canvas, contentRect gfx.Rect, _ popup.RenderState) {
			c.Paint(canvas, contentRect)
		},
		PaintStaticContent: func(canvas *gfx.Canvas, contentRect gfx.Rect) {
			c.PaintStatic(canvas, contentRect)
		},
		PaintDynamicContent: func(canvas *gfx.Canvas, contentRect gfx.Rect, _ popup.RenderState) {
			c.PaintDynamic(canvas, contentRect)
		},
		HitTestContent: func(x, y float64, contentRect gfx.Rect) bool {
			return c.dayAt(x, y, contentRect) > 0
		},
		OnContentMove: func(x, y float64, contentRect gfx.Rect) bool {
			d := c.dayAt(x, y, contentRect)
			if d != c.hoveredDay {
				c.hoveredDay = d
				return true
			}
			return false
		},
		OnContentDown: func(x, y float64, contentRect gfx.Rect) bool {
			d := c.dayAt(x, y, contentRect)
			if d <= 0 {
				return false
			}
			now := c.nowFunc().Local()
			c.selectedYear = c.viewYear
			c.selectedMonth = c.viewMonth
			c.selectedDay = d
			c.todayFocused = c.viewYear == now.Year() && c.viewMonth == now.Month() && d == now.Day()
			return true
		},
		OnContentLeave: func() bool {
			if c.hoveredDay != 0 {
				c.hoveredDay = 0
				return true
			}
			return false
		},
		OnDPIChanged: func(dpi uint32) {
			_ = c.SetDPI(dpi)
		},
	}
}

// Paint renders the faded logo watermark, weekday header, monthly day grid, and any active glitter burst.
func (c *Calendar) Paint(canvas *gfx.Canvas, contentRect gfx.Rect) {
	c.PaintStatic(canvas, contentRect)
	c.PaintDynamic(canvas, contentRect)
}

// PaintStatic renders the unchanging calendar backdrop layers (watermark, weekday header, divider) once per DPI.
func (c *Calendar) PaintStatic(canvas *gfx.Canvas, contentRect gfx.Rect) {
	scale := canvas.EffectiveScale()
	targetDPI := uint32(math.Round(96.0 * scale))
	if targetDPI > 0 && targetDPI != c.dpi {
		_ = c.SetDPI(targetDPI)
	}

	// 1. Faded project logo watermark centered at logical (246, 335) behind calendar text.
	if c.watermark != nil {
		wx := int(math.Round(float64(watermarkCenterX)*scale - float64(c.watermark.Width)*0.5))
		wy := int(math.Round(float64(watermarkCenterY)*scale - float64(c.watermark.Height)*0.5))
		canvas.DrawSprite(wx, wy, c.watermark, watermarkAlpha)
	}

	// 2. Weekday header row (SUN .. SAT) + subtle separator line.
	colW := contentRect.W / float64(gridCols)
	for col := 0; col < gridCols; col++ {
		r := gfx.Rect{
			X: contentRect.X + float64(col)*colW,
			Y: weekdayRowTop,
			W: colW,
			H: weekdayRowHeight,
		}
		colColor := colorWeekday
		if col == 0 {
			colColor = colorSunday
		}
		canvas.DrawTextCentered(r, c.weekdayFont, weekdayNames[col], colColor)
	}
	canvas.StrokeHorizontalLine(
		contentRect.X+6,
		contentRect.Right()-6,
		dividerY,
		1.0,
		gfx.Solid(gfx.RGBA(255, 255, 255, 16)),
	)
}

// PaintDynamic renders only the per-frame dynamic calendar cells and glitter effects.
func (c *Calendar) PaintDynamic(canvas *gfx.Canvas, contentRect gfx.Rect) {
	scale := canvas.EffectiveScale()
	targetDPI := uint32(math.Round(96.0 * scale))
	if targetDPI > 0 && targetDPI != c.dpi {
		_ = c.SetDPI(targetDPI)
	}

	// 3. Day grid (1..daysInMonth).
	now := c.nowFunc().Local()
	isCurrentMonth := c.viewYear == now.Year() && c.viewMonth == now.Month()
	todayDay := now.Day()

	days := DaysInMonth(c.viewYear, c.viewMonth)
	firstWeekday := int(time.Date(c.viewYear, c.viewMonth, 1, 0, 0, 0, 0, time.Local).Weekday())
	pillRadii := gfx.UniformRadii(cellPillRadius)
	colW := contentRect.W / float64(gridCols)
	rowH := (gridBottom - gridTop) / float64(gridRows)

	var todayPill gfx.Rect
	var hasTodayPill bool

	for day := 1; day <= days; day++ {
		slot := firstWeekday + (day - 1)
		row := slot / gridCols
		col := slot % gridCols
		cellX := contentRect.X + float64(col)*colW
		cellY := gridTop + float64(row)*rowH
		pill := gfx.Rect{
			X: cellX + colW*0.5 - cellPillSize*0.5,
			Y: cellY + rowH*0.5 - cellPillSize*0.5,
			W: cellPillSize,
			H: cellPillSize,
		}

		isToday := isCurrentMonth && day == todayDay
		isSelected := c.selectedYear == c.viewYear && c.selectedMonth == c.viewMonth && c.selectedDay == day
		isHovered := c.hoveredDay == day

		if isToday {
			todayPill = pill
			hasTodayPill = true
		}

		// Draw glitter glow behind today's pill before painting the cell foreground.
		if isToday && c.glitterActive {
			c.paintGlitterBackGlow(canvas, pill)
		}

		// Cell pill background/ring.
		switch {
		case isToday && c.todayFocused:
			fill := gfx.VerticalGradient(pill.Y, pill.Bottom(), []gfx.Stop{
				{Pos: 0.0, Color: gfx.RGBA(255, 226, 77, 58)},
				{Pos: 1.0, Color: gfx.RGBA(255, 193, 7, 36)},
			})
			canvas.FillRoundedRect(pill, pillRadii, fill)
			ring := gfx.VerticalGradient(pill.Y, pill.Bottom(), []gfx.Stop{
				{Pos: 0.0, Color: gfx.RGBA(255, 248, 220, 235)},
				{Pos: 0.5, Color: gfx.RGBA(255, 226, 77, 235)},
				{Pos: 1.0, Color: gfx.RGBA(255, 193, 7, 225)},
			})
			canvas.StrokeRoundedRect(pill.Inset(0.8), gfx.UniformRadii(cellPillRadius-0.8), 1.75, nil, ring)
		case isToday:
			fillAlpha := uint8(28)
			if isHovered {
				fillAlpha = 42
			}
			canvas.FillRoundedRect(pill, pillRadii, gfx.Solid(gfx.RGBA(255, 193, 7, fillAlpha)))
			canvas.StrokeRoundedRect(pill.Inset(0.75), gfx.UniformRadii(cellPillRadius-0.75), 1.5, nil, gfx.Solid(gfx.RGBA(255, 193, 7, 200)))
		case isSelected:
			fillAlpha := uint8(24)
			if isHovered {
				fillAlpha = 34
			}
			canvas.FillRoundedRect(pill, pillRadii, gfx.Solid(gfx.RGBA(255, 255, 255, fillAlpha)))
			canvas.StrokeRoundedRect(pill.Inset(0.6), gfx.UniformRadii(cellPillRadius-0.6), 1.2, nil, gfx.Solid(gfx.RGBA(255, 255, 255, 85)))
		case isHovered:
			canvas.FillRoundedRect(pill, pillRadii, gfx.Solid(gfx.RGBA(255, 255, 255, 18)))
			canvas.StrokeRoundedRect(pill.Inset(0.5), gfx.UniformRadii(cellPillRadius-0.5), 1.0, nil, gfx.Solid(gfx.RGBA(255, 255, 255, 34)))
		}

		// Golden shimmer sweep clipped inside today's pill.
		if isToday && c.glitterActive {
			c.paintGlitterShimmer(canvas, pill)
		}

		// Day number label.
		txtColor := colorDayText
		if isToday {
			if c.todayFocused {
				txtColor = colorCornsilk
			} else {
				txtColor = colorGold
			}
		} else if col == 0 {
			txtColor = colorSunday
		}
		canvas.DrawTextCentered(pill, c.dayFont, dayLabels[day], txtColor)
	}

	// 4. Twinkling 4-point star sparkles and gold dust motes over today's cell.
	if hasTodayPill && c.glitterActive {
		c.paintGlitterSparkles(canvas, todayPill)
	}
}

func (c *Calendar) paintGlitterBackGlow(canvas *gfx.Canvas, pill gfx.Rect) {
	t := gfx.Clamp01(c.glitterProgress)
	fadeIn := gfx.Clamp01(t / 0.06)
	fadeOut := math.Pow(1.0-t, 1.55)
	env := fadeIn * fadeOut
	if env <= 0.001 {
		return
	}

	cx := pill.CenterX()
	cy := pill.CenterY()
	pulse := 0.82 + 0.18*math.Sin(t*math.Pi*4.0)
	glowR := 34.0 + 14.0*math.Sin(t*math.Pi*0.65)

	glowGrad := gfx.RadialGradient(cx, cy, glowR, []gfx.Stop{
		{Pos: 0.00, Color: gfx.RGBA(255, 248, 220, uint8(math.Round(90*env*pulse)))},
		{Pos: 0.42, Color: gfx.RGBA(255, 226, 77, uint8(math.Round(68*env*pulse)))},
		{Pos: 0.75, Color: gfx.RGBA(255, 193, 7, uint8(math.Round(28*env*pulse)))},
		{Pos: 1.00, Color: gfx.RGBA(255, 193, 7, 0)},
	})
	canvas.FillCircle(cx, cy, glowR, glowGrad)

	// Expanding soft golden halo ring around today's cell pill.
	expand := 2.0 + 11.0*t
	haloRect := pill.Expand(-expand, -expand, expand, expand)
	haloAlpha := uint8(math.Round(145 * fadeOut * fadeIn))
	if haloAlpha > 0 {
		canvas.StrokeRoundedRect(
			haloRect,
			gfx.UniformRadii(cellPillRadius+expand),
			1.5,
			nil,
			gfx.Solid(gfx.RGBA(255, 226, 77, haloAlpha)),
		)
	}
}

func (c *Calendar) paintGlitterShimmer(canvas *gfx.Canvas, pill gfx.Rect) {
	t := gfx.Clamp01(c.glitterProgress)
	if t >= 0.78 {
		return
	}
	st := t / 0.78
	sweepEnv := math.Sin(st*math.Pi) * math.Pow(1.0-t, 1.1)
	if sweepEnv <= 0.01 {
		return
	}

	cx := pill.CenterX()
	cy := pill.CenterY()
	travel := (st - 0.5) * 68.0
	sx := cx + travel
	sy := cy + travel
	const halfSpan = 20.0
	shimmerGrad := gfx.LinearGradient(sx-halfSpan, sy-halfSpan, sx+halfSpan, sy+halfSpan, []gfx.Stop{
		{Pos: 0.00, Color: gfx.RGBA(255, 248, 220, 0)},
		{Pos: 0.32, Color: gfx.RGBA(255, 226, 77, uint8(math.Round(95*sweepEnv)))},
		{Pos: 0.50, Color: gfx.RGBA(255, 248, 220, uint8(math.Round(165*sweepEnv)))},
		{Pos: 0.68, Color: gfx.RGBA(255, 226, 77, uint8(math.Round(95*sweepEnv)))},
		{Pos: 1.00, Color: gfx.RGBA(255, 193, 7, 0)},
	})
	canvas.FillRoundedRect(pill, gfx.UniformRadii(cellPillRadius), shimmerGrad)
}

func (c *Calendar) paintGlitterSparkles(canvas *gfx.Canvas, pill gfx.Rect) {
	t := gfx.Clamp01(c.glitterProgress)
	globalFade := math.Pow(1.0-t, 1.35)
	if globalFade <= 0.001 {
		return
	}

	cx := pill.CenterX()
	cy := pill.CenterY()

	for _, sp := range c.sparkles {
		lt := (t - sp.delay) / sp.life
		if lt <= 0 || lt >= 1.0 {
			continue
		}
		ease := 1.0 - math.Pow(1.0-lt, 2.2)
		dist := sp.r0 + (sp.r1-sp.r0)*ease
		px := cx + math.Cos(sp.angle)*dist
		py := cy + math.Sin(sp.angle)*dist + sp.riseY*ease

		twinkle := 0.45 + 0.55*math.Abs(math.Sin(lt*sp.twinkleFreq*math.Pi+sp.twinklePhase))
		envelope := math.Sin(math.Pow(lt, 0.72) * math.Pi)
		alpha := gfx.Clamp01(envelope * twinkle * globalFade)
		if alpha <= 0.01 {
			continue
		}

		col := sp.color
		col.A = alpha

		if sp.isStar {
			scale := 0.45 + 0.55*math.Sin(lt*math.Pi)
			outerR := sp.maxSize * scale
			innerR := outerR * 0.22
			rot := sp.rot0 + sp.rotSpeed*lt
			canvas.FillSparkleStar(px, py, outerR, innerR, rot, col)
			coreCol := colorCornsilk
			coreCol.A = alpha * 0.9
			canvas.FillCircle(px, py, math.Max(0.7, outerR*0.18), gfx.Solid(coreCol))
		} else {
			r := sp.maxSize * (0.55 + 0.45*math.Sin(lt*math.Pi))
			canvas.FillCircle(px, py, r, gfx.Solid(col))
		}
	}
}

func buildSparkles() []sparkleParticle {
	palette := []gfx.Color{colorCornsilk, colorGold, colorAmber}
	const count = 24
	out := make([]sparkleParticle, 0, count)
	for i := 0; i < count; i++ {
		fi := float64(i)
		// Golden-angle distribution for organic, even coverage around the cell perimeter.
		angle := fi*2.3999632297 + 0.25
		isStar := i%3 != 2
		r0 := 11.0 + math.Mod(fi*5.7, 9.0)
		r1 := 24.0 + math.Mod(fi*7.3, 18.0)
		maxSize := 4.4 + math.Mod(fi*1.9, 4.4)
		if !isStar {
			r0 = 8.0 + math.Mod(fi*4.3, 10.0)
			r1 = 20.0 + math.Mod(fi*6.1, 16.0)
			maxSize = 1.2 + math.Mod(fi*0.7, 1.3)
		}
		out = append(out, sparkleParticle{
			angle:        angle,
			r0:           r0,
			r1:           r1,
			riseY:        -4.0 - math.Mod(fi*2.9, 9.0),
			delay:        math.Mod(fi*0.037, 0.22),
			life:         0.62 + math.Mod(fi*0.09, 0.30),
			maxSize:      maxSize,
			rot0:         fi * 0.42,
			rotSpeed:     (0.4 + math.Mod(fi*0.23, 0.7)) * (1 - 2*float64(i%2)),
			twinkleFreq:  3.0 + math.Mod(fi, 3.0),
			twinklePhase: fi * 1.1,
			color:        palette[i%len(palette)],
			isStar:       isStar,
		})
	}
	return out
}
