#include "ui/CalendarHeader.h"
#include "ui/CalendarShellTheme.h"
#include "ui/CalendarShellWindow.h"
#include "ui/CloseButton.h"
#include "ui/PillActionButton.h"

#include <QApplication>
#include <QDir>
#include <QIcon>
#include <QImage>
#include <QLayout>
#include <QPainter>
#include <QtGlobal>

#include <iostream>

static bool check(bool condition, const char* message) {
    if (!condition) {
        std::cerr << "FAIL: " << message << std::endl;
        return false;
    }
    return true;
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

    // 0. Embedded app icon loads cleanly
    const QIcon embeddedIcon(QStringLiteral(":/icons/qtgui.png"));
    ok &= check(!embeddedIcon.isNull() && !embeddedIcon.pixmap(64, 64).isNull(),
                "Embedded qtgui application icon loads cleanly");

    // 1. Frameless + translucent attributes
    ok &= check(window.windowFlags().testFlag(Qt::FramelessWindowHint),
                "Window must have Qt::FramelessWindowHint");
    ok &= check(window.testAttribute(Qt::WA_TranslucentBackground),
                "Window must have Qt::WA_TranslucentBackground");

    // 2. Geometry & non-clipping checks
    const QRectF card = window.cardRect();
    ok &= check(card.left() >= CalendarShellTheme::OuterPaddingLeft,
                "Card has left outer padding");
    ok &= check(card.top() >= CalendarShellTheme::RingProtrudeTop + 10.0,
                "Top padding clears protruding metallic rings");
    ok &= check(window.width() - card.right() >= CalendarShellTheme::OuterPaddingRight,
                "Card has right outer padding");
    ok &= check(window.height() - card.bottom() >= CalendarShellTheme::OuterPaddingBottom,
                "Bottom padding clears overlapping pill button and shadow");

    // 3. Header & CloseButton positioning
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

    // 4. Content canvas cleanliness & layout bounds
    QWidget* content = window.contentContainer();
    ok &= check(content != nullptr && content->layout() != nullptr,
                "Content container and layout exist");
    ok &= check(content->layout()->count() == 0,
                "Middle content area starts clean and empty");
    ok &= check(content->y() >= card.top() + CalendarShellTheme::HeaderHeight,
                "Content sits below red header");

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

    // 6. Render offscreen with full alpha to verify transparency & visual output
    QImage rendered(window.size(), QImage::Format_ARGB32_Premultiplied);
    rendered.fill(Qt::transparent);
    window.render(&rendered, QPoint(), QRegion(), QWidget::DrawChildren | QWidget::DrawWindowBackground);

    // Outer corner pixel (0, 0) must be completely transparent
    const QRgb cornerPixel = rendered.pixel(0, 0);
    ok &= check(qAlpha(cornerPixel) == 0, "Outer corner pixel is fully transparent");

    // Pixel inside red header (avoiding ring & close button) should be opaque red-ish
    const QRgb headerPixel = rendered.pixel(qRound(card.center().x()), qRound(card.top() + 55));
    ok &= check(qAlpha(headerPixel) == 255 && qRed(headerPixel) > qBlue(headerPixel) + 80,
                "Red header band renders opaque red");

    // Pixel inside dark middle body should be opaque dark
    const QRgb bodyPixel = rendered.pixel(qRound(card.center().x()), qRound(card.center().y()));
    ok &= check(qAlpha(bodyPixel) == 255 && qRed(bodyPixel) < 35 && qGreen(bodyPixel) < 35 && qBlue(bodyPixel) < 40,
                "Middle body renders solid dark/black");

    // Pixel on yellow pill button should be opaque yellow/amber
    const QRgb pillPixel = rendered.pixel(btnPillGlobal.center().x(), btnPillGlobal.top() + 6);
    ok &= check(qAlpha(pillPixel) == 255 && qRed(pillPixel) > 200 && qGreen(pillPixel) > 150 && qBlue(pillPixel) < 120,
                "Bottom pill button renders opaque yellow/amber");

    // Pixel in ring protrusion area above card top should be non-transparent on ring 0
    const qreal firstRingX = card.left() + CalendarShellTheme::RingHorizontalInset;
    const QRgb ringTopPixel = rendered.pixel(qRound(firstRingX), qRound(card.top() - 12.0));
    ok &= check(qAlpha(ringTopPixel) > 200,
                "Metallic ring extends visibly above card top edge");

    // Optional preview export when path is passed via argv[1]
    if (argc > 1) {
        const QString outPath = QString::fromLocal8Bit(argv[1]);
        QImage composited(rendered.size(), QImage::Format_ARGB32_Premultiplied);
        // Subtle light-grey checkerboard to inspect shadows & transparent padding clearly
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

    return ok ? 0 : 1;
}
