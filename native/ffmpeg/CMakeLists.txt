cmake_minimum_required(VERSION 3.25)
project(AlvorKitFfmpeg LANGUAGES C)

set(CMAKE_C_STANDARD 11)
set(CMAKE_C_STANDARD_REQUIRED ON)
set(CMAKE_POSITION_INDEPENDENT_CODE ON)
set(CMAKE_C_VISIBILITY_PRESET hidden)

file(STRINGS "${CMAKE_CURRENT_SOURCE_DIR}/version/TAG" FFMPEG_TAG LIMIT_COUNT 1)
string(STRIP "${FFMPEG_TAG}" FFMPEG_TAG)
set(FFMPEG_SHA256 "d1406dea139dba8b99409d78222272fe25fe30cc5dad7e11c70874f45e4ed17f")

get_filename_component(WORK_PARENT "${CMAKE_CURRENT_BINARY_DIR}" DIRECTORY)
set(FFMPEG_ARCHIVE "${WORK_PARENT}/ffmpeg-${FFMPEG_TAG}.tar.xz")
set(FFMPEG_SRC_DIR "${WORK_PARENT}/ffmpeg-${FFMPEG_TAG}")
set(FFMPEG_BUILD_DIR "${CMAKE_CURRENT_BINARY_DIR}/ffmpeg-obj")
set(FFMPEG_INSTALL_DIR "${CMAKE_CURRENT_BINARY_DIR}/ffmpeg-install")

if(NOT EXISTS "${FFMPEG_ARCHIVE}")
    message(STATUS "Downloading FFmpeg ${FFMPEG_TAG}...")
    file(DOWNLOAD "https://ffmpeg.org/releases/ffmpeg-${FFMPEG_TAG}.tar.xz" "${FFMPEG_ARCHIVE}"
        EXPECTED_HASH SHA256=${FFMPEG_SHA256}
        SHOW_PROGRESS
        STATUS DOWNLOAD_STATUS)
    list(GET DOWNLOAD_STATUS 0 DOWNLOAD_CODE)
    if(NOT DOWNLOAD_CODE EQUAL 0)
        message(FATAL_ERROR "Failed to download FFmpeg ${FFMPEG_TAG}: ${DOWNLOAD_STATUS}")
    endif()
endif()

if(NOT EXISTS "${FFMPEG_SRC_DIR}/configure")
    message(STATUS "Extracting FFmpeg ${FFMPEG_TAG}...")
    file(ARCHIVE_EXTRACT INPUT "${FFMPEG_ARCHIVE}" DESTINATION "${WORK_PARENT}")
endif()

set(ALVORKIT_FFMPEG_ARCH "x64" CACHE STRING "Target architecture: x64, x86, arm64, arm")

if(WIN32)
    set(FFMPEG_OS "windows")
    set(MSYS2_BIN_HINTS "")
    if(DEFINED ENV{MSYS2_ROOT} AND NOT "$ENV{MSYS2_ROOT}" STREQUAL "")
        list(APPEND MSYS2_BIN_HINTS "$ENV{MSYS2_ROOT}/usr/bin")
    endif()
    # portable-path-allow: default MSYS2 installation root on Windows
    list(APPEND MSYS2_BIN_HINTS "C:/msys64/usr/bin")
    find_program(BASH_EXE NAMES bash PATHS ${MSYS2_BIN_HINTS} NO_DEFAULT_PATH REQUIRED)
    set(ENV{MSYS2_PATH_TYPE} "inherit")
elseif(APPLE)
    set(FFMPEG_OS "macos")
    set(BASH_EXE "/bin/bash")
else()
    set(FFMPEG_OS "linux")
    set(BASH_EXE "/bin/bash")
endif()

message(STATUS "Building stripped LGPL FFmpeg ${FFMPEG_TAG} (${FFMPEG_OS}/${ALVORKIT_FFMPEG_ARCH})...")
execute_process(
    COMMAND "${BASH_EXE}" "${CMAKE_CURRENT_SOURCE_DIR}/build-ffmpeg.sh"
        "${FFMPEG_OS}" "${ALVORKIT_FFMPEG_ARCH}"
        "${FFMPEG_SRC_DIR}" "${FFMPEG_BUILD_DIR}" "${FFMPEG_INSTALL_DIR}"
    RESULT_VARIABLE FFMPEG_BUILD_RESULT)
if(NOT FFMPEG_BUILD_RESULT EQUAL 0)
    message(FATAL_ERROR "FFmpeg build failed with exit code ${FFMPEG_BUILD_RESULT}")
endif()

add_library(alvor_ffmpeg SHARED
    src/alvor_ffmpeg_common.c
    src/alvor_ffmpeg_encode.c
    src/alvor_ffmpeg_encode_audio.c
    src/alvor_ffmpeg_decode.c
    src/alvor_ffmpeg_decode_audio.c)

target_include_directories(alvor_ffmpeg PRIVATE
    "${CMAKE_CURRENT_SOURCE_DIR}/src"
    "${FFMPEG_INSTALL_DIR}/include")

if(WIN32)
    set(FFMPEG_LIB_DIR "${FFMPEG_INSTALL_DIR}/bin")
    set(FFMPEG_DLL_DIR "${FFMPEG_INSTALL_DIR}/bin")
    target_link_libraries(alvor_ffmpeg PRIVATE
        "${FFMPEG_LIB_DIR}/avformat.lib"
        "${FFMPEG_LIB_DIR}/avcodec.lib"
        "${FFMPEG_LIB_DIR}/avutil.lib"
        "${FFMPEG_LIB_DIR}/swscale.lib"
        "${FFMPEG_LIB_DIR}/swresample.lib")
    set(FFMPEG_RUNTIME_FILES
        "${FFMPEG_DLL_DIR}/avutil-59.dll"
        "${FFMPEG_DLL_DIR}/avcodec-61.dll"
        "${FFMPEG_DLL_DIR}/avformat-61.dll"
        "${FFMPEG_DLL_DIR}/swscale-8.dll"
        "${FFMPEG_DLL_DIR}/swresample-5.dll")
