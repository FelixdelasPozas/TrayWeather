/*
 bvTrayWeather: Windows 11 look. GPL-3.0-or-later, same as TrayWeather.
 */
#include <Win11Style.h>

#include <QApplication>
#include <QEvent>
#include <QFile>
#include <QFont>
#include <QPalette>
#include <QSettings>
#include <QStyleFactory>
#include <QWidget>

#ifdef Q_OS_WIN
#include <windows.h>
#include <dwmapi.h>
#endif

namespace
{
  bool s_light = true;

  QColor accent()
  {
    QSettings dwm("HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\DWM", QSettings::NativeFormat);
    const auto value = dwm.value("AccentColor");
    if(!value.isValid()) return QColor("#0067C0");
    const auto abgr = value.toUInt();
    return QColor(abgr & 0xFF, (abgr >> 8) & 0xFF, (abgr >> 16) & 0xFF);
  }

  /** Rounded corners and matching title bar. Ignored by older Windows. */
  void decorate(QWidget *widget)
  {
#ifdef Q_OS_WIN
    const auto hwnd = reinterpret_cast<HWND>(widget->winId());
    const BOOL dark = !s_light;
    const int corners = 2; // DWMWCP_ROUND
    const COLORREF caption = s_light ? RGB(243,243,243) : RGB(32,32,32);
    DwmSetWindowAttribute(hwnd, 20, &dark, sizeof(dark));
    DwmSetWindowAttribute(hwnd, 33, &corners, sizeof(corners));
    DwmSetWindowAttribute(hwnd, 35, &caption, sizeof(caption));
#else
    Q_UNUSED(widget);
#endif
  }

  class Decorator : public QObject
  {
    public:
      using QObject::QObject;
      bool eventFilter(QObject *object, QEvent *event) override
      {
        auto widget = qobject_cast<QWidget *>(object);
        if(event->type() == QEvent::Show && widget && widget->isWindow() && widget->windowType() != Qt::Popup && widget->windowType() != Qt::ToolTip)
          decorate(widget);
        return false;
      }
  };
}

QColor Win11Style::surface(bool light)
{
  return QColor(light ? "#FBFBFB" : "#2B2B2B");
}

void Win11Style::apply(bool light)
{
  s_light = light;
  static Decorator *decorator = nullptr;
  if(!decorator)
  {
    decorator = new Decorator(qApp);
    qApp->installEventFilter(decorator);
  }

  const QColor window(light ? "#F3F3F3" : "#202020");
  const QColor card = surface(light);
  const QColor text(light ? "#1B1B1B" : "#FFFFFF");
  const QColor highlight = accent();
  const QColor onAccent(highlight.lightness() > 150 ? "#000000" : "#FFFFFF");

  QPalette palette;
  palette.setColor(QPalette::Window, window);
  palette.setColor(QPalette::Base, card);
  palette.setColor(QPalette::AlternateBase, window);
  palette.setColor(QPalette::Button, card);
  palette.setColor(QPalette::WindowText, text);
  palette.setColor(QPalette::Text, text);
  palette.setColor(QPalette::ButtonText, text);
  palette.setColor(QPalette::ToolTipBase, card);
  palette.setColor(QPalette::ToolTipText, text);
  palette.setColor(QPalette::Highlight, highlight);
  palette.setColor(QPalette::HighlightedText, onAccent);
  palette.setColor(QPalette::Link, highlight);
  palette.setColor(QPalette::Disabled, QPalette::Text, QColor("#8A8A8A"));
  palette.setColor(QPalette::Disabled, QPalette::WindowText, QColor("#8A8A8A"));
  palette.setColor(QPalette::Disabled, QPalette::ButtonText, QColor("#8A8A8A"));

  qApp->setStyle(QStyleFactory::create("Fusion"));
  qApp->setPalette(palette);

  QFont font("Segoe UI Variable Text");
  font.setPointSize(9);
  qApp->setFont(font);

  QFile file(":/win11/win11.qss");
  file.open(QFile::ReadOnly | QFile::Text);
  auto sheet = QString::fromUtf8(file.readAll());
  sheet.replace("@window", window.name()).replace("@card", card.name()).replace("@text", text.name())
       .replace("@border", light ? "#E5E5E5" : "#3A3A3A").replace("@hover", light ? "#F0F0F0" : "#353535")
       .replace("@accent", highlight.name()).replace("@onaccent", onAccent.name());
  qApp->setStyleSheet(sheet);

  for(auto widget: qApp->topLevelWidgets()) if(widget->isVisible()) decorate(widget);
}
