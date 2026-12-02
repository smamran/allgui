#include "ui/CalendarGridWidget.h"
#include "ui/CalendarShellTheme.h"

#include <QFont>
#include <QLinearGradient>
#include <QMouseEvent>
#include <QPainter>
#include <QPainterPath>
#include <QRadialGradient>
#include <QRandomGenerator>
#include <QtMath>

namespace {

constexpr int kColumnCount = 7;
constexpr int kRowCount = 6;

const QPainterPath& unitFourPointStarPath() {
    static const QPainterPath star = []() {
        constexpr qreal outer = 1.0;
        constexpr qreal inner = 0.28;
        QPainterPath path;
        path.moveTo(0.0, -outer);
        path.quadTo(inner * 0.45, -inner * 0.45, outer, 0.0);
        path.quadTo(inner * 0.45, inner * 0.45, 0.0, outer);
        path.quadTo(-inner * 0.45, inner * 0.45, -outer, 0.0);
        path.quadTo(-inner * 0.45, -inner * 0.45, 0.0, -outer);
        path.closeSubpath();
        return path;
    }();
    return star;
}

const QPixmap& glitterGlowSprite() {
    static const QPixmap sprite = []() {
        constexpr int size = 128;
        constexpr qreal half = size * 0.5;
        QPixmap img(size, size);
        img.fill(Qt::transparent);
        QPainter p(&img);
        p.setRenderHint(QPainter::Antialiasing, true);
        QRadialGradient grad(QPointF(half, half), half - 2.0);
        QColor core = CalendarShellTheme::CalendarGlitterCore;
        core.setAlpha(115);
        QColor gold = CalendarShellTheme::CalendarGlitterGold;
        gold.setAlpha(72);
        QColor amber = CalendarShellTheme::CalendarGlitterAmber;
        amber.setAlpha(26);
        QColor outer = amber;
        outer.setAlpha(0);
        grad.setColorAt(0.00, core);
        grad.setColorAt(0.38, gold);
        grad.setColorAt(0.72, amber);
        grad.setColorAt(1.00, outer);
        p.setPen(Qt::NoPen);
        p.setBrush(grad);
        p.drawEllipse(QPointF(half, half), half - 2.0, half - 2.0);
        p.end();
        return img;
    }();
    return sprite;
}

const QString& dayLabel(int day) {
    static const QString labels[32] = {
        QString(),
        QStringLiteral("1"),  QStringLiteral("2"),  QStringLiteral("3"),  QStringLiteral("4"),
        QStringLiteral("5"),  QStringLiteral("6"),  QStringLiteral("7"),  QStringLiteral("8"),
        QStringLiteral("9"),  QStringLiteral("10"), QStringLiteral("11"), QStringLiteral("12"),
        QStringLiteral("13"), QStringLiteral("14"), QStringLiteral("15"), QStringLiteral("16"),
        QStringLiteral("17"), QStringLiteral("18"), QStringLiteral("19"), QStringLiteral("20"),
        QStringLiteral("21"), QStringLiteral("22"), QStringLiteral("23"), QStringLiteral("24"),
        QStringLiteral("25"), QStringLiteral("26"), QStringLiteral("27"), QStringLiteral("28"),
        QStringLiteral("29"), QStringLiteral("30"), QStringLiteral("31")
    };
    return (day >= 1 && day <= 31) ? labels[day] : labels[0];
}

qreal computeGlitterFade(qreal progress) {
    if (progress <= 0.0 || progress >= 1.0) {
        return 0.0;
    }
    constexpr qreal kAttackEnd = 0.08;
    if (progress < kAttackEnd) {
        return progress / kAttackEnd;
    }
    const qreal decayT = (progress - kAttackEnd) / (1.0 - kAttackEnd);
    return qPow(1.0 - decayT, 1.45);
}

} // namespace

