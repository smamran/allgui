#include "ui/CalendarHeader.h"
#include "ui/CalendarShellTheme.h"
#include "ui/CloseButton.h"

#include <QLinearGradient>
#include <QMouseEvent>
#include <QPainter>
#include <QPainterPath>
#include <QRadialGradient>

CalendarHeader::CalendarHeader(QWidget* parent)
    : QWidget(parent)
    , m_closeButton(new CloseButton(this)) {
    setAttribute(Qt::WA_TranslucentBackground);
    setMouseTracking(true);

    connect(m_closeButton, &QAbstractButton::clicked, this, &CalendarHeader::closeRequested);
    layoutControls();
}

QRectF CalendarHeader::headerBandRect() const {
    return QRectF(
        0.0,
        CalendarShellTheme::RingProtrudeTop,
        static_cast<qreal>(width()),
        static_cast<qreal>(CalendarShellTheme::HeaderHeight)
    );
}

void CalendarHeader::layoutControls() {
    const QRectF band = headerBandRect();
    const int x = qRound(band.right()) - CalendarShellTheme::CloseButtonMargin - m_closeButton->width();
    const int y = qRound(band.top()) + CalendarShellTheme::CloseButtonMargin;
    m_closeButton->move(x, y);
}

void CalendarHeader::resizeEvent(QResizeEvent* event) {
    QWidget::resizeEvent(event);
    layoutControls();
}

void CalendarHeader::mousePressEvent(QMouseEvent* event) {
    if (event->button() == Qt::LeftButton && headerBandRect().contains(event->position())) {
        // Only start drag if not clicking the close button
        if (!m_closeButton->geometry().contains(event->pos())) {
            if (QWidget* topWin = window()) {
                m_dragging = true;
                m_dragOffset = event->globalPosition().toPoint() - topWin->frameGeometry().topLeft();
                setCursor(Qt::ClosedHandCursor);
                event->accept();
                return;
            }
        }
    }
    QWidget::mousePressEvent(event);
}

void CalendarHeader::mouseMoveEvent(QMouseEvent* event) {
    if (m_dragging && (event->buttons() & Qt::LeftButton)) {
        if (QWidget* topWin = window()) {
            topWin->move(event->globalPosition().toPoint() - m_dragOffset);
            event->accept();
            return;
        }
    }
    QWidget::mouseMoveEvent(event);
}

void CalendarHeader::mouseReleaseEvent(QMouseEvent* event) {
    if (m_dragging && event->button() == Qt::LeftButton) {
        m_dragging = false;
        setCursor(Qt::ArrowCursor);
        event->accept();
        return;
    }
    QWidget::mouseReleaseEvent(event);
}

void CalendarHeader::paintRedHeaderBand(QPainter& painter, const QRectF& band) const {
    const qreal r = CalendarShellTheme::CardCornerRadius;

    // Build path with rounded top corners and square bottom corners
    QPainterPath bandPath;
    bandPath.moveTo(band.left(), band.bottom());
    bandPath.lineTo(band.left(), band.top() + r);
    bandPath.arcTo(QRectF(band.left(), band.top(), r * 2.0, r * 2.0), 180.0, -90.0);
    bandPath.lineTo(band.right() - r, band.top());
    bandPath.arcTo(QRectF(band.right() - r * 2.0, band.top(), r * 2.0, r * 2.0), 90.0, -90.0);
    bandPath.lineTo(band.right(), band.bottom());
    bandPath.closeSubpath();

    // Rich crimson vertical gradient
    QLinearGradient headerGrad(band.topLeft(), band.bottomLeft());
    headerGrad.setColorAt(0.00, CalendarShellTheme::HeaderTopColor);
    headerGrad.setColorAt(0.55, CalendarShellTheme::HeaderMidColor);
    headerGrad.setColorAt(1.00, CalendarShellTheme::HeaderBottomColor);

    painter.fillPath(bandPath, headerGrad);

    // Subtle glossy top inner highlight along the upper curve
    painter.save();
    painter.setClipPath(bandPath);

    QRectF innerBand = band.adjusted(0.75, 0.75, -0.75, 2.0);
    QPainterPath topHighlightPath;
    topHighlightPath.moveTo(innerBand.left(), innerBand.top() + r);
    topHighlightPath.arcTo(QRectF(innerBand.left(), innerBand.top(), r * 2.0, r * 2.0), 180.0, -90.0);
    topHighlightPath.lineTo(innerBand.right() - r, innerBand.top());
    topHighlightPath.arcTo(QRectF(innerBand.right() - r * 2.0, innerBand.top(), r * 2.0, r * 2.0), 90.0, -90.0);

    painter.strokePath(topHighlightPath, QPen(CalendarShellTheme::HeaderTopHighlight, 1.3));

    // Crisp bottom seam separating red header from black body
    painter.setPen(QPen(CalendarShellTheme::HeaderBottomSeam, 1.2));
    painter.drawLine(QPointF(band.left(), band.bottom() - 0.5),
                     QPointF(band.right(), band.bottom() - 0.5));

    painter.restore();
}

