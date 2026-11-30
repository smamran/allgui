package main

import (
	"log"

	"appgocute/gfx"
	"appgocute/popup"
)

func main() {
	err := popup.Run(popup.Config{
		Title:     "Calendar Popup",
		PillLabel: "Today",
		OnPillClick: func() {
			// Hook for primary pill button action (e.g., jump calendar to today).
		},
		Hooks: popup.ContentHooks{
			PaintContent: func(canvas *gfx.Canvas, contentRect gfx.Rect, state popup.RenderState) {
				// Clean content area (56, 140, 380, 385) ready for custom calendar grids or cells.
			},
			HitTestContent: func(x, y float64, contentRect gfx.Rect) bool {
				return false
			},
		},
	})
	if err != nil {
		log.Fatalf("popup error: %v", err)
	}
}
