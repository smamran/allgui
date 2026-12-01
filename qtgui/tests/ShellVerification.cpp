#include "ui/CalendarGridWidget.h"
#include "ui/CalendarHeader.h"
#include "ui/CalendarShellTheme.h"
#include "ui/CalendarShellWindow.h"
#include "ui/CloseButton.h"
#include "ui/PillActionButton.h"

#include <QApplication>
#include <QDate>
#include <QEventLoop>
#include <QIcon>
#include <QImage>
#include <QKeyEvent>
#include <QLayout>
#include <QMouseEvent>
#include <QPainter>
#include <QPixmap>
#include <QTimer>
#include <QtGlobal>

#include <iostream>

static bool check(bool condition, const char* message) {
    if (!condition) {
        std::cerr << "FAIL: " << message << std::endl;
        return false;
    }
    return true;
}

static void pumpEventsForMs(int ms) {
    QEventLoop loop;
    QTimer::singleShot(ms, &loop, &QEventLoop::quit);
    loop.exec();
}

int main(int argc, char* argv[]) {
    qputenv("QT_QPA_PLATFORM", "offscreen");
#ifdef Q_OS_WIN
    if (qEnvironmentVariableIsEmpty("QT_QPA_FONTDIR")) {
        qputenv("QT_QPA_FONTDIR", "C:/Windows/Fonts");
    }
#endif
    QApplication app(argc, argv);

    CalendarShellWindow window;
    window.setActionButtonText(QStringLiteral("Today"));
    window.show();
    QApplication::processEvents();

    bool ok = true;

    // 0. Embedded app icon & watermark logo load cleanly
    const QIcon embeddedIcon(QStringLiteral(":/icons/qtgui.png"));
    ok &= check(!embeddedIcon.isNull() && !embeddedIcon.pixmap(64, 64).isNull(),
                "Embedded qtgui application icon loads cleanly");

    const QPixmap watermarkLogo(QStringLiteral(":/assets/qtgui_logo.png"));
    ok &= check(!watermarkLogo.isNull(),
                "Embedded qtgui watermark logo loads cleanly");

    // 1. Frameless + translucent attributes + exact reference window geometry (492 x 622)
    ok &= check(window.windowFlags().testFlag(Qt::FramelessWindowHint),
                "Window must have Qt::FramelessWindowHint");
    ok &= check(window.testAttribute(Qt::WA_TranslucentBackground),
                "Window must have Qt::WA_TranslucentBackground");
    ok &= check(window.size() == QSize(492, 622),
                "Window matches standardized 492x622 geometry");

    // 2. Geometry & non-clipping checks
    const QRectF card = window.cardRect();
    ok &= check(card == QRectF(36, 46, 420, 520),
                "Card rect matches (36, 46, 420, 520)");
    ok &= check(card.left() >= CalendarShellTheme::OuterPaddingLeft,
                "Card has left outer padding");
    ok &= check(card.top() >= CalendarShellTheme::RingProtrudeTop + 10.0,
                "Top padding clears protruding metallic rings");
    ok &= check(window.width() - card.right() >= CalendarShellTheme::OuterPaddingRight,
                "Card has right outer padding");
    ok &= check(window.height() - card.bottom() >= CalendarShellTheme::OuterPaddingBottom,
                "Bottom padding clears overlapping pill button and shadow");

    // 3. Header, CloseButton, and Month/Year navigation positioning
    CalendarHeader* hdr = window.header();
    ok &= check(hdr != nullptr, "Header exists");
    ok &= check(hdr->y() < card.top(), "Header widget extends above card top for rings");
    const QRect closeGlobal(
        hdr->mapTo(&window, hdr->closeButton()->pos()),
        hdr->closeButton()->size()
    );
    ok &= check(card.contains(QRectF(closeGlobal)),
                "Close button sits inside the card header");
    ok &= check(closeGlobal.right() > card.center().x(),
                "Close button is in top-right quadrant");

    const QRect prevGlobal(hdr->mapTo(&window, hdr->prevButton()->pos()), hdr->prevButton()->size());
    const QRect nextGlobal(hdr->mapTo(&window, hdr->nextButton()->pos()), hdr->nextButton()->size());
    const QRectF yearGlobal = hdr->yearLabelRect().translated(hdr->pos());
    ok &= check(prevGlobal.top() >= 78 && prevGlobal.bottom() <= 122,
                "Previous month button sits in lower crimson header band below grommets");
    ok &= check(nextGlobal.left() > prevGlobal.right(),
                "Next month button sits to the right of previous month button");
    ok &= check(yearGlobal.right() <= 404.0 && yearGlobal.right() < closeGlobal.left(),
                "Year label sits to the left of close button (right <= 404)");

    // 4. Calendar grid presence & layout bounds
    QWidget* content = window.contentContainer();
    CalendarGridWidget* grid = window.calendarGrid();
    ok &= check(content != nullptr && content->layout() != nullptr,
                "Content container and layout exist");
    ok &= check(grid != nullptr && content->layout()->count() == 1,
                "Calendar grid widget is mounted in content container");
    ok &= check(content->geometry() == QRect(56, 140, 380, 385),
                "Content canvas spans x=56..436 and stays clear above Today pill");

    const QDate today = QDate::currentDate();
    ok &= check(grid->year() == today.year() && grid->month() == today.month(),
                "Calendar initializes to current local year and month");
    ok &= check(grid->selectedDate() == today,
                "Calendar initializes selection to today's date");
    ok &= check(hdr->displayedYear() == today.year() && hdr->displayedMonth() == today.month(),
                "Header initializes to current local year and month");

    // 5. Bottom overlapping pill button
    PillActionButton* btn = window.actionButton();
    const QRect btnPillGlobal(
        btn->mapTo(&window, btn->pillRect().topLeft().toPoint()),
        btn->pillRect().size().toSize()
    );
    ok &= check(btnPillGlobal.top() < card.bottom() && btnPillGlobal.bottom() > card.bottom(),
                "Yellow pill button overlaps the bottom edge of the black card");
    ok &= check(qAbs(btnPillGlobal.center().x() - qRound(card.center().x())) <= 1,
                "Yellow pill button is horizontally centered");
    ok &= check(content->geometry().bottom() < btnPillGlobal.top(),
                "Content area stays clear above the overlapping pill button");

    // 6. Month wrapping navigation (< and >) and Today jump + glitter fade-out
    grid->setMonthYear(2026, 1);
    QApplication::processEvents();
    ok &= check(hdr->displayedYear() == 2026 && hdr->displayedMonth() == 1,
                "Header updates when calendar navigates to Jan 2026");

    hdr->prevButton()->click();
    QApplication::processEvents();
    ok &= check(grid->year() == 2025 && grid->month() == 12
                && hdr->displayedYear() == 2025 && hdr->displayedMonth() == 12,
                "Previous button wraps January 2026 -> December 2025");

    hdr->nextButton()->click();
    QApplication::processEvents();
    ok &= check(grid->year() == 2026 && grid->month() == 1
                && hdr->displayedYear() == 2026 && hdr->displayedMonth() == 1,
                "Next button wraps December 2025 -> January 2026");

    // Move away from current month, then click Today pill
    hdr->prevButton()->click();
    QApplication::processEvents();
    btn->click();
    QApplication::processEvents();

    ok &= check(grid->year() == today.year() && grid->month() == today.month(),
                "Clicking Today jumps back to current local month and year");
    ok &= check(grid->selectedDate() == today,
                "Clicking Today focuses today's date cell");
    ok &= check(grid->isGlitterActive() && grid->glitterAlpha() > 0.0,
                "Clicking Today triggers golden glitter animation");

    // Render offscreen while glitter is active (or export preview if requested)
    pumpEventsForMs(180);
    QImage rendered(window.size(), QImage::Format_ARGB32_Premultiplied);
    rendered.fill(Qt::transparent);
    window.render(&rendered, QPoint(), QRegion(), QWidget::DrawChildren | QWidget::DrawWindowBackground);

    // Optional preview export when path is passed via argv[1]
    if (argc > 1) {
        const QString outPath = QString::fromLocal8Bit(argv[1]);
        QImage composited(rendered.size(), QImage::Format_ARGB32_Premultiplied);
        QPainter p(&composited);
        const int tile = 16;
        for (int y = 0; y < composited.height(); y += tile) {
            for (int x = 0; x < composited.width(); x += tile) {
                const bool even = ((x / tile) + (y / tile)) % 2 == 0;
                p.fillRect(x, y, tile, tile, even ? QColor("#EAECEF") : QColor("#DCDFE4"));
            }
        }
        p.drawImage(0, 0, rendered);
        p.end();
        composited.save(outPath);
    }

    // Wait for ~1.8s glitter fade-out to complete cleanly
    pumpEventsForMs(1850);
    ok &= check(!grid->isGlitterActive() && grid->glitterAlpha() == 0.0,
                "Glitter animation fades out cleanly and stops timer after ~1.8s");

    // Clicking Today again retriggers glitter
    btn->click();
    QApplication::processEvents();
    ok &= check(grid->isGlitterActive() && grid->glitterAlpha() > 0.0,
                "Clicking Today again retriggers glitter burst");

    // 6b. Keyboard navigation: immediate focus, Left/Right/Up/Down, day clamping, Space/Home + auto-repeat
    ok &= check(window.focusPolicy() == Qt::StrongFocus && window.hasFocus(),
                "Frameless popup window has keyboard focus immediately after show()");

    auto sendKey = [&](Qt::Key key, bool autoRepeat = false) {
        QWidget* target = QApplication::focusWidget() ? QApplication::focusWidget() : &window;
        QKeyEvent press(QEvent::KeyPress, key, Qt::NoModifier, QString(), autoRepeat);
        QApplication::sendEvent(target, &press);
        QKeyEvent release(QEvent::KeyRelease, key, Qt::NoModifier, QString(), autoRepeat);
        QApplication::sendEvent(target, &release);
        QApplication::processEvents();
    };

    auto clickDayCell = [&](int day) {
        const QPointF center = grid->cellRectForDay(day).center();
        QMouseEvent press(QEvent::MouseButtonPress, center, grid->mapToGlobal(center),
                          Qt::LeftButton, Qt::LeftButton, Qt::NoModifier);
        QApplication::sendEvent(grid, &press);
        QApplication::processEvents();
    };

    // Month wrapping via Left / Right
    grid->setMonthYear(2026, 1);
    QApplication::processEvents();
    sendKey(Qt::Key_Left);
    ok &= check(grid->year() == 2025 && grid->month() == 12
                && hdr->displayedYear() == 2025 && hdr->displayedMonth() == 12,
                "Left arrow wraps Jan 2026 -> Dec 2025");
    sendKey(Qt::Key_Right);
    ok &= check(grid->year() == 2026 && grid->month() == 1
                && hdr->displayedYear() == 2026 && hdr->displayedMonth() == 1,
                "Right arrow wraps Dec 2025 -> Jan 2026");

    // Preserve month on Up / Down year change
    grid->setMonthYear(2026, 7);
    QApplication::processEvents();
    sendKey(Qt::Key_Up);
    ok &= check(grid->year() == 2027 && grid->month() == 7
                && hdr->displayedYear() == 2027 && hdr->displayedMonth() == 7,
                "Up arrow moves July 2026 -> July 2027 preserving month");
    sendKey(Qt::Key_Down);
    ok &= check(grid->year() == 2026 && grid->month() == 7
                && hdr->displayedYear() == 2026 && hdr->displayedMonth() == 7,
                "Down arrow moves July 2027 -> July 2026 preserving month");

    // Day clamping: Jan 31 -> Right -> Feb 28 (non-leap)
    grid->setMonthYear(2026, 1);
    QApplication::processEvents();
    clickDayCell(31);
    ok &= check(grid->selectedDate() == QDate(2026, 1, 31),
                "Clicking day 31 in Jan 2026 selects 2026-01-31");
    sendKey(Qt::Key_Right);
    ok &= check(grid->year() == 2026 && grid->month() == 2
                && grid->selectedDate() == QDate(2026, 2, 28),
                "Right arrow clamps Jan 31 2026 -> Feb 28 2026");

    // Day clamping: Feb 29 (leap) -> Up -> Feb 28 (non-leap)
    grid->setMonthYear(2024, 2);
    QApplication::processEvents();
    clickDayCell(29);
    ok &= check(grid->selectedDate() == QDate(2024, 2, 29),
                "Clicking day 29 in Feb 2024 selects 2024-02-29");
    sendKey(Qt::Key_Up);
    ok &= check(grid->year() == 2025 && grid->month() == 2
                && grid->selectedDate() == QDate(2025, 2, 28),
                "Up arrow clamps Feb 29 2024 -> Feb 28 2025");

    // Space & Home jump to Today + glitter, ignoring auto-repeat
    int actionSignalCount = 0;
    QObject::connect(&window, &CalendarShellWindow::actionClicked, [&]() {
        ++actionSignalCount;
    });

    sendKey(Qt::Key_Space);
    ok &= check(grid->year() == today.year() && grid->month() == today.month()
                && grid->selectedDate() == today
                && grid->isGlitterActive() && grid->glitterAlpha() > 0.0
                && actionSignalCount == 1,
                "Space jumps to today, selects today, triggers glitter, and emits actionClicked");

    // Auto-repeat Space should be ignored
    sendKey(Qt::Key_Space, true);
    ok &= check(actionSignalCount == 1,
                "Auto-repeat Space is ignored");

    // Move away and test Home + auto-repeat Home
    sendKey(Qt::Key_Left);
    ok &= check(!grid->isGlitterActive(),
                "Arrow navigation stops active glitter when leaving month");
    sendKey(Qt::Key_Home);
    ok &= check(grid->year() == today.year() && grid->month() == today.month()
                && grid->selectedDate() == today
                && grid->isGlitterActive() && grid->glitterAlpha() > 0.0
                && actionSignalCount == 2,
                "Home aliases Today + glitter");
    sendKey(Qt::Key_Home, true);
    ok &= check(actionSignalCount == 2,
                "Auto-repeat Home is ignored");

    // 7. Render steady-state offscreen pixels for transparency & palette checks
    pumpEventsForMs(1900);
    rendered.fill(Qt::transparent);
    window.render(&rendered, QPoint(), QRegion(), QWidget::DrawChildren | QWidget::DrawWindowBackground);

    // Outer corner pixel (0, 0) must be completely transparent
    const QRgb cornerPixel = rendered.pixel(0, 0);
    ok &= check(qAlpha(cornerPixel) == 0, "Outer corner pixel is fully transparent");

    // Pixel inside red header (clear of rings, nav controls, and close button) should be opaque red
    const QRgb headerPixel = rendered.pixel(qRound(card.center().x()), qRound(card.top() + 18));
    ok &= check(qAlpha(headerPixel) == 255 && qRed(headerPixel) > qBlue(headerPixel) + 80,
                "Red header band renders opaque red");

    // Pixel inside dark body (bottom-left margin area away from watermark & day pills) should be solid dark
    const QRgb bodyPixel = rendered.pixel(qRound(card.left() + 12), qRound(card.bottom() - 18));
    ok &= check(qAlpha(bodyPixel) == 255 && qRed(bodyPixel) < 35 && qGreen(bodyPixel) < 35 && qBlue(bodyPixel) < 40,
                "Dark body renders solid dark/black");

    // Pixel on yellow pill button should be opaque yellow/amber
    const QRgb pillPixel = rendered.pixel(btnPillGlobal.center().x(), btnPillGlobal.top() + 6);
    ok &= check(qAlpha(pillPixel) == 255 && qRed(pillPixel) > 200 && qGreen(pillPixel) > 150 && qBlue(pillPixel) < 120,
                "Bottom pill button renders opaque yellow/amber");

    // Pixel in ring protrusion area above card top should be non-transparent on ring 0
    const qreal firstRingX = card.left() + CalendarShellTheme::RingHorizontalInset;
    const QRgb ringTopPixel = rendered.pixel(qRound(firstRingX), qRound(card.top() - 12.0));
    ok &= check(qAlpha(ringTopPixel) > 200,
                "Metallic ring extends visibly above card top edge");

    return ok ? 0 : 1;
}
