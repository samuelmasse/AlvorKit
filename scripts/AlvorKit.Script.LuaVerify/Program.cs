namespace AlvorKit;

/// <summary>Exercises the packaged Lua native runtime and managed bindings across all target platforms.</summary>
internal static class Program
{
    private const string HashOrderScript = """
        local t = {}
        for i = 1, 64 do
            t["key_" .. i .. "_probe"] = i
        end
        local out = {}
        for k, v in pairs(t) do
            out[#out + 1] = k .. "=" .. v
        end
        return table.concat(out, ",")
        """;

    private static readonly Lua SharedLua = new LuaBackend();

    /// <summary>Runs the packaged Lua verification gate.</summary>
    private static int Main(string[] args)
    {
        var root = new RootCommand("Exercises the packaged Lua native runtime and managed bindings.");
        root.SetAction(_ =>
        {
            Verify(SharedLua);
            return 0;
        });

        return root.Parse(args).Invoke();
    }

    /// <summary>Validates deterministic seeding, thread safety, custom allocators, callbacks, and GC.</summary>
    private static void Verify(Lua lua)
    {
        VerifyDeterminism(lua);
        VerifyThreadSafety(lua);
        VerifyUnseededIsolation(lua);
        VerifyCustomAllocator(lua);
        VerifyBindingsAndCallbacks(lua);
        Console.WriteLine($"PASS {RuntimeInformation.RuntimeIdentifier}: Lua seeded determinism, threads, allocator, callbacks, and GC.");
    }

    /// <summary>Verifies identical hash order for equal seeds (including zero) and variation across distinct seeds.</summary>
    private static void VerifyDeterminism(Lua lua)
    {
        var zeroFirst = EvaluateHashOrder(lua, 0u);
        var zeroSecond = EvaluateHashOrder(lua, 0u);

        if (zeroFirst != zeroSecond)
            throw new InvalidOperationException("Seed 0 did not produce deterministic Lua table iteration order.");

        var seededFirst = EvaluateHashOrder(lua, 1337u);
        var seededSecond = EvaluateHashOrder(lua, 1337u);

        if (seededFirst != seededSecond)
            throw new InvalidOperationException("Seed 1337 did not produce deterministic Lua table iteration order.");

        var observed = new HashSet<string> { zeroFirst, seededFirst };

        for (uint seed = 1; seed <= 32; seed++)
            observed.Add(EvaluateHashOrder(lua, seed));

        if (observed.Count < 2)
            throw new InvalidOperationException("Distinct Lua seeds produced identical hash iteration order across 32 probes.");
    }

    /// <summary>Verifies concurrent seeded state creation does not leak seeds across threads.</summary>
    private static void VerifyThreadSafety(Lua lua)
    {
        uint[] seeds = [0u, 11u, 2026u, 0xDEADBEEFu];
        var expected = new string[seeds.Length];

        for (var i = 0; i < seeds.Length; i++)
            expected[i] = EvaluateHashOrder(lua, seeds[i]);

        var tasks = new Task[seeds.Length];

        for (var i = 0; i < seeds.Length; i++)
        {
            var seed = seeds[i];
            var baseline = expected[i];
            tasks[i] = Task.Run(() =>
            {
                for (var iteration = 0; iteration < 16; iteration++)
                {
                    var actual = EvaluateHashOrder(lua, seed);

                    if (actual != baseline)
                        throw new InvalidOperationException($"Thread-safety mismatch for seed {seed} at iteration {iteration}.");
                }
            });
        }

        Task.WaitAll(tasks);
    }

    /// <summary>Verifies ordinary unseeded state creation works cleanly after seeded state creation.</summary>
    private static void VerifyUnseededIsolation(Lua lua)
    {
        var state = lua.AuxNewState();

        if (state.Handle == 0)
            throw new InvalidOperationException("luaL_newstate returned null.");

        try
        {
            lua.OpenLibs(state);
            RequireOk(lua, state, lua.DoString(state, "return 6 * 7"));
            var value = lua.Tointegerx(state, -1, out var isNumber);

            if (isNumber == 0 || value != 42)
                throw new InvalidOperationException($"Expected 42 from unseeded state, got {value} (isNumber={isNumber}).");
        }
        finally
        {
            lua.Close(state);
        }
    }

