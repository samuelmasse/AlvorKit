# Game Scope Organization

AlvorKit game code can be organized around explicit dependency-injection
scopes. Each scope owns a coherent lifetime and a vocabulary of services for
one layer of the game. The type names intentionally carry the scope name as a
prefix: `RootState`, `GameFiles`, `ContentLoader`, `WorldPaths`,
`LevelChunks`, and `PlayerRenderer` all tell the reader where the service
belongs.

This convention keeps large games navigable without creating generic
`Manager` or `Service` names. A constructor should usually read like a small
map of the game layer it participates in.

## Scope Prefixes

Use the scope name as the prefix for services owned by that scope.

```csharp
[Level]
public class LevelChunkStreamer(
    LevelChunks chunks,
    LevelConnections connections,
    WorldClock clock)
{
    public void Run() { }
}
```

The prefix is not cosmetic. It declares the lifetime, cache, and ambient
dependencies used by the service.

Common scope prefix choices:

- `Root`: shared runtime services that live for the host's root lifetime.
- `Game` or `App`: application-wide configuration, logs, resource roots, and
  discovered content.
- `Content`, `Module`, or `Plugin`: loaded gameplay content, registries,
  asset catalogs, and content-defined factories.
- `World`, `Campaign`, or `Save`: one loaded save, campaign, or persistent
  simulation.
- `Level`, `Scene`, `Zone`, or `Dimension`: one loaded playable area inside a
  larger world.
- `Player`, `Client`, or `Avatar`: one player view, controller, or local
  session.
- `Server` or `Host`: server runtime services for a hosted world.

A voxel game might choose `App -> Module -> World -> Dimension -> Player`.
A space game might choose `Game -> Content -> Campaign -> Sector -> Ship`.
The important thing is that the prefix reflects the lifetime and domain.

Each scope has a matching attribute and scope type:

```csharp
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
public class LevelAttribute : InjectorAttribute;

[Level]
public class LevelScope : InjectorScope<LevelAttribute>;
```

In game projects, put those two marker files in a `Scope/` directory, such as
`Scope/LevelAttribute.cs` and `Scope/LevelScope.cs`. They are registration
plumbing rather than primary domain files, so they should not take the most
visible root slots in a project folder. Keep the namespace flat unless the
project already uses folder-based namespaces.

Types that belong to the scope are marked with the matching attribute:

```csharp
[Level]
public class LevelBlocks;

[Level]
public class LevelMeshBuilder(RootCube cube, LevelBlocks blocks);
```

The scope prefix should normally match the attribute. A type named
`LevelMeshBuilder` should be `[Level]`, not `[World]` or `[Root]`.

## Root Scope

`Root` is the reserved prefix for root runtime services. Do not rename
root services just to make them sound more general. The prefix is the signal
that the service is available from the root scope.

Use `AlvorKit.Engine.*` for packages whose primary job is to provide or
compose the application's root runtime. For example, `AlvorKit.Windowing`
provides `Keyboard`, and `AlvorKit.Engine.Frontend` exposes it in the root
scope as `RootKeyboard`. Likewise `AlvorKit.Engine.UI` supplies `RootUi`,
the host's shared UI runtime. Each surface owns a separate `UiRoot` tree.

`AlvorKit.Engine.Root` provides scope identity, files, setup, and unload hooks.
It also supplies shared AlvorKit dependencies for game code, including
`AlvorKit.ECS.Indexed`. Each game scope owns its ECS arenas and indexes.
`AlvorKit.Engine.Root.Host` supplies the FastNoise2 backend. Calling
`RootHost.Start()` creates the injector and root scope and starts logging. The
root and its descendants share one `Log`, `FnGraph`, and `InjectorScopeGraph`.
`AlvorKit.Engine.Frontend` adds scoped window and graphics services.
`AlvorKit.Engine.States` owns the current state and scripts. The desktop host
in `AlvorKit.Engine.Loop` starts the session and dispatches frames.

Examples of root-scope services:

- `RootScope`: the shared runtime scope itself.
- `RootFs`, `RootFiles`: storage access and ordered resource lookup.
- `RootState`: owns the current top-level `State`.
- `RootScripts`: owns long-lived `Script` instances.
- `RootScreen`, `RootCanvas`, `RootKeyboard`, `RootMouse`, `RootInput`: window facades.
- `RootInputActions`, `RootInputPrompts`, `RootControlsMenu`: centralized rebindable input, prompts, and menu controller.
- `RootSprites`, `RootText`: shared 2D rendering helpers.
- `RootFonts`: root-owned fonts, including embedded UI fonts.
- `RootFontPacking`: rendering-time atlas packing across active font collections.
- `RootMetrics`, `RootBackbuffer`, `RootScale`: frame and display helpers.
- `RootCube`, `RootQuadIndexBuffer`: shared rendering geometry resources.

