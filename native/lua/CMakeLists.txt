cmake_minimum_required(VERSION 3.25)
project(AlvorKitLua LANGUAGES C)

include(FetchContent)
set(CMAKE_C_STANDARD 11)
set(CMAKE_C_STANDARD_REQUIRED ON)
set(CMAKE_POSITION_INDEPENDENT_CODE ON)

file(STRINGS "${CMAKE_CURRENT_SOURCE_DIR}/version/TAG" LUA_TAG LIMIT_COUNT 1)
string(STRIP "${LUA_TAG}" LUA_TAG)
set(LUA_SHA256 "2335b6c582a52654f94612bf10d2f4672805d05329aa6568b1d8cd9e5c6fb8e6")

FetchContent_Declare(lua_source
    URL "https://www.lua.org/ftp/lua-${LUA_TAG}.tar.gz"
    URL_HASH SHA256=${LUA_SHA256}
    SOURCE_SUBDIR alvorkit-no-subproject)
FetchContent_MakeAvailable(lua_source)

file(GLOB LUA_SOURCES CONFIGURE_DEPENDS "${lua_source_SOURCE_DIR}/src/*.c")
list(FILTER LUA_SOURCES EXCLUDE REGEX "/(lua|luac|onelua)\\.c$")

add_library(lua SHARED ${LUA_SOURCES} src/alvor_lua.c)
target_include_directories(lua PRIVATE
    "${lua_source_SOURCE_DIR}/src"
    "${CMAKE_CURRENT_SOURCE_DIR}/include"
    "${CMAKE_CURRENT_SOURCE_DIR}/src")
target_compile_definitions(lua PRIVATE
    ALVOR_LUA_BUILD
    LUA_USER_H="alvor_lua_user.h")

if(WIN32)
    target_compile_definitions(lua PRIVATE
        LUA_BUILD_AS_DLL
        _CRT_SECURE_NO_WARNINGS)
elseif(UNIX)
    target_compile_definitions(lua PRIVATE
        LUA_USE_POSIX
        LUA_USE_DLOPEN)
    target_link_libraries(lua PRIVATE m ${CMAKE_DL_LIBS})
endif()

if(APPLE)
    set_target_properties(lua PROPERTIES
        MACOSX_RPATH ON
        INSTALL_NAME_DIR "@rpath"
        BUILD_WITH_INSTALL_RPATH ON)
endif()