    /// <summary>Verifies seeded state creation with a custom unmanaged allocator and full release on close.</summary>
    private static unsafe void VerifyCustomAllocator(Lua lua)
    {
        var stats = (long*)NativeMemory.AllocZeroed(2, (nuint)sizeof(long));

        try
        {
            delegate* unmanaged[Cdecl]<nint, nint, nuint, nuint, nint> allocFn = &CountingAlloc;
            var state = lua.NewStateAllocSeeded((nint)allocFn, (nint)stats, 777u);

            if (state.Handle == 0)
                throw new InvalidOperationException("alvor_lua_newstate_alloc_seeded returned null.");

            try
            {
                lua.OpenLibs(state);
                RequireOk(lua, state, lua.DoString(state, HashOrderScript));
                lua.ToString(state, -1, out var order);

                if (order != EvaluateHashOrder(lua, 777u))
                    throw new InvalidOperationException("Custom-allocator seeded state diverged from default seeded state.");

                lua.Pop(state, 1);
                lua.Gc(state, LuaGcWhat.Collect, 0);
            }
            finally
            {
                lua.Close(state);
            }

            if (stats[0] <= 0 || stats[1] != 0)
                throw new InvalidOperationException($"Unexpected allocator counts: total={stats[0]}, live={stats[1]}.");
        }
        finally
        {
            NativeMemory.Free(stats);
        }
    }

    /// <summary>Verifies registry/upvalue indices, C function registration, protected calls, and string decoding.</summary>
    private static unsafe void VerifyBindingsAndCallbacks(Lua lua)
    {
        var registryIndex = lua.RegistryIndex();

        if (registryIndex >= -1000000)
            throw new InvalidOperationException($"Unexpected LUA_REGISTRYINDEX value: {registryIndex}.");

        if (lua.UpvalueIndex(1) != registryIndex - 1)
            throw new InvalidOperationException("alvor_lua_upvalue_index(1) did not match LUA_REGISTRYINDEX - 1.");

        var state = lua.NewStateSeeded(99u);

        if (state.Handle == 0)
            throw new InvalidOperationException("alvor_lua_newstate_seeded returned null.");

        try
        {
            lua.OpenLibs(state);
            delegate* unmanaged[Cdecl]<LuaState, int> callback = &AddTenCallback;
            lua.PushCFunction(state, (nint)callback);
            lua.Setglobal(state, "add_ten");
            RequireOk(lua, state, lua.DoString(state, "return tostring(add_ten(32))"));
            lua.ToString(state, -1, out var result);
            lua.Pop(state, 1);

            if (result != "42")
                throw new InvalidOperationException($"Expected callback result '42', got '{result}'.");
        }
        finally
        {
            lua.Close(state);
        }
    }

    /// <summary>Runs the table hash-order probe in an isolated seeded Lua state.</summary>
    private static string EvaluateHashOrder(Lua lua, uint seed)
    {
        var state = lua.NewStateSeeded(seed);

        if (state.Handle == 0)
            throw new InvalidOperationException($"alvor_lua_newstate_seeded({seed}) returned null.");

        try
        {
            lua.OpenLibs(state);
            RequireOk(lua, state, lua.DoString(state, HashOrderScript));
            lua.ToString(state, -1, out var text);
            lua.Pop(state, 1);
            return text ?? throw new InvalidOperationException("Hash order script did not return a string.");
        }
        finally
        {
            lua.Close(state);
        }
    }

    /// <summary>Throws with the Lua stack error message when a call returns a non-OK status.</summary>
    private static void RequireOk(Lua lua, LuaState state, LuaStatus status)
    {
        if (status == LuaStatus.Ok)
            return;

        lua.ToString(state, -1, out var message);
        throw new InvalidOperationException($"Lua returned {status}: {message ?? "<no error message>"}");
    }

    /// <summary>Unmanaged C allocator tracking total allocations and active live blocks.</summary>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe nint CountingAlloc(nint ud, nint ptr, nuint osize, nuint nsize)
    {
        var stats = (long*)ud;

        if (nsize == 0)
        {
            if (ptr != 0)
            {
                NativeMemory.Free((void*)ptr);
                stats[1]--;
            }

            return 0;
        }

        if (ptr == 0)
        {
            var block = (nint)NativeMemory.Alloc(nsize);

            if (block != 0)
            {
                stats[0]++;
                stats[1]++;
            }

            return block;
        }

        return (nint)NativeMemory.Realloc((void*)ptr, nsize);
    }

    /// <summary>Unmanaged C callback adding ten to its integer Lua argument.</summary>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int AddTenCallback(LuaState state)
    {
        var value = SharedLua.Checkinteger(state, 1);
        SharedLua.Pushinteger(state, value + 10);
        return 1;
    }
}
