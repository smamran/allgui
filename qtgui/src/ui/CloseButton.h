#pragma once

#include <QAbstractButton>

/**
 * @brief Subtle vector "X" close button intended for the top-right corner
 *        of the red calendar header.
 */
class CloseButton : public QAbstractButton {
    Q_OBJECT

public:
    explicit CloseButton(QWidget* parent = nullptr);

    QSize sizeHint() const override;

protected:
    void paintEvent(QPaintEvent* event) override;
    void enterEvent(QEnterEvent* event) override;
    void leaveEvent(QEvent* event) override;

private:
    bool m_hovered = false;
};
