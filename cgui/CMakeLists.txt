cmake_minimum_required(VERSION 3.20)
project(cgui LANGUAGES C)

set(CMAKE_C_STANDARD 17)
set(CMAKE_C_STANDARD_REQUIRED ON)
set(CMAKE_C_EXTENSIONS OFF)

add_executable(cgui WIN32
    src/main.c
    src/window.c
    src/render.c
    src/calendar.c
    cgui.rc
)

target_include_directories(cgui PRIVATE
    "${CMAKE_CURRENT_SOURCE_DIR}/src"
)

target_compile_definitions(cgui PRIVATE
    UNICODE
    _UNICODE
    WIN32_LEAN_AND_MEAN
    NOMINMAX
)

if(MSVC)
    target_compile_options(cgui PRIVATE /W4 /utf-8)
else()
    target_compile_options(cgui PRIVATE -Wall -Wextra -Wpedantic)
endif()

target_link_libraries(cgui PRIVATE
    user32
    gdi32
    gdiplus
    ole32
    winmm
)

if(MSVC)
    target_link_options(cgui PRIVATE /SUBSYSTEM:WINDOWS)
else()
    target_link_options(cgui PRIVATE -mwindows)
endif()
