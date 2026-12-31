# Pure LLVM/Clang 23 + ld.lld toolchain targeting Linux x64 (Ubuntu 22.04 glibc 2.35 + GCC 11 libstdc++).
# Works identically from Windows x64 or Linux x64 hosts using LLVM_SYSROOTS_DIR/linux-x64.

include("${CMAKE_CURRENT_LIST_DIR}/llvm-common.cmake")

set(CMAKE_SYSTEM_NAME Linux)
set(CMAKE_SYSTEM_PROCESSOR x86_64)

_llvm_find_tool(_clang clang)
_llvm_find_tool(_clangxx clang++)
_llvm_find_tool(_llvm_ar llvm-ar)
_llvm_find_tool(_llvm_ranlib llvm-ranlib)
_llvm_find_tool(_llvm_strip llvm-strip)
_llvm_find_tool(_llvm_objcopy llvm-objcopy)
_llvm_find_tool(_llvm_nm llvm-nm)
_llvm_resolve_sysroots_dir(_sysroots_dir)

set(_linux_sysroot "${_sysroots_dir}/linux-x64")
if(NOT EXISTS "${_linux_sysroot}/usr/include/stdlib.h")
    message(FATAL_ERROR
        "Linux x64 sysroot not found at '${_linux_sysroot}'. "
        "Sync sysroots into LLVM_SYSROOTS_DIR (linux-x64) before building.")
endif()

# Locate the GCC runtime directory inside the sysroot (e.g. usr/lib/gcc/x86_64-linux-gnu/11).
file(GLOB _gcc_dirs LIST_DIRECTORIES true "${_linux_sysroot}/usr/lib/gcc/x86_64-linux-gnu/*")
set(_gcc_install_dir "")
foreach(_cand IN LISTS _gcc_dirs)
    if(IS_DIRECTORY "${_cand}" AND EXISTS "${_cand}/crtbeginS.o")
        set(_gcc_install_dir "${_cand}")
    endif()
endforeach()
if("${_gcc_install_dir}" STREQUAL "")
    message(FATAL_ERROR "No GCC runtime directory (crtbeginS.o) found under '${_linux_sysroot}/usr/lib/gcc/x86_64-linux-gnu/'.")
endif()

set(CMAKE_C_COMPILER "${_clang}")
set(CMAKE_CXX_COMPILER "${_clangxx}")
set(CMAKE_C_COMPILER_TARGET x86_64-linux-gnu)
set(CMAKE_CXX_COMPILER_TARGET x86_64-linux-gnu)
set(CMAKE_SYSROOT "${_linux_sysroot}")
set(CMAKE_AR "${_llvm_ar}")
set(CMAKE_RANLIB "${_llvm_ranlib}")
set(CMAKE_STRIP "${_llvm_strip}")
set(CMAKE_OBJCOPY "${_llvm_objcopy}")
set(CMAKE_NM "${_llvm_nm}")
set(CMAKE_SHARED_LIBRARY_PREFIX "lib")
set(CMAKE_SHARED_LIBRARY_SUFFIX ".so")

if(NOT DEFINED _LLVM_LINUX_X64_FLAGS_APPLIED)
    set(_LLVM_LINUX_X64_FLAGS_APPLIED TRUE)
    set(_compile_flags "--gcc-install-dir=\"${_gcc_install_dir}\"")
    set(_link_flags "${_compile_flags} --rtlib=libgcc --unwindlib=libgcc -fuse-ld=lld")

    string(APPEND CMAKE_C_FLAGS_INIT " ${_compile_flags}")
    string(APPEND CMAKE_CXX_FLAGS_INIT " ${_compile_flags}")
    string(APPEND CMAKE_EXE_LINKER_FLAGS_INIT " ${_link_flags}")
    string(APPEND CMAKE_SHARED_LINKER_FLAGS_INIT " ${_link_flags}")
    string(APPEND CMAKE_MODULE_LINKER_FLAGS_INIT " ${_link_flags}")
endif()

if(EXISTS "${_linux_sysroot}/usr/lib/x86_64-linux-gnu/pkgconfig")
    set(ENV{PKG_CONFIG_SYSROOT_DIR} "${_linux_sysroot}")
    set(ENV{PKG_CONFIG_LIBDIR} "${_linux_sysroot}/usr/lib/x86_64-linux-gnu/pkgconfig:${_linux_sysroot}/usr/share/pkgconfig")
endif()

set(CMAKE_FIND_ROOT_PATH "${_linux_sysroot}")
set(CMAKE_FIND_ROOT_PATH_MODE_PROGRAM NEVER)
set(CMAKE_FIND_ROOT_PATH_MODE_LIBRARY ONLY)
set(CMAKE_FIND_ROOT_PATH_MODE_INCLUDE ONLY)
set(CMAKE_FIND_ROOT_PATH_MODE_PACKAGE ONLY)
