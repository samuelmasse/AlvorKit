# AlvorKit Game Repository Instructions

## Scope And Preflight

These shared instructions apply to an AlvorKit game repository whose root
`AGENTS.md` routes here. Paths below assume the game repository root and an
AlvorKit sibling at `../AlvorKit`.

Before design or editing:

1. Read the game `README.md`, requested files, nearby projects and source, and
   every applicable local `AGENTS.md` from the game root to each target.
2. Identify all intended game and AlvorKit read/write paths. Read AlvorKit's
   root and applicable scoped instructions before designing a solution that
   changes AlvorKit; do not wait until the edit begins.
3. Inspect `FACADE.md`, consumers, tests, benchmarks, generators, templates,
   resource references, and documentation relevant to the contract.
4. Read every matching policy in the router below. Semantic and path triggers
   are cumulative. Repeat when the solution scope expands.

Do not assume another sibling game repository exists.

## Shared Invariants

- **CORE-COMPAT-001:** The game is unshipped unless its own root explicitly
  declares it shipped and names the compatibility surface. Change
  repository-owned producers and consumers together and delete superseded
  designs; do not add compatibility shims, legacy aliases or overloads,
  migrations, adapters, or dual paths.
- **CORE-FALLBACK-001:** Implement one correct design for the supported
  contract. Do not add slower, legacy, approximate, reduced-fidelity,
  best-effort, default-result, retry, stale, or partial fallback paths.
- **CORE-NOISE-001:** When coherent procedural noise is appropriate, use
  AlvorKit's typed `FnGraph` capability. Game code must constructor-inject and
  use `FnGraph` and `FnGraphNode`; never inject, receive, store, or call raw
  `Fn`, manage raw `FnNode` handles, or own runtime metadata tables. Raw `Fn`
  is restricted to AlvorKit's generated bindings and backends, graph-wrapper
  implementation, and dedicated binding or parity verification. Do not replace
  FastNoise2 with hand-written equations that imitate noise. If `FnGraph` is
  insufficient, identify the concrete wrapper gap and ask. Read
  `../AlvorKit/docs/AgentRules/FastNoise2.md` before choosing or configuring
  noise nodes.
- **CORE-INPUT-001:** Route all player-facing gameplay, menu, camera, tool,
  debug, and opt-in engine actions through `AlvorKit.Input` (`RootInputActions`),
  never raw `RootKeyboard`/`RootMouse` checks. Persist release game settings and
  saves in `Documents/My Games/<Game>/` via `GameUserPaths` (`WindowConfigSetup`,
  `InputConfigSetup`); omit both in `.Dev` so dev runs stay defaults-only. Always
  support KBM and laptop trackpads; controllers are opt-in per genre. Display
  live bindings via `RootInputPrompts`. Read
  `../AlvorKit/docs/AgentRules/InputAndControls.md` before changing input.
- **Config TOML style:** All user and runtime configuration TOML files
  (`Window.toml`, `Controls.toml`, `Settings.toml`, and any game-specific config
  TOMLs) use PascalCase filenames, section headers, and keys—never `snake_case`.
  Match `WindowConfigStore` and `InputConfigTomlGuide`: include a plain-English
  top header (how to edit, apply, and reset), inline `#` comments explaining
  keys/groups, and a `# Reference:` section at the bottom. Generate missing
  config TOMLs atomically on boot while keeping headless tests isolated.
- **CORE-LANGUAGE-001:** Whenever repository-owned prose, identifiers, labels,
  or diagnostics use English, use American English exclusively. Preserve exact
  externally owned identifiers and verbatim quotations. The established
  AlvorKit `Maths` terminology is the sole repository-owned exception.
- **SOLUTION-GENERATED-001:** Each repository has one buildable, gitignored
  `<checkout-name>.slnx`. Generate it with `AlvorKit.Script.Solution`; never
  hand-edit or commit solutions. Edit project files and references to change
  membership, then regenerate before solution-based commands. Do not assume a
  watcher is running. See `../AlvorKit/docs/Solutions.md`.
- AlvorKit is owned source, not a fixed external dependency. Put engine, UI,
  injection, windowing, GL lifetime, maths, bindings, scripts, and reusable
  harness capability in AlvorKit rather than forcing a game-local workaround.
  Keep genuinely game-specific behavior in the game.
