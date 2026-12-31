cmake_minimum_required(VERSION 3.25)
project(AlvorKitLua LANGUAGES C)

include(FetchContent)
set(CMAKE_C_STANDARD 11)
set(CMAKE_C_STANDARD_REQUIRED ON)
set(CMAKE_POSITION_INDEPENDENT_CODE ON)

file(STRINGS "${CMAKE_CURRENT_SOURCE_DIR}/version/TAG" LUA_TAG LIMIT_COUNT 1)
string(STRIP "${LUA_TAG}" LUA_TAG)
set(LUA_SHA256 "1c4b4068d67061f2a2231ad2b5422e77acea1487ea9890f6320af614f4373dce")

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
    "${CMAKE_CURRENT_SOURCE_DIR}/include")
target_compile_definitions(lua PRIVATE ALVOR_LUA_BUILD)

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
