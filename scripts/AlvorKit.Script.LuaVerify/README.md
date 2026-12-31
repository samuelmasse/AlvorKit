# Lua package verification

This executable consumes the packaged `AlvorKit.Lua.Backend` NuGet package rather than
generated project references. The Lua release workflow publishes and runs it on every
supported runtime identifier before publishing any package.

It verifies deterministic seeded table hashing (including seed `0`), seed sensitivity,
concurrent multi-threaded state creation, unseeded isolation, custom unmanaged allocators,
registry/upvalue indices, C callbacks, protected calls, string marshaling, and GC.