- Keep AlvorKit and game status, staging, and commits separate.

## Working And Verification Defaults

Use Working Mode unless the user explicitly requests cleanup, final
verification, staging, committing, pushing, a PR, or commit readiness. Targeted
builds and AlvorSense checks are allowed when useful. Broad lint, coverage,
timing gates, generated-output review, staging, and commits are explicit-request
or Commit Mode work.

- **GAME-TEST-DEFAULT-001:** Do not create, add, expand, or run game unit tests
  unless the user explicitly requests tests or an existing test is being
  diagnosed. Prefer targeted builds and behavior or AlvorSense verification.
- **FACADE-TEST-OVERRIDE-001:** A project containing `FACADE.md` requires
  dedicated behavioral unit tests through its supported production
  composition. This overrides `GAME-TEST-DEFAULT-001` for facade creation,
  behavior, and implementation changes.
- Game C# source files have a 350-line hard ceiling. Test files may be up to
  750 lines when related scenarios read better together.
- Every desktop AlvorKit game repository maintains release, development, and
  packaging executables:
  - `src/<Game>/<Game>.csproj` with `<OutputType>WinExe</OutputType>` for
    console-free release launches, excluding `AlvorKit.Engine.Bridge` and
    `AlvorKit.Bridge`.
  - `scripts/<Game>.Dev/<Game>.Dev.csproj` with `<OutputType>Exe</OutputType>`,
    `<WorkspaceStartup>true</WorkspaceStartup>`, and `AlvorKit.Engine.Bridge`
    wired with `new BridgeSetup()` (or `new BridgeSetup("<Game>")`) for console +
    AlvorBridge development launches.
  - `scripts/<Game>.Package/<Game>.Package.csproj` and
    `scripts/<Game>.PackageAndRun/<Game>.PackageAndRun.csproj` (`Exe`,
    `<AlvorUseIcon>false</AlvorUseIcon>`) calling `AlvorKit.Packaging`.
- Import `$(AlvorKitRoot)build\AlvorKit.Icon.targets` and
  `$(AlvorKitRoot)build\AlvorKit.Package.targets` from the root
  `Directory.Build.targets`. Supply a square `res/Icon.png` (or `<AlvorIcon>`)
  for a custom icon; omitting it applies AlvorKit's default icon.
- Window titles are static process identity inferred at startup from
  `<AssemblyTitle>` (defaulting to the assembly name, including `.Dev`). Do not
  set `screen.Title` or mutate the window title at runtime; keep live state in
  in-game UI or AlvorBridge.
- Every desktop AlvorKit game implements `../AlvorKit/docs/WindowingAndDisplay.md`
  and `../AlvorKit/docs/InputAndControls.md`: `GameUserPaths` (`My Games/<Game>/`,
  machine-local `LocalCacheDirectory` for regenerable caches), release-only
  `WindowConfigSetup` and `InputConfigSetup` (omitted in `.Dev`), opt-in
  `EngineShortcutsSetup`, `PerfOverlaySetup` + `IPerfSection`, 3-state windowing,
  2-way `VSyncMode`, FPS caps, and no duplicate window/keybind config files.

## Game Policy Router

Read all matching documents before design:

- `../AlvorKit/docs/AgentRules/CSharp.md`: every C# file and C# template.
- `../AlvorKit/docs/AgentRules/GameCodeDesign.md`: game source, runtime
  services, state, failure semantics, ownership, concurrency, or data layout.
- `../AlvorKit/docs/AgentRules/RuntimePerformance.md`: update/render/polling,
  simulation, resources, validation, native boundaries, allocation, cleanup,
  disposal, or teardown.
- `../AlvorKit/docs/AgentRules/Facades.md`: existing or proposed facades,
  paired debug facades, consumers, tests, and benchmarks.
- `../AlvorKit/docs/AgentRules/Hashing.md`: any hash, checksum, fingerprint,
  deterministic procedural sampling, or table mapping.
- `../AlvorKit/docs/AgentRules/FastNoise2.md`: procedural noise, FastNoise2
  graphs, terrain, cellular fields, fractals, domain warping, or sampling.
