#define LUA_CORE
#define LUA_LIB

#include "alvor_lua.h"
#include "lualib.h"

#include <stdio.h>

static int alvor_lua_panic(lua_State *state) {
  const char *msg =
      (lua_type(state, -1) == LUA_TSTRING) ? lua_tostring(state, -1) : NULL;
  if (msg == NULL) {
    msg = "error object is not a string";
  }
  fprintf(stderr, "PANIC: unprotected error in call to Lua API (%s)\n", msg);
  fflush(stderr);
  return 0;
}

ALVOR_LUA_API lua_State *alvor_lua_newstate_seeded(unsigned int seed) {
  lua_State *state = lua_newstate(luaL_alloc, NULL, seed);
  if (state != NULL) {
    lua_atpanic(state, alvor_lua_panic);
  }
  return state;
}

ALVOR_LUA_API lua_State *
alvor_lua_newstate_alloc_seeded(lua_Alloc alloc, void *ud, unsigned int seed) {
  return lua_newstate(alloc != NULL ? alloc : luaL_alloc, ud, seed);
}

ALVOR_LUA_API int alvor_lua_registry_index(void) { return LUA_REGISTRYINDEX; }

ALVOR_LUA_API int alvor_lua_upvalue_index(int index) {
  return lua_upvalueindex(index);
}

ALVOR_LUA_API void alvor_lua_pop(lua_State *state, int count) {
  lua_pop(state, count);
}

ALVOR_LUA_API int alvor_lua_pcall(lua_State *state, int nargs, int nresults,
                                  int errfunc) {
  return lua_pcall(state, nargs, nresults, errfunc);
}

ALVOR_LUA_API const char *alvor_lua_tostring(lua_State *state, int index) {
  return lua_tostring(state, index);
}

ALVOR_LUA_API void alvor_lua_pushcfunction(lua_State *state, lua_CFunction fn) {
  lua_pushcfunction(state, fn);
}

ALVOR_LUA_API int alvor_lua_dofile(lua_State *state, const char *path) {
  return luaL_dofile(state, path);
}

ALVOR_LUA_API int alvor_lua_dostring(lua_State *state, const char *code) {
  return luaL_dostring(state, code);
}

ALVOR_LUA_API int alvor_lua_gc(lua_State *state, int what, int data) {
  if (what == LUA_GCSTEP) {
    return lua_gc(state, what, data);
  }
  return lua_gc(state, what);
}

ALVOR_LUA_API void alvor_lua_openlibs(lua_State *state) {
  luaL_openlibs(state);
}
