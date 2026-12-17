/* bvTrayWeather: opens the provider maps page in the default browser. GPL-3.0-or-later. */
#ifndef MAPS_H_
#define MAPS_H_

#include <Provider.h>
#include <QDesktopServices>
#include <QDir>
#include <QFile>
#include <QUrl>

inline void openMapsInBrowser(WeatherProvider &provider)
{
  QFile file(QDir::temp().absoluteFilePath("bvTrayWeather-maps.html"));
  if(!file.open(QFile::WriteOnly | QFile::Truncate)) return;
  file.write(provider.mapsPage().toUtf8());
  file.close();
  QDesktopServices::openUrl(QUrl::fromLocalFile(file.fileName()));
}
#endif