CalendarGridWidget::CalendarGridWidget(QWidget* parent)
    : QWidget(parent) {
    setAttribute(Qt::WA_TranslucentBackground);
    setMouseTracking(true);
    setFocusPolicy(Qt::NoFocus);

    const QDate today = QDate::currentDate();
    m_year = today.year();
    m_month = today.month();
    m_selectedDate = today;

    m_glitterTimer.setInterval(CalendarShellTheme::GlitterTimerIntervalMs);
    m_glitterTimer.setTimerType(Qt::PreciseTimer);
    connect(&m_glitterTimer, &QTimer::timeout, this, &CalendarGridWidget::onGlitterTick);
}

void CalendarGridWidget::setMonthYearInternal(int year, int month, bool syncSelection) {
    if (month < 1 || month > 12) {
        const int totalMonths = year * 12 + (month - 1);
        year = (totalMonths >= 0) ? (totalMonths / 12) : ((totalMonths - 11) / 12);
        month = ((totalMonths % 12) + 12) % 12 + 1;
    }

    if (year < 1 || year > 9999) {
        return;
    }

    if (m_year == year && m_month == month) {
        return;
    }

    const int prevYear = m_year;
    const int prevMonth = m_month;

    m_year = year;
    m_month = month;
    m_hoveredDay = 0;

    if (syncSelection
        && m_selectedDate.isValid()
        && m_selectedDate.year() == prevYear
        && m_selectedDate.month() == prevMonth) {
        const int maxDay = QDate(m_year, m_month, 1).daysInMonth();
        const int clampedDay = qMin(m_selectedDate.day(), maxDay);
        m_selectedDate = QDate(m_year, m_month, clampedDay);
        emit dateSelected(m_selectedDate);
    }

    if (m_glitterActive) {
        m_glitterTimer.stop();
        m_glitterActive = false;
        m_glitterAlpha = 0.0;
        m_glitterProgress = 0.0;
    }

    emit monthYearChanged(m_year, m_month);
    update();
}

void CalendarGridWidget::setMonthYear(int year, int month) {
    setMonthYearInternal(year, month, false);
}

void CalendarGridWidget::previousMonth() {
    setMonthYear(m_year, m_month - 1);
}

void CalendarGridWidget::nextMonth() {
    setMonthYear(m_year, m_month + 1);
}

void CalendarGridWidget::navigateMonth(int deltaMonths) {
    setMonthYearInternal(m_year, m_month + deltaMonths, true);
}

void CalendarGridWidget::navigateYear(int deltaYears) {
    setMonthYearInternal(m_year + deltaYears, m_month, true);
}

void CalendarGridWidget::jumpToToday() {
    const QDate today = QDate::currentDate();
    const bool changedMonth = (m_year != today.year() || m_month != today.month());
    m_year = today.year();
    m_month = today.month();
    m_selectedDate = today;
    m_hoveredDay = 0;

    if (changedMonth) {
        emit monthYearChanged(m_year, m_month);
    }
    emit dateSelected(today);

    startGlitterBurst();
    update();
}

void CalendarGridWidget::startGlitterBurst() {
    constexpr int kSparkleCount = 22;
    constexpr qreal kGoldenAngle = 2.399963229728653;

    m_sparkles.clear();
    m_sparkles.reserve(kSparkleCount);

    auto* rng = QRandomGenerator::global();
    for (int i = 0; i < kSparkleCount; ++i) {
        GlitterSparkle s;
        const qreal jitter = (rng->generateDouble() - 0.5) * 0.45;
        s.angle = i * kGoldenAngle + jitter;
        s.startRadius = 14.0 + rng->generateDouble() * 5.0;
        s.endRadius = 20.0 + rng->generateDouble() * 6.5;
        s.verticalDrift = -1.5 - rng->generateDouble() * 5.5;
        s.baseSize = 2.6 + rng->generateDouble() * 3.2;
        s.twinkleSpeed = 9.0 + rng->generateDouble() * 9.0;
        s.twinklePhase = rng->generateDouble() * 2.0 * M_PI;
        s.rotation = rng->generateDouble() * M_PI_4;
        s.colorIndex = i % 3;
        m_sparkles.push_back(s);
    }

    m_glitterActive = true;
    m_glitterProgress = 0.01;
    m_glitterAlpha = computeGlitterFade(m_glitterProgress);
    m_glitterElapsed.restart();
    m_glitterTimer.start();
}

