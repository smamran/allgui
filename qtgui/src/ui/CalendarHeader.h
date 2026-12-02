#pragma once

#include <QAbstractButton>
#include <QPixmap>
#include <QPoint>
#include <QRectF>
#include <QWidget>

class CloseButton;

/**
 * @brief Top red gradient header band with 4 metallic binding rings extending
 *        above the card edge, dark grommet holes, month/year navigation bar,
 *        window drag support, and a subtle top-right close button.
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

    /**
     * @brief Updates the displayed uppercase month name and 4-digit year.
     */
    void setMonthYear(int year, int month);
    int displayedYear() const { return m_year; }
    int displayedMonth() const { return m_month; }

    CloseButton* closeButton() const { return m_closeButton; }
    QAbstractButton* prevButton() const { return m_prevButton; }
    QAbstractButton* nextButton() const { return m_nextButton; }
    QRectF monthLabelRect() const;
    QRectF yearLabelRect() const;

signals:
    void closeRequested();
    void previousMonthRequested();
    void nextMonthRequested();

protected:
    void paintEvent(QPaintEvent* event) override;
    void resizeEvent(QResizeEvent* event) override;
    void mousePressEvent(QMouseEvent* event) override;
    void mouseMoveEvent(QMouseEvent* event) override;
    void mouseReleaseEvent(QMouseEvent* event) override;

private:
    void layoutControls();
    QFont monthFont() const;
    QFont yearFont() const;
    int monthLabelWidth() const;
    void paintRedHeaderBand(QPainter& painter, const QRectF& band) const;
    void paintMonthYearLabels(QPainter& painter) const;
    void paintBindingRingAssembly(QPainter& painter, qreal centerX, qreal bandTopY) const;

    CloseButton* m_closeButton = nullptr;
    QAbstractButton* m_prevButton = nullptr;
    QAbstractButton* m_nextButton = nullptr;
    int m_year = 2026;
    int m_month = 1;
    bool m_dragging = false;
    QPoint m_dragOffset;
    mutable QPixmap m_staticHeaderCache;
    mutable QSize m_cachedHeaderSize;
    mutable qreal m_cachedHeaderDpr = 0.0;
};
