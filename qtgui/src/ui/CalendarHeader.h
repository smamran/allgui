#pragma once

#include <QPoint>
#include <QWidget>

class CloseButton;

/**
 * @brief Top red gradient header band with 4 metallic binding rings extending
 *        above the card edge, dark grommet holes, window drag support, and
 *        a subtle top-right close button.
 */
class CalendarHeader : public QWidget {
    Q_OBJECT

public:
    explicit CalendarHeader(QWidget* parent = nullptr);

    /**
     * @brief Returns the rectangle of the red header band itself
     *        (excluding the transparent ring-protrusion strip at the top).
     */
    QRectF headerBandRect() const;

    CloseButton* closeButton() const { return m_closeButton; }

signals:
    void closeRequested();

protected:
    void paintEvent(QPaintEvent* event) override;
    void resizeEvent(QResizeEvent* event) override;
    void mousePressEvent(QMouseEvent* event) override;
    void mouseMoveEvent(QMouseEvent* event) override;
    void mouseReleaseEvent(QMouseEvent* event) override;

private:
    void layoutControls();
    void paintRedHeaderBand(QPainter& painter, const QRectF& band) const;
    void paintBindingRingAssembly(QPainter& painter, qreal centerX, qreal bandTopY) const;

    CloseButton* m_closeButton = nullptr;
    bool m_dragging = false;
    QPoint m_dragOffset;
};
