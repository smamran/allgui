#include "window.h"
#include "calendar.h"
#include "resource.h"

#include <mmsystem.h>
#include <wchar.h>

#define CGUI_CLASS_NAME     L"CguiLayeredPopupClass"
#define TIMER_ANIM          1
#define PILL_HOVER_ANIM_MS  140.0f
#define TIMER_INTERVAL_MS   16

static int signExtendLoword(LPARAM lp) {
    return (int)(short)(LOWORD((DWORD_PTR)lp));
}

static int signExtendHiword(LPARAM lp) {
    return (int)(short)(HIWORD((DWORD_PTR)lp));
}

static void syncAnimTimer(CguiWindow *win) {
    if (!win) return;
    bool needAnim = (win->state.hwnd != NULL) && (win->pillAnimActive || win->state.glitterActive);
    if (needAnim && !win->animTimerRunning) {
        if (!win->animPeriodActive) {
            timeBeginPeriod(1);
            win->animPeriodActive = true;
        }
        SetTimer(win->state.hwnd, TIMER_ANIM, TIMER_INTERVAL_MS, NULL);
        win->animTimerRunning = true;
    } else if (!needAnim) {
        if (win->animTimerRunning && win->state.hwnd) {
            KillTimer(win->state.hwnd, TIMER_ANIM);
        }
        win->animTimerRunning = false;
        if (win->animPeriodActive) {
            timeEndPeriod(1);
            win->animPeriodActive = false;
        }
    }
}

static void startPillHoverAnimation(CguiWindow *win) {
    if (!win || !win->state.hwnd) return;
    win->state.lastAnimTickMs = GetTickCount64();
    win->pillAnimActive = true;
    syncAnimTimer(win);
}

static void stopGlitterAnimation(CguiWindow *win) {
    if (!win) return;
    win->state.glitterActive = false;
    win->state.glitterElapsedMs = 0.0f;
    syncAnimTimer(win);
}

static void triggerGlitterBurst(CguiWindow *win) {
    if (!win || !win->state.hwnd) return;
    CguiState *s = &win->state;
    s->glitterActive = true;
    s->glitterStartTickMs = GetTickCount64();
    s->glitterElapsedMs = 0.0f;
    s->glitterSeed += 1u;
    syncAnimTimer(win);
}

static void activateTodayAction(CguiWindow *win) {
    if (!win) return;
    CguiState *s = &win->state;
    CguiCalendar_JumpToToday(s);
    triggerGlitterBurst(win);
    if (s->onPillClick) {
        s->onPillClick(s);
    }
}

static bool hasQueuedNavKey(HWND hwnd) {
    MSG nextMsg;
    if (!hwnd || !PeekMessageW(&nextMsg, hwnd, WM_KEYDOWN, WM_KEYDOWN, PM_NOREMOVE)) {
        return false;
    }
    return nextMsg.wParam == VK_LEFT || nextMsg.wParam == VK_RIGHT ||
           nextMsg.wParam == VK_UP || nextMsg.wParam == VK_DOWN;
}

static void navigateViewMonth(CguiWindow *win, int delta, bool coalesce) {
    if (!win) return;
    stopGlitterAnimation(win);
    CguiCalendar_StepMonth(&win->state, delta);
    if (!coalesce || !hasQueuedNavKey(win->state.hwnd)) {
        RenderPopupFrame(&win->surface, &win->state);
    }
}

static void navigateViewYear(CguiWindow *win, int delta, bool coalesce) {
    if (!win) return;
    stopGlitterAnimation(win);
    CguiCalendar_StepYear(&win->state, delta);
    if (!coalesce || !hasQueuedNavKey(win->state.hwnd)) {
        RenderPopupFrame(&win->surface, &win->state);
    }
}