elseif(APPLE)
    set(FFMPEG_LIB_DIR "${FFMPEG_INSTALL_DIR}/lib")
    target_link_libraries(alvor_ffmpeg PRIVATE
        "${FFMPEG_LIB_DIR}/libavformat.61.dylib"
        "${FFMPEG_LIB_DIR}/libavcodec.61.dylib"
        "${FFMPEG_LIB_DIR}/libavutil.59.dylib"
        "${FFMPEG_LIB_DIR}/libswscale.8.dylib"
        "${FFMPEG_LIB_DIR}/libswresample.5.dylib")
    set_target_properties(alvor_ffmpeg PROPERTIES
        BUILD_RPATH "@loader_path"
        INSTALL_RPATH "@loader_path")
    set(FFMPEG_RUNTIME_FILES
        "${FFMPEG_LIB_DIR}/libavutil.59.dylib"
        "${FFMPEG_LIB_DIR}/libavcodec.61.dylib"
        "${FFMPEG_LIB_DIR}/libavformat.61.dylib"
        "${FFMPEG_LIB_DIR}/libswscale.8.dylib"
        "${FFMPEG_LIB_DIR}/libswresample.5.dylib")
else()
    set(FFMPEG_LIB_DIR "${FFMPEG_INSTALL_DIR}/lib")
    target_link_libraries(alvor_ffmpeg PRIVATE
        "${FFMPEG_LIB_DIR}/libavformat.so.61"
        "${FFMPEG_LIB_DIR}/libavcodec.so.61"
        "${FFMPEG_LIB_DIR}/libavutil.so.59"
        "${FFMPEG_LIB_DIR}/libswscale.so.8"
        "${FFMPEG_LIB_DIR}/libswresample.so.5")
    set_target_properties(alvor_ffmpeg PROPERTIES
        BUILD_RPATH "$ORIGIN"
        INSTALL_RPATH "$ORIGIN")
    set(FFMPEG_RUNTIME_FILES
        "${FFMPEG_LIB_DIR}/libavutil.so.59"
        "${FFMPEG_LIB_DIR}/libavcodec.so.61"
        "${FFMPEG_LIB_DIR}/libavformat.so.61"
        "${FFMPEG_LIB_DIR}/libswscale.so.8"
        "${FFMPEG_LIB_DIR}/libswresample.so.5")
endif()

set(STAGED_DIR "${CMAKE_CURRENT_BINARY_DIR}/staged")
file(MAKE_DIRECTORY "${STAGED_DIR}")
set_target_properties(alvor_ffmpeg PROPERTIES
    RUNTIME_OUTPUT_DIRECTORY "${STAGED_DIR}"
    LIBRARY_OUTPUT_DIRECTORY "${STAGED_DIR}")

foreach(RT_FILE IN LISTS FFMPEG_RUNTIME_FILES)
    get_filename_component(RT_NAME "${RT_FILE}" NAME)
    add_custom_command(TARGET alvor_ffmpeg POST_BUILD
        COMMAND "${CMAKE_COMMAND}" -E copy_if_different "${RT_FILE}" "${STAGED_DIR}/${RT_NAME}")
endforeach()

if(APPLE)
    foreach(RT_FILE IN LISTS FFMPEG_RUNTIME_FILES)
        get_filename_component(RT_NAME "${RT_FILE}" NAME)
        add_custom_command(TARGET alvor_ffmpeg POST_BUILD
            COMMAND install_name_tool -change "${RT_FILE}" "@loader_path/${RT_NAME}" "$<TARGET_FILE:alvor_ffmpeg>")
    endforeach()
    foreach(STAGE_SRC IN LISTS FFMPEG_RUNTIME_FILES)
        get_filename_component(STAGE_NAME "${STAGE_SRC}" NAME)
        set(STAGED_DYLIB "${STAGED_DIR}/${STAGE_NAME}")
        add_custom_command(TARGET alvor_ffmpeg POST_BUILD
            COMMAND chmod u+w "${STAGED_DYLIB}"
            COMMAND install_name_tool -id "@rpath/${STAGE_NAME}" "${STAGED_DYLIB}")
        foreach(DEP_FILE IN LISTS FFMPEG_RUNTIME_FILES)
            get_filename_component(DEP_NAME "${DEP_FILE}" NAME)
            add_custom_command(TARGET alvor_ffmpeg POST_BUILD
                COMMAND install_name_tool -change "${DEP_FILE}" "@loader_path/${DEP_NAME}" "${STAGED_DYLIB}")
        endforeach()
    endforeach()
endif()

if(EXISTS "${FFMPEG_SRC_DIR}/COPYING.LGPLv2.1")
    file(READ "${FFMPEG_SRC_DIR}/COPYING.LGPLv2.1" FFMPEG_LGPL)
    file(WRITE "${CMAKE_CURRENT_BINARY_DIR}/THIRD-PARTY-NOTICES.txt"
        "FFmpeg ${FFMPEG_TAG} (LGPL-2.1-or-later, dynamically linked without GPL/nonfree components)\n\n${FFMPEG_LGPL}")
endif()
