cmake_minimum_required(VERSION 3.20)
project(appccute LANGUAGES C)

set(CMAKE_C_STANDARD 17)
set(CMAKE_C_STANDARD_REQUIRED ON)
set(CMAKE_C_EXTENSIONS OFF)

add_executable(appccute WIN32
    src/main.c
    src/window.c
    src/render.c
    appccute.rc
)

target_include_directories(appccute PRIVATE
    "${CMAKE_CURRENT_SOURCE_DIR}/src"
)

target_compile_definitions(appccute PRIVATE
    UNICODE
    _UNICODE
    WIN32_LEAN_AND_MEAN
    NOMINMAX
)

if(MSVC)
    target_compile_options(appccute PRIVATE /W4 /utf-8)
else()
    target_compile_options(appccute PRIVATE -Wall -Wextra -Wpedantic)
endif()

target_link_libraries(appccute PRIVATE
    user32
    gdi32
    gdiplus
)

if(MSVC)
    target_link_options(appccute PRIVATE /SUBSYSTEM:WINDOWS)
else()
    target_link_options(appccute PRIVATE -mwindows)
endif()
