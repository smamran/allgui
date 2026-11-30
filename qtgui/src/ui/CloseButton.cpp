#include "ui/CloseButton.h"
#include "ui/CalendarShellTheme.h"

#include <QPainter>
#include <QPainterPath>

CloseButton::CloseButton(QWidget* parent)
    : QAbstractButton(parent) {
    setFixedSize(CalendarShellTheme::CloseButtonSize, CalendarShellTheme::CloseButtonSize);
    setCursor(Qt::PointingHandCursor);
    setToolTip(tr("Close"));
    setFocusPolicy(Qt::NoFocus);
    setAttribute(Qt::WA_TranslucentBackground);
}

QSize CloseButton::sizeHint() const {
    return QSize(CalendarShellTheme::CloseButtonSize, CalendarShellTheme::CloseButtonSize);
}

void CloseButton::enterEvent(QEnterEvent* event) {
    m_hovered = true;
    update();
    QAbstractButton::enterEvent(event);
}

void CloseButton::leaveEvent(QEvent* event) {
    m_hovered = false;
    update();
    QAbstractButton::leaveEvent(event);
}

void CloseButton::paintEvent(QPaintEvent* /*event*/) {
    QPainter painter(this);
    painter.setRenderHint(QPainter::Antialiasing, true);

    const QRectF bounds = QRectF(rect()).adjusted(1.0, 1.0, -1.0, -1.0);

    // Subtle circular backdrop on hover/press
    if (isDown()) {
        painter.setPen(Qt::NoPen);
        painter.setBrush(QColor(0, 0, 0, 95));
        painter.drawEllipse(bounds);
    } else if (m_hovered) {
        painter.setPen(QPen(QColor(255, 255, 255, 45), 1.0));
        painter.setBrush(QColor(0, 0, 0, 55));
        painter.drawEllipse(bounds);
    }

    // Vector "X" glyph
    const qreal inset = 9.0;
    const QPointF center = bounds.center();
    const qreal half = bounds.width() * 0.5 - inset + 1.0;

    QColor strokeColor = isDown()
        ? QColor(255, 255, 255, 245)
        : (m_hovered ? QColor(255, 255, 255, 235) : QColor(255, 255, 255, 170));

    QPen pen(strokeColor, 1.85, Qt::SolidLine, Qt::RoundCap, Qt::RoundJoin);
    painter.setPen(pen);

    const qreal yShift = isDown() ? 0.5 : 0.0;
    painter.drawLine(
        QPointF(center.x() - half, center.y() - half + yShift),
        QPointF(center.x() + half, center.y() + half + yShift)
    );
    painter.drawLine(
        QPointF(center.x() + half, center.y() - half + yShift),
        QPointF(center.x() - half, center.y() + half + yShift)
    );
}
