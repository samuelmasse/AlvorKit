# AlvorKit.Lua.Native

Native shared-library builds of upstream [Lua](https://www.lua.org/) plus deterministic
state-seeding helpers (`alvor_lua.h`) for Windows (`win-x64`, `win-arm64`), Linux
(`linux-x64`, `linux-arm64`), and macOS (`osx-x64`, `osx-arm64`).

The package version is `<upstream-tag>.<revision>`, where the 4th segment is the AlvorKit
packaging revision.

## Deterministic state seeding

All builds export thread-safe deterministic state constructors:

- `alvor_lua_newstate_seeded(unsigned int seed)`: creates a Lua state using the default
  allocator with the supplied internal hash seed.
- `alvor_lua_newstate_alloc_seeded(lua_Alloc alloc, void* ud, unsigned int seed)`: creates
  a Lua state using a caller-supplied allocator (or default allocator when `NULL`) with the
  supplied internal hash seed.

On Lua 5.4.x, deterministic seeding is implemented through a thread-local `LUA_USER_H`
`luai_makeseed` hook that preserves full unseeded entropy for ordinary `luaL_newstate()` /
`lua_newstate()` calls. On Lua 5.5.x+, both helpers forward directly to upstream
`lua_newstate(alloc, ud, seed)`.

## Build configuration

- Compiled from the pinned official `lua.org` tarball with SHA-256 verification.
- Standalone REPL/compiler entry points (`lua.c`, `luac.c`, `onelua.c`) are excluded.
- Built without `libreadline` so Linux binaries depend only on `libc` and `libm`.
- Windows builds link the static CRT (`/MT`) and export the public Lua C API via
  `LUA_BUILD_AS_DLL`.

| RID         | Binary         |
| ----------- | -------------- |
| win-x64     | `lua.dll`      |
| win-arm64   | `lua.dll`      |
| linux-x64   | `liblua.so`    |
| linux-arm64 | `liblua.so`    |
| osx-x64     | `liblua.dylib` |
| osx-arm64   | `liblua.dylib` |
