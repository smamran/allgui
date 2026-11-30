#include "PopupWindow.hpp"

#include <windows.h>
#include <objidl.h>
#include <gdiplus.h>

namespace {

class GdiplusScope {
public:
    GdiplusScope() {
        Gdiplus::GdiplusStartupInput input;
        ok_ = (Gdiplus::GdiplusStartup(&token_, &input, nullptr) == Gdiplus::Ok);
    }

    ~GdiplusScope() {
        if (ok_) {
            Gdiplus::GdiplusShutdown(token_);
        }
    }

    GdiplusScope(const GdiplusScope&) = delete;
    GdiplusScope& operator=(const GdiplusScope&) = delete;

    bool IsOk() const { return ok_; }

private:
    ULONG_PTR token_ = 0;
    bool ok_ = false;
};

} // namespace

int WINAPI wWinMain(HINSTANCE instance, HINSTANCE /*prevInstance*/, PWSTR /*cmdLine*/, int cmdShow) {
    GdiplusScope gdiplus;
    if (!gdiplus.IsOk()) {
        return 1;
    }

    cppgui::PopupConfig config;
    config.pillLabel = L"Today";
    config.onPillClick = []() {
        // Hook action for the bottom pill button (e.g., jump calendar view to today).
    };

    cppgui::PopupWindow popup(std::move(config));
    if (!popup.Create(instance, cmdShow)) {
        return 1;
    }

    MSG msg{};
    while (GetMessageW(&msg, nullptr, 0, 0) > 0) {
        TranslateMessage(&msg);
        DispatchMessageW(&msg);
    }

    return static_cast<int>(msg.wParam);
}