void CalendarGridWidget::onGlitterTick() {
    if (!m_glitterActive) {
        m_glitterTimer.stop();
        return;
    }

    const qint64 elapsedMs = m_glitterElapsed.elapsed();
    if (elapsedMs >= CalendarShellTheme::GlitterDurationMs) {
        m_glitterTimer.stop();
        m_glitterActive = false;
        m_glitterProgress = 1.0;
        m_glitterAlpha = 0.0;
        update();
        return;
    }

    m_glitterProgress = static_cast<qreal>(elapsedMs)
                      / static_cast<qreal>(CalendarShellTheme::GlitterDurationMs);
    m_glitterAlpha = computeGlitterFade(m_glitterProgress);
    update();
}

int CalendarGridWidget::firstWeekdayOffset() const {
    const QDate firstDay(m_year, m_month, 1);
    return firstDay.isValid() ? (firstDay.dayOfWeek() % 7) : 0;
}

QRectF CalendarGridWidget::weekdayHeaderRect(int col) const {
    if (col < 0 || col >= kColumnCount) {
        return QRectF();
    }
    const qreal colW = static_cast<qreal>(width()) / static_cast<qreal>(kColumnCount);
    return QRectF(col * colW, 0.0, colW, static_cast<qreal>(CalendarShellTheme::WeekdayHeaderHeight));
}

QRectF CalendarGridWidget::cellRectForDay(int day) const {
    const QDate date(m_year, m_month, 1);
    const int daysInMonth = date.daysInMonth();
    if (day < 1 || day > daysInMonth) {
        return QRectF();
    }

    const int index = firstWeekdayOffset() + (day - 1);
    const int row = index / kColumnCount;
    const int col = index % kColumnCount;

    const qreal gridTop = static_cast<qreal>(CalendarShellTheme::WeekdayHeaderHeight
                                           + CalendarShellTheme::GridTopGap);
    const qreal gridH = qMax(60.0, static_cast<qreal>(height()) - gridTop);
    const qreal colW = static_cast<qreal>(width()) / static_cast<qreal>(kColumnCount);
    const qreal rowH = gridH / static_cast<qreal>(kRowCount);

    return QRectF(col * colW, gridTop + row * rowH, colW, rowH);
}

QRectF CalendarGridWidget::pillRectForDay(int day) const {
    const QRectF cell = cellRectForDay(day);
    if (cell.isEmpty()) {
        return QRectF();
    }
    const qreal pillW = qMin(44.0, cell.width() - 8.0);
    const qreal pillH = qMin(38.0, cell.height() - 10.0);
    return QRectF(
        cell.center().x() - pillW * 0.5,
        cell.center().y() - pillH * 0.5,
        pillW,
        pillH
    );
}

int CalendarGridWidget::dayAtPosition(const QPointF& pos) const {
    const QDate firstDay(m_year, m_month, 1);
    const int daysInMonth = firstDay.daysInMonth();
    for (int day = 1; day <= daysInMonth; ++day) {
        if (cellRectForDay(day).contains(pos)) {
            return day;
        }
    }
    return 0;
}

void CalendarGridWidget::mouseMoveEvent(QMouseEvent* event) {
    const int hitDay = dayAtPosition(event->position());
    if (hitDay != m_hoveredDay) {
        m_hoveredDay = hitDay;
        setCursor(hitDay > 0 ? Qt::PointingHandCursor : Qt::ArrowCursor);
        update();
    }
    QWidget::mouseMoveEvent(event);
}

void CalendarGridWidget::leaveEvent(QEvent* event) {
    if (m_hoveredDay != 0) {
        m_hoveredDay = 0;
        setCursor(Qt::ArrowCursor);
        update();
    }
    QWidget::leaveEvent(event);
}

void CalendarGridWidget::mousePressEvent(QMouseEvent* event) {
    if (event->button() == Qt::LeftButton) {
        const int hitDay = dayAtPosition(event->position());
        if (hitDay > 0) {
            m_selectedDate = QDate(m_year, m_month, hitDay);
            emit dateSelected(m_selectedDate);
            update();
            event->accept();
            return;
        }
    }
    QWidget::mousePressEvent(event);
}

