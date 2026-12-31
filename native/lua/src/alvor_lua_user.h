#ifndef ALVOR_LUA_USER_H
#define ALVOR_LUA_USER_H

#ifdef __cplusplus
extern "C" {
#endif

/** Returns the deterministic thread-local seed when active, or an entropy-mixed fallback seed. */
unsigned int alvor_lua_makeseed(void* state);

#ifdef __cplusplus
}
#endif

#define luai_makeseed(L) alvor_lua_makeseed((void*)(L))

#endif
