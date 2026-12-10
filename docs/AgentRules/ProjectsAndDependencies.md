# Projects And Dependencies Policy

## Scope

Read this policy before changing solution generation, creating or reorganizing
projects, changing project or package references, adding a launchable project,
changing game scopes, or working with ECS, GL ownership, maths types, or menus.

## Hard Stops

**NATIVE-BUILD-001:** Creating a project does not authorize native package
builds or dependency installation. Those operations require an explicit user
request and permission for that run.

## Generated Repository Solutions

**SOLUTION-GENERATED-001:** Every repository, including AlvorKit, has one
buildable, gitignored `<checkout-name>.slnx`. Generate it with
`AlvorKit.Script.Solution`; never maintain solution membership by hand or commit
solution files. Author projects in the documented source areas and express
dependencies through MSBuild project references. Use `WorkspaceStartup` for an
explicit startup executable and `WorkspaceProject=false` only for intentional
root exclusions. See [Solutions.md](../Solutions.md) for discovery, watcher,
configuration, and CI contracts. There are no solution templates or manifests.

After creating, moving, renaming, or deleting a project, fix its authored
references and paths, then run the generator before solution-based commands.
Do not use IDE solution edits or `dotnet sln add/remove` to manage membership.
The watcher is optional and does not repair project references; agents and CI
must not assume it is installed or running.

## VS Code Launch Configurations

Add checked-in VS Code launch configurations and build tasks only for projects
whose project files are tracked by Git. Verify that status mechanically with
`git ls-files --error-unmatch -- <project-path>` before changing `.vscode`.
Ignored and untracked projects, including anything under `tmp/`, must not add
or change checked-in `.vscode/launch.json` or `.vscode/tasks.json` entries.

For a tracked project that can be launched directly, add a checked-in launch
configuration under `.vscode/launch.json` and any corresponding
`.vscode/tasks.json` build task referenced by `preLaunchTask`. Include the
working directory, arguments, and environment required for the launch
configuration to exercise the project's supported launch contract.

## Game Launchers And Icons

Every desktop AlvorKit game repository has both a release launcher and a
development launcher:

- `src/<Game>/<Game>.csproj`: `<OutputType>WinExe</OutputType>` for console-free
  release launches. It must not reference `AlvorKit.Engine.Bridge` or
  `AlvorKit.Bridge`.
- `scripts/<Game>.Dev/<Game>.Dev.csproj`: `<OutputType>Exe</OutputType>`,
  `<WorkspaceStartup>true</WorkspaceStartup>`, and a reference to
  `AlvorKit.Engine.Bridge` (plus `AlvorKit.Bridge.Generator` as an analyzer)
  with `new BridgeSetup()` passed to `RootLoop.Run`.
- Put `<Game>.Dev` first in `.vscode/launch.json` with
  `"console": "integratedTerminal"`, and also include a launch configuration for
  the release `src/<Game>` executable.
- `RootLoop` infers the initial window title once at window creation from the
  entry assembly's `<AssemblyTitle>` (`AssemblyTitleAttribute`), which the .NET
  SDK populates from the project/assembly name by default (so `<Game>.Dev`
  launches show `<Game>.Dev`). Set `<AssemblyTitle>` in an executable `.csproj`
  only when a custom display title is wanted; do not dynamically mutate window
  titles at runtime.

Import `$(AlvorKitRoot)build\AlvorKit.Icon.targets` from a root
`Directory.Build.targets`. For all non-test executable projects (`WinExe`,
`Exe`, or projects declaring `<AlvorIcon>`):

- Place a square `res/Icon.png` (recommended 256×256+) for a game-specific icon,
  or set `<AlvorIcon>path/to/icon.png</AlvorIcon>` on an individual project.
  An explicit `<AlvorIcon>` path that does not exist fails the build.
- When neither `<AlvorIcon>` nor `res/Icon.png` is present, MSBuild applies
  `AlvorKit/res/icons/AlvorKit.ico` to `<ApplicationIcon>` and `RootLoop`
  applies AlvorKit's embedded multi-size icon automatically before showing the
  window. Individual projects can opt out with `<AlvorUseIcon>false</AlvorUseIcon>`.

## Project Split Model

Before creating or reorganizing game projects, package boundaries, frontend,
backend, server, protocol, or menu packages, read
[ProjectSplitModel.md](../ProjectSplitModel.md). Keep dependency
direction consistent with the pure/frontend/menu/backend/server split.

