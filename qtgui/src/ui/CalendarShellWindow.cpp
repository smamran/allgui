#include "ui/CalendarShellWindow.h"
#include "ui/CalendarGridWidget.h"
#include "ui/CalendarHeader.h"
#include "ui/CalendarShellTheme.h"
#include "ui/PillActionButton.h"

#include <QKeyEvent>
#include <QLinearGradient>
#include <QPainter>
#include <QPainterPath>
#include <QShowEvent>
#include <QVBoxLayout>

CalendarShellWindow::CalendarShellWindow(QWidget* parent)
    : QWidget(parent)
    , m_header(new CalendarHeader(this))
    , m_contentContainer(new QWidget(this))
    , m_contentLayout(new QVBoxLayout(m_contentContainer))
    , m_calendarGrid(new CalendarGridWidget(m_contentContainer))
    , m_actionButton(new PillActionButton(tr("Today"), this))
    , m_watermarkPixmap(QStringLiteral(":/assets/qtgui_logo.png")) {
    // Frameless, transparent top-level window
    setWindowFlags(Qt::Window | Qt::FramelessWindowHint);
    setAttribute(Qt::WA_TranslucentBackground, true);
    setAttribute(Qt::WA_NoSystemBackground, true);
    setFocusPolicy(Qt::StrongFocus);
    setWindowTitle(tr("Calendar"));

    // Content canvas hosting the interactive monthly calendar grid
    m_header->setFocusPolicy(Qt::NoFocus);
    m_contentContainer->setFocusPolicy(Qt::NoFocus);
    m_contentContainer->setAttribute(Qt::WA_TranslucentBackground, true);
    m_contentLayout->setContentsMargins(0, 0, 0, 0);
    m_contentLayout->setSpacing(0);
    m_contentLayout->addWidget(m_calendarGrid);

    m_header->setMonthYear(m_calendarGrid->year(), m_calendarGrid->month());

    connect(m_header, &CalendarHeader::closeRequested, this, &QWidget::close);
    connect(m_header, &CalendarHeader::previousMonthRequested,
            m_calendarGrid, &CalendarGridWidget::previousMonth);
    connect(m_header, &CalendarHeader::nextMonthRequested,
            m_calendarGrid, &CalendarGridWidget::nextMonth);
    connect(m_calendarGrid, &CalendarGridWidget::monthYearChanged,
            m_header, &CalendarHeader::setMonthYear);

    connect(m_actionButton, &QAbstractButton::clicked,
            m_calendarGrid, &CalendarGridWidget::jumpToToday);
    connect(m_actionButton, &QAbstractButton::clicked,
            this, &CalendarShellWindow::actionClicked);

    setCardSize(CalendarShellTheme::DefaultCardSize);

    // Ensure overlapping layers (rings header & pill button) stay above content
    m_contentContainer->lower();
    m_header->raise();
    m_actionButton->raise();
}

QRectF CalendarShellWindow::cardRect() const {
    const QMargins& m = CalendarShellTheme::OuterMargins;
    return QRectF(
        m.left(),
        m.top(),
        qMax(120, width() - m.left() - m.right()),
        qMax(160, height() - m.top() - m.bottom())
    );
}

void CalendarShellWindow::setCardSize(const QSize& size) {
    const QMargins& m = CalendarShellTheme::OuterMargins;
    const QSize totalSize(
        size.width() + m.left() + m.right(),
        size.height() + m.top() + m.bottom()
    );
    setFixedSize(totalSize);
    updateChildGeometry();
}

QSize CalendarShellWindow::cardSize() const {
    return cardRect().size().toSize();
}

void CalendarShellWindow::setContentWidget(QWidget* widget) {
    while (QLayoutItem* item = m_contentLayout->takeAt(0)) {
        if (QWidget* existing = item->widget()) {
            if (existing == m_calendarGrid) {
                m_calendarGrid = nullptr;
            }
            existing->deleteLater();
        }
        delete item;
    }
    if (widget) {
        m_contentLayout->addWidget(widget);
    }
}

void CalendarShellWindow::setActionButtonText(const QString& text) {
    m_actionButton->setText(text);
}

