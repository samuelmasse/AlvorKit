# Repository Instructions

## Scope And Preflight

These instructions apply repository-wide. A closer `AGENTS.md` adds rules only
for its descendant directory. Topic policies under `docs/AgentRules/` remain
applicable when their path or semantic trigger matches the work.

Before designing or editing:

1. Read this repository's `README.md`, the requested files, and nearby project
   and source files.
2. Identify every repository and intended read or write path in the proposed
   solution. For each path, read every `AGENTS.md` from that repository's root
   through the target's parent directory, even when the client did not load a
   descendant file automatically.
3. Inspect project markers such as `FACADE.md`, project references, consumers,
   tests, generators, and templates that define the affected contract.
4. Use the router below to read every matching policy. Path and semantic
   triggers are cumulative, not alternatives.
5. Repeat this preflight before design when the scope expands or enters another
   repository. When applicability is uncertain, read the policy.

Rules have four strengths: **invariant**, **approval gate**, **scoped default**,
and **workflow**. An approval gate requires stopping before the gated mutation.
A scoped default applies unless a more specific policy explicitly overrides it.
Workflow guidance controls how to perform an authorized operation. Conflicts
resolve in favor of the more specific applicable rule; explicit rule IDs and
documented overrides take precedence over general prose.

## Core Invariants

### CORE-COMPAT-001: Unshipped development

AlvorKit and inheriting game repositories are unshipped unless a game root
explicitly declares otherwise and names its compatibility surfaces. Existing
repository-owned APIs, ABIs, commands, configuration, saves, serialized data,
protocols, generated output, and behavior are not compatibility surfaces merely
because they exist. Prefer the cleanest current design, change producers and
consumers together, and delete superseded APIs and implementations. Do not add
migrations, compatibility shims, legacy aliases or overloads, adapters,
dual-read/write paths, version bridges, or deprecation layers.

### CORE-FALLBACK-001: No fallback designs

Implement one correct design for the supported contract. Do not pair it with a
slower, legacy, approximate, reduced-fidelity, best-effort, default-result,
catch-and-retry, stale, partial, or otherwise inferior fallback. Strengthen the
representation or ask for a missing product decision. Separately specified
platforms and backends are first-class modes, not fallbacks.

### CORE-NOISE-001: Use FastNoise2 for procedural noise

When coherent procedural noise is appropriate for a task, use AlvorKit's
typed `FnGraph` capability. Application, engine, game, demo, and ordinary
tooling code must use `FnGraph` and `FnGraphNode`; constructor-inject `FnGraph`
where injection is available. Never inject, receive, store, or call the raw
`Fn` binding or manage raw `FnNode` handles in those consumers. Raw `Fn` use is
restricted to generated bindings and backends, the `AlvorKit.FastNoise2.Graph`
implementation, and dedicated binding or parity verification. Do not substitute
hand-written trigonometric, hash-based, polynomial, or other ad hoc mathematical
equations that imitate noise. If `FnGraph` cannot satisfy the requirement,
identify the concrete wrapper gap and ask for direction. Before choosing or
configuring noise nodes, read `docs/AgentRules/FastNoise2.md` and its linked
structured feature catalog.

### CORE-INPUT-001: Centralized rebindable input and user paths

Route all player-facing gameplay, menu, camera, tool, debug, and opt-in engine
actions through `AlvorKit.Input` (`RootInputActions`), not hardcoded raw
`RootKeyboard`/`RootMouse` checks. Persist release game configs and saves under
`Documents/My Games/<Game>/` via `GameUserPaths` (`WindowConfigSetup`,
`InputConfigSetup`); keep `.Dev` launchers and demos defaults-only. User/runtime
config TOMLs use PascalCase filenames, sections, and keys (never `snake_case`),
header/key `#` comments + bottom `# Reference:`, and atomic boot generation.
Always support KBM and laptop trackpads; controllers are opt-in per genre. Read
`docs/AgentRules/InputAndControls.md` before changing input or bindings.

### CORE-LANGUAGE-001: American English

Use American English in repository-owned prose, identifiers, labels, and
diagnostics (preserving external identifiers and `Maths`).

### CORE-PORTABLE-001: Machine portability and scoped config