static bool updateHoverAtPoint(CguiWindow *win, int px, int py) {
    CguiState *s = &win->state;
    int hitContentId = -1;
    CguiHitZone zone = Cgui_HitTest(s, (REAL)px, (REAL)py, &hitContentId);

    bool newCloseHovered = (zone == CGUI_HIT_CLOSE);
    bool newPrevHovered = (zone == CGUI_HIT_PREV_MONTH);
    bool newNextHovered = (zone == CGUI_HIT_NEXT_MONTH);
    bool newPillHovered = (zone == CGUI_HIT_PILL);
    int newHoveredDay = (zone == CGUI_HIT_DAY_CELL) ? hitContentId : 0;
    int newContentHovered = (zone == CGUI_HIT_CONTENT) ? hitContentId : -1;

    bool changed = false;
    if (newCloseHovered != s->closeHovered) {
        s->closeHovered = newCloseHovered;
        changed = true;
    }
    if (newPrevHovered != s->prevHovered) {
        s->prevHovered = newPrevHovered;
        changed = true;
    }
    if (newNextHovered != s->nextHovered) {
        s->nextHovered = newNextHovered;
        changed = true;
    }
    if (newPillHovered != s->pillHovered) {
        s->pillHovered = newPillHovered;
        startPillHoverAnimation(win);
        changed = true;
    }
    if (newHoveredDay != s->hoveredDay) {
        s->hoveredDay = newHoveredDay;
        changed = true;
    }
    if (newContentHovered != s->hoveredContentId) {
        s->hoveredContentId = newContentHovered;
        changed = true;
    }
    return changed;
}

static void onAnimTimer(CguiWindow *win) {
    CguiState *s = &win->state;
    ULONGLONG now = GetTickCount64();
    bool rendered = false;

    if (win->pillAnimActive) {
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
            win->pillAnimActive = false;
        }
        rendered = true;
    }

    if (s->glitterActive) {
        ULONGLONG elapsed = (now >= s->glitterStartTickMs) ? (now - s->glitterStartTickMs) : 0;
        s->glitterElapsedMs = (float)elapsed;
        if (s->glitterElapsedMs >= CGUI_GLITTER_DURATION_MS) {
            s->glitterActive = false;
            s->glitterElapsedMs = 0.0f;
        }
        rendered = true;
    }

    syncAnimTimer(win);

    if (rendered) {
        RenderPopupFrame(&win->surface, s);
    }
}

