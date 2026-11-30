#include "window.h"
#include "resource.h"

#include <wchar.h>

#define APPCCUTE_CLASS_NAME L"AppccuteLayeredPopupClass"
#define TIMER_PILL_HOVER    1
#define PILL_HOVER_ANIM_MS  140.0f
#define TIMER_INTERVAL_MS   16

static int signExtendLoword(LPARAM lp) {
    return (int)(short)(LOWORD((DWORD_PTR)lp));
}

static int signExtendHiword(LPARAM lp) {
    return (int)(short)(HIWORD((DWORD_PTR)lp));
}

static void startPillHoverAnimation(AppccuteWindow *win) {
    if (!win || !win->state.hwnd) return;
    win->state.lastAnimTickMs = GetTickCount64();
    SetTimer(win->state.hwnd, TIMER_PILL_HOVER, TIMER_INTERVAL_MS, NULL);
}

static bool updateHoverAtPoint(AppccuteWindow *win, int px, int py) {
    AppccuteState *s = &win->state;
    int hitContentId = -1;
    AppccuteHitZone zone = Appccute_HitTest(s, (REAL)px, (REAL)py, &hitContentId);

    bool newCloseHovered = (zone == APPCCUTE_HIT_CLOSE);
    bool newPillHovered = (zone == APPCCUTE_HIT_PILL);
    int newContentHovered = (zone == APPCCUTE_HIT_CONTENT) ? hitContentId : -1;

    bool changed = false;
    if (newCloseHovered != s->closeHovered) {
        s->closeHovered = newCloseHovered;
        changed = true;
    }
    if (newPillHovered != s->pillHovered) {
        s->pillHovered = newPillHovered;
        startPillHoverAnimation(win);
        changed = true;
    }
    if (newContentHovered != s->hoveredContentId) {
        s->hoveredContentId = newContentHovered;
        changed = true;
    }
    return changed;
}

static void onHoverTimer(AppccuteWindow *win) {
    AppccuteState *s = &win->state;
    ULONGLONG now = GetTickCount64();
    ULONGLONG elapsed = (now >= s->lastAnimTickMs) ? (now - s->lastAnimTickMs) : 0;
    s->lastAnimTickMs = now;

    float target = s->pillHovered ? 1.0f : 0.0f;
    float delta = (float)elapsed / PILL_HOVER_ANIM_MS;
    if (delta < 0.01f) delta = 0.01f;

    if (s->pillHoverAnim < target) {
        s->pillHoverAnim += delta;
        if (s->pillHoverAnim >= target) s->pillHoverAnim = target;
    } else if (s->pillHoverAnim > target) {
        s->pillHoverAnim -= delta;
        if (s->pillHoverAnim <= target) s->pillHoverAnim = target;
    }

    if (s->pillHoverAnim == target) {
        KillTimer(s->hwnd, TIMER_PILL_HOVER);
    }

    RenderPopupFrame(&win->surface, s);
}