For the `AlvorKit.Engine.*` package naming rule, see
[Root Scope](../GameScopeOrganization.md#root-scope).

## Game Scope Organization

Before creating or reorganizing game dependency-injection scopes,
root/game/world/level/player services, loader scopes, or state transitions, read
[GameScopeOrganization.md](../GameScopeOrganization.md). Keep scope
prefixes, attributes, service names, and constructor dependency ordering
consistent with that guide.

## Game Ents And ECS

AlvorKit game templates and game repositories must use AlvorKit ECS for game
Ents. Use `Ent` in every context. The word `Entity` is banned; use `Ents` for
the plural. This applies to prose, code identifiers, type and member names,
parameters and locals, filenames, directories, labels, and compound names.

Before creating or significantly changing generated component declarations,
Ent handles or arenas, Indexed contexts, hooks, bags, indexes, or Ent lifetime,
read [ECS.md](../ECS.md). Keep game behavior in injected systems and
services, keep Ent state in components, and follow the guide's ownership,
registration, mutation, iteration, and teardown contracts.

## GL Object Ownership

Before creating, deleting, or wiring the lifetime of any GL object (buffers,
textures, vertex arrays, programs), read [GlOwnership.md](../GlOwnership.md).
`GlLayer` is hierarchical: objects belong to the scope node that created them,
and a scope-lifetime object must not get its own `IDisposable` or `Delete*`
teardown — disposing the scope's node reclaims everything it owns in one sweep.

## Graphics Coordinate Conventions

Before loading textures, authoring 2D/3D UVs, sampling offscreen render targets,
or writing shaders, read [GraphicsConventions.md](../GraphicsConventions.md).
All CPU images, uploaded textures, `SpriteBatch` coordinates, and 3D mesh UVs
use top-left origin (`row 0 = top`, `V = 0 = top`) across OpenGL and Vulkan.
Tag OpenGL framebuffer color-attachment textures with `TextureOrigin.BottomLeft`
so `SpriteBatch` samples them upright without manual vertical flips.

## Maths Types

Before adding a maths helper, choosing vector or matrix shapes for an API, or
searching for maths type sources, read [Maths.md](../Maths.md). The
concrete `Vec`, `Mat`, `Quat`, box, and geometry structs are generated into
the `AlvorKit.Maths.Primitives` package by `scripts/AlvorKit.Script.MathsGen`
and have no committed source under `src/`; the doc lists every public type,
the naming scheme, and the usage rules, and
[MathsReference.md](../MathsReference.md) documents each family's
members.

Using the AlvorKit maths types and published maths operations is mandatory,
not stylistic.
Represent positions, sizes, offsets, directions, extents, ranges, rotations,
and transforms with the published maths types, and call the published vector
and matrix functions instead of re-deriving them. Use `Math`, `MathF`,
concrete primitive static functions, and `BitOperations` directly for
concrete scalar operations. Reserve `ScalarMath` for its distinct semantics
and genuinely generic scalar code. Do not model
a maths value as a scalar tuple such as `(int, int, int)`, parallel `x`/`y`/
`z` parameters or fields, or a local vector, box, or range type, and do not
hand-roll clamp, lerp, saturate, distance, power-of-two, or bit-count logic
that the maths or BCL surface already provides. A project that
needs a maths value but lacks the reference gains the `AlvorKit.Maths`
reference; a missing reference is never a reason to invent a local shape.

## UI Menu Authoring

Before creating or significantly changing an AlvorKit UI menu, read
[MenuAuthoring.md](../MenuAuthoring.md). Menu classes should follow that
single-`Create`-method shape unless a more specific `AGENTS.md` explicitly
allows a different local pattern.

## Dependency Direction

Before adding a project reference, preserve the role boundaries in
`ProjectSplitModel.md`. Pure packages must not reference UI, GL, frontend,
menu, audio, or windowing packages. Frontend packages may depend on
`AlvorKit.Engine.Frontend`. Menus use `AlvorKit.Engine.States` for frame
participation. Executables own desktop startup through `AlvorKit.Engine.Loop`.

## Minimal Direct Dependencies

Declare only the direct project references needed to supply a project's
dependencies. If A references B and B already exposes C transitively, A must
not also reference C, even when A uses C's types directly. Do not repeat
transitive references for documentation or convenience.

Check the evaluated dependency graph when adding or changing references. Keep
it acyclic, remove redundant direct edges, and preserve role boundaries through
the entire transitive graph. Never add a wrong-way dependency just to gain
transitive access to a lower package.

References with distinct build behavior are not interchangeable. For example,
a required analyzer or source-generator reference that does not flow
transitively is not supplied by an ordinary assembly reference. Keep a direct
reference for such behavior only when it is actually required, and document
the reason. Verify the resulting graph with a targeted build.
