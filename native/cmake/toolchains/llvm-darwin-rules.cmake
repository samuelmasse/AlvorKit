# On Windows hosts, CMake's Ninja generator runs <TARGET_INSTALLNAME_DIR> through
# Windows path conversion, turning "@rpath/" into "@rpath\" inside Mach-O LC_ID_DYLIB.
# Emit a POSIX "@rpath/<TARGET_SONAME>" install name directly when cross-compiling from Windows.
if(CMAKE_HOST_WIN32 AND CMAKE_SYSTEM_NAME STREQUAL "Darwin")
    foreach(_lang C CXX OBJC OBJCXX)
        set(CMAKE_${_lang}_CREATE_SHARED_LIBRARY
            "<CMAKE_${_lang}_COMPILER> <LANGUAGE_COMPILE_FLAGS> <LINK_FLAGS> -o <TARGET> <SONAME_FLAG> @rpath/<TARGET_SONAME> <OBJECTS> <LINK_LIBRARIES>")
        set(CMAKE_${_lang}_CREATE_MACOSX_FRAMEWORK
            "<CMAKE_${_lang}_COMPILER> <LANGUAGE_COMPILE_FLAGS> <LINK_FLAGS> -o <TARGET> <SONAME_FLAG> @rpath/<TARGET_SONAME> <OBJECTS> <LINK_LIBRARIES>")
    endforeach()
    unset(_lang)
endif()
