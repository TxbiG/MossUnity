cmake_minimum_required(VERSION 3.20)
project(MossUnityNative VERSION 0.2.1 LANGUAGES CXX)

set(CMAKE_CXX_STANDARD 17)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_CXX_EXTENSIONS OFF)

set(MOSS_ROOT "" CACHE PATH "Path to the Moss Framework repository root")
option(MOSSUNITY_BUILD_TESTS "Build MossUnity native bridge tests" ON)
set(MOSSUNITY_UNITY_PLUGIN_DIR "" CACHE PATH "Optional Unity Plugins platform directory to copy the built native library into")

if(NOT MOSS_ROOT)
    message(FATAL_ERROR "MOSS_ROOT is required. Set it to the root of your Moss C++17 repository (the folder containing include/Moss).")
endif()
if(NOT EXISTS "${MOSS_ROOT}/include/Moss/Resources/Timer.h" OR NOT EXISTS "${MOSS_ROOT}/include/Moss/Resources/Json.h")
    message(FATAL_ERROR "MOSS_ROOT does not contain the required Moss Timer.h and Json.h public headers.")
endif()

add_library(MossUnityNative SHARED
    src/MossUnityNative.cpp
    include/MossUnityNative.h
)
add_library(MossUnity::Native ALIAS MossUnityNative)
target_compile_definitions(MossUnityNative PRIVATE MOSSUNITY_NATIVE_BUILD=1)
target_include_directories(MossUnityNative
    PUBLIC "${CMAKE_CURRENT_SOURCE_DIR}/include"
)
target_include_directories(MossUnityNative SYSTEM PRIVATE "${MOSS_ROOT}/include")
set_target_properties(MossUnityNative PROPERTIES
    CXX_VISIBILITY_PRESET hidden
    VISIBILITY_INLINES_HIDDEN YES
    OUTPUT_NAME "MossUnityNative"
)
if(MSVC)
    target_compile_options(MossUnityNative PRIVATE /W4 /permissive-)
else()
    target_compile_options(MossUnityNative PRIVATE -Wall -Wextra -Wpedantic)
endif()

if(MOSSUNITY_UNITY_PLUGIN_DIR)
    add_custom_command(TARGET MossUnityNative POST_BUILD
        COMMAND ${CMAKE_COMMAND} -E make_directory "${MOSSUNITY_UNITY_PLUGIN_DIR}"
        COMMAND ${CMAKE_COMMAND} -E copy "$<TARGET_FILE:MossUnityNative>" "${MOSSUNITY_UNITY_PLUGIN_DIR}/$<TARGET_FILE_NAME:MossUnityNative>"
        VERBATIM
    )
endif()

if(MOSSUNITY_BUILD_TESTS)
    enable_testing()
    add_executable(MossUnityNativeTests tests/native_tests.cpp)
    target_link_libraries(MossUnityNativeTests PRIVATE MossUnityNative)
    add_test(NAME MossUnityNativeTests COMMAND MossUnityNativeTests)
endif()

install(TARGETS MossUnityNative
    RUNTIME DESTINATION .
    LIBRARY DESTINATION .
    ARCHIVE DESTINATION .
)
install(FILES include/MossUnityNative.h DESTINATION include)
