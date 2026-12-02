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

    m_labelFont = font();
    m_labelFont.setPointSize(11);
    m_labelFont.setWeight(QFont::DemiBold);
    m_labelFont.setLetterSpacing(QFont::AbsoluteSpacing, 0.3);

    const QRectF restPill = pillRect();
    const qreal radius = restPill.height() * 0.5;
    m_restPath.addRoundedRect(restPill, radius, radius);
    const QRectF restHi = restPill.adjusted(1.0, 1.0, -1.0, -1.0);
    m_restHighlightPath.addRoundedRect(restHi, radius - 1.0, radius - 1.0);

    const QRectF pressedPill = restPill.translated(0.0, 1.5);
    m_pressedPath.addRoundedRect(pressedPill, radius, radius);
    const QRectF pressedHi = pressedPill.adjusted(1.0, 1.0, -1.0, -1.0);
    m_pressedHighlightPath.addRoundedRect(pressedHi, radius - 1.0, radius - 1.0);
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

void PillActionButton::ensureShadowCaches(qreal dpr) const {
    if (!m_shadowNormalCache.isNull()
        && !m_shadowPressedCache.isNull()
        && qFuzzyCompare(m_cachedShadowDpr, dpr)) {
        return;
    }

    auto bakeShadow = [&](const QRectF& pill, bool pressed) {
        const QSize pixSize(qRound(width() * dpr), qRound(height() * dpr));
        QPixmap cache(pixSize);
        cache.setDevicePixelRatio(dpr);
        cache.fill(Qt::transparent);

        const int layers = pressed ? 8 : 13;
        const qreal offsetY = pressed ? 3.0 : 7.0;
        const qreal maxSpread = pressed ? 7.0 : 13.0;

        QPainter sp(&cache);
        sp.setRenderHint(QPainter::Antialiasing, true);
        sp.setPen(Qt::NoPen);
        for (int i = layers; i >= 1; --i) {
            const qreal ratio = static_cast<qreal>(i) / static_cast<qreal>(layers);
            const qreal spread = maxSpread * ratio;
            const qreal alpha = (1.0 - ratio) * (1.0 - ratio) * (pressed ? 24.0 : 28.0);
            const QRectF shadowRect = pill.adjusted(-spread * 0.75, -spread * 0.35 + offsetY,
                                                    spread * 0.75,  spread + offsetY);
            const qreal radius = shadowRect.height() * 0.5;
            QPainterPath path;
            path.addRoundedRect(shadowRect, radius, radius);
            sp.fillPath(path, QColor(0, 0, 0, qRound(alpha)));
        }
        sp.end();
        return cache;
    };

    const QRectF restPill = pillRect();
    m_shadowNormalCache = bakeShadow(restPill, false);
    m_shadowPressedCache = bakeShadow(restPill.translated(0.0, 1.5), true);
    m_cachedShadowDpr = dpr;
}

void PillActionButton::paintDropShadow(QPainter& painter, const QRectF& /*pill*/) const {
    const qreal dpr = qMax<qreal>(1.0, devicePixelRatioF());
    ensureShadowCaches(dpr);
    painter.drawPixmap(0, 0, isDown() ? m_shadowPressedCache : m_shadowNormalCache);
}

void PillActionButton::paintEvent(QPaintEvent* /*event*/) {
    QPainter painter(this);
    painter.setRenderHint(QPainter::Antialiasing, true);

    const bool pressed = isDown();
    const QRectF pill = pillRect().translated(0.0, pressed ? 1.5 : 0.0);

    // 1. Soft outer drop shadow beneath the pill (cached per scale & pressed state)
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

    const QPainterPath& pillPath = pressed ? m_pressedPath : m_restPath;
    painter.fillPath(pillPath, fillGrad);

    // 3. Crisp inner specular rim along top edge + subtle warm outline
    painter.save();
    painter.setClipPath(pillPath);
    const QRectF highlightRect = pill.adjusted(1.0, 1.0, -1.0, -1.0);
    QLinearGradient rimGrad(highlightRect.topLeft(), highlightRect.bottomLeft());
    rimGrad.setColorAt(0.0, pressed ? QColor(255, 255, 255, 80) : CalendarShellTheme::PillTopHighlight);
    rimGrad.setColorAt(0.45, QColor(255, 255, 255, 0));
    painter.strokePath(pressed ? m_pressedHighlightPath : m_restHighlightPath, QPen(rimGrad, 1.4));
    painter.restore();

    painter.strokePath(pillPath, QPen(CalendarShellTheme::PillBorderColor, 1.0));

    // 4. Optional label text
    if (!text().isEmpty()) {
        painter.setFont(m_labelFont);
        painter.setPen(CalendarShellTheme::PillTextColor);
        painter.drawText(pill, Qt::AlignCenter, text());
    }
}
