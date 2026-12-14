/*
 bvTrayWeather: Windows 11 look. GPL-3.0-or-later, same as TrayWeather.
 */
#ifndef WIN11_STYLE_H_
#define WIN11_STYLE_H_

#include <QColor>

namespace Win11Style
{
  /** Applies palette, style sheet, font and title bar colors to the whole application. */
  void apply(bool light);

  /** Background color of cards and charts. */
  QColor surface(bool light);
}
#endif
