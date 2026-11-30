cmake_minimum_required(VERSION 3.20)
project(CuteCalendarPopup LANGUAGES CXX)

set(CMAKE_CXX_STANDARD 17)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_CXX_EXTENSIONS OFF)

add_executable(CuteCalendarPopup WIN32
    src/main.cpp
    src/LayeredSurface.cpp
    src/PopupWindow.cpp
    res/app.rc
)

target_include_directories(CuteCalendarPopup PRIVATE
    ${CMAKE_CURRENT_SOURCE_DIR}/src
    ${CMAKE_CURRENT_SOURCE_DIR}/res
)

target_compile_definitions(CuteCalendarPopup PRIVATE
    UNICODE
    _UNICODE
    NOMINMAX
    WIN32_LEAN_AND_MEAN
)

if(MSVC)
    target_compile_options(CuteCalendarPopup PRIVATE /W4 /permissive-)
else()
    target_compile_options(CuteCalendarPopup PRIVATE -Wall -Wextra -Wpedantic)
    if(MINGW)
        target_link_options(CuteCalendarPopup PRIVATE -municode)
    endif()
endif()

target_link_libraries(CuteCalendarPopup PRIVATE
    user32
    gdi32
    gdiplus
)
