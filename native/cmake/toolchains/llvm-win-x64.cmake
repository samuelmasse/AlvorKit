# Pure LLVM/Clang 23 + lld-link toolchain targeting Windows x64 (MSVC ABI).
# Works natively on Windows x64 (using VS/Windows SDK) or cross-compiling from Linux x64 (using xwin sysroot).

include("${CMAKE_CURRENT_LIST_DIR}/llvm-common.cmake")

set(CMAKE_SYSTEM_NAME Windows)
set(CMAKE_SYSTEM_PROCESSOR AMD64)

_llvm_find_tool(_clang_cl clang-cl)
_llvm_find_tool(_lld_link lld-link)
_llvm_find_tool(_llvm_lib llvm-lib)
_llvm_find_tool(_llvm_rc llvm-rc)
_llvm_find_tool(_llvm_mt llvm-mt)

set(CMAKE_C_COMPILER "${_clang_cl}")
set(CMAKE_CXX_COMPILER "${_clang_cl}")
set(CMAKE_C_COMPILER_TARGET x86_64-pc-windows-msvc)
set(CMAKE_CXX_COMPILER_TARGET x86_64-pc-windows-msvc)
set(CMAKE_LINKER "${_lld_link}")
set(CMAKE_AR "${_llvm_lib}")
set(CMAKE_RC_COMPILER "${_llvm_rc}")
set(CMAKE_MT "${_llvm_mt}")

option(LLVM_USE_XWIN "Use xwin CRT/SDK sysroot under LLVM_SYSROOTS_DIR/win-x64 even on Windows hosts" OFF)

if(NOT CMAKE_HOST_WIN32 OR LLVM_USE_XWIN)
    _llvm_resolve_sysroots_dir(_sysroots_dir)
    set(_win_sysroot "${_sysroots_dir}/win-x64")
    if(NOT EXISTS "${_win_sysroot}/crt/include" OR NOT EXISTS "${_win_sysroot}/sdk/include/ucrt")
        message(FATAL_ERROR
            "Windows x64 xwin sysroot not found at '${_win_sysroot}'. "
            "Sync sysroots into LLVM_SYSROOTS_DIR (win-x64) before cross-compiling.")
    endif()

    set(_xwin_inc
        "-Wno-unused-command-line-argument"
        "/imsvc\"${_win_sysroot}/crt/include\""
        "/imsvc\"${_win_sysroot}/sdk/include/ucrt\""
        "/imsvc\"${_win_sysroot}/sdk/include/shared\""
        "/imsvc\"${_win_sysroot}/sdk/include/um\""
        "/imsvc\"${_win_sysroot}/sdk/include/winrt\""
        "/imsvc\"${_win_sysroot}/sdk/include/cppwinrt\""
    )
    string(JOIN " " _xwin_inc_str ${_xwin_inc})

    set(_xwin_lib
        "/libpath:\"${_win_sysroot}/crt/lib/x86_64\""
        "/libpath:\"${_win_sysroot}/sdk/lib/ucrt/x86_64\""
        "/libpath:\"${_win_sysroot}/sdk/lib/um/x86_64\""
    )
    string(JOIN " " _xwin_lib_str ${_xwin_lib})

    set(_xwin_rc
        "/I \"${_win_sysroot}/crt/include\""
        "/I \"${_win_sysroot}/sdk/include/ucrt\""
        "/I \"${_win_sysroot}/sdk/include/shared\""
        "/I \"${_win_sysroot}/sdk/include/um\""
    )
    string(JOIN " " _xwin_rc_str ${_xwin_rc})

    if(NOT DEFINED _LLVM_WIN_X64_FLAGS_APPLIED)
        set(_LLVM_WIN_X64_FLAGS_APPLIED TRUE)
        string(APPEND CMAKE_C_FLAGS_INIT " ${_xwin_inc_str}")
        string(APPEND CMAKE_CXX_FLAGS_INIT " ${_xwin_inc_str}")
        string(APPEND CMAKE_EXE_LINKER_FLAGS_INIT " ${_xwin_lib_str}")
        string(APPEND CMAKE_SHARED_LINKER_FLAGS_INIT " ${_xwin_lib_str}")
        string(APPEND CMAKE_MODULE_LINKER_FLAGS_INIT " ${_xwin_lib_str}")
        string(APPEND CMAKE_RC_FLAGS_INIT " ${_xwin_rc_str}")
    endif()

    set(CMAKE_TRY_COMPILE_CONFIGURATION Release)
    set(CMAKE_FIND_ROOT_PATH "${_win_sysroot}")
    set(CMAKE_FIND_ROOT_PATH_MODE_PROGRAM NEVER)
    set(CMAKE_FIND_ROOT_PATH_MODE_LIBRARY ONLY)
    set(CMAKE_FIND_ROOT_PATH_MODE_INCLUDE ONLY)
    set(CMAKE_FIND_ROOT_PATH_MODE_PACKAGE ONLY)
endif()
