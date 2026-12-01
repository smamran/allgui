package main

import (
	"log"

	"gogui/calendar"
	"gogui/popup"
)

func main() {
	cal, err := calendar.New()
	if err != nil {
		log.Fatalf("calendar init error: %v", err)
	}
	defer cal.Close()

	err = popup.Run(popup.Config{
		Title:        "Calendar Popup",
		PillLabel:    "Today",
		HeaderLabels: cal.HeaderLabels,
		OnPrevMonth:  cal.PrevMonth,
		OnNextMonth:  cal.NextMonth,
		OnPrevYear:   cal.PrevYear,
		OnNextYear:   cal.NextYear,
		OnPillClick:  cal.TriggerToday,
		OnUpdate:     cal.Update,
		Hooks:        cal.Hooks(),
	})
	if err != nil {
		log.Fatalf("popup error: %v", err)
	}
}