void CalendarHeader::paintBindingRingAssembly(QPainter& painter, qreal centerX, qreal bandTopY) const {
    const qreal ringW = CalendarShellTheme::RingWidth;
    const qreal ringTop = bandTopY - CalendarShellTheme::RingProtrudeTop;
    const qreal grommetY = bandTopY + CalendarShellTheme::RingPenetrate;
    const qreal grommetR = CalendarShellTheme::GrommetRadius;

    // 1. Soft cast shadow behind the ring onto the red header
    {
        QRectF shadowRect(
            centerX - ringW * 0.5 - 2.0,
            bandTopY + 1.0,
            ringW + 5.0,
            CalendarShellTheme::RingPenetrate + 5.0
        );
        QPainterPath shadowPath;
        shadowPath.addRoundedRect(shadowRect, shadowRect.width() * 0.5, shadowRect.width() * 0.5);
        painter.fillPath(shadowPath, QColor(0, 0, 0, 55));
    }

    // 2. Dark punched grommet / hole base on the red header
    {
        const QPointF holeCenter(centerX, grommetY);

        // Subtle recessed bevel around the hole
        QLinearGradient rimGrad(
            QPointF(centerX, grommetY - grommetR - 1.5),
            QPointF(centerX, grommetY + grommetR + 1.5)
        );
        rimGrad.setColorAt(0.0, CalendarShellTheme::GrommetRimOuter);
        rimGrad.setColorAt(1.0, CalendarShellTheme::GrommetRimInner);

        painter.setPen(Qt::NoPen);
        painter.setBrush(rimGrad);
        painter.drawEllipse(holeCenter, grommetR + 1.5, grommetR + 1.5);

        // Deep dark hole interior
        QRadialGradient holeGrad(holeCenter + QPointF(0.0, 1.5), grommetR);
        holeGrad.setColorAt(0.0, QColor("#070203"));
        holeGrad.setColorAt(0.75, CalendarShellTheme::GrommetHoleColor);
        holeGrad.setColorAt(1.0, QColor("#290708"));
        painter.setBrush(holeGrad);
        painter.drawEllipse(holeCenter, grommetR, grommetR);
    }

    // 3. Vertical metallic silver/grey binding ring shaft
    const qreal ringBottom = grommetY + 2.5;
    const QRectF ringRect(
        centerX - ringW * 0.5,
        ringTop,
        ringW,
        ringBottom - ringTop
    );
    const qreal capsuleRadius = ringW * 0.5;

    QPainterPath ringPath;
    ringPath.addRoundedRect(ringRect, capsuleRadius, capsuleRadius);

    // Horizontal cylindrical chrome/silver sheen
    QLinearGradient metalGrad(ringRect.topLeft(), ringRect.topRight());
    metalGrad.setColorAt(0.00, CalendarShellTheme::RingMetalEdge);
    metalGrad.setColorAt(0.18, QColor("#BDC5CE"));
    metalGrad.setColorAt(0.36, CalendarShellTheme::RingMetalBright);
    metalGrad.setColorAt(0.56, CalendarShellTheme::RingMetalMid);
    metalGrad.setColorAt(0.82, QColor("#676E78"));
    metalGrad.setColorAt(1.00, CalendarShellTheme::RingMetalDark);

    painter.fillPath(ringPath, metalGrad);

    // Vertical lighting & depth shading (brighter crown, shaded entry into hole)
    QLinearGradient depthGrad(ringRect.topLeft(), ringRect.bottomLeft());
    depthGrad.setColorAt(0.00, QColor(255, 255, 255, 65));
    depthGrad.setColorAt(0.22, QColor(255, 255, 255, 10));
    depthGrad.setColorAt(0.72, QColor(0, 0, 0, 10));
    depthGrad.setColorAt(1.00, QColor(0, 0, 0, 125));
    painter.fillPath(ringPath, depthGrad);

    // Crisp specular highlight line along the left-center spine
    painter.save();
    painter.setClipPath(ringPath);
    const qreal specX = ringRect.left() + ringW * 0.34;
    QLinearGradient specGrad(QPointF(specX, ringRect.top()), QPointF(specX, ringRect.bottom()));
    specGrad.setColorAt(0.0, QColor(255, 255, 255, 200));
    specGrad.setColorAt(0.5, QColor(255, 255, 255, 130));
    specGrad.setColorAt(1.0, QColor(255, 255, 255, 20));
    painter.setPen(QPen(specGrad, 1.4, Qt::SolidLine, Qt::RoundCap));
    painter.drawLine(
        QPointF(specX, ringRect.top() + 3.5),
        QPointF(specX, ringRect.bottom() - 4.0)
    );
    painter.restore();

    // Subtle dark outer contour so ring stays crisp against any background
    painter.strokePath(ringPath, QPen(CalendarShellTheme::RingOutline, 0.9));
}

void CalendarHeader::paintEvent(QPaintEvent* /*event*/) {
    QPainter painter(this);
    painter.setRenderHint(QPainter::Antialiasing, true);

    const QRectF band = headerBandRect();

    // Paint red gradient header first
    paintRedHeaderBand(painter, band);

    // Paint the 4 evenly spaced metallic rings & grommets on top
    const int count = CalendarShellTheme::RingCount;
    const qreal leftX = CalendarShellTheme::RingHorizontalInset;
    const qreal rightX = band.width() - CalendarShellTheme::RingHorizontalInset;
    const qreal step = (count > 1) ? (rightX - leftX) / static_cast<qreal>(count - 1) : 0.0;

    for (int i = 0; i < count; ++i) {
        const qreal cx = (count > 1) ? (leftX + i * step) : band.center().x();
        paintBindingRingAssembly(painter, cx, band.top());
    }
}
