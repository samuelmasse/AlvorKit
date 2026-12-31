#ifndef ALVOR_LUA_H
#define ALVOR_LUA_H

#include "lauxlib.h"
#include "lua.h"

#ifdef __cplusplus
extern "C" {
#endif

#ifndef ALVOR_LUA_API
#if defined(_WIN32)
#if defined(ALVOR_LUA_BUILD)
#define ALVOR_LUA_API __declspec(dllexport)
#else
#define ALVOR_LUA_API __declspec(dllimport)
#endif
#elif defined(__GNUC__)
#define ALVOR_LUA_API __attribute__((visibility("default")))
#else
#define ALVOR_LUA_API
#endif
#endif

/**
 * Creates a new Lua state using the default allocator with a deterministic internal hash seed.
 * Thread-safe on all versions: uses a thread-local luai_makeseed hook on Lua 5.4 and native
 * lua_newstate(alloc, ud, seed) on Lua 5.5+.
 */
ALVOR_LUA_API lua_State* alvor_lua_newstate_seeded(unsigned int seed);

/**
 * Creates a new Lua state using the supplied allocator (or the default allocator when alloc is NULL)
 * with a deterministic internal hash seed.
 */
ALVOR_LUA_API lua_State* alvor_lua_newstate_alloc_seeded(lua_Alloc alloc, void* ud, unsigned int seed);

/** Returns the LUA_REGISTRYINDEX pseudo-index for the compiled Lua runtime version. */
ALVOR_LUA_API int alvor_lua_registry_index(void);

/** Returns the pseudo-index for the 1-based C-closure upvalue matching lua_upvalueindex(index). */
ALVOR_LUA_API int alvor_lua_upvalue_index(int index);

/** Pops count elements from the Lua stack (callable equivalent of the lua_pop macro). */
ALVOR_LUA_API void alvor_lua_pop(lua_State* state, int count);

/** Calls a function in protected mode (callable equivalent of the lua_pcall macro). */
ALVOR_LUA_API int alvor_lua_pcall(lua_State* state, int nargs, int nresults, int errfunc);

/** Converts the value at index to a NUL-terminated string (callable equivalent of lua_tostring). */
ALVOR_LUA_API const char* alvor_lua_tostring(lua_State* state, int index);

/** Pushes a C function onto the stack (callable equivalent of the lua_pushcfunction macro). */
ALVOR_LUA_API void alvor_lua_pushcfunction(lua_State* state, lua_CFunction fn);

/** Loads and runs the file at path in protected mode (callable equivalent of luaL_dofile). */
ALVOR_LUA_API int alvor_lua_dofile(lua_State* state, const char* path);

/** Loads and runs a NUL-terminated Lua chunk in protected mode (callable equivalent of luaL_dostring). */
ALVOR_LUA_API int alvor_lua_dostring(lua_State* state, const char* code);

/** Runs a fixed-arity Lua garbage-collector operation (collect, stop, restart, count, isrunning, or step). */
ALVOR_LUA_API int alvor_lua_gc(lua_State* state, int what, int data);

/** Opens all standard Lua libraries in state (callable equivalent of the luaL_openlibs macro). */
ALVOR_LUA_API void alvor_lua_openlibs(lua_State* state);

#ifdef __cplusplus
}
#endif

#endif
