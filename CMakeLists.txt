cmake_minimum_required (VERSION 3.19)

project(TrayWeather)

# Version Number
set (TRAYWEATHER_VERSION_MAJOR 1)
set (TRAYWEATHER_VERSION_MINOR 37)
set (TRAYWEATHER_VERSION_PATCH 2)

set (UPDATER_VERSION_MAJOR 1)
set (UPDATER_VERSION_MINOR 0)
set (UPDATER_VERSION_PATCH 0)

set(CMAKE_CXX_STANDARD 17)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_CXX_EXTENSIONS OFF)

# Current year, used in configured files. 
string(TIMESTAMP CURRENT_YEAR "%Y")

# Find includes in corresponding build directories
set(CMAKE_INCLUDE_CURRENT_DIR ON)

# Instruct CMake to run moc automatically when needed.
set(CMAKE_AUTOMOC ON)

# Find the Qt5 library
find_package(Qt6 6.4 REQUIRED COMPONENTS Widgets Network Charts LinguistTools)

set(CMAKE_CXX_FLAGS "${CMAKE_CXX_FLAGS} -Wall -Wno-deprecated ")
#set(CMAKE_CXX_FLAGS "${CMAKE_CXX_FLAGS} -Wall -Wno-deprecated -mconsole -m64")

if (CMAKE_BUILD_TYPE MATCHES Debug)
  set(CORE_EXTERNAL_LIBS ${CORE_EXTERNAL_LIBS} ${QT_QTTEST_LIBRARY})
endif (CMAKE_BUILD_TYPE MATCHES Debug)

if(DEFINED MINGW)
  configure_file("${PROJECT_SOURCE_DIR}/resources.rc.in" "${PROJECT_BINARY_DIR}/resources.rc")
  configure_file("${PROJECT_SOURCE_DIR}/installer/script.iss.in" "${PROJECT_BINARY_DIR}/script.iss")
  set(CORE_SOURCES ${CORE_SOURCES} ${CMAKE_CURRENT_BINARY_DIR}/resources.rc)
  set(CMAKE_RC_COMPILE_OBJECT "<CMAKE_RC_COMPILER> -O coff -o <OBJECT> -i <SOURCE>")
  enable_language(RC)
endif(DEFINED MINGW)

include_directories(
  ${CMAKE_SOURCE_DIR}
  ${PROJECT_BINARY_DIR}
  ${CMAKE_CURRENT_SOURCE_DIR}
  ${CMAKE_BINARY_DIR}          # Generated .h files
  ${CMAKE_CURRENT_BINARY_DIR}  # For wrap/ui files
  )

set(TRANSLATIONS_TS_FILES
  languages/es_ES.ts
  languages/ru_RU.ts
  languages/de_DE.ts
  languages/fr_FR.ts
  languages/zh_CN.ts
  languages/pt_BR.ts
  languages/uk_UA.ts
  languages/sl_SI.ts
  languages/ko_KR.ts  
  languages/pl_PL.ts
  languages/tr_TR.ts
  languages/it_IT.ts
  languages/hu_HU.ts  
)

qt6_add_translation(TRANSLATIONS_QM_FILES ${TRANSLATIONS_TS_FILES})
add_custom_target(translations DEPENDS ${TRANSLATIONS_QM_FILES})
# Qt's own translations come from the installed Qt; missing ones are left out.
get_target_property(QMAKE_EXE Qt6::qmake IMPORTED_LOCATION)
execute_process(COMMAND ${QMAKE_EXE} -query QT_INSTALL_TRANSLATIONS OUTPUT_VARIABLE QT_TR_DIR OUTPUT_STRIP_TRAILING_WHITESPACE)
file(STRINGS languages/translations.qrc QRC_LINES)
set(QRC_OUT "")
foreach(LINE IN LISTS QRC_LINES)
  if(LINE MATCHES "(qt_[A-Za-z_]+\\.qm)")
    set(QM ${CMAKE_MATCH_1})
    if(NOT EXISTS "${QT_TR_DIR}/${QM}")
      continue()
    endif()
    file(COPY "${QT_TR_DIR}/${QM}" DESTINATION ${CMAKE_BINARY_DIR}/translations)
  endif()
  string(APPEND QRC_OUT "${LINE}\n")
endforeach()
file(WRITE ${CMAKE_BINARY_DIR}/translations.qrc "${QRC_OUT}")

# Add Qt Resource files
qt6_add_resources(RESOURCES
  rsc/resources.qrc
  rsc/darktheme/style.qrc
  ${CMAKE_BINARY_DIR}/translations.qrc
)

qt6_wrap_ui(CORE_UI
  # .ui for Qt
  dialogs/ConfigurationDialog.ui
  dialogs/AboutDialog.ui
  dialogs/WeatherDialog.ui
  dialogs/LocationFinderDialog.ui
  widgets/WeatherWidget.ui
  widgets/PollutionWidget.ui
  widgets/UVWidget.ui
  widgets/AlertsWidget.ui
  widgets/ErrorWidget.ui
  widgets/CurrentWeatherWidget.ui
)
	
set (CORE_SOURCES
  ${CORE_SOURCES}
  ${RESOURCES}
  ${CORE_UI}
  ${TRANSLATIONS_QM_FILES}
  Main.cpp
  Win11Style.cpp
  Utils.cpp
  TrayWeather.cpp  
  dialogs/AboutDialog.cpp
  dialogs/ConfigurationDialog.cpp
  dialogs/LocationFinderDialog.cpp
  dialogs/WeatherDialog.cpp
  widgets/WeatherWidget.cpp
  widgets/PollutionWidget.cpp
  widgets/UVWidget.cpp
  widgets/AlertsWidget.cpp
  widgets/CurrentWeatherWidget.cpp
  Provider.cpp
  Providers/OWM25.cpp
  Providers/OWM30.cpp
  Providers/OpenMeteo.cpp
  Providers/WeatherAPI.cpp
)

set(CORE_EXTERNAL_LIBS
  Qt6::Charts
  Qt6::Widgets
  Qt6::Network
)
if(WIN32)
  list(APPEND CORE_EXTERNAL_LIBS advapi32 dwmapi)
endif()

add_executable(TrayWeather WIN32 ${CORE_SOURCES})
set_target_properties(TrayWeather PROPERTIES OUTPUT_NAME bvTrayWeather)
target_link_libraries(TrayWeather ${CORE_EXTERNAL_LIBS})