void CalendarShellWindow::updateChildGeometry() {
    const QRectF card = cardRect();

    // 1. Header spans full card width and extends upward for the protruding rings
    const int headerX = qRound(card.left());
    const int headerY = qRound(card.top() - CalendarShellTheme::RingProtrudeTop);
    const int headerW = qRound(card.width());
    const int headerH = qRound(CalendarShellTheme::RingProtrudeTop) + CalendarShellTheme::HeaderHeight;
    m_header->setGeometry(headerX, headerY, headerW, headerH);

    // 2. Bottom overlapping yellow pill button centered horizontally on the bottom edge
    const int pillCenterY = qRound(card.bottom()) + CalendarShellTheme::PillVerticalOffsetFromBottom;
    const int pillVisualTop = pillCenterY - (CalendarShellTheme::PillButtonSize.height() / 2);
    const int btnX = qRound(card.center().x() - m_actionButton->width() * 0.5);
    const int btnY = pillVisualTop - CalendarShellTheme::PillShadowPadTop;
    m_actionButton->move(btnX, btnY);

    // 3. Clean middle content container inside the black body, clear of header & pill button
    const int pillOverlapInside = qMax(0, qRound(card.bottom()) - pillVisualTop);
    const int contentX = qRound(card.left()) + CalendarShellTheme::ContentPaddingLeft;
    const int contentY = qRound(card.top()) + CalendarShellTheme::HeaderHeight + CalendarShellTheme::ContentPaddingTop;
    const int contentW = qRound(card.width()) - CalendarShellTheme::ContentPaddingLeft - CalendarShellTheme::ContentPaddingRight;
    const int contentH = qRound(card.height())
                       - CalendarShellTheme::HeaderHeight
                       - CalendarShellTheme::ContentPaddingTop
                       - pillOverlapInside
                       - CalendarShellTheme::ContentPaddingBottom;
    m_contentContainer->setGeometry(contentX, contentY, qMax(0, contentW), qMax(0, contentH));
}

void CalendarShellWindow::resizeEvent(QResizeEvent* event) {
    QWidget::resizeEvent(event);
    updateChildGeometry();
}

void CalendarShellWindow::showEvent(QShowEvent* event) {
    QWidget::showEvent(event);
    if (!event->spontaneous()) {
        activateWindow();
        setFocus(Qt::ActiveWindowFocusReason);
    }
}

void CalendarShellWindow::keyPressEvent(QKeyEvent* event) {
    const Qt::KeyboardModifiers mods = event->modifiers()
        & (Qt::ControlModifier | Qt::AltModifier | Qt::MetaModifier);

    switch (event->key()) {
    case Qt::Key_Escape:
        event->accept();
        close();
        return;

    case Qt::Key_Space:
    case Qt::Key_Home:
        if (mods != Qt::NoModifier) {
            break;
        }
        event->accept();
        if (!event->isAutoRepeat()) {
            if (m_actionButton && m_actionButton->isEnabled()) {
                m_actionButton->click();
            } else if (m_calendarGrid) {
                m_calendarGrid->jumpToToday();
                emit actionClicked();
            }
        }
        return;

    case Qt::Key_Left:
        if (mods != Qt::NoModifier || !m_calendarGrid) {
            break;
        }
        event->accept();
        m_calendarGrid->navigateMonth(-1);
        return;

    case Qt::Key_Right:
        if (mods != Qt::NoModifier || !m_calendarGrid) {
            break;
        }
        event->accept();
        m_calendarGrid->navigateMonth(1);
        return;

    case Qt::Key_Up:
        if (mods != Qt::NoModifier || !m_calendarGrid) {
            break;
        }
        event->accept();
        m_calendarGrid->navigateYear(1);
        return;

    case Qt::Key_Down:
        if (mods != Qt::NoModifier || !m_calendarGrid) {
            break;
        }
        event->accept();
        m_calendarGrid->navigateYear(-1);
        return;

    default:
        break;
    }

    QWidget::keyPressEvent(event);
}

void CalendarShellWindow::paintCardDropShadow(QPainter& painter, const QRectF& card) const {
    const qreal r = CalendarShellTheme::CardCornerRadius;
    const int layers = 18;
    const qreal maxSpread = 24.0;
    const qreal offsetY = 10.0;

    painter.save();
    painter.setPen(Qt::NoPen);

    for (int i = layers; i >= 1; --i) {
        const qreal ratio = static_cast<qreal>(i) / static_cast<qreal>(layers);
        const qreal spread = maxSpread * ratio;
        const qreal alpha = (1.0 - ratio) * (1.0 - ratio) * 26.0;

        QRectF shadowRect = card.adjusted(
            -spread * 0.85,
            -spread * 0.45 + offsetY,
            spread * 0.85,
            spread + offsetY
        );

        QPainterPath path;
        path.addRoundedRect(shadowRect, r + spread * 0.45, r + spread * 0.45);
        painter.fillPath(path, QColor(0, 0, 0, qRound(alpha)));
    }

    painter.restore();
}

