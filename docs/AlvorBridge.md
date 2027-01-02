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
When launched inside an AlvorSense session (`ALVORSENSE_SESSION_ID` set in the environment,
or overridden via `BridgeSetup.WithAlvorSenseSessionId(...)`), `BridgeHost` records that
identifier as `alvorSenseSessionId` in both the discovery manifest and `GET /api/session` so
external viewers (such as `http://alv.local`) and CLI tools can pair Bridge and AlvorSense
sessions automatically.
All mutating HTTP endpoints (`POST`, `PATCH`, `DELETE`) require the per-session
`X-Bridge-Token` header and reject non-loopback `Host` or cross-site `Origin` headers.

When `BridgeSetup` runs on an `IAgentWindowHost` (such as `AgentGlfwWindowHost`), it also
automatically installs `BridgeEngineUiAuditor`, `BridgeAgentUiLocator`,
`BridgeAgentLiveEventSink`, and `BridgeAgentUiInputDriver` so both AlvorBridge and inline
AlvorSense UI commands share live UI auditing, semantic clicking, and event streaming.

## HTTP Endpoints

- `GET /` — Embedded Deck UI (Scopes, Ents, Spatial, UI Debug, GPU, Sections, Actions,
  Perf, Patches, Services, JSON, and bottom Events/Logs dock).
- `GET /api/session` (token-free summary including `hasUi`, `hasPatch`, `hasClock`,
  `hasActions`, and optional `alvorSenseSessionId`), `GET /api/scopes`, `GET /api/timeline`,
  `GET /api/events` (SSE).
- `GET /api/scopes/{id}/services`, `GET /api/scopes/{id}/ents`,
  `GET /api/scopes/{id}/ents/{entId}`, `GET /api/scopes/{id}/spatial`,
  `GET /api/scopes/{id}/ui`, `GET /api/scopes/{id}/ui/audit` (optional `?story=<name>`),
  `GET /api/scopes/{id}/gpu`, `GET /api/scopes/{id}/sections[/{name}]`,
  `GET /api/scopes/{id}/frame.bmp`, `GET /api/scopes/{id}/frame.png` (both accept optional
  `?maxWidth=<64..1920>`, default `1280`).
- `POST /api/scopes/{id}/ui/interact` — token-authenticated semantic UI interaction
  (`{ "action": "click-text" | "hover-text" | "click-id", "text"?, "key"?, "exact"?, "index"? }`);
  locates the target node on the frame thread, drives pointer input via `IBridgeUiInputDriver`
  when registered, publishes an `interaction` SSE event, and returns the matched `entId`,
  `nodePath`, `uiKey`, `center`, and `screenRect`.
- `POST/PATCH /api/scopes/{id}/ents/{entId}/components/{name}`,
  `DELETE /api/scopes/{id}/ents/{entId}`.
- `GET/POST /api/clock`, `GET /api/logs`, `GET /api/actions`, `POST /api/actions/{name}`,
  `GET /api/perf`, `POST /api/scopes/{id}/snapshots`, `POST /api/scopes/{id}/diff`.
- `GET /api/references`, `GET /api/heartbeat`, `POST /api/scopes/{id}/eval`.
- `GET /api/patch`, `POST /api/patch`.

### Live Telemetry SSE Events (`GET /api/events`)

In addition to `scopes`, `timeline`, `scopeEvent`, `logs`, and `logEntry`, `GET /api/events`
streams live UI and visual automation telemetry published on `BridgeHost`:

- `frame` (`BridgeFrameEvent`): `{ frameNumber, width, height, story, timestampUtc }` —
  signals that a fresh framebuffer capture is available (including screenshots forwarded by
  `BridgeAgentLiveEventSink`).
- `audit` (`BridgeUiAuditReport`): structured layout, typography, glyph, overlap, and
  focusability audit report covering `UI_PARENT_OVERFLOW`, `UI_TEXT_CLIPPED_X`,
  `UI_TEXT_CLIPPED_Y`, `UI_MISSING_GLYPH`, `UI_FLOATING_COLLISION`,
  `UI_ZERO_SIZE_DRAWABLE`, `UI_RELATIVE_PLUS_FIXED`, and `UI_OFFSCREEN_FOCUSABLE`.
- `interaction` (`BridgeInteractionEvent`): `{ action, target, nodePath, uiKey, x, y, timestampUtc }` —
  emitted on executed `/ui/interact` actions and forwarded AlvorSense pointer/UI interactions.

## Unified CLI (`AlvorKit.Script.AlvorBridge`)

```powershell
$bridge = '..\AlvorKit\scripts\AlvorKit.Script.AlvorBridge'

# Discover sessions & inspect state
dotnet run --project $bridge -- sessions
dotnet run --project $bridge -- scopes --session MyGame
dotnet run --project $bridge -- ents --scope WorldScope --limit 50
dotnet run --project $bridge -- mutate ent-1 Health --value 100 --scope WorldScope

# Semantic UI inspection, layout audit & interaction
dotnet run --project $bridge -- ui-tree --session MyGame --visible-only
dotnet run --project $bridge -- ui-audit --session MyGame --fail-on-error
dotnet run --project $bridge -- click-text "New World" --session MyGame
dotnet run --project $bridge -- hover-text "Advanced" --exact --index 0 --session MyGame
dotnet run --project $bridge -- click-id "new-world-begin" --session MyGame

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