```csharp
[Root]
public class RootHudScript(
    RootCanvas canvas,
    RootHud hud,
    RootHudInput input,
    RootHudDraw draw) : Script
{
    public override Vec2? DrawArea => canvas.Size;

    public override void Frame(double time)
    {
        input.Update(hud);
        hud.Cleanup();
    }

    public override void Draw() => draw.Draw(hud);
}
```

## Startup Setup

Compose optional root features at the executable entry point:

```csharp
RootLoop.RunGlfw<RootLoadState>(new UiSetup());
```

`RootLoop.RunGlfw` owns the root host for the desktop session. Dedicated
server launchers reference `AlvorKit.Engine.Root.Host` and start it directly.

For startup overrides, the optional configuration callback receives the new
`RootScope` before setups run. The engine normally closes the window on an
unhandled exception. A host can disable that behavior by registering
`root.Add(new RootFailSafeConfig { Enabled = false })` in its callback.

Setups run in the supplied order before the boot state is constructed.
`UiSetup` attaches the root-scoped `RootUi` to the update and draw phases.
Game services inject `RootUi ui` to access the default surface, mouse, focus,
scale, and active viewport. Child scopes inherit the same runtime. Code that
selects a surface passes its `UiRoot` or a mount node to its menus, or binds
that tree explicitly in their child scope. Root shutdown releases all the trees.

Menus inject `RootBlendUi` from `AlvorKit.Engine.UI.Blend`. The injector
creates it on first use with `RootUi`, `RootInter`, and `RootGl`.
Games that choose app-specific metrics or app-owned control textures declare
an `[App] AppBlendUi` and inject it in the menus that use that choice.

## Scope Tree

A game normally starts at `RootScope`, enters an application-level scope, then
creates narrower scopes as the game loads content, worlds, levels, players, or
server runtime services.

```mermaid
flowchart TD
    Root["RootScope: engine process"]
    Game["GameScope: application services"]
    Content["ContentScope: loaded content"]
    World["WorldScope: loaded save or session"]
    Level["LevelScope: loaded area"]
    Player["PlayerScope: player session"]
    Server["ServerScope: hosted runtime"]

    Root --> Game
    Game --> Content
    Content --> World
    World --> Level
    Level --> Player
    World --> Server
```

Not every game path needs every scope. A tool might use only
`RootScope -> GameScope`. A dedicated server might use
`RootScope -> GameScope -> ContentScope -> WorldScope -> ServerScope`. A local client
usually adds a level or scene scope plus a player scope once play begins.

## Constructor Order

Primary constructor parameters should be ordered by scope from widest lifetime
to narrowest lifetime. A `[Level]` service that depends on root, world, and
level services should list them in that order: `Root`, then `World`, then
`Level`. A `[Player]` service can continue the chain with `Player` after
`Level`.

```csharp
[Level]
public class LevelSpawnPlanner(
    RootMetrics metrics,
    RootRandom random,
    WorldClock clock,
    WorldMapSize mapSize,
    WorldBiomeCatalog biomes,
    LevelBounds bounds,
    LevelChunks chunks,
    LevelSpawnRules spawnRules,
    LevelSpawnDebugOverlay debugOverlay)
{
    public void Plan() { }
}
```

Within each scope group, put the most general-purpose dependencies first. In
the world group above, `WorldMapSize` is broadly useful state, so it appears
before more specialized catalogs. In the level group, `LevelBounds` and
`LevelChunks` describe the level's basic shape and storage, while
`LevelSpawnRules` and `LevelSpawnDebugOverlay` are narrower feature helpers.

Narrower-scope parameters should appear only when the type itself is in that
narrower scope, or when the type's job is to create, seed, or transition into a
child scope. A world service should not depend on a player service just to keep
an ordering convention; the scope tree still defines what dependencies are
valid.

## Fluent Loading

AlvorKit's injector provides direct scope operations: `Scope<T>()`, `Add`,
`Handler`, `Get<T>()`, and `New<T>()`. It also includes small fluent helpers
for common setup chains: `Run` and `With`. They are extension methods in
`AlvorKit.Injection`, so they preserve the concrete scope type while reading
like part of the scope API.

