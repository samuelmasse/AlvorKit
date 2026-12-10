# Agent Live Development

AlvorKit live development rests on two clean pillars:

- **AlvorSense** (`scripts/AlvorKit.Script.AlvorSense`): black-box visual harness owning
  deterministic clock ticks, input injection, rendering, screenshots, and video recording.
- **AlvorBridge** (`scripts/AlvorKit.Script.AlvorBridge`): white-box loopback HTTP/SSE
  runtime and CLI owning live scope/Ent/UI/GPU/perf/log inspection, live Ent mutation,
  simulation clock control, typed dev actions, scoped C# `eval`, frozen-frame inspection,
  and Debug EnC `patch` hot-reloading.

Choose the narrowest mechanism that answers the question:

1. Use **AlvorSense** for deterministic input, updates, rendering, screenshots, and
   user-visible proof.
2. Use **AlvorBridge inspect / mutate / actions / clock / diff** when structured Bridge
   endpoints already expose the state or mutation you need.
3. Use **AlvorBridge `eval`** when you need custom ad-hoc C# inspection or scripting inside
   an active DI scope (or `--frozen` only after `heartbeat` reports the main loop stalled).
4. Use **AlvorBridge `patch`** when you want to test an ordinary single-method body edit
   in its original `.cs` file inside a running editable Debug session.

## Editable Debug Launch For Hot Patching

Launch an editable target through AlvorSense `--editable-project`:

```powershell
dotnet run --project ..\AlvorKit\scripts\AlvorKit.Script.AlvorSense -- start `
  --id live-dev `
  --editable-project scripts\MyGame.Dev\MyGame.Dev.csproj
```

`--editable-project` builds with Debug portable PDBs and optimizations disabled, copies the
immutable output into the AlvorSense session directory, writes the launch manifest, and
starts the target with `DOTNET_MODIFIABLE_ASSEMBLIES=debug` and
`ALVORKIT_BRIDGE_PATCH_MANIFEST` set. `BridgeSetup` automatically verifies the PE/PDB
hashes and MVID on startup and enables `GET/POST /api/patch`.

## Inspect, Eval, And Hot-Patch Loop

```powershell
$bridge = '..\AlvorKit\scripts\AlvorKit.Script.AlvorBridge'
$sense  = '..\AlvorKit\scripts\AlvorKit.Script.AlvorSense'

# 1. Inspect scopes and live state
dotnet run --project $bridge -- scopes --session MyGame

# 2. Run a concise scoped C# diagnostic snippet
dotnet run --project $bridge -- eval --session MyGame --scope WorldScope `
  --inject 'WorldEnts ents' `
  --code 'output.Value("ents", ents.Count);'

# 3. Edit an ordinary method body in a .cs file, then apply directly from disk
dotnet run --project $bridge -- patch apply --session MyGame src\MyGame.World\Step.cs

# 4. Advance frames and capture visual proof in AlvorSense
@'
update 0.016
render
screenshot out\alvorsense-sessions\live-dev\after.png
'@ | dotnet run --project $sense -- send --id live-dev
```

The first `patch apply` automatically starts a detached per-session Roslyn coordinator that
reads the immutable launch manifest directly from `GET /api/patch`, diffs the edited file
against the last acknowledged source generation, validates the single-method-body EnC
boundary, and posts the delta to `POST /api/patch`.

## Guardrails And Cleanup

- Never copy the AlvorBridge capability token into tracked files, logs, or chat handoffs.
- Hot-patch edits are forward runtime generations; if `status` reports `restart-required`,
  restart the target process before applying further patches.
- Stop agent-owned patch coordinators and AlvorSense sessions when finished:

```powershell
dotnet run --project $bridge -- patch stop --session MyGame
dotnet run --project $sense  -- stop --id live-dev
```

See [`AlvorSense.md`](AlvorSense.md) and [`AlvorBridge.md`](AlvorBridge.md) for complete
command references.
