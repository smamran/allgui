#include "ui/PillActionButton.h"
#include "ui/CalendarShellTheme.h"

#include <QFont>
#include <QLinearGradient>
#include <QMouseEvent>
#include <QPainter>
#include <QPainterPath>

namespace {

QColor lerpColor(const QColor& a, const QColor& b, qreal t) {
    const qreal clamped = qBound(0.0, t, 1.0);
    return QColor(
        qRound(a.red()   + (b.red()   - a.red())   * clamped),
        qRound(a.green() + (b.green() - a.green()) * clamped),
        qRound(a.blue()  + (b.blue()  - a.blue())  * clamped),
        qRound(a.alpha() + (b.alpha() - a.alpha()) * clamped)
    );
}

} // namespace

PillActionButton::PillActionButton(const QString& text, QWidget* parent)
    : QAbstractButton(parent)
    , m_hoverAnim(new QPropertyAnimation(this, "hoverProgress", this)) {
    setText(text);
    setMouseTracking(true);
    setFocusPolicy(Qt::NoFocus);
    setAttribute(Qt::WA_TranslucentBackground);
    setFixedSize(sizeHint());

    m_hoverAnim->setDuration(140);
    m_hoverAnim->setEasingCurve(QEasingCurve::OutCubic);
}

QSize PillActionButton::sizeHint() const {
    return QSize(
        CalendarShellTheme::PillButtonSize.width()  + CalendarShellTheme::PillShadowPadX * 2,
        CalendarShellTheme::PillButtonSize.height() + CalendarShellTheme::PillShadowPadTop
            + CalendarShellTheme::PillShadowPadBottom
    );
}

void PillActionButton::setHoverProgress(qreal value) {
    m_hoverProgress = value;
    update();
}

QRectF PillActionButton::pillRect() const {
    return QRectF(
        CalendarShellTheme::PillShadowPadX,
        CalendarShellTheme::PillShadowPadTop,
        CalendarShellTheme::PillButtonSize.width(),
        CalendarShellTheme::PillButtonSize.height()
    );
}

bool PillActionButton::hitButton(const QPoint& pos) const {
    const QRectF pill = pillRect();
    const qreal radius = pill.height() * 0.5;
    QPainterPath path;
    path.addRoundedRect(pill, radius, radius);
    return path.contains(QPointF(pos));
}

void PillActionButton::animateHover(qreal target) {
    m_hoverAnim->stop();
    m_hoverAnim->setStartValue(m_hoverProgress);
    m_hoverAnim->setEndValue(target);
    m_hoverAnim->start();
}

void PillActionButton::enterEvent(QEnterEvent* event) {
    const bool inside = hitButton(event->position().toPoint());
    m_pointerInsidePill = inside;
    setCursor(inside ? Qt::PointingHandCursor : Qt::ArrowCursor);
    animateHover(inside ? 1.0 : 0.0);
    QAbstractButton::enterEvent(event);
}

void PillActionButton::mouseMoveEvent(QMouseEvent* event) {
    const bool inside = hitButton(event->pos());
    if (inside != m_pointerInsidePill) {
        m_pointerInsidePill = inside;
        setCursor(inside ? Qt::PointingHandCursor : Qt::ArrowCursor);
        animateHover(inside ? 1.0 : 0.0);
    }
    QAbstractButton::mouseMoveEvent(event);
}

void PillActionButton::leaveEvent(QEvent* event) {
    m_pointerInsidePill = false;
    setCursor(Qt::ArrowCursor);
    animateHover(0.0);
    QAbstractButton::leaveEvent(event);
}

void PillActionButton::paintDropShadow(QPainter& painter, const QRectF& pill) const {
    const bool pressed = isDown();
    const int layers = pressed ? 8 : 13;
    const qreal offsetY = pressed ? 3.0 : 7.0;
    const qreal maxSpread = pressed ? 7.0 : 13.0;

    painter.save();
    painter.setPen(Qt::NoPen);

    for (int i = layers; i >= 1; --i) {
        const qreal ratio = static_cast<qreal>(i) / static_cast<qreal>(layers);
        const qreal spread = maxSpread * ratio;
        const qreal alpha = (1.0 - ratio) * (1.0 - ratio) * (pressed ? 24.0 : 28.0);

        QRectF shadowRect = pill.adjusted(-spread * 0.75, -spread * 0.35 + offsetY,
                                          spread * 0.75,  spread + offsetY);
        const qreal radius = shadowRect.height() * 0.5;

        QPainterPath path;
        path.addRoundedRect(shadowRect, radius, radius);
        painter.fillPath(path, QColor(0, 0, 0, qRound(alpha)));
    }

    painter.restore();
}

void PillActionButton::paintEvent(QPaintEvent* /*event*/) {
    QPainter painter(this);
    painter.setRenderHint(QPainter::Antialiasing, true);

    const bool pressed = isDown();
    const QRectF pill = pillRect().translated(0.0, pressed ? 1.5 : 0.0);
    const qreal radius = pill.height() * 0.5;

    // 1. Soft outer drop shadow beneath the pill
    paintDropShadow(painter, pill);

    // 2. Pill gradient fill (normal -> hover -> pressed)
    QColor topColor;
    QColor midColor;
    QColor bottomColor;

    if (pressed) {
        topColor    = CalendarShellTheme::PillTopPressed;
        midColor    = CalendarShellTheme::PillMidPressed;
        bottomColor = CalendarShellTheme::PillBottomPressed;
    } else {
        topColor    = lerpColor(CalendarShellTheme::PillTopNormal,    CalendarShellTheme::PillTopHover,    m_hoverProgress);
        midColor    = lerpColor(CalendarShellTheme::PillMidNormal,    CalendarShellTheme::PillMidHover,    m_hoverProgress);
        bottomColor = lerpColor(CalendarShellTheme::PillBottomNormal, CalendarShellTheme::PillBottomHover, m_hoverProgress);
    }

    QLinearGradient fillGrad(pill.topLeft(), pill.bottomLeft());
    fillGrad.setColorAt(0.00, topColor);
    fillGrad.setColorAt(0.48, midColor);
    fillGrad.setColorAt(1.00, bottomColor);

    QPainterPath pillPath;
    pillPath.addRoundedRect(pill, radius, radius);

    painter.fillPath(pillPath, fillGrad);

    // 3. Crisp inner specular rim along top edge + subtle warm outline
    painter.save();
    painter.setClipPath(pillPath);
    QRectF highlightRect = pill.adjusted(1.0, 1.0, -1.0, -1.0);
    QPainterPath highlightPath;
    highlightPath.addRoundedRect(highlightRect, radius - 1.0, radius - 1.0);

    QLinearGradient rimGrad(highlightRect.topLeft(), highlightRect.bottomLeft());
    rimGrad.setColorAt(0.0, pressed ? QColor(255, 255, 255, 80) : CalendarShellTheme::PillTopHighlight);
    rimGrad.setColorAt(0.45, QColor(255, 255, 255, 0));
    painter.strokePath(highlightPath, QPen(rimGrad, 1.4));
    painter.restore();

    painter.strokePath(pillPath, QPen(CalendarShellTheme::PillBorderColor, 1.0));

    // 4. Optional label text
    if (!text().isEmpty()) {
        QFont f = font();
        f.setPointSize(11);
        f.setWeight(QFont::DemiBold);
        f.setLetterSpacing(QFont::AbsoluteSpacing, 0.3);
        painter.setFont(f);
        painter.setPen(CalendarShellTheme::PillTextColor);
        painter.drawText(pill, Qt::AlignCenter, text());
    }
}