- `../AlvorKit/docs/AgentRules/InputAndControls.md`: input actions, bindings,
  `Controls.toml`, `GameUserPaths`, gamepads, hotkeys, prompts, or trackpads.
- `../AlvorKit/docs/AgentRules/ProjectsAndDependencies.md`: solution generation,
  project creation or reorganization, references, package roles,
  scopes, ECS, GL, maths, and menus.
- `../AlvorKit/docs/AgentRules/GeneratedBindings.md`: generators, templates,
  generated output or documentation, bindings, and native test doubles.
- `../AlvorKit/docs/AgentRules/Documentation.md`: public or generated docs.

Hard gates remain visible here:

- **FACADE-API-001:** Stop before changing an established facade public API or
  documented behavior; obtain approval for the exact declarations and consumer
  scope.
- A game-local facade proposal gate may also apply before creating or materially
  expanding a facade. Approval covers both only when exact API and scope are
  explicit.
- **HASH-EXTEND-001:** Stop and obtain approval before adding hashing machinery
  outside the approved closed set.
- **NATIVE-BUILD-001:** Do not run native package builds or install native build
  dependencies without an explicit user request and permission for that run.

## Canonical Guides

- `../AlvorKit/docs/ECS.md`: game Ents, components, handles, arenas, Indexed
  contexts, hooks, bags, ownership, iteration, and teardown. Use `Ent` and
  `Ents`; the word `Entity` is banned in code, prose, names, paths, and labels.
- `../AlvorKit/docs/ProjectSplitModel.md`: pure, frontend, menu, backend,
  server, protocol, and executable package boundaries.
- `../AlvorKit/docs/GameScopeOrganization.md`: DI scopes, loaders, states,
  controls, seeding, and dependency ordering.
- `../AlvorKit/docs/GlOwnership.md`: hierarchical `GlLayer` ownership.
- `../AlvorKit/docs/Maths.md` and `MathsReference.md`: mandatory AlvorKit maths
  types and operations; use direct BCL scalar operations and reserve
  `ScalarMath` for its distinct generic helpers. Add the reference instead of
  inventing local vector, box, range, tuple, or parallel-scalar forms.
- `../AlvorKit/docs/MenuAuthoring.md`: AlvorKit UI menus.
- `../AlvorKit/docs/WindowingAndDisplay.md`: mandatory windowing, display
  settings, `WindowConfigSetup`, `PerfOverlaySetup`, tooltips, and render-scale
  standards for every full desktop game.
- `../AlvorKit/docs/InputAndControls.md`: centralized `AlvorKit.Input` actions,
  `Controls.toml`, `GameUserPaths`, `EngineShortcutsSetup`, prompts, and
  `ControlsMenuState` / `BlendControlsMenu`.
- `../AlvorKit/docs/Logging.md`: engine-loop and custom-host logging.
- `../AlvorKit/docs/AlvorSense.md`: visual automation.
- `../AlvorKit/docs/AlvorBridge.md` and `AgentLiveDevelopment.md`: AlvorBridge
  inspection, live mutation, scoped C# eval, frozen inspection, and Debug hot
  patching.
- `../AlvorKit/docs/AgentVerification.md`, `AgentCoordination.md`, and
  `GeneratedOutputChecks.md`: verification, coordination, and generation
  workflows.

Before adding a `ProjectReference`, preserve the package split. Pure packages
must not reference UI, GL, frontend, menu, audio, or windowing. Frontend may
use `AlvorKit.Engine.Frontend`. Menus participate through `AlvorKit.Engine.States`;
executables start the desktop host through `AlvorKit.Engine.Loop`.

For background agent work, launch interactive game and development clients
through AlvorSense (forwarding target CLI arguments with `--arg` or `--`) or
with `ALVORKIT_WINDOWING_AGENT=1` and `ALVORKIT_AUDIO_SILENT=1` set rather than
starting unisolated desktop processes directly, and pass `--allow-audio` only
when explicitly requested by the user. When AlvorSense applies, run it from the
game root with `--workdir .` so ignored artifacts stay in the game. It cannot
drive real desktop windows or OS-level focus/input; verify those manually or
with purpose-built tooling.