static LRESULT CALLBACK CguiWndProc(HWND hwnd, UINT msg, WPARAM wParam, LPARAM lParam) {
    CguiWindow *win = (CguiWindow *)GetWindowLongPtrW(hwnd, GWLP_USERDATA);

    switch (msg) {
    case WM_NCCREATE: {
        CREATESTRUCTW *cs = (CREATESTRUCTW *)lParam;
        win = (CguiWindow *)cs->lpCreateParams;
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
            CguiHitZone zone = Cgui_HitTest(&win->state, (REAL)pt.x, (REAL)pt.y, NULL);
            bool isInteractive =
                zone == CGUI_HIT_CLOSE ||
                zone == CGUI_HIT_PREV_MONTH ||
                zone == CGUI_HIT_NEXT_MONTH ||
                zone == CGUI_HIT_PILL ||
                zone == CGUI_HIT_DAY_CELL;
            LPCWSTR cursorId = isInteractive ? IDC_HAND : IDC_ARROW;
            SetCursor(LoadCursorW(NULL, cursorId));
            return TRUE;
        }
        break;
    }

    case WM_MOUSEMOVE: {
        if (!win) break;
        CguiState *s = &win->state;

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
            MSG nextMove;
            if (!PeekMessageW(&nextMove, hwnd, WM_MOUSEMOVE, WM_MOUSEMOVE, PM_NOREMOVE)) {
                RenderPopupFrame(&win->surface, s);
            }
        }
        return 0;
    }

    case WM_MOUSELEAVE: {
        if (!win) break;
        CguiState *s = &win->state;
        s->mouseTracked = false;

        bool changed = false;
        if (s->closeHovered) {
            s->closeHovered = false;
            changed = true;
        }
        if (s->prevHovered) {
            s->prevHovered = false;
            changed = true;
        }
        if (s->nextHovered) {
            s->nextHovered = false;
            changed = true;
        }
        if (s->pillHovered) {
            s->pillHovered = false;
            startPillHoverAnimation(win);
            changed = true;
        }
        if (s->hoveredDay != 0) {
            s->hoveredDay = 0;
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
        CguiState *s = &win->state;
        int px = signExtendLoword(lParam);
        int py = signExtendHiword(lParam);
        int cid = -1;
        CguiHitZone zone = Cgui_HitTest(s, (REAL)px, (REAL)py, &cid);

        if (zone == CGUI_HIT_CLOSE) {
            s->closePressed = true;
            SetCapture(hwnd);
            RenderPopupFrame(&win->surface, s);
        } else if (zone == CGUI_HIT_PREV_MONTH) {
            s->prevPressed = true;
            SetCapture(hwnd);
            RenderPopupFrame(&win->surface, s);
        } else if (zone == CGUI_HIT_NEXT_MONTH) {
            s->nextPressed = true;
            SetCapture(hwnd);
            RenderPopupFrame(&win->surface, s);
        } else if (zone == CGUI_HIT_PILL) {
            s->pillPressed = true;
            SetCapture(hwnd);
            RenderPopupFrame(&win->surface, s);
        } else if (zone == CGUI_HIT_HEADER) {
            RECT wr = {0};
            GetWindowRect(hwnd, &wr);
            GetCursorPos(&s->dragStartCursor);
            s->dragStartWindow.x = wr.left;
            s->dragStartWindow.y = wr.top;
            s->dragging = true;
            SetCapture(hwnd);
        } else if (zone == CGUI_HIT_DAY_CELL) {
            s->pressedDay = cid;
            SetCapture(hwnd);
            RenderPopupFrame(&win->surface, s);
        } else if (zone == CGUI_HIT_CONTENT) {
            s->pressedContentId = cid;
            SetCapture(hwnd);
            RenderPopupFrame(&win->surface, s);
        }
        return 0;
    }

    case WM_LBUTTONUP: {
        if (!win) break;
        CguiState *s = &win->state;
        int px = signExtendLoword(lParam);
        int py = signExtendHiword(lParam);

        if (s->dragging) {
            s->dragging = false;
            ReleaseCapture();
            return 0;
        }

        if (s->closePressed) {
            bool inside = Cgui_HitTestCloseButton((REAL)px, (REAL)py);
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

        if (s->prevPressed) {
            bool inside = Cgui_HitTestPrevButton((REAL)px, (REAL)py);
            s->prevPressed = false;
            ReleaseCapture();
            if (inside) {
                stopGlitterAnimation(win);
                CguiCalendar_StepMonth(s, -1);
            }
            updateHoverAtPoint(win, px, py);
            RenderPopupFrame(&win->surface, s);
            return 0;
        }

        if (s->nextPressed) {
            bool inside = Cgui_HitTestNextButton((REAL)px, (REAL)py);
            s->nextPressed = false;
            ReleaseCapture();
            if (inside) {
                stopGlitterAnimation(win);
                CguiCalendar_StepMonth(s, 1);
            }
            updateHoverAtPoint(win, px, py);
            RenderPopupFrame(&win->surface, s);
            return 0;
        }

        if (s->pillPressed) {
            bool inside = Cgui_HitTestPillButton((REAL)px, (REAL)py, true);
            s->pillPressed = false;
            ReleaseCapture();
            if (inside) {
                activateTodayAction(win);
            }
            updateHoverAtPoint(win, px, py);
            RenderPopupFrame(&win->surface, s);
            return 0;
        }

        if (s->pressedDay > 0) {
            int releasedDay = CguiCalendar_HitTestDay(s, (REAL)px, (REAL)py);
            int pressedDay = s->pressedDay;
            s->pressedDay = 0;
            ReleaseCapture();
            if (releasedDay == pressedDay && releasedDay > 0) {
                s->selectedYear = s->viewYear;
                s->selectedMonth = s->viewMonth;
                s->selectedDay = releasedDay;
                s->todayFocused = (s->viewYear == s->todayYear &&
                                   s->viewMonth == s->todayMonth &&
                                   releasedDay == s->todayDay);
            }
            updateHoverAtPoint(win, px, py);
            RenderPopupFrame(&win->surface, s);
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
        CguiState *s = &win->state;
        bool needRender = s->closePressed || s->prevPressed || s->nextPressed ||
            s->pillPressed || (s->pressedDay > 0) || (s->pressedContentId >= 0);
        s->dragging = false;
        s->closePressed = false;
        s->prevPressed = false;
        s->nextPressed = false;
        s->pillPressed = false;
        s->pressedDay = 0;
        s->pressedContentId = -1;
        if (needRender) {
            RenderPopupFrame(&win->surface, s);
        }
        return 0;
    }

    case WM_TIMER: {
        if (!win) break;
        if (wParam == TIMER_ANIM) {
            onAnimTimer(win);
            return 0;
        }
        break;
    }

    case WM_KEYDOWN: {
        if (!win) break;
        bool isRepeat = ((lParam & ((LPARAM)1 << 30)) != 0);
        switch (wParam) {
        case VK_ESCAPE:
            DestroyWindow(hwnd);
            return 0;
        case VK_SPACE:
        case VK_HOME:
            if (!isRepeat) {
                activateTodayAction(win);
                RenderPopupFrame(&win->surface, &win->state);
            }
            return 0;
        case VK_LEFT:
            navigateViewMonth(win, -1, true);
            return 0;
        case VK_RIGHT:
            navigateViewMonth(win, 1, true);
            return 0;
        case VK_UP:
            navigateViewYear(win, 1, true);
            return 0;
        case VK_DOWN:
            navigateViewYear(win, -1, true);
            return 0;
        default:
            break;
        }
        break;
    }

    case WM_DESTROY: {
        KillTimer(hwnd, TIMER_ANIM);
        if (win) {
            win->pillAnimActive = false;
            win->state.glitterActive = false;
            win->animTimerRunning = false;
            if (win->animPeriodActive) {
                timeEndPeriod(1);
                win->animPeriodActive = false;
            }
            if (win->state.logoBitmap) {
                GdipDisposeImage((GpImage *)win->state.logoBitmap);
                win->state.logoBitmap = NULL;
            }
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

bool CguiWindow_Create(
    CguiWindow *win,
    HINSTANCE hInstance,
    int nCmdShow,
    const WCHAR *pillLabel,
    PaintContentFn paintContent,
    HitTestContentFn hitTestContent,
    OnPillClickFn onPillClick,
    void *userData)
{
    if (!win) return false;
    *win = (CguiWindow){0};

    win->state.hoveredContentId = -1;
    win->state.pressedContentId = -1;
    win->state.paintContent = paintContent;
    win->state.hitTestContent = hitTestContent;
    win->state.onPillClick = onPillClick;
    win->state.userData = userData;
    win->state.glitterSeed = (unsigned int)GetTickCount64();
    CguiCalendar_InitToday(&win->state);
    win->state.logoBitmap = Cgui_LoadPngResourceBitmap(hInstance, IDR_LOGO_PNG);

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

    if (!RenderSurface_Create(&win->surface, CGUI_WIN_W, CGUI_WIN_H)) {
        return false;
    }

    WNDCLASSEXW wc = {0};
    wc.cbSize = sizeof(WNDCLASSEXW);
    wc.style = CS_HREDRAW | CS_VREDRAW;
    wc.lpfnWndProc = CguiWndProc;
    wc.hInstance = hInstance;
    wc.hIcon = LoadIconW(hInstance, MAKEINTRESOURCEW(IDI_APPICON));
    wc.hIconSm = (HICON)LoadImageW(
        hInstance, MAKEINTRESOURCEW(IDI_APPICON), IMAGE_ICON, 16, 16, LR_DEFAULTCOLOR);
    wc.hCursor = NULL;
    wc.lpszClassName = CGUI_CLASS_NAME;

    if (!RegisterClassExW(&wc)) {
        DWORD err = GetLastError();
        if (err != ERROR_CLASS_ALREADY_EXISTS) {
            RenderSurface_Destroy(&win->surface);
            return false;
        }
    }

    RECT workArea = { 0, 0, 1280, 720 };
    SystemParametersInfoW(SPI_GETWORKAREA, 0, &workArea, 0);
    int posX = workArea.left + ((workArea.right - workArea.left) - CGUI_WIN_W) / 2;
    int posY = workArea.top + ((workArea.bottom - workArea.top) - CGUI_WIN_H) / 2;

    HWND hwnd = CreateWindowExW(
        WS_EX_LAYERED,
        CGUI_CLASS_NAME,
        L"cgui",
        WS_POPUP,
        posX,
        posY,
        CGUI_WIN_W,
        CGUI_WIN_H,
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
    if (nCmdShow != SW_HIDE) {
        SetForegroundWindow(hwnd);
        SetFocus(hwnd);
    }
    UpdateWindow(hwnd);
    return true;
}

int CguiWindow_RunMessageLoop(void) {
    MSG msg;
    while (GetMessageW(&msg, NULL, 0, 0) > 0) {
        TranslateMessage(&msg);
        DispatchMessageW(&msg);
    }
    return (int)msg.wParam;
}