Never commit hardcoded absolute paths (drive paths, UNC paths, `/home/<user>`,
`/Users/<user>`), raw `"My Games"` joins, or raw `Environment.GetEnvironmentVariable`
reads in game `src/`. Use `GameUserPaths`, `SteamLibraryLocator`, and
`AlvorKit.Config` (`ConfigBuilder`, `GameLauncher`, `TomlConfigStore<T>`). For
concurrent agent builds, serialize via `scripts/AlvorKit.Script.Build`
(`Local\AlvorBuildLock`). Read `docs/AgentRules/PortabilityAndConfig.md`.

### SOLUTION-GENERATED-001: Generated repository solutions

Each repository has one buildable, gitignored `<checkout-name>.slnx` generated
by `AlvorKit.Script.Solution`; never hand-edit or commit solutions. See
`docs/Solutions.md`.

## Approval And Authorization Gates

- **FACADE-API-001:** Before changing an established public API or documented
  public behavior in a project containing `FACADE.md`, read
  `docs/AgentRules/Facades.md` and obtain approval for the exact declaration and
  consumer change.
- **HASH-EXTEND-001:** Before adding a non-approved hashing mechanism, read
  `docs/AgentRules/Hashing.md`, explain why every approved mechanism fails the
  requirement, and obtain explicit approval.
- **NATIVE-BUILD-001:** Never run `AlvorKit.Script.NativeBuild`, build native
  runtime packages, or install native build dependencies on a developer machine
  without an explicit user request and permission for that run.

Repository-local gates may add stricter requirements, including proposal gates
for creating a facade. One approval satisfies multiple gates only when it
explicitly approves every gate's exact API and scope.

## Working Mode And Commit Mode

Use **Working Mode** by default: make requested changes and run targeted
builds/tests/checks; skip leases, broad lint/coverage, staging, or commits
unless asked, and report skipped Commit Mode checks. Use **Commit Mode** only
when explicitly requested: audit diffs, preserve concurrent work, stage
explicit paths, and read `docs/AgentCoordination.md` for leases.

## Policy Router

Read these policies when any listed trigger matches:

- `docs/AgentRules/CSharp.md`: any hand-authored or generated C# or C# template.
- `docs/AgentRules/RuntimePerformance.md`: runtime loops, polling, simulation,
  rendering, resources, native boundaries, allocation, disposal, or teardown.
- `docs/AgentRules/GeneratedBindings.md`: generators, templates, bindings,
  generated documentation, generated projects, or native test doubles.
- `docs/AgentRules/Hashing.md`: hashes, checksums, fingerprints, deterministic
  sampling, table mapping, or cryptographic hashing.
- `docs/AgentRules/FastNoise2.md`: procedural noise, FastNoise2 graphs, terrain,
  cellular fields, fractals, domain warping, or noise sampling.
- `docs/AgentRules/InputAndControls.md`: input actions, control bindings,
  `Controls.toml`, `GameUserPaths`, gamepads, hotkeys, or prompts.
- `docs/AgentRules/PortabilityAndConfig.md`: paths, retail discovery,
  `GameUserPaths`, env vars, CLI flags, `Config.toml`, or build isolation.
- `docs/AgentRules/ProjectsAndDependencies.md`: solution generation, new
  or reorganized projects, package references, launchable projects, DI scopes,
  ECS, GL ownership, maths, or menus.
- `docs/AgentRules/Documentation.md`: public or generated documentation.
- `docs/AgentRules/Web.md`: web UIs, TypeScript, React, Vite, CSS, or embedded
  browser pages.
- `docs/AgentRules/GameCodeDesign.md`: game/runtime design in a game repository.
- `docs/AgentRules/Facades.md`: a `FACADE.md` project, its paired debug project,
  its consumers, tests, or benchmarks; also any proposed new facade.

Focused canonical guides such as `ECS.md`, `Maths.md`, `GlOwnership.md`,
`ProjectSplitModel.md`, and `GameScopeOrganization.md` remain required when the
router policy names them. `docs/AgentRules/RuleManifest.json` is the machine-
readable inventory of modules, gates, triggers, and overrides.

## Repository Areas And Workflows

Read the closest scoped instructions under `src/`, `scripts/`, `demos/`,
`tests/`, `native/`, and `res/templates/` before changing descendants.

- Use `scripts/AlvorKit.Script.AlvorSense` and read `docs/AlvorSense.md` for
  engine-native visual automation.
- Read `docs/AlvorBridge.md` and `docs/AgentLiveDevelopment.md` for AlvorBridge
  live inspection/patching; never expose capability tokens.
- Read `docs/GeneratedOutputChecks.md` and `docs/AgentVerification.md` for checks.
- Sibling game repos route to `docs/GameRepositoryInstructions.md`.