void CalendarGridWidget::paintWeekdayHeaders(QPainter& painter) const {
    static constexpr const char* kWeekdays[kColumnCount] = {
        "SUN", "MON", "TUE", "WED", "THU", "FRI", "SAT"
    };

    QFont f = font();
    f.setPixelSize(11);
    f.setWeight(QFont::Bold);
    f.setLetterSpacing(QFont::AbsoluteSpacing, 0.9);
    painter.setFont(f);

    for (int col = 0; col < kColumnCount; ++col) {
        const QRectF rect = weekdayHeaderRect(col);
        painter.setPen(col == 0
            ? CalendarShellTheme::CalendarSundayColor
            : CalendarShellTheme::CalendarWeekdayColor);
        painter.drawText(rect, Qt::AlignCenter, QString::fromLatin1(kWeekdays[col]));
    }

    const qreal sepY = static_cast<qreal>(CalendarShellTheme::WeekdayHeaderHeight) + 1.5;
    painter.setPen(QPen(QColor(255, 255, 255, 20), 1.0));
    painter.drawLine(QPointF(6.0, sepY), QPointF(static_cast<qreal>(width()) - 6.0, sepY));
}

void CalendarGridWidget::ensureWeekdayCache(qreal dpr) const {
    const int cacheH = qCeil(static_cast<qreal>(CalendarShellTheme::WeekdayHeaderHeight) + 3.0);
    const QSize targetSize(width(), qMin(height(), cacheH));
    if (targetSize.isEmpty()) {
        return;
    }
    if (!m_weekdayCache.isNull()
        && m_cachedWeekdaySize == targetSize
        && qFuzzyCompare(m_cachedWeekdayDpr, dpr)) {
        return;
    }

    const QSize pixSize(qRound(targetSize.width() * dpr), qRound(targetSize.height() * dpr));
    QPixmap cache(pixSize);
    cache.setDevicePixelRatio(dpr);
    cache.fill(Qt::transparent);

    QPainter wp(&cache);
    wp.setRenderHint(QPainter::Antialiasing, true);
    wp.setRenderHint(QPainter::TextAntialiasing, true);
    paintWeekdayHeaders(wp);
    wp.end();

    m_weekdayCache = cache;
    m_cachedWeekdaySize = targetSize;
    m_cachedWeekdayDpr = dpr;
}

void CalendarGridWidget::paintGlitterGlow(QPainter& painter, const QRectF& todayPill) const {
    if (!m_glitterActive || m_glitterAlpha <= 0.001 || todayPill.isEmpty()) {
        return;
    }

    const QPointF center = todayPill.center();
    const qreal t = m_glitterProgress;
    const qreal elapsedSec = t * (static_cast<qreal>(CalendarShellTheme::GlitterDurationMs) / 1000.0);

    painter.save();

    // 1. Soft pulsing amber glow centered on today's cell (pre-baked radial sprite)
    const qreal pulse = 1.0 + 0.14 * qSin(elapsedSec * 7.5);
    const qreal glowRadius = 38.0 * pulse * (64.0 / 62.0);
    const QPixmap& glow = glitterGlowSprite();
    painter.setOpacity(qBound<qreal>(0.0, m_glitterAlpha, 1.0));
    painter.drawPixmap(QRectF(center.x() - glowRadius, center.y() - glowRadius,
                              glowRadius * 2.0, glowRadius * 2.0),
                       glow, QRectF(glow.rect()));
    painter.setOpacity(1.0);

    // 2. Subtle expanding amber halo ring during early burst
    if (t < 0.65) {
        const qreal ringT = t / 0.65;
        const qreal expand = 10.0 * (1.0 - qPow(1.0 - ringT, 2.0));
        const QRectF ringRect = todayPill.adjusted(-expand, -expand * 0.85, expand, expand * 0.85);
        QColor ringColor = CalendarShellTheme::CalendarGlitterGold;
        ringColor.setAlpha(qRound(165.0 * (1.0 - ringT) * m_glitterAlpha));
        painter.setBrush(Qt::NoBrush);
        painter.setPen(QPen(ringColor, 1.5));
        painter.drawRoundedRect(ringRect, ringRect.height() * 0.5, ringRect.height() * 0.5);
    }

    painter.restore();
}

