#ifndef APPCCUTE_WINDOW_H
#define APPCCUTE_WINDOW_H

#include "appccute.h"
#include "render.h"

#ifdef __cplusplus
extern "C" {
#endif

typedef struct AppccuteWindow {
    AppccuteState state;
    RenderSurface surface;
    HICON iconBig;
    HICON iconSmall;
} AppccuteWindow;

/* Creates, renders, and shows the frameless layered popup window centered in the work area. */
bool AppccuteWindow_Create(
    AppccuteWindow *win,
    HINSTANCE hInstance,
    int nCmdShow,
    const WCHAR *pillLabel,
    PaintContentFn paintContent,
    HitTestContentFn hitTestContent,
    OnPillClickFn onPillClick,
    void *userData);

/* Runs the Win32 message loop until the popup is closed. */
int AppccuteWindow_RunMessageLoop(void);

#ifdef __cplusplus
}
#endif

#endif /* APPCCUTE_WINDOW_H */