```csharp
public static class InjectorScopeExtensions
{
    public static T Run<T>(this T scope, Action<T> action) where T : InjectorScope
    {
        action(scope);
        return scope;
    }

    public static T With<T>(this T scope, object instance) where T : InjectorScope
    {
        scope.Add(instance);
        return scope;
    }

    public static T With<T>(this T scope, Func<T, object> create) where T : InjectorScope
    {
        scope.Add(create(scope));
        return scope;
    }
}
```

Use `With` to seed a scope with data that was selected or loaded externally.
Use `Run` for ordered setup steps. The chain returns the same scope, so later
steps can keep adding dependencies, registering handlers, or entering child
scopes.

```csharp
public override void Load() => root.Scope<GameScope>()
    .With(x => new GameContentList(x.Get<GameContentFinder>().Find()))
    .Run(x => x.Scope<GameLoaderScope>()
        .Run(x => x.Get<GameLogLoader>().Run())
        .Run(x => x.Get<GameAssetLoader>().Run()))
    .Run(x => scripts.Add(x.Get<GameScript>()))
    .Run(x => state.Current = x.New<MainMenuState>());
```

The same setup without the fluent helpers is more explicit but equivalent:

```csharp
var game = root.Scope<GameScope>();
game.Add(new GameContentList(game.Get<GameContentFinder>().Find()));

var loader = game.Scope<GameLoaderScope>();
loader.Get<GameLogLoader>().Run();
loader.Get<GameAssetLoader>().Run();

scripts.Add(game.Get<GameScript>());
state.Current = game.New<MainMenuState>();
```

The chain should tell the story in lifetime order:

1. Create the child scope.
2. Seed it with required values.
3. Register scope-local handlers.
4. Run loader scopes.
5. Create or switch to the state that uses the loaded scope.

Keep this setup readable. A load chain is allowed to perform startup side
effects before the final state transition when that is the natural order for the
game. Do not contort ordinary application startup into transactional rollback
code just to cover unrecoverable constructor or loader failures. Add explicit
`try`/`catch` cleanup only when the program is expected to recover and keep
running in-process.

## Loader Scopes

Loader scopes separate setup/teardown objects from the long-lived runtime
scope. `WorldLoaderScope` contains services that load or unload a world, while
`WorldScope` contains the world after it is loaded.

```csharp
var world = content.Scope<WorldScope>()
    .With(paths)
    .With(worldMetadata.Read(paths))
    .Run(x => x.Scope<WorldLoaderScope>()
        .Run(x => x.Get<WorldCoreLoader>().Run())
        .Run(x => x.Get<WorldPersistenceLoader>().Run()));
```

Loader services can depend on their parent scope services. A `LevelLoader` can
consume `LevelChunks`, `LevelPlayerBag`, or other `[Level]` services while
itself being cached in `LevelLoaderScope`.

Game Ents, Ent contexts, arenas, and bags must follow the ownership and
registration contracts in [`ECS.md`](ECS.md). The long-lived scope owns those
objects; its loader scope only performs their ordered registration and setup.

```csharp
[LevelLoader]
public class LevelLoader(
    LevelEntContext context,
    LevelChunkBag chunkBag,
    LevelPlayerBag playerBag)
{
    public void Run()
    {
        context.AddBag(chunkBag);
        context.AddBag(playerBag);
    }
}
```

Use loader scopes for ordered side effects, not for every helper method. A
loader should have a small public surface, usually `Run`, `Start`, `Stop`,
`Load`, or `Unload`.

Loader scopes do not need to make each startup step failure-atomic by default.
For normal boot, content load, or state-entry failures, fail fast and let the
process or root loop shutdown path handle teardown. Reserve compensating
unloaders for normal state transitions, hot reload, recoverable loading errors,
or other flows where the application deliberately continues after a failed
load.

## Child Scope Seeding

When a scope represents a concrete runtime selection, seed it immediately. A
level scope should know which level descriptor it owns before its loaders run.

```csharp
var level = world.Scope<LevelScope>()
    .With(new LevelDescriptor(selectedLevel))
    .With(x => new LevelTerrainSource(
        (ITerrainSource)x.Get(selectedLevel.TerrainSourceType)))
    .With(x => new LevelWeatherSource(
        (IWeatherSource)x.Get(selectedLevel.WeatherSourceType)))
    .Run(x => x.Scope<LevelLoaderScope>()
        .Run(x => x.Get<LevelCoreLoader>().Run())
        .Run(x => x.Get<LevelBackendLoader>().Run())
        .Run(x => x.Get<LevelFrontendLoader>().Run()));
```

