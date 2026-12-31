#define LUA_CORE
#define LUA_LIB

#include "alvor_lua.h"
#include "alvor_lua_user.h"

#include <stdint.h>
#include <stdlib.h>
#include <time.h>

#if defined(_MSC_VER) && !defined(__clang__)
#define ALVOR_THREAD_LOCAL __declspec(thread)
#else
#define ALVOR_THREAD_LOCAL _Thread_local
#endif

static ALVOR_THREAD_LOCAL int g_seed_active = 0;
static ALVOR_THREAD_LOCAL unsigned int g_pending_seed = 0u;

static void *alvor_lua_default_alloc(void *ud, void *ptr, size_t osize,
                                     size_t nsize) {
  (void)ud;
  (void)osize;
  if (nsize == 0) {
    free(ptr);
    return NULL;
  }
  return realloc(ptr, nsize);
}

unsigned int alvor_lua_makeseed(void *state) {
  if (g_seed_active) {
    g_seed_active = 0;
    return g_pending_seed;
  }

  uint64_t h = (uint64_t)time(NULL);
  const uint64_t entropy[3] = {
      (uintptr_t)state,
      (uintptr_t)&h,
      (uintptr_t)&alvor_lua_makeseed,
  };
  h ^= 0x9e3779b97f4a7c15ULL;
  for (size_t i = 0; i < 3; ++i) {
    h ^= entropy[i] + 0x9e3779b97f4a7c15ULL + (h << 6) + (h >> 2);
  }
  return (unsigned int)(h ^ (h >> 32));
}

ALVOR_LUA_API lua_State *alvor_lua_newstate_seeded(unsigned int seed) {
  const int prev_active = g_seed_active;
  const unsigned int prev_seed = g_pending_seed;
  g_seed_active = 1;
  g_pending_seed = seed;
  lua_State *state = luaL_newstate();
  g_pending_seed = prev_seed;
  g_seed_active = prev_active;
  return state;
}

ALVOR_LUA_API lua_State *
alvor_lua_newstate_alloc_seeded(lua_Alloc alloc, void *ud, unsigned int seed) {
  const int prev_active = g_seed_active;
  const unsigned int prev_seed = g_pending_seed;
  g_seed_active = 1;
  g_pending_seed = seed;
  lua_State *state =
      lua_newstate(alloc != NULL ? alloc : alvor_lua_default_alloc, ud);
  g_pending_seed = prev_seed;
  g_seed_active = prev_active;
  return state;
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