void CalendarGridWidget::paintGlitterShimmer(QPainter& painter, const QRectF& todayPill) const {
    if (!m_glitterActive || m_glitterAlpha <= 0.001 || todayPill.isEmpty() || m_glitterProgress >= 0.55) {
        return;
    }

    const qreal sweepT = m_glitterProgress / 0.55;
    const qreal pillRadius = todayPill.height() * 0.5;

    QPainterPath pillClip;
    pillClip.addRoundedRect(todayPill, pillRadius, pillRadius);
    painter.save();
    painter.setClipPath(pillClip);

    const qreal sweepX = todayPill.left() - todayPill.width() * 0.6
                       + sweepT * (todayPill.width() * 2.2);
    QLinearGradient shimmerGrad(
        QPointF(sweepX - 18.0, todayPill.top()),
        QPointF(sweepX + 18.0, todayPill.bottom())
    );
    QColor edgeColor = CalendarShellTheme::CalendarGlitterCore;
    edgeColor.setAlpha(0);
    QColor peakColor = CalendarShellTheme::CalendarGlitterCore;
    peakColor.setAlpha(qRound(165.0 * (1.0 - sweepT * 0.35) * m_glitterAlpha));

    shimmerGrad.setColorAt(0.0, edgeColor);
    shimmerGrad.setColorAt(0.5, peakColor);
    shimmerGrad.setColorAt(1.0, edgeColor);

    painter.fillRect(todayPill, shimmerGrad);
    painter.restore();
}

void CalendarGridWidget::paintGlitterSparkles(QPainter& painter, const QRectF& todayPill) const {
    if (!m_glitterActive || m_glitterAlpha <= 0.001 || todayPill.isEmpty()) {
        return;
    }

    const QPointF center = todayPill.center();
    const qreal t = m_glitterProgress;
    const qreal elapsedSec = t * (static_cast<qreal>(CalendarShellTheme::GlitterDurationMs) / 1000.0);

    const QColor palette[3] = {
        CalendarShellTheme::CalendarGlitterCore,
        CalendarShellTheme::CalendarGlitterGold,
        CalendarShellTheme::CalendarGlitterAmber
    };

    painter.save();
    painter.setPen(Qt::NoPen);
    const QPainterPath& unitStar = unitFourPointStarPath();
    const QTransform baseTx = painter.transform();
    const qreal easeOut = 1.0 - qPow(1.0 - t, 2.2);
    for (const GlitterSparkle& s : m_sparkles) {
        const qreal dist = s.startRadius + (s.endRadius - s.startRadius) * easeOut;
        const qreal px = center.x() + qCos(s.angle) * dist;
        const qreal py = center.y() + qSin(s.angle) * dist + s.verticalDrift * easeOut;

        const qreal twinkle = 0.45 + 0.55 * qSin(s.twinklePhase + elapsedSec * s.twinkleSpeed);
        const qreal sparkleAlpha = qBound(0.0, m_glitterAlpha * (0.35 + 0.65 * twinkle), 1.0);
        const qreal starRadius = s.baseSize * (0.65 + 0.45 * twinkle);
        if (starRadius <= 0.3) {
            continue;
        }

        QColor haloColor = CalendarShellTheme::CalendarGlitterGold;
        haloColor.setAlpha(qRound(90.0 * sparkleAlpha));
        painter.setTransform(baseTx);
        painter.setBrush(haloColor);
        painter.drawEllipse(QPointF(px, py), starRadius * 0.75, starRadius * 0.75);

        QColor starColor = palette[s.colorIndex];
        starColor.setAlpha(qRound(255.0 * sparkleAlpha));
        painter.setBrush(starColor);
        painter.translate(px, py);
        painter.rotate(qRadiansToDegrees(s.rotation + elapsedSec * 0.8));
        painter.scale(starRadius, starRadius);
        painter.drawPath(unitStar);
    }
    painter.setTransform(baseTx);
    painter.restore();
}