Use `With(Func<TScope, object>)` when the seed value depends on services inside
the new scope. This keeps dynamic choices local to the scope being initialized.

## Service Bindings

An ordinary library object can be constructed explicitly and added to an
attributed scope without defining a game-specific subclass or scope attribute:

```csharp
app.Add<TimeProvider>(TimeProvider.System);
```

The registering scope owns the supplied instance. Constructors in that scope
and descendants receive the same object; sibling scopes can register their own
instances. `Add(object)`, `Add<TService>(instance)`, `Add(Type, instance)`, and
`With(instance)` support this explicit ownership. Typed registrations also
expose the concrete instance type, and unmarked service aliases must still be
registered explicitly. Existing scope attributes remain constraints: an
attributed instance must match the registering scope, and an attributed service
alias must match its provider.

Only the supplied object is registered. Its implementation objects and
dependencies are not inspected, registered, or reconstructed. Library
composition should own those objects itself. `New<T>()` rejects these
instance bindings; it cannot recreate the caller's explicit construction.
Unregistered unmarked constructor parameters keep their existing root
resolution behavior. `Bind<TImplementation>()` and injector construction in
attributed scopes still require the matching scope attribute.

Use `Bind<TImplementation>()` when a scope-specific implementation should
provide one or more marked interfaces or abstract base classes. This is useful
for extension points where the constructor should depend on the public contract,
while the scope decides which concrete provider belongs to that lifetime.

```csharp
[Dimension]
public interface DimensionBiomeGeneratorApi
{
    Biome PickBiome(int x, int z);
}

[Dimension]
public abstract class DimensionBiomeGeneratorBase
{
    public abstract Biome PickBiome(int x, int z);
}

[Dimension]
public class DimensionBiomeGenerator(
    WorldBiomeCatalog catalog,
    DimensionClimate climate) : DimensionBiomeGeneratorBase, DimensionBiomeGeneratorApi
{
    public override Biome PickBiome(int x, int z) =>
        catalog.Pick(climate.Sample(x, z));
}
```

Register the concrete implementation once during scope setup:

```csharp
var dimension = world.Scope<DimensionScope>()
    .Run(x => x.Bind<DimensionBiomeGenerator>())
    .With(dimensionDescriptor)
    .Run(x => x.Get<DimensionLoader>().Run());
```

Both marked service surfaces resolve to the same cached implementation:

```csharp
[Dimension]
public class DimensionTerrain(DimensionBiomeGeneratorApi biomes);

[Dimension]
public class DimensionDebugPanel(DimensionBiomeGeneratorBase biomes);
```

Automatic binding only includes service surfaces that are themselves marked with
the same scope attribute as the implementation. It does not infer an unmarked
interface through a marked abstract base class, and it does not bind interfaces
or base classes that have no scope attribute.

Use `Bind(instance)` when the provider was already created outside the scope,
and use explicit `Bind<TService, TImplementation>()` or `Add<TService>()` for
unmarked contracts that should still resolve through a service type. Explicit
service bindings are exact, so bind each unmarked service surface that
constructors are allowed to request.

## States And Scripts

`State` is the top-level mode currently owned by `RootState`. Assigning
`RootState.Current` unloads the previous state and loads the new one.

```csharp
[Level]
public class LevelEnterAction(RootState state, LevelScope scope)
{
    public void Run(Ent playerEnt)
    {
        scope.Scope<PlayerScope>()
            .With(new PlayerEnt(playerEnt))
            .Run(x => x.Get<PlayerMetrics>().Start())
            .Run(x => state.Current = x.New<PlayerExplorationState>());
    }
}
```

Use `Get<T>()` for cached services owned by a scope. Use `New<T>()` for states,
menus, one-shot actions, or other objects that should be constructed fresh.

`Script` is for long-lived frame/update behavior that runs alongside the
current state. Add scripts through `RootScripts` when a system must stay alive
across state transitions.

```csharp
scripts.Add(game.Get<GameScript>());
scripts.Add(root.Get<RootHudScript>());
```

## Scoped Facades

Scoped facades are useful when a narrower scope should expose a parent resource
under a narrower type. For example, a rendering stack can narrow root graphics
access as scopes become more specific:

