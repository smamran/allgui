#pragma once

#include <QPixmap>
#include <QSize>
#include <QWidget>

class CalendarGridWidget;
class CalendarHeader;
class PillActionButton;
class QVBoxLayout;

/**
 * @brief Frameless, transparent desktop popup shell structured like a bound
 *        calendar card:
 *          - Red gradient header with 4 metallic rings, month/year nav & close button
 *          - Solid dark/black rounded body with faded logo watermark & monthly grid
 *          - Pill-shaped overlapping yellow/amber "Today" button across bottom edge
 *          - Generous transparent outer padding for rings, shadows, and button
 */
class CalendarShellWindow : public QWidget {
    Q_OBJECT

public:
    explicit CalendarShellWindow(QWidget* parent = nullptr);

    /**
     * @brief Returns the visual rectangle of the calendar card (excluding
     *        transparent outer padding).
     */
    QRectF cardRect() const;

    /**
     * @brief Sets the size of the inner calendar card; automatically expands
     *        the outer transparent window to preserve padding.
     */
    void setCardSize(const QSize& size);
    QSize cardSize() const;

    /**
     * @brief Access the clean dark inner canvas where you can place a calendar
     *        grid, dates, or any custom widgets.
     */
    QWidget* contentContainer() const { return m_contentContainer; }
    QVBoxLayout* contentLayout() const { return m_contentLayout; }

    /**
     * @brief Convenience helper that replaces any existing widget in the
     *        content canvas with @p widget.
     */
    void setContentWidget(QWidget* widget);

    /**
     * @brief Access the header, calendar grid, or bottom pill button.
     */
    CalendarHeader* header() const { return m_header; }
    CalendarGridWidget* calendarGrid() const { return m_calendarGrid; }
    PillActionButton* actionButton() const { return m_actionButton; }

    void setActionButtonText(const QString& text);

signals:
    void actionClicked();

protected:
    void paintEvent(QPaintEvent* event) override;
    void resizeEvent(QResizeEvent* event) override;
    void showEvent(QShowEvent* event) override;
    void keyPressEvent(QKeyEvent* event) override;

private:
    void updateChildGeometry();
    void paintCardDropShadow(QPainter& painter, const QRectF& card) const;
    void paintDarkBody(QPainter& painter, const QRectF& card) const;
    void paintWatermark(QPainter& painter, const QRectF& card) const;

    CalendarHeader* m_header = nullptr;
    QWidget* m_contentContainer = nullptr;
    QVBoxLayout* m_contentLayout = nullptr;
    CalendarGridWidget* m_calendarGrid = nullptr;
    PillActionButton* m_actionButton = nullptr;
    QPixmap m_watermarkPixmap;
    mutable QPixmap m_staticBackdropCache;
    mutable QSize m_cachedBackdropSize;
    mutable qreal m_cachedBackdropDpr = 0.0;
};
