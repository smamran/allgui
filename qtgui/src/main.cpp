#include "ui/CalendarShellWindow.h"

#include <QApplication>
#include <QGuiApplication>
#include <QIcon>
#include <QScreen>

int main(int argc, char* argv[]) {
    QApplication app(argc, argv);
    app.setApplicationName(QStringLiteral("qtgui"));
    const QIcon appIcon(QStringLiteral(":/icons/qtgui.png"));
    app.setWindowIcon(appIcon);

    CalendarShellWindow window;
    window.setWindowTitle(QStringLiteral("qtgui"));
    window.setWindowIcon(appIcon);

    // Optional: customize button label or drop your own calendar widget into
    // window.contentLayout() / window.setContentWidget(yourCalendarWidget).
    window.setActionButtonText(QStringLiteral("Today"));

    // Center the window cleanly on the primary screen
    if (const QScreen* screen = QGuiApplication::primaryScreen()) {
        const QRect avail = screen->availableGeometry();
        window.move(
            avail.center().x() - window.width() / 2,
            avail.center().y() - window.height() / 2
        );
    }

    window.show();
    return app.exec();
}
