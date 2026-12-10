# AlvorBridge

AlvorBridge is AlvorKit's unified in-process white-box development runtime and browser/CLI
tooling for inspecting, mutating, evaluating scoped C#, and hot-patching running `.Dev`
game processes over loopback HTTP and Server-Sent Events (`http://127.0.0.1:27750..27781`).

## Packages And Boundaries

- `src/AlvorKit.Bridge`: pure loopback HTTP/SSE host, scope/Ent/service inspection, live
  component mutation, clock/action/GPU/perf/section/diff endpoints, collectible `eval`
  runner, frame heartbeat / frozen-inspection lane, and Debug EnC `patch` ledger. No Roslyn
  or OpenGL dependencies.
- `src/AlvorKit.Bridge.Generator`: incremental analyzer attached to `<Game>.Dev` projects
  that publishes `[assembly: BridgeGlobalUsingAttribute(...)]` for external `eval` builds.
- `src/AlvorKit.Engine.Bridge`: `BridgeSetup` and `RootBridgeScript` wiring `BridgeHost`,
  `BridgeFramePump`, `Log.Published`, UI debug view, GPU layer inspection, frame perf,
  frame heartbeats, and automatic Debug hot-patch ledger activation.
- `scripts/AlvorKit.Script.AlvorBridge`: unified external CLI for all HTTP endpoints plus
  out-of-process Roslyn `eval` compilation and EnC `patch` delta generation.

Release game executables (`src/<Game>/<Game>.csproj`) must never reference
`AlvorKit.Bridge` or `AlvorKit.Engine.Bridge`.

## Wiring A Dev Client

Attach `BridgeSetup` in `scripts/<Game>.Dev/Program.cs` and reference
`AlvorKit.Engine.Bridge` plus `AlvorKit.Bridge.Generator` (as an analyzer) in
`<Game>.Dev.csproj`:

```csharp
var bridge = new BridgeSetup("MyGame");
RootLoop.Run<RootLoadState>(new GlfwOpenGLHost(), [new UiSetup(), bridge]);
```

On startup, `RootBridgeScript` prints the loopback URL (which serves the embedded Deck UI)
and writes a per-user discovery manifest under `%LocalAppData%/AlvorKit/AlvorBridge/`.
All mutating HTTP endpoints (`POST`, `PATCH`, `DELETE`) require the per-session
`X-Bridge-Token` header and reject non-loopback `Host` or cross-site `Origin` headers.

## HTTP Endpoints

- `GET /` — Embedded Deck UI (Scopes, Ents, Spatial, UI Debug, GPU, Sections, Actions,
  Perf, Patches, Services, JSON, and bottom Events/Logs dock).
- `GET /api/session`, `GET /api/scopes`, `GET /api/timeline`, `GET /api/events` (SSE).
- `GET /api/scopes/{id}/services`, `GET /api/scopes/{id}/ents`,
  `GET /api/scopes/{id}/ents/{entId}`, `GET /api/scopes/{id}/spatial`,
  `GET /api/scopes/{id}/ui`, `GET /api/scopes/{id}/gpu`,
  `GET /api/scopes/{id}/sections[/{name}]`, `GET /api/scopes/{id}/frame.bmp`.
- `POST/PATCH /api/scopes/{id}/ents/{entId}/components/{name}`,
  `DELETE /api/scopes/{id}/ents/{entId}`.
- `GET/POST /api/clock`, `GET /api/logs`, `GET /api/actions`, `POST /api/actions/{name}`,
  `GET /api/perf`, `POST /api/scopes/{id}/snapshots`, `POST /api/scopes/{id}/diff`.
- `GET /api/references`, `GET /api/heartbeat`, `POST /api/scopes/{id}/eval`.
- `GET /api/patch`, `POST /api/patch`.

## Unified CLI (`AlvorKit.Script.AlvorBridge`)

```powershell
$bridge = '..\AlvorKit\scripts\AlvorKit.Script.AlvorBridge'

# Discover sessions & inspect state
dotnet run --project $bridge -- sessions
dotnet run --project $bridge -- scopes --session MyGame
dotnet run --project $bridge -- ents --scope WorldScope --limit 50
dotnet run --project $bridge -- mutate ent-1 Health --value 100 --scope WorldScope

# Scoped C# eval (auto-injects scope attribute & project global usings)
dotnet run --project $bridge -- eval --scope WorldScope `
  --inject 'WorldEnts ents' `
  --code 'output.Value("count", ents.Count);'

# Out-of-band frozen eval when the main frame loop stalls
dotnet run --project $bridge -- heartbeat
dotnet run --project $bridge -- eval --frozen --scope WorldScope --file inspect.cs

# Live Debug EnC hot patch (reads launch manifest directly from GET /api/patch)
dotnet run --project $bridge -- patch apply src\MyGame.World\PlayerMove.cs
dotnet run --project $bridge -- patch status
dotnet run --project $bridge -- patch stop
```

## Debug-Only Hot Patch Enforcement

Hot patching (`POST /api/patch`) is disabled by default on normal Debug and Release runs.
It activates only when the process starts with:

1. `DOTNET_MODIFIABLE_ASSEMBLIES=debug` and `MetadataUpdater.IsSupported == true`.
2. An immutable launch manifest in `ALVORKIT_BRIDGE_PATCH_MANIFEST` (populated
   automatically by `AlvorSense start --editable-project <csproj>`).
3. Exact loaded PE SHA-256, portable PDB SHA-256, and MVID match with no managed debugger
   or profiler attached.

Each patch validates a single ordinary existing method-body change, applies the Roslyn EnC
delta on the frame safe-point, runs `[MetadataUpdateHandler]` callbacks, advances the
generation counter, and surfaces generation history and `RestartRequired` status in both
`GET /api/patch` and the Deck UI's **Patches** tab.
