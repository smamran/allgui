#ifndef CGUI_WINDOW_H
#define CGUI_WINDOW_H

#include "cgui.h"
#include "render.h"

#ifdef __cplusplus
extern "C" {
#endif

typedef struct CguiWindow {
    CguiState state;
    RenderSurface surface;
    HICON iconBig;
    HICON iconSmall;
    bool pillAnimActive;
    bool animTimerRunning;
    bool animPeriodActive;
} CguiWindow;

/* Creates, renders, and shows the frameless layered popup window centered in the work area. */
bool CguiWindow_Create(
    CguiWindow *win,
    HINSTANCE hInstance,
    int nCmdShow,
    const WCHAR *pillLabel,
    PaintContentFn paintContent,
    HitTestContentFn hitTestContent,
    OnPillClickFn onPillClick,
    void *userData);

/* Runs the Win32 message loop until the popup is closed. */
int CguiWindow_RunMessageLoop(void);

#ifdef __cplusplus
}
#endif

#endif /* CGUI_WINDOW_H */