static LRESULT CALLBACK AppccuteWndProc(HWND hwnd, UINT msg, WPARAM wParam, LPARAM lParam) {
    AppccuteWindow *win = (AppccuteWindow *)GetWindowLongPtrW(hwnd, GWLP_USERDATA);

    switch (msg) {
    case WM_NCCREATE: {
        CREATESTRUCTW *cs = (CREATESTRUCTW *)lParam;
        win = (AppccuteWindow *)cs->lpCreateParams;
        SetWindowLongPtrW(hwnd, GWLP_USERDATA, (LONG_PTR)win);
        if (win) {
            win->state.hwnd = hwnd;
        }
        return DefWindowProcW(hwnd, msg, wParam, lParam);
    }

    case WM_CREATE: {
        if (win) {
            HINSTANCE hInst = GetModuleHandleW(NULL);
            win->iconBig = (HICON)LoadImageW(
                hInst,
                MAKEINTRESOURCEW(IDI_APPICON),
                IMAGE_ICON,
                GetSystemMetrics(SM_CXICON),
                GetSystemMetrics(SM_CYICON),
                LR_DEFAULTCOLOR);
            win->iconSmall = (HICON)LoadImageW(
                hInst,
                MAKEINTRESOURCEW(IDI_APPICON),
                IMAGE_ICON,
                GetSystemMetrics(SM_CXSMICON),
                GetSystemMetrics(SM_CYSMICON),
                LR_DEFAULTCOLOR);
            if (win->iconBig) {
                SendMessageW(hwnd, WM_SETICON, ICON_BIG, (LPARAM)win->iconBig);
            }
            if (win->iconSmall) {
                SendMessageW(hwnd, WM_SETICON, ICON_SMALL, (LPARAM)win->iconSmall);
            }
        }
        return 0;
    }

    case WM_ERASEBKGND:
        return 1;

    case WM_SETCURSOR: {
        if (win && LOWORD(lParam) == HTCLIENT) {
            POINT pt;
            GetCursorPos(&pt);
            ScreenToClient(hwnd, &pt);
            AppccuteHitZone zone = Appccute_HitTest(&win->state, (REAL)pt.x, (REAL)pt.y, NULL);
            LPCWSTR cursorId = (zone == APPCCUTE_HIT_CLOSE || zone == APPCCUTE_HIT_PILL)
                ? IDC_HAND
                : IDC_ARROW;
            SetCursor(LoadCursorW(NULL, cursorId));
            return TRUE;
        }
        break;
    }

    case WM_MOUSEMOVE: {
        if (!win) break;
        AppccuteState *s = &win->state;

        if (s->dragging) {
            POINT cur;
            GetCursorPos(&cur);
            int nx = s->dragStartWindow.x + (cur.x - s->dragStartCursor.x);
            int ny = s->dragStartWindow.y + (cur.y - s->dragStartCursor.y);
            SetWindowPos(hwnd, NULL, nx, ny, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
            return 0;
        }

        if (!s->mouseTracked) {
            TRACKMOUSEEVENT tme = { sizeof(TRACKMOUSEEVENT), TME_LEAVE, hwnd, 0 };
            if (TrackMouseEvent(&tme)) {
                s->mouseTracked = true;
            }
        }

        int px = signExtendLoword(lParam);
        int py = signExtendHiword(lParam);
        if (updateHoverAtPoint(win, px, py)) {
            RenderPopupFrame(&win->surface, s);
        }
        return 0;
    }

    case WM_MOUSELEAVE: {
        if (!win) break;
        AppccuteState *s = &win->state;
        s->mouseTracked = false;

        bool changed = false;
        if (s->closeHovered) {
            s->closeHovered = false;
            changed = true;
        }
        if (s->pillHovered) {
            s->pillHovered = false;
            startPillHoverAnimation(win);
            changed = true;
        }
        if (s->hoveredContentId != -1) {
            s->hoveredContentId = -1;
            changed = true;
        }
        if (changed) {
            RenderPopupFrame(&win->surface, s);
        }
        return 0;
    }

    case WM_LBUTTONDOWN: {
        if (!win) break;
        AppccuteState *s = &win->state;
        int px = signExtendLoword(lParam);
        int py = signExtendHiword(lParam);
        int cid = -1;
        AppccuteHitZone zone = Appccute_HitTest(s, (REAL)px, (REAL)py, &cid);

        if (zone == APPCCUTE_HIT_CLOSE) {
            s->closePressed = true;
            SetCapture(hwnd);
            RenderPopupFrame(&win->surface, s);
        } else if (zone == APPCCUTE_HIT_PILL) {
            s->pillPressed = true;
            SetCapture(hwnd);
            RenderPopupFrame(&win->surface, s);
        } else if (zone == APPCCUTE_HIT_HEADER) {
            RECT wr = {0};
            GetWindowRect(hwnd, &wr);
            GetCursorPos(&s->dragStartCursor);
            s->dragStartWindow.x = wr.left;
            s->dragStartWindow.y = wr.top;
            s->dragging = true;
            SetCapture(hwnd);
        } else if (zone == APPCCUTE_HIT_CONTENT) {
            s->pressedContentId = cid;
            SetCapture(hwnd);
            RenderPopupFrame(&win->surface, s);
        }
        return 0;
    }

    case WM_LBUTTONUP: {
        if (!win) break;
        AppccuteState *s = &win->state;
        int px = signExtendLoword(lParam);
        int py = signExtendHiword(lParam);

        if (s->dragging) {
            s->dragging = false;
            ReleaseCapture();
            return 0;
        }

        if (s->closePressed) {
            bool inside = Appccute_HitTestCloseButton((REAL)px, (REAL)py);
            s->closePressed = false;
            ReleaseCapture();
            if (inside) {
                DestroyWindow(hwnd);
                return 0;
            }
            updateHoverAtPoint(win, px, py);
            RenderPopupFrame(&win->surface, s);
            return 0;
        }

        if (s->pillPressed) {
            bool inside = Appccute_HitTestPillButton((REAL)px, (REAL)py, true);
            s->pillPressed = false;
            ReleaseCapture();
            updateHoverAtPoint(win, px, py);
            RenderPopupFrame(&win->surface, s);
            if (inside && s->onPillClick) {
                s->onPillClick(s);
            }
            return 0;
        }

        if (s->pressedContentId >= 0) {
            s->pressedContentId = -1;
            ReleaseCapture();
            updateHoverAtPoint(win, px, py);
            RenderPopupFrame(&win->surface, s);
            return 0;
        }
        return 0;
    }

    case WM_CAPTURECHANGED: {
        if (!win) break;
        AppccuteState *s = &win->state;
        bool needRender = s->closePressed || s->pillPressed || (s->pressedContentId >= 0);
        s->dragging = false;
        s->closePressed = false;
        s->pillPressed = false;
        s->pressedContentId = -1;
        if (needRender) {
            RenderPopupFrame(&win->surface, s);
        }
        return 0;
    }

    case WM_TIMER: {
        if (win && wParam == TIMER_PILL_HOVER) {
            onHoverTimer(win);
            return 0;
        }
        break;
    }

    case WM_KEYDOWN: {
        if (wParam == VK_ESCAPE) {
            DestroyWindow(hwnd);
            return 0;
        }
        break;
    }

    case WM_DESTROY: {
        KillTimer(hwnd, TIMER_PILL_HOVER);
        if (win) {
            RenderSurface_Destroy(&win->surface);
            if (win->iconBig) {
                DestroyIcon(win->iconBig);
                win->iconBig = NULL;
            }
            if (win->iconSmall) {
                DestroyIcon(win->iconSmall);
                win->iconSmall = NULL;
            }
            win->state.hwnd = NULL;
        }
        PostQuitMessage(0);
        return 0;
    }

    default:
        break;
    }

    return DefWindowProcW(hwnd, msg, wParam, lParam);
}

bool AppccuteWindow_Create(
    AppccuteWindow *win,
    HINSTANCE hInstance,
    int nCmdShow,
    const WCHAR *pillLabel,
    PaintContentFn paintContent,
    HitTestContentFn hitTestContent,
    OnPillClickFn onPillClick,
    void *userData)
{
    if (!win) return false;
    *win = (AppccuteWindow){0};

    win->state.hoveredContentId = -1;
    win->state.pressedContentId = -1;
    win->state.paintContent = paintContent;
    win->state.hitTestContent = hitTestContent;
    win->state.onPillClick = onPillClick;
    win->state.userData = userData;

    if (pillLabel && pillLabel[0] != L'\0') {
        size_t cap = sizeof(win->state.pillLabel) / sizeof(win->state.pillLabel[0]);
        size_t i = 0;
        for (; i < cap - 1 && pillLabel[i] != L'\0'; ++i) {
            win->state.pillLabel[i] = pillLabel[i];
        }
        win->state.pillLabel[i] = L'\0';
    } else {
        const WCHAR *defLabel = L"Today";
        for (size_t i = 0; i < 6; ++i) {
            win->state.pillLabel[i] = defLabel[i];
        }
    }

    if (!RenderSurface_Create(&win->surface, APPCCUTE_WIN_W, APPCCUTE_WIN_H)) {
        return false;
    }

    WNDCLASSEXW wc = {0};
    wc.cbSize = sizeof(WNDCLASSEXW);
    wc.style = CS_HREDRAW | CS_VREDRAW;
    wc.lpfnWndProc = AppccuteWndProc;
    wc.hInstance = hInstance;
    wc.hIcon = LoadIconW(hInstance, MAKEINTRESOURCEW(IDI_APPICON));
    wc.hIconSm = (HICON)LoadImageW(
        hInstance, MAKEINTRESOURCEW(IDI_APPICON), IMAGE_ICON, 16, 16, LR_DEFAULTCOLOR);
    wc.hCursor = NULL;
    wc.lpszClassName = APPCCUTE_CLASS_NAME;

    if (!RegisterClassExW(&wc)) {
        DWORD err = GetLastError();
        if (err != ERROR_CLASS_ALREADY_EXISTS) {
            RenderSurface_Destroy(&win->surface);
            return false;
        }
    }

    RECT workArea = { 0, 0, 1280, 720 };
    SystemParametersInfoW(SPI_GETWORKAREA, 0, &workArea, 0);
    int posX = workArea.left + ((workArea.right - workArea.left) - APPCCUTE_WIN_W) / 2;
    int posY = workArea.top + ((workArea.bottom - workArea.top) - APPCCUTE_WIN_H) / 2;

    HWND hwnd = CreateWindowExW(
        WS_EX_LAYERED,
        APPCCUTE_CLASS_NAME,
        L"appccute",
        WS_POPUP,
        posX,
        posY,
        APPCCUTE_WIN_W,
        APPCCUTE_WIN_H,
        NULL,
        NULL,
        hInstance,
        win);

    if (!hwnd) {
        RenderSurface_Destroy(&win->surface);
        return false;
    }

    RenderPopupFrame(&win->surface, &win->state);
    ShowWindow(hwnd, nCmdShow);
    UpdateWindow(hwnd);
    return true;
}

int AppccuteWindow_RunMessageLoop(void) {
    MSG msg;
    while (GetMessageW(&msg, NULL, 0, 0) > 0) {
        TranslateMessage(&msg);
        DispatchMessageW(&msg);
    }
    return (int)msg.wParam;
}
