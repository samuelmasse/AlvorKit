# Alvor Starter

Alvor Starter is an AlvorKit game scaffold. It references the sibling
`../AlvorKit` checkout directly and starts with:

- a low-level OpenGL color triangle,
- direct `RootSprites` sprite-batch drawing,
- a Blend UI menu with a click counter.

The project split follows `../AlvorKit/docs/ProjectSplitModel.md`:

- `AlvorStarter.App`: pure app scope and app state,
- `AlvorStarter.App.Frontend`: GL, sprite drawing, and client presentation,
- `AlvorStarter.Menus`: menu UI, menu styling, and state glue,
- `AlvorStarter`: console-free (`WinExe`) release executable,
- `scripts/AlvorStarter.Dev`: console (`Exe`) development executable with AlvorBridge live inspection.

Drop a square `res/Icon.png` (recommended 256×256+) to customize the game icon; when omitted, builds automatically apply AlvorKit's built-in icon.

`UiSetup` attaches the shared `RootUi` runtime to the window loop. Menus inject
`RootBlendUi bl` and use `bl.S` for standard recipes. The engine provides the
shared Inter fonts and owns the control textures for the root lifetime. Add
an `AppStyle s` collaborator when the game needs custom styling.

The engine loop registers an `AlvorKit.Logging.Log` before the root state loads,
so any app scope can inject the same application log. See
`../AlvorKit/docs/Logging.md` for custom and headless hosting.

Keep the split real in `.csproj` files. Pure packages should not reference UI,
OpenGL, windowing, audio, menu, or frontend packages. Frontend packages should
use `AlvorKit.Engine.Frontend`. Menus use the state and script APIs supplied by
`AlvorKit.Engine.States`. The executable starts the host through `AlvorKit.Engine.Loop`.

Game Ents must use AlvorKit ECS. Before adding players, enemies,
projectiles, items, chunks, or other mutable simulated objects, read
`../AlvorKit/docs/ECS.md` for component declaration, Ent ownership, Indexed
bags and hooks, iteration, and teardown.

Run the development client (console + AlvorBridge) from the repository root:

```powershell
dotnet run --project scripts\AlvorStarter.Dev
```

Run the console-free release client:

```powershell
dotnet run --project src\AlvorStarter -c Release
```

For visual automation, read `../AlvorKit/docs/AlvorSense.md` and run:

```powershell
dotnet run --project ..\AlvorKit\scripts\AlvorKit.Script.AlvorSense -- start --id AlvorStarter --project scripts\AlvorStarter.Dev --workdir .
```

## Repository solution

Initialize the new Git repository, then generate the gitignored solution before opening it:

```powershell
git init
dotnet run --project ../AlvorKit/scripts/AlvorKit.Script.Solution -- --repo-root .
```

Add `--watch` for continuous updates. The output uses the checkout directory name.
See [the solution workflow](../AlvorKit/docs/Solutions.md).
