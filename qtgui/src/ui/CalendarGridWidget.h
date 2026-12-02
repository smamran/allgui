#pragma once

#include <QDate>
#include <QElapsedTimer>
#include <QPixmap>
#include <QTimer>
#include <QVector>
#include <QWidget>

/**
 * @brief Monthly calendar grid widget (SUN..SAT) with interactive day hover/selection,
 *        today accent highlighting, and a 60 fps golden glitter burst animation.
 */
class CalendarGridWidget : public QWidget {
    Q_OBJECT

public:
    explicit CalendarGridWidget(QWidget* parent = nullptr);

    int year() const { return m_year; }
    int month() const { return m_month; }
    QDate selectedDate() const { return m_selectedDate; }

    void setMonthYear(int year, int month);
    void previousMonth();
    void nextMonth();
    void navigateMonth(int deltaMonths);
    void navigateYear(int deltaYears);

    /**
     * @brief Jumps to the system's current local month/year, focuses today's date,
     *        and triggers the golden glitter burst animation.
     */
    void jumpToToday();

    bool isGlitterActive() const { return m_glitterActive; }
    qreal glitterAlpha() const { return m_glitterAlpha; }

    /**
     * @brief Returns the cell rectangle (in local widget coordinates) for @p day
     *        in the currently displayed month, or an empty QRectF if invalid.
     */
    QRectF cellRectForDay(int day) const;

    /**
     * @brief Returns the visual pill rectangle for @p day in local widget coordinates.
     */
    QRectF pillRectForDay(int day) const;

    /**
     * @brief Returns the weekday header cell rectangle for column @p col (0=SUN..6=SAT).
     */
    QRectF weekdayHeaderRect(int col) const;

signals:
    void monthYearChanged(int year, int month);
    void dateSelected(const QDate& date);

protected:
    void paintEvent(QPaintEvent* event) override;
    void mouseMoveEvent(QMouseEvent* event) override;
    void leaveEvent(QEvent* event) override;
    void mousePressEvent(QMouseEvent* event) override;

private slots:
    void onGlitterTick();

private:
    struct GlitterSparkle {
        qreal angle = 0.0;
        qreal startRadius = 8.0;
        qreal endRadius = 24.0;
        qreal verticalDrift = -4.0;
        qreal baseSize = 4.0;
        qreal twinkleSpeed = 12.0;
        qreal twinklePhase = 0.0;
        qreal rotation = 0.0;
        int colorIndex = 0;
    };

    int dayAtPosition(const QPointF& pos) const;
    int firstWeekdayOffset() const;
    void setMonthYearInternal(int year, int month, bool syncSelection);
    void startGlitterBurst();
    void paintWeekdayHeaders(QPainter& painter) const;
    void ensureWeekdayCache(qreal dpr) const;
    void paintDaysGrid(QPainter& painter) const;
    void paintGlitterGlow(QPainter& painter, const QRectF& todayPill) const;
    void paintGlitterShimmer(QPainter& painter, const QRectF& todayPill) const;
    void paintGlitterSparkles(QPainter& painter, const QRectF& todayPill) const;

    int m_year = 2026;
    int m_month = 1;
    QDate m_selectedDate;
    int m_hoveredDay = 0;

    QTimer m_glitterTimer;
    QElapsedTimer m_glitterElapsed;
    bool m_glitterActive = false;
    qreal m_glitterProgress = 0.0;
    qreal m_glitterAlpha = 0.0;
    QVector<GlitterSparkle> m_sparkles;
    mutable QPixmap m_weekdayCache;
    mutable QSize m_cachedWeekdaySize;
    mutable qreal m_cachedWeekdayDpr = 0.0;
};
