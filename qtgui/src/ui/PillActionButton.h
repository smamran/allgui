#pragma once

#include <QAbstractButton>
#include <QFont>
#include <QPainterPath>
#include <QPixmap>
#include <QPropertyAnimation>

/**
 * @brief Pill-shaped yellow/amber button designed to overlap the bottom edge
 *        of the calendar card, with a soft drop shadow and hover/active states.
 */
class PillActionButton : public QAbstractButton {
    Q_OBJECT
    Q_PROPERTY(qreal hoverProgress READ hoverProgress WRITE setHoverProgress)

public:
    explicit PillActionButton(const QString& text = QString(), QWidget* parent = nullptr);

    QSize sizeHint() const override;

    qreal hoverProgress() const { return m_hoverProgress; }
    void setHoverProgress(qreal value);

    /**
     * @brief Returns the pill's visual rectangle inside the padded widget bounds.
     */
    QRectF pillRect() const;

protected:
    bool hitButton(const QPoint& pos) const override;
    void paintEvent(QPaintEvent* event) override;
    void enterEvent(QEnterEvent* event) override;
    void leaveEvent(QEvent* event) override;
    void mouseMoveEvent(QMouseEvent* event) override;

private:
    void animateHover(qreal target);
    void ensureShadowCaches(qreal dpr) const;
    void paintDropShadow(QPainter& painter, const QRectF& pill) const;

    qreal m_hoverProgress = 0.0;
    bool m_pointerInsidePill = false;
    QPropertyAnimation* m_hoverAnim = nullptr;
    QFont m_labelFont;
    QPainterPath m_restPath;
    QPainterPath m_pressedPath;
    QPainterPath m_restHighlightPath;
    QPainterPath m_pressedHighlightPath;
    mutable QPixmap m_shadowNormalCache;
    mutable QPixmap m_shadowPressedCache;
    mutable qreal m_cachedShadowDpr = 0.0;
};
