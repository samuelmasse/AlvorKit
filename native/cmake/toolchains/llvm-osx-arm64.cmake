# Pure LLVM/Clang 23 + ld64.lld toolchain targeting macOS ARM64 (Apple Silicon).
# Works from Windows x64, Linux x64, or macOS hosts using LLVM_SYSROOTS_DIR/macos/MacOSX.sdk.

include("${CMAKE_CURRENT_LIST_DIR}/llvm-common.cmake")

set(CMAKE_SYSTEM_NAME Darwin)
set(CMAKE_SYSTEM_PROCESSOR arm64)
set(CMAKE_OSX_ARCHITECTURES arm64 CACHE STRING "" FORCE)

if(NOT DEFINED CMAKE_OSX_DEPLOYMENT_TARGET OR "${CMAKE_OSX_DEPLOYMENT_TARGET}" STREQUAL "")
    set(CMAKE_OSX_DEPLOYMENT_TARGET "13.0" CACHE STRING "Minimum macOS deployment version")
endif()

_llvm_find_tool(_clang clang)
_llvm_find_tool(_clangxx clang++)
_llvm_find_tool(_llvm_ar llvm-ar)
_llvm_find_tool(_llvm_ranlib llvm-ranlib)
_llvm_find_tool(_llvm_strip llvm-strip)
_llvm_find_tool(_llvm_nm llvm-nm)
_llvm_resolve_sysroots_dir(_sysroots_dir)

set(_macos_sdk "${_sysroots_dir}/macos/MacOSX.sdk")
if(NOT EXISTS "${_macos_sdk}/usr/include/stdlib.h")
    message(FATAL_ERROR
        "macOS SDK not found at '${_macos_sdk}'. "
        "Sync sysroots into LLVM_SYSROOTS_DIR (macos) before cross-compiling.")
endif()

set(CMAKE_C_COMPILER "${_clang}")
set(CMAKE_CXX_COMPILER "${_clangxx}")
set(CMAKE_OBJC_COMPILER "${_clang}")
set(CMAKE_OBJCXX_COMPILER "${_clangxx}")
set(CMAKE_C_COMPILER_TARGET "arm64-apple-macos${CMAKE_OSX_DEPLOYMENT_TARGET}")
set(CMAKE_CXX_COMPILER_TARGET "arm64-apple-macos${CMAKE_OSX_DEPLOYMENT_TARGET}")
set(CMAKE_OBJC_COMPILER_TARGET "arm64-apple-macos${CMAKE_OSX_DEPLOYMENT_TARGET}")
set(CMAKE_OBJCXX_COMPILER_TARGET "arm64-apple-macos${CMAKE_OSX_DEPLOYMENT_TARGET}")
set(CMAKE_OSX_SYSROOT "${_macos_sdk}" CACHE PATH "" FORCE)
set(CMAKE_AR "${_llvm_ar}")
set(CMAKE_RANLIB "${_llvm_ranlib}")
set(CMAKE_STRIP "${_llvm_strip}")
set(CMAKE_NM "${_llvm_nm}")
set(CMAKE_SHARED_LIBRARY_PREFIX "lib")
set(CMAKE_SHARED_LIBRARY_SUFFIX ".dylib")
set(CMAKE_MACOSX_RPATH ON)
set(CMAKE_INSTALL_NAME_DIR "@rpath")
set(CMAKE_BUILD_WITH_INSTALL_RPATH ON)

if(CMAKE_HOST_WIN32 AND NOT DEFINED CMAKE_USER_MAKE_RULES_OVERRIDE)
    set(CMAKE_USER_MAKE_RULES_OVERRIDE "${CMAKE_CURRENT_LIST_DIR}/llvm-darwin-rules.cmake")
endif()

# Explicit -isysroot and -stdlib=libc++ prevent host GCC/MSVC header bleed on Windows/Linux hosts.
# ld64.lld parses .tbd stubs natively and writes the required ARM64 ad-hoc LC_CODE_SIGNATURE.
if(NOT DEFINED _LLVM_OSX_ARM64_FLAGS_APPLIED)
    set(_LLVM_OSX_ARM64_FLAGS_APPLIED TRUE)
    set(_darwin_c_flags "-isysroot \"${_macos_sdk}\" -mmacosx-version-min=${CMAKE_OSX_DEPLOYMENT_TARGET}")
    set(_darwin_cxx_flags "${_darwin_c_flags} -stdlib=libc++ -nostdinc++ -isystem \"${_macos_sdk}/usr/include/c++/v1\"")
    set(_darwin_link_flags "${_darwin_c_flags} -fuse-ld=lld -Wl,-adhoc_codesign")

    string(APPEND CMAKE_C_FLAGS_INIT " ${_darwin_c_flags}")
    string(APPEND CMAKE_CXX_FLAGS_INIT " ${_darwin_cxx_flags}")
    string(APPEND CMAKE_OBJC_FLAGS_INIT " ${_darwin_c_flags}")
    string(APPEND CMAKE_OBJCXX_FLAGS_INIT " ${_darwin_cxx_flags}")
    string(APPEND CMAKE_EXE_LINKER_FLAGS_INIT " ${_darwin_link_flags}")
    string(APPEND CMAKE_SHARED_LINKER_FLAGS_INIT " ${_darwin_link_flags}")
    string(APPEND CMAKE_MODULE_LINKER_FLAGS_INIT " ${_darwin_link_flags}")

    set(_darwin_rt "${_sysroots_dir}/macos/lib/darwin/libclang_rt.osx.a")
    if(EXISTS "${_darwin_rt}")
        string(APPEND CMAKE_C_STANDARD_LIBRARIES_INIT " \"${_darwin_rt}\"")
        string(APPEND CMAKE_CXX_STANDARD_LIBRARIES_INIT " \"${_darwin_rt}\"")
        string(APPEND CMAKE_OBJC_STANDARD_LIBRARIES_INIT " \"${_darwin_rt}\"")
        string(APPEND CMAKE_OBJCXX_STANDARD_LIBRARIES_INIT " \"${_darwin_rt}\"")
    endif()
endif()

set(CMAKE_FIND_ROOT_PATH "${_macos_sdk}")
set(CMAKE_FIND_ROOT_PATH_MODE_PROGRAM NEVER)
set(CMAKE_FIND_ROOT_PATH_MODE_LIBRARY ONLY)
set(CMAKE_FIND_ROOT_PATH_MODE_INCLUDE ONLY)
set(CMAKE_FIND_ROOT_PATH_MODE_PACKAGE ONLY)