```csharp
[Root]
public class RootGraphics(GlLayer gl)
{
    public GlLayer GL => gl;
}

[Game]
public class GameGraphics(RootGraphics graphics)
{
    public GlLayer GL => graphics.GL;
}

[World]
public class WorldGraphics(GameGraphics graphics)
{
    public GlLayer GL => graphics.GL;
}

[Level]
public class LevelGraphics(WorldGraphics graphics)
{
    public GlLayer GL => graphics.GL;
}

[Player]
public class PlayerGraphics(LevelGraphics graphics)
{
    public GlLayer GL => graphics.GL;
}
```

This style avoids passing the whole parent scope into rendering services. A
`PlayerRenderer` can request `PlayerGraphics`, while level mesh transfer code
can request `LevelGraphics`.

## Controls

Define prioritized contexts and rebindable actions on `RootInputActions`
during application initialization, and expose the zero-allocation action
handles (`DigitalAction`, `AxisAction`, `Vector2Action`) through a scoped
input service:

```csharp
[Game]
public class GameControls
{
    public InputContext Gameplay { get; }
    public Vector2Action Move { get; }
    public DigitalAction Jump { get; }
    public DigitalAction Sprint { get; }

    public GameControls(RootInputActions actions)
    {
        Gameplay = actions.DefineContext("Gameplay", InputPriority.Gameplay);
        Move = actions.DefineVector2("Gameplay", "Move", "Move", InputBinding.Wasd(), InputBinding.Stick(GamepadStick.Left));
        Jump = actions.DefineDigital("Gameplay", "Jump", "Jump", InputBinding.Key(Keys.Space), InputBinding.Gamepad(GamepadButtons.A));
        Sprint = actions.DefineDigital("Gameplay", "Sprint", "Sprint", InputBinding.Modifier(InputModifierMask.Shift));
    }
}

[Player]
public class PlayerMovement(GameControls controls)
{
    public void Update(double time)
    {
        var dir = controls.Move.Value;
        if (controls.Jump.WasPressed)
        {
            // Trigger jump.
        }
    }
}
```

Attach `new InputConfigSetup(paths.ControlsConfigPath)` in the release
launcher (`src/<Game>/Program.cs`) using `GameUserPaths` so user overrides
persist in `Documents/My Games/<Game>/controls.toml`, while keeping `.Dev`
launchers defaults-only. See [`InputAndControls.md`](InputAndControls.md).

## Unloading

Teardown is explicit and usually runs through loader scopes again. This keeps
unload ordering visible and lets unloaders resolve the same scoped resources as
loaders.

```csharp
foreach (var level in worldLevels.Loaded)
{
    var loader = level.Scope<LevelLoaderScope>();
    loader.Get<LevelFrontendUnloader>().Run();
    loader.Get<LevelBackendUnloader>().Run();
    loader.Get<LevelCoreUnloader>().Run();
}

var worldLoader = world.Scope<WorldLoaderScope>();
worldLoader.Get<WorldFrontendUnloader>().Run();
worldLoader.Get<WorldPersistenceUnloader>().Run();
worldLoader.Get<WorldCoreUnloader>().Run();
```

Unload in the opposite conceptual order from load: player-facing/frontend
systems first, backend or persistence systems next, core ownership last.

## Practical Rules

- Keep the scope prefix on services that belong to a scope. `RootText` and
  `LevelChunks` are clearer than `TextService` or `ChunkManager`.
- Put each game scope's `*Attribute` and `*Scope` marker files in a `Scope/`
  directory.
- Use `Root*` only for engine root-scope services.
- Pick domain-specific scope names. `Level`, `Scene`, `Ship`, `Match`, and
  `Player` are all better than generic tiers when they match the game.
- Order primary constructor parameters by scope from widest to narrowest, and
  order dependencies within each scope from most general-purpose to most niche.
- Use child scopes to model real lifetimes, not folders or namespaces.
- Use loader scopes for ordered setup and teardown.
- Seed scopes with `With` before running loaders when using the fluent helper.
- Use `Run` to make side effects visible in the loading chain.
- Inject services directly by constructor. Pass a scope only to code whose job
  is to create child scopes, seed them, or switch states.
- Prefer `New<T>()` for transient states, menus, and one-shot objects.
- Prefer `Get<T>()` for cached scoped services.
- Keep pure gameplay packages free of `AlvorKit.Input` and `AlvorKit.Windowing`
  references; translate actions into plain simulation intent structs at the
  frontend/player boundary.
