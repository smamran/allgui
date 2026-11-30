cmake_minimum_required(VERSION 3.21)

project(qtgui VERSION 1.0.0 LANGUAGES CXX)

set(CMAKE_CXX_STANDARD 17)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_CXX_EXTENSIONS OFF)

set(CMAKE_AUTOMOC ON)
set(CMAKE_AUTORCC ON)
set(CMAKE_AUTOUIC ON)

find_package(Qt6 REQUIRED COMPONENTS Widgets)

qt_standard_project_setup()

set(PROJECT_SOURCES
    src/main.cpp
    src/ui/CalendarGridWidget.h
    src/ui/CalendarGridWidget.cpp
    src/ui/CalendarShellTheme.h
    src/ui/CalendarShellWindow.h
    src/ui/CalendarShellWindow.cpp
    src/ui/CalendarHeader.h
    src/ui/CalendarHeader.cpp
    src/ui/CloseButton.h
    src/ui/CloseButton.cpp
    src/ui/PillActionButton.h
    src/ui/PillActionButton.cpp
    resources/resources.qrc
)

if (WIN32)
    list(APPEND PROJECT_SOURCES resources/qtgui.rc)
endif()

qt_add_executable(qtgui
    WIN32
    ${PROJECT_SOURCES}
)

target_include_directories(qtgui
    PRIVATE
        ${CMAKE_CURRENT_SOURCE_DIR}/src
)

target_link_libraries(qtgui
    PRIVATE
        Qt6::Widgets
)

if (WIN32)
    target_compile_definitions(qtgui PRIVATE WIN32_LEAN_AND_MEAN NOMINMAX)

    if (TARGET Qt6::qmake)
        get_target_property(_qt_qmake_exe Qt6::qmake IMPORTED_LOCATION)
        get_filename_component(_qt_bin_dir "${_qt_qmake_exe}" DIRECTORY)
    endif()
    find_program(WINDEPLOYQT_EXECUTABLE windeployqt HINTS "${_qt_bin_dir}" "$ENV{QTDIR}/bin")
    if (WINDEPLOYQT_EXECUTABLE)
        add_custom_command(TARGET qtgui POST_BUILD
            COMMAND "${WINDEPLOYQT_EXECUTABLE}"
                --no-translations
                --no-system-d3d-compiler
                --no-opengl-sw
                "$<TARGET_FILE:qtgui>"
            COMMENT "Deploying Qt runtime dependencies..."
        )
    endif()
endif()

include(CTest)
if (BUILD_TESTING)
    add_executable(ShellVerification
        tests/ShellVerification.cpp
        src/ui/CalendarGridWidget.h
        src/ui/CalendarGridWidget.cpp
        src/ui/CalendarShellTheme.h
        src/ui/CalendarShellWindow.h
        src/ui/CalendarShellWindow.cpp
        src/ui/CalendarHeader.h
        src/ui/CalendarHeader.cpp
        src/ui/CloseButton.h
        src/ui/CloseButton.cpp
        src/ui/PillActionButton.h
        src/ui/PillActionButton.cpp
        resources/resources.qrc
    )
    target_include_directories(ShellVerification PRIVATE ${CMAKE_CURRENT_SOURCE_DIR}/src)
    target_link_libraries(ShellVerification PRIVATE Qt6::Widgets)
    add_test(NAME ShellVerification COMMAND ShellVerification)
    if (WIN32)
        get_filename_component(_qt_root_dir "${_qt_bin_dir}" DIRECTORY)
        set_tests_properties(ShellVerification PROPERTIES
            ENVIRONMENT "QT_PLUGIN_PATH=${_qt_root_dir}/plugins;PATH=${_qt_bin_dir};$ENV{PATH}"
        )
    endif()
endif()
