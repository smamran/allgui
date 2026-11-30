#ifndef WIN32_LEAN_AND_MEAN
#define WIN32_LEAN_AND_MEAN
#endif
#include <windows.h>

#include "gdip_c.h"
#include "window.h"

int WINAPI WinMain(HINSTANCE hInstance, HINSTANCE hPrevInstance, LPSTR pCmdLine, int nCmdShow) {
    (void)hPrevInstance;
    (void)pCmdLine;

    ULONG_PTR gdipToken = 0;
    GdiplusStartupInput gdipInput = { 1, NULL, FALSE, FALSE };
    if (GdiplusStartup(&gdipToken, &gdipInput, NULL) != GpOk) {
        return 1;
    }

    AppccuteWindow window;
    int exitCode = 1;
    if (AppccuteWindow_Create(&window, hInstance, nCmdShow, L"Today", NULL, NULL, NULL, NULL)) {
        exitCode = AppccuteWindow_RunMessageLoop();
    }

    GdiplusShutdown(gdipToken);
    return exitCode;
}
