# Shared helpers for Pure LLVM/Clang 23 + LLD cross-compilation toolchains.

if(DEFINED _LLVM_TOOLCHAIN_COMMON_INCLUDED)
    return()
endif()
set(_LLVM_TOOLCHAIN_COMMON_INCLUDED TRUE)

function(_llvm_find_tool out_var tool_name)
    set(_hints "")
    if(DEFINED LLVM_ROOT AND NOT "${LLVM_ROOT}" STREQUAL "")
        list(APPEND _hints "${LLVM_ROOT}/bin" "${LLVM_ROOT}")
    endif()
    if(DEFINED ENV{LLVM_ROOT} AND NOT "$ENV{LLVM_ROOT}" STREQUAL "")
        list(APPEND _hints "$ENV{LLVM_ROOT}/bin" "$ENV{LLVM_ROOT}")
    endif()
    if(CMAKE_HOST_WIN32 AND DEFINED ENV{ProgramFiles} AND NOT "$ENV{ProgramFiles}" STREQUAL "")
        list(APPEND _hints "$ENV{ProgramFiles}/LLVM/bin")
    endif()

    find_program(_found_tool
        NAMES ${tool_name}
        HINTS ${_hints}
        NO_CMAKE_FIND_ROOT_PATH
    )
    if(NOT _found_tool)
        message(FATAL_ERROR "LLVM tool '${tool_name}' not found. Install LLVM 23 or set LLVM_ROOT.")
    endif()
    file(TO_CMAKE_PATH "${_found_tool}" _found_tool)
    set(${out_var} "${_found_tool}" PARENT_SCOPE)
    unset(_found_tool CACHE)
endfunction()

function(_llvm_find_optional_tool out_var tool_name)
    set(_hints "")
    if(DEFINED LLVM_ROOT AND NOT "${LLVM_ROOT}" STREQUAL "")
        list(APPEND _hints "${LLVM_ROOT}/bin" "${LLVM_ROOT}")
    endif()
    if(DEFINED ENV{LLVM_ROOT} AND NOT "$ENV{LLVM_ROOT}" STREQUAL "")
        list(APPEND _hints "$ENV{LLVM_ROOT}/bin" "$ENV{LLVM_ROOT}")
    endif()
    if(CMAKE_HOST_WIN32 AND DEFINED ENV{ProgramFiles} AND NOT "$ENV{ProgramFiles}" STREQUAL "")
        list(APPEND _hints "$ENV{ProgramFiles}/LLVM/bin")
    endif()

    find_program(_found_opt
        NAMES ${tool_name}
        HINTS ${_hints}
        NO_CMAKE_FIND_ROOT_PATH
    )
    if(_found_opt)
        file(TO_CMAKE_PATH "${_found_opt}" _found_opt)
        set(${out_var} "${_found_opt}" PARENT_SCOPE)
    else()
        set(${out_var} "" PARENT_SCOPE)
    endif()
    unset(_found_opt CACHE)
endfunction()

function(_llvm_resolve_sysroots_dir out_var)
    set(_dir "")
    if(DEFINED LLVM_SYSROOTS_DIR AND NOT "${LLVM_SYSROOTS_DIR}" STREQUAL "")
        set(_dir "${LLVM_SYSROOTS_DIR}")
    elseif(DEFINED ENV{LLVM_SYSROOTS_DIR} AND NOT "$ENV{LLVM_SYSROOTS_DIR}" STREQUAL "")
        set(_dir "$ENV{LLVM_SYSROOTS_DIR}")
    elseif(CMAKE_HOST_WIN32 AND DEFINED ENV{LOCALAPPDATA} AND NOT "$ENV{LOCALAPPDATA}" STREQUAL "")
        set(_dir "$ENV{LOCALAPPDATA}/llvm-sysroots")
    elseif(DEFINED ENV{HOME} AND NOT "$ENV{HOME}" STREQUAL "")
        set(_dir "$ENV{HOME}/.cache/llvm-sysroots")
    endif()

    if("${_dir}" STREQUAL "")
        message(FATAL_ERROR "LLVM_SYSROOTS_DIR is not set and no host cache directory could be inferred.")
    endif()
    file(TO_CMAKE_PATH "${_dir}" _dir)
    set(${out_var} "${_dir}" PARENT_SCOPE)
endfunction()
