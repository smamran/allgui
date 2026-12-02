cmake_minimum_required(VERSION 3.20)
project(cppgui LANGUAGES CXX)

set(CMAKE_CXX_STANDARD 17)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_CXX_EXTENSIONS OFF)

add_executable(cppgui WIN32
    src/main.cpp
    src/LayeredSurface.cpp
    src/PopupWindow.cpp
    src/CalendarWindow.cpp
    res/cppgui.rc
)

set_target_properties(cppgui PROPERTIES
    OUTPUT_NAME "cppgui"
)

target_include_directories(cppgui PRIVATE
    ${CMAKE_CURRENT_SOURCE_DIR}/src
    ${CMAKE_CURRENT_SOURCE_DIR}/res
)

target_compile_definitions(cppgui PRIVATE
    UNICODE
    _UNICODE
    NOMINMAX
    WIN32_LEAN_AND_MEAN
)

if(MSVC)
    target_compile_options(cppgui PRIVATE /W4 /permissive-)
else()
    target_compile_options(cppgui PRIVATE -Wall -Wextra -Wpedantic)
    if(MINGW)
        target_link_options(cppgui PRIVATE -municode)
    endif()
endif()

target_link_libraries(cppgui PRIVATE
    user32
    gdi32
    gdiplus
    ole32
    winmm
)