void CalendarShellWindow::paintWatermark(QPainter& painter, const QRectF& card) const {
    if (m_watermarkPixmap.isNull()) {
        return;
    }

    const QSizeF targetBox(CalendarShellTheme::WatermarkSize);
    const QSizeF imgSize(m_watermarkPixmap.size());
    const qreal scale = qMin(targetBox.width() / imgSize.width(),
                             targetBox.height() / imgSize.height());
    const qreal drawW = imgSize.width() * scale;
    const qreal drawH = imgSize.height() * scale;

    const QPointF center(card.center().x(), card.top() + CalendarShellTheme::WatermarkCenterYInCard);
    const QRectF targetRect(center.x() - drawW * 0.5, center.y() - drawH * 0.5, drawW, drawH);

    painter.save();
    painter.setRenderHint(QPainter::SmoothPixmapTransform, true);
    painter.setOpacity(CalendarShellTheme::WatermarkOpacity);
    painter.drawPixmap(targetRect, m_watermarkPixmap, QRectF(m_watermarkPixmap.rect()));
    painter.restore();
}

void CalendarShellWindow::paintDarkBody(QPainter& painter, const QRectF& card) const {
    const qreal r = CalendarShellTheme::CardCornerRadius;
    const qreal bodyTop = card.top() + CalendarShellTheme::HeaderHeight;

    // Square top edge (joins red header), rounded bottom corners
    QPainterPath bodyPath;
    bodyPath.moveTo(card.left(), bodyTop);
    bodyPath.lineTo(card.right(), bodyTop);
    bodyPath.lineTo(card.right(), card.bottom() - r);
    bodyPath.arcTo(QRectF(card.right() - r * 2.0, card.bottom() - r * 2.0, r * 2.0, r * 2.0), 0.0, -90.0);
    bodyPath.lineTo(card.left() + r, card.bottom());
    bodyPath.arcTo(QRectF(card.left(), card.bottom() - r * 2.0, r * 2.0, r * 2.0), 270.0, -90.0);
    bodyPath.closeSubpath();

    QLinearGradient bodyGrad(QPointF(card.left(), bodyTop), card.bottomLeft());
    bodyGrad.setColorAt(0.0, CalendarShellTheme::BodyTopColor);
    bodyGrad.setColorAt(1.0, CalendarShellTheme::BodyBottomColor);
    painter.fillPath(bodyPath, bodyGrad);

    // Clipped inner details: faded logo watermark, top seam highlight, and inner stroke
    painter.save();
    painter.setClipPath(bodyPath);

    paintWatermark(painter, card);

    painter.setPen(QPen(CalendarShellTheme::BodyTopSeamHighlight, 1.0));
    painter.drawLine(QPointF(card.left(), bodyTop + 0.5), QPointF(card.right(), bodyTop + 0.5));

    // Crisp subtle 1px inner border around left, right, and bottom rounded edges
    QRectF inner = card.adjusted(0.6, 0.0, -0.6, -0.6);
    QPainterPath borderPath;
    borderPath.moveTo(inner.left(), bodyTop);
    borderPath.lineTo(inner.left(), inner.bottom() - r);
    borderPath.arcTo(QRectF(inner.left(), inner.bottom() - r * 2.0, r * 2.0, r * 2.0), 180.0, 90.0);
    borderPath.lineTo(inner.right() - r, inner.bottom());
    borderPath.arcTo(QRectF(inner.right() - r * 2.0, inner.bottom() - r * 2.0, r * 2.0, r * 2.0), 270.0, 90.0);
    borderPath.lineTo(inner.right(), bodyTop);
    painter.strokePath(borderPath, QPen(CalendarShellTheme::BodyInnerStroke, 1.0));
    painter.restore();
}

void CalendarShellWindow::paintEvent(QPaintEvent* /*event*/) {
    const qreal dpr = qMax<qreal>(1.0, devicePixelRatioF());
    const QSize curSize = size();
    if (m_staticBackdropCache.isNull()
        || m_cachedBackdropSize != curSize
        || !qFuzzyCompare(m_cachedBackdropDpr, dpr)) {
        const QSize pixSize(qRound(curSize.width() * dpr), qRound(curSize.height() * dpr));
        QPixmap cache(pixSize);
        cache.setDevicePixelRatio(dpr);
        cache.fill(Qt::transparent);

        QPainter bp(&cache);
        bp.setRenderHint(QPainter::Antialiasing, true);
        const QRectF card = cardRect();
        paintCardDropShadow(bp, card);
        paintDarkBody(bp, card);
        bp.end();

        m_staticBackdropCache = cache;
        m_cachedBackdropSize = curSize;
        m_cachedBackdropDpr = dpr;
    }

    QPainter painter(this);
    painter.drawPixmap(0, 0, m_staticBackdropCache);
}