void CalendarGridWidget::paintDaysGrid(QPainter& painter) const {
    const QDate firstDay(m_year, m_month, 1);
    const int daysInMonth = firstDay.daysInMonth();
    const int offset = firstWeekdayOffset();
    const QDate today = QDate::currentDate();
    const bool viewingCurrentMonth = (m_year == today.year() && m_month == today.month());
    const int todayDay = viewingCurrentMonth ? today.day() : -1;
    const int selectedDay = (m_selectedDate.isValid()
                             && m_selectedDate.year() == m_year
                             && m_selectedDate.month() == m_month)
        ? m_selectedDate.day()
        : -1;

    QRectF todayPillRect;
    if (viewingCurrentMonth) {
        todayPillRect = pillRectForDay(todayDay);
        paintGlitterGlow(painter, todayPillRect);
    }

    QFont dayFont = font();
    dayFont.setPixelSize(14);
    dayFont.setWeight(QFont::DemiBold);

    QFont todayFont = dayFont;
    todayFont.setWeight(QFont::Bold);

    for (int day = 1; day <= daysInMonth; ++day) {
        const int col = (offset + (day - 1)) % kColumnCount;
        const bool isSunday = (col == 0);
        const bool isToday = (day == todayDay);
        const bool isSelected = (day == selectedDay);
        const bool isHovered = (day == m_hoveredDay);

        const QRectF pill = pillRectForDay(day);
        const qreal radius = pill.height() * 0.5;

        // Cell background / ring states
        if (isToday) {
            const qreal boost = m_glitterActive ? (0.35 * m_glitterAlpha) : 0.0;
            QColor fillColor(255, 193, 7, isSelected ? qRound(48 + 55 * boost) : 24);
            QColor borderColor = CalendarShellTheme::CalendarTodayAccent;
            borderColor.setAlpha(isSelected ? 255 : 185);

            painter.setBrush(fillColor);
            painter.setPen(QPen(borderColor, isSelected ? 1.85 : 1.4));
            painter.drawRoundedRect(pill, radius, radius);

            paintGlitterShimmer(painter, pill);
        } else if (isSelected) {
            painter.setBrush(CalendarShellTheme::CalendarDaySelectedFill);
            painter.setPen(QPen(CalendarShellTheme::CalendarDaySelectedBorder, 1.3));
            painter.drawRoundedRect(pill, radius, radius);
        } else if (isHovered) {
            painter.setBrush(CalendarShellTheme::CalendarDayHoverFill);
            painter.setPen(QPen(CalendarShellTheme::CalendarDayHoverBorder, 1.0));
            painter.drawRoundedRect(pill, radius, radius);
        }

        // Day number text
        painter.setFont(isToday ? todayFont : dayFont);
        QColor textColor;
        if (isToday && isSelected) {
            textColor = CalendarShellTheme::CalendarGlitterCore;
        } else if (isToday) {
            textColor = CalendarShellTheme::CalendarGlitterGold;
        } else if (isSunday) {
            textColor = CalendarShellTheme::CalendarSundayColor;
        } else {
            textColor = CalendarShellTheme::CalendarDayTextColor;
        }

        painter.setPen(textColor);
        painter.drawText(pill, Qt::AlignCenter, dayLabel(day));
    }

    if (viewingCurrentMonth) {
        paintGlitterSparkles(painter, todayPillRect);
    }
}

void CalendarGridWidget::paintEvent(QPaintEvent* /*event*/) {
    const qreal dpr = qMax<qreal>(1.0, devicePixelRatioF());
    ensureWeekdayCache(dpr);

    QPainter painter(this);
    painter.setRenderHint(QPainter::Antialiasing, true);
    painter.setRenderHint(QPainter::TextAntialiasing, true);

    if (!m_weekdayCache.isNull()) {
        painter.drawPixmap(0, 0, m_weekdayCache);
    } else {
        paintWeekdayHeaders(painter);
    }
    paintDaysGrid(painter);
}
