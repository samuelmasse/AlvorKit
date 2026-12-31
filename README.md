<p align="center">
  <img src="res/icons/AlvorKit.png" alt="AlvorKit" width="128" />
</p>

<h1 align="center">AlvorKit</h1>

<p align="center">
  <a href="https://github.com/samuelmasse/AlvorKit/actions/workflows/dotnet.yml"><img src="https://github.com/samuelmasse/AlvorKit/actions/workflows/dotnet.yml/badge.svg" alt=".NET CI" /></a>
  <a href="https://github.com/samuelmasse/AlvorKit/actions/workflows/linter.yml"><img src="https://github.com/samuelmasse/AlvorKit/actions/workflows/linter.yml/badge.svg" alt="Lint" /></a>
  <img src="https://img.shields.io/badge/.NET-11-512BD4" alt=".NET 11" />
  <a href="LICENSE"><img src="https://img.shields.io/badge/License-MIT-blue" alt="MIT License" /></a>
</p>

AlvorKit is an AI-native C# / .NET 11 game engine and runtime toolkit built on Vulkan 1.3, OpenGL, build-time Slang shaders, source-generated ECS and UI, CoreCLR runtime method interception, and native agent automation tooling across Windows, Linux, and macOS.

It separates pure game simulation from Vulkan, OpenGL, audio, and windowing frontends through explicit dependency scopes, so games and emulators built on AlvorKit can run headlessly at thousands of tics per second and be driven, inspected, evaluated, and hot-patched live by humans or coding agents.

| `AlvorKit.UI.Blend` + `AlvorKit.FastNoise2.Graph` (`NoiseLab`)        | `AlvorKit.Ranges` interactive allocator visualizer (`0 B` managed op) |
| :-------------------------------------------------------------------- | :-------------------------------------------------------------------- |
| ![Noise Lab Terrain Demo](docs/images/noiselab-terrain.png)           | ![Ranges Allocator Visualizer](docs/images/ranges-visualizer.png)     |
| **Vulkan 1.3 + build-time Slang shaders (SPIR-V, Metal, WGSL, DXIL)** | **3D skeletal `.glb` animation + `AlvorKit.UI.Blend` inspector**      |
| ![Vulkan Slang Shaders Demo](docs/images/vulkan-shaders-sunset.png)   | ![Azure Tentacle Demo](docs/images/azure-tentacle.png)                |

https://github.com/user-attachments/assets/e02d0fc8-3c89-4300-96a5-5a80f60cc9b3

_60 fps showcase reel recorded with AlvorSense: NoiseLab (Blend UI + FastNoise2), Ranges allocator visualizer, Vulkan 1.3 + build-time Slang shaders, Azure Tentacle skeletal animation, an autonomous AlvorSense visual solve, and a live AlvorBridge Debug EnC hot patch (Gen 0 -> Gen 1, zero restart)._

## Built for AI-assisted development

Most game engines treat interactive rendering and live state as an opaque desktop window that only a human with a mouse can test. AlvorKit builds deterministic offscreen control, white-box live inspection, scoped C# evaluation, and Edit-and-Continue hot patching directly into the engine loop.

### AlvorBridge (live observatory, scoped C# eval, and live hot patching)

`AlvorKit.Bridge`, `AlvorKit.Bridge.Generator`, `AlvorKit.Engine.Bridge`, and `AlvorKit.Script.AlvorBridge` expose a loopback HTTP/SSE server and an embedded React 19 **Live Observatory** (`Scopes`, `Ents`, `Spatial`, `UI Debugger`, `GPU`, `Perf`, `Actions`, `Snapshots`, `Diff`, `Patches`, `Logs`) on every `.Dev` client while staying stripped out of release `WinExe` builds.

| Live `Scopes` and `Ent` inspector (`Patched gen 1`)            | Live `UI Debugger` (720p live frame, wireframes, box model, tree) |
| :------------------------------------------------------------- | :---------------------------------------------------------------- |
| ![AlvorBridge Ent Inspector](docs/images/alvorbridge-ents.png) | ![AlvorBridge UI Debugger](docs/images/alvorbridge-ui.png)        |

- **Live inspection and mutation:** Browse active DI scopes, search and filter live `Ents`, inspect GPU layers and perf timings, or edit component fields and trigger game-registered actions on the fly.
- **Scoped Roslyn C# `eval`:** Compile and execute arbitrary C# snippets injected directly into any live scope (`RootScope`, `WorldScope`, `LevelScope`), including an out-of-band frozen lane when the main frame loop stalls.
- **Live Debug Edit-and-Continue hot patching:** Edit a `.cs` method body on disk and apply the Roslyn EnC delta straight into the running process at a frame safe-point (`POST /api/patch`) after verifying exact PE and PDB SHA-256 hashes, with zero restart and full state preserved.

| Before hot patch (`Gen 0`, `Clicks: 1`)                   | After live `patch apply` (`Gen 1`, zero restart, `Clicks: 1`) |
| :-------------------------------------------------------- | :------------------------------------------------------------ |
| ![Before Live Hot Patch](docs/images/hotpatch-before.png) | ![After Live Hot Patch](docs/images/hotpatch-after.png)       |

```powershell
# Launch editable Debug session through AlvorSense (verifies PE/PDB hashes + MVID)
dotnet run --project scripts/AlvorKit.Script.AlvorSense -- start `
  --id live-dev --editable-project scripts/MyGame.Dev/MyGame.Dev.csproj

# Run ad-hoc C# directly inside a live DI scope
dotnet run --project scripts/AlvorKit.Script.AlvorBridge -- eval `
  --session MyGame.Dev --scope WorldScope --inject 'WorldEnts ents' `
  --code 'output.Value("count", ents.Count);'

# Edit a method body on disk, then hot-patch the live running process
dotnet run --project scripts/AlvorKit.Script.AlvorBridge -- patch apply `
  --session MyGame.Dev src/MyGame.App.Frontend/AppSpriteScene.cs
# -> { "ok": true, "state": "applied", "generation": 1, "methodName": "AppSpriteScene.Draw", "restartRequired": false }
```

See [docs/AlvorBridge.md](docs/AlvorBridge.md) and [docs/AgentLiveDevelopment.md](docs/AgentLiveDevelopment.md).

### AlvorSense (deterministic offscreen visual harness)

`AlvorKit.Windowing.Agent` and `AlvorKit.Script.AlvorSense` run any AlvorKit game or demo offscreen in a persistent background session with silent audio and zero interference with your real mouse or desktop windows.

- **Exact simulated time:** Send `updates 50 0.016` and the game executes exactly 50 fixed updates of `0.016` seconds, then pauses cleanly while you inspect frames or logs.
- **Full input simulation:** Inject keyboard, mouse move/click/drag/wheel, text, clipboard, file drops, and synthetic gamepads.
- **Screenshots and frame-locked video:** Capture PNG screenshots or record synchronized H.264/MP4 (+ AAC audio), lossless FFV1 MKV (+ PCM), or GIF video through `AlvorKit.Video` alongside a frame-indexed `.events.jsonl` timeline.

```powershell
dotnet run --project scripts/AlvorKit.Script.AlvorSense -- start --id demo --project demos/AlvorKit.Script.AlvorSense.Demo
@'
key D down
updates 15 0.016
key D up
drag 690 306 855 306 25 0.016
text KIT
record-start out/demo.mp4 --fps 60 --profile review --audio
updates 120 0.016
record-stop
screenshot out/after.png
'@ | dotnet run --project scripts/AlvorKit.Script.AlvorSense -- send --id demo
```

See [docs/AlvorSense.md](docs/AlvorSense.md) for commands and session workflows.

### Pure simulation vs. frontend scope isolation

AlvorKit organizes application lifetimes through `InjectorScopeGraph` (`Root -> App -> World -> Level`) with symmetric loaders and unloaders. Pure packages hold rules, ECS `Ents`, physics, and state without referencing Vulkan, OpenGL, audio, windowing, or UI. Frontends attach cleanly on top. That split lets regression suites and agents run full deterministic simulations headlessly before ever opening a graphics device.

See [docs/ProjectSplitModel.md](docs/ProjectSplitModel.md) and [docs/GameScopeOrganization.md](docs/GameScopeOrganization.md).

## Source-generated ECS (sparse, archetypal, and indexed)

`AlvorKit.ECS`, `AlvorKit.ECS.Indexed`, and `AlvorKit.ECS.Generator` implement a zero-reflection, zero-boxing ECS that lets you choose the right storage and observation model per component and per arena instead of forcing every system into one layout:

- **Hybrid sparse and archetypal storage on the same `Ent`:** Mark hot properties with `[Archetypal]` inside a `[Components]` interface to pack them into contiguous typed columns with chunk `Span<T>`, generated per-query `Rows()` enumerators, and `Vector256` SIMD traversal (with unbounded registered component counts, not capped by a 64-bit bitmask). Unmarked fields stay in sparse pages on the very same `Ent`.
- **Non-indexed vs. indexed arenas:** Use `EntArena` when you want raw creation and iteration throughput. Opt into `EntIdxArena` and `EntIdxContext` (`AlvorKit.ECS.Indexed`) for synchronous `OnWrite` / `OnChange` reactions (`readonly ref struct EntChange<T>`), maintained external indexes (`AddIndex` for ID, spatial, dirty, or replication maps updated strictly before reactions), boolean bags (`EntIdxBag`), gated bags (`EntIdxGatedBag<IsProjectile, IsReady>` so half-initialized `Ents` never leak into systems), and pre-teardown `OnClearing` / `OnDisposing` hooks. Handles remain 16-byte `unmanaged` value types with zero finalizers.
- **Multi-arena concurrency:** Archetypal rows and component columns partition by `allocId`, allowing separate owning threads to read and write the same archetype group on distinct arenas concurrently.

```csharp
[Components]
public interface IMotionComponents
{
    string Name { get; set; } // Sparse storage (supports Indexed hooks and bags)

    [Archetypal]
    Vec3 Position { get; set; } // Contiguous archetypal column (span + SIMD queries)
}

using var context = new EntIdxContext();
var projectiles = new EntIdxGatedBag<Components.IsProjectile, Components.IsReady>();
context.AddGatedBag(projectiles);
context.OnChange<int, Components.Health>((ent, in change) => ent.IsScratched = true);

using var arena = new EntIdxArena(context);
var rocket = arena.Alloc().Mutate()
    .Name("rocket")
    .Health(10)
    .IsProjectile(true)
    .IsReady(true)
    .Ent;
```

### Benchmark comparison across 10 C# ECS frameworks

`bench/AlvorKit.ECS.Bench.Comparison` benchmarks both **AlvorKit Archetypal** and **AlvorKit Sparse** against 9 established C# ECS frameworks (`Arch`, `DefaultEcs`, `Entitas`, `Fennecs`, `Flecs.NET`, `Frent`, `Friflo.Engine.ECS`, `Morpeh`, and `Svelto.ECS`) across 7 workloads (`Create1/2/3`, `Update1/2/3`, `Mixed`, 100,000 matching `Ents`, Scalar and SIMD, 200 parameterized cases) with timed allocation tracking and an offline HTML heatmap report:

![AlvorKit ECS Benchmark Heatmap](docs/images/ecs-benchmark-heatmap.png)

_Scalar workloads at 100,000 matching `Ents` on `.NET 11.0.1` (`AlvorKit / Archetypal` hits `1.00x` at `0.298 ns/Ent` and `0 B/Ent` on `Update 1` and `Update 3` and `1.06x` on `Mixed`, `AlvorKit / Sparse` hits `1.00x` on `Create 1` and `Create 2`, and `Query_SIMD` reaches `4.38B Ent/s` on `Mixed` with `0 B/Ent`). See [bench/AlvorKit.ECS.Bench.Comparison/README.md](bench/AlvorKit.ECS.Bench.Comparison/README.md) for methodology, independent-process studies, and reproduction commands._

See [docs/ECS.md](docs/ECS.md), [docs/ECS.Archetypal.md](docs/ECS.Archetypal.md), and [docs/ECS.Indexed.md](docs/ECS.Indexed.md).

## Architecture and core systems

```mermaid
flowchart TD
    Loop["Engine.Loop<br/>Window + Input"] --> Root["Engine.Root<br/>Scopes + ECS"]
    Loop --> Gfx["Vulkan / GL<br/>Slang shaders"]
    Loop --> Ui["UI + Blend<br/>Source-gen UI"]
    Loop --> Bridge["AlvorBridge<br/>Eval + Patch"]
    Loop --> Sense["AlvorSense<br/>Offscreen run"]
    Root --> Core["Maths + Ranges<br/>Noise + Audio"]
```

AlvorKit spans 55 source packages, 27 tooling scripts, 12 native library packages, 61 test projects, 8 benchmark suites, and 32 runnable demos.

| Area                               | Key packages                                                                                                      | What it provides                                                                                                                                                                                                                                                                                                             |
| :--------------------------------- | :---------------------------------------------------------------------------------------------------------------- | :--------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| **Graphics & shaders**             | `AlvorKit.Vulkan.Layer`, `AlvorKit.OpenGL.Layer`, `AlvorKit.ShaderCompiler`, `AlvorKit.Graphics2D.*`              | Vulkan 1.3 (with bundled MoltenVK for macOS), OpenGL with allocation-free maths overloads, MSBuild build-time Slang compilation to SPIR-V / Metal / WGSL / DXIL with zero runtime `slang.dll`, 2D rendering, and FreeType fonts.                                                                                             |
| **Source-generated ECS**           | `AlvorKit.ECS`, `AlvorKit.ECS.Indexed`, `AlvorKit.ECS.Generator`                                                  | Archetypal and arena-indexed ECS with source-generated typed `Ent` components, handles, observed mutations, hooks, and maintained bags with zero reflection or boxing.                                                                                                                                                       |
| **Retained UI & Blend**            | `AlvorKit.UI`, `AlvorKit.UI.Generator`, `AlvorKit.UI.Blend`, `AlvorKit.Engine.UI.Blend`                           | Source-generated reactive UI tree plus a styled dark desktop/tool widget kit (`Blend`) with scroll views, dropdowns, sliders, text fields, popups, controls remapping, and perf overlays.                                                                                                                                    |
| **Maths, ranges & noise**          | `AlvorKit.Maths`, `AlvorKit.Ranges`, `AlvorKit.Spatial`, `AlvorKit.Hashing`, `AlvorKit.FastNoise2.Graph`          | Generated vector, matrix, box, and interval primitives (`MathsGen`), zero-allocation range/memory allocators, spatial indexing, deterministic hashing, and typed FastNoise2 procedural graphs.                                                                                                                               |
| **Audio, video & I/O**             | `AlvorKit.Audio`, `AlvorKit.Video`, `AlvorKit.Input`, `AlvorKit.Config`, `AlvorKit.Logging`, `AlvorKit.Packaging` | Spatial miniaudio playback, FFmpeg video/audio encoding and decoding, rebindable KBM/trackpad/gamepad action contexts, layered CLI/env/TOML config (`SteamLibraryLocator`), structured logging, and single-file cross-platform packaging.                                                                                    |
| **CoreCLR interception & mocking** | `AlvorKit.Interception`, `AlvorKit.Interception.CoreClr`, `AlvorKit.Mocking.*`                                    | Native C++ CoreCLR profiler (`native/interception-profiler`) enabling zero-allocation exact-ABI `calli` interception of concrete, static, constructor, field, and struct targets in live optimized processes, backing zero-interface mocking.                                                                                |
| **Native bindings pipeline**       | `AlvorKit.Script.Bindgen`, `AlvorKit.Script.NativeBuild`, `AlvorKit.Script.BindingAbi`                            | Automated C-header (Clang), OpenGL XML, and Vulkan XML binding generators plus cross-platform native builds for 12 C/C++ libraries (`glfw`, `vulkan`, `moltenvk`, `opengl`, `slang`, `freetype`, `miniaudio`, `fastnoise2`, `ffmpeg`, `nfde`, `trampoline`, `interception-profiler`) published via NuGet Trusted Publishing. |

### CoreCLR method interception and zero-interface mocking

`AlvorKit.Interception.CoreClr` and `AlvorKit.Mocking` use a native C++ CoreCLR profiler (`native/interception-profiler`) with exact-ABI `calli` dispatch so tests can mock concrete non-virtual classes, sealed types, or static calls directly in live optimized CoreCLR processes while untouched instances execute original IL with zero managed allocation:

```csharp
[TestClass]
public class CheckoutServiceTests : MockedTest<CheckoutService>
{
    [Mock] private readonly InventoryStore store = null!; // Concrete non-virtual class

    [TestMethod]
    public void PlaceOrder_ReservesStock()
    {
        Mock.When(() => store.ComputeTotal(10, 4)).Return(40);
        Mock.When(() => store.Reserve("ITEM-7", 4)).DoNothing();

        Assert.AreEqual(40, Sut.PlaceOrder("ITEM-7", 10, 4));
        Mock.Verify(() => store.Reserve("ITEM-7", 4)).Once();
    }
}
```

## Native stack and generated bindings

AlvorKit does not depend on third-party C# graphics or media wrapper packages. Wrapper libraries often lag behind upstream C/C++ releases, get abandoned, or ship opinionated abstractions and opaque prebuilt binaries. Instead, AlvorKit owns its entire native and binding stack end to end:

- **Pinned upstream sources, built reproducibly:** Every native dependency is pinned to an exact upstream release tag or Khronos registry commit under `native/<lib>/`, built from source across Windows, Linux, and macOS via `AlvorKit.Script.NativeBuild` with strict shared-library dependency allowlists in `native-build.yml`.
- **Generated thin C# bindings with ABI checks:** `AlvorKit.Script.Bindgen` generates strongly typed C# APIs and P/Invoke backends directly from Clang C headers, Khronos `vk.xml`, and Khronos `gl.xml` (including official OpenGL reference documentation), verified by `AlvorKit.Script.BindingAbi` and published through NuGet Trusted Publishing.
- **Seamless upgrades at any time:** Moving to a newer Vulkan spec, Slang compiler, FFmpeg, MoltenVK, GLFW, FreeType, or FastNoise2 release is bumping the pinned tag, running `NativeBuild` and `Bindgen`, diffing the generated C# output (`--output-root`), and publishing a new package revision without waiting on external maintainers. Consumers use published `.nupkg` versions by default (`AlvorKit.Packages.props`) and switch automatically to local generated projects under `out/bindgen` during binding development.

### Runtime and pinned native stack

Built on **`.NET 11` (`11.0.100`)** with Roslyn source generators (`ECS.Generator`, `UI.Generator`, `Bridge.Generator`) and `MathsGen`.

| Component                     | Pinned upstream version               | Build and binding pipeline                                               | Role in stack                                                                                          |
| :---------------------------- | :------------------------------------ | :----------------------------------------------------------------------- | :----------------------------------------------------------------------------------------------------- |
| **Vulkan**                    | API `1.3` (`Vulkan-Docs v1.4.363`)    | Khronos `vk.xml` -> `AlvorKit.Vulkan`                                    | Primary GPU API (`VK_KHR_surface`, `swapchain`, `debug_utils`, `portability_enumeration`).             |
| **MoltenVK**                  | `1.4.2`                               | Built from source (`osx-arm64`, `osx-x64`)                               | Runs Vulkan 1.3 on macOS over Metal with no system Vulkan SDK install required.                        |
| **Shader Slang**              | `2026.23`                             | Built from source (`slang-compiler`, `slang-glslang`, Win/Linux/macOS)   | Build-time Slang compilation to SPIR-V, Metal, WGSL, and DXIL with zero runtime `slang.dll`.           |
| **OpenGL**                    | Core `4.6` (`OpenGL-Registry` pinned) | Khronos `gl.xml` + `OpenGL-Refpages` -> `AlvorKit.OpenGL`                | Secondary GPU backend with typed enum groups and allocation-free `AlvorKit.OpenGL.Maths` overloads.    |
| **GLFW**                      | `3.4`                                 | CMake shared build + Clang C headers -> `AlvorKit.GLFW`                  | Cross-platform windowing, monitors, input, and Vulkan/OpenGL surfaces.                                 |
| **FFmpeg**                    | `7.1.6` (stripped LGPL-2.1)           | Custom Ninja/CMake build + `alvor_ffmpeg` C facade -> `AlvorKit.FFmpeg`  | Hardware H.264/HEVC (`MF`, `VideoToolbox`, `VA-API`), lossless FFV1 MKV, GIF, Bink 1, AAC/Opus/Vorbis. |
| **miniaudio**                 | `0.11.25`                             | Custom CMake build + C shim -> `AlvorKit.MiniAudio`                      | Low-latency cross-platform audio playback and deterministic offline audio capture (`AlvorKit.Audio`).  |
| **FreeType**                  | `2.14.3`                              | Minimal CMake build (no zlib/png/harfbuzz/brotli) -> `AlvorKit.FreeType` | Font rasterization (`AlvorKit.Graphics2D.Fonts`).                                                      |
| **FastNoise2**                | `1.1.1`                               | CMake build (`FastSIMD` dispatch, strict FP) -> `AlvorKit.FastNoise2`    | SIMD procedural noise backing typed `AlvorKit.FastNoise2.Graph` (`FnGraph`).                           |
| **nativefiledialog-extended** | `1.3.0`                               | CMake shared build (Win32 / Cocoa / D-Bus) -> `AlvorKit.NFDe`            | Native OS open, save, and folder picker dialogs.                                                       |

### Hand-authored native C / C++ components

In addition to upstream C/C++ builds, AlvorKit builds and ships its own native C and C++ code directly inside `native/`:

- **`native/interception-profiler` (`v0.4.0`, CoreCLR `v10.0.9` headers):** Native C++ `ICorProfilerCallback` CoreCLR ReJIT backend (`win-x64`, `linux-x64`, `linux-arm64`, `osx-arm64`) with a versioned C ABI (`alvorkit_interception_profiler.h`) and generated bindings. Catalogs modules by MVID and exact signature hash, requests ReJIT on target methods and existing inliners, and restores original IL on teardown.
- **`native/trampoline` (zero-CRT Windows x64 C stub):** Tiny custom launcher compiled in both `/SUBSYSTEM:CONSOLE` and `/SUBSYSTEM:WINDOWS` variants for `AlvorKit.RunSnapshot.targets`. Reads the active snapshot pointer from `<LaunchDir>\.current` so running apps never lock `bin/` against concurrent builds, and `WinExe` builds never flash a console window while still attaching cleanly when run from a terminal.
- **`native/ffmpeg/src` (`alvor_ffmpeg` C facade) and `native/miniaudio/src` (C shim):** Narrow, hand-written C facades that keep the generated P/Invoke boundary small, explicit, and insulated from upstream internal struct churn across library upgrades.

## Sibling repository workflow (engine as live source)

AlvorKit intentionally splits how native code and engine C# code are consumed. Heavy C/C++ native runtimes and generated raw bindings are published as pinned NuGet packages, so cloning a game only requires the `.NET 11` SDK (no CMake, Clang, Ninja, or Vulkan SDK install). The C# engine itself is consumed directly as a sibling source checkout next to each game repository:

```text
workspace/
â”œâ”€â”€ AlvorKit/
â””â”€â”€ MyGame/
```

Games reference `../AlvorKit/src/...` via `ProjectReference` rather than an opaque precompiled engine binary. When a game needs a new UI widget, shader helper, windowing behavior, or profiler hook, you or a coding agent edit `AlvorKit` directly in the same solution and rebuild in one pass instead of building game-local workarounds or waiting on package releases. Keeping each game as a sibling repository rather than a monorepo or submodule keeps Git histories, CI workflows, and licensing independent while keeping the engine completely transparent.

Scaffold a new sibling game repository (pre-wired with release `WinExe`, `AlvorBridge`-enabled `.Dev`, single-file `.Package` scripts, and CI) with `AlvorKit.Script.NewGame`:

```powershell
dotnet run --project scripts/AlvorKit.Script.NewGame -- MyGame
```

Then run `AlvorKit.Script.Solution` from the game directory to generate a gitignored `MyGame.slnx` containing the game and every evaluated `AlvorKit` project dependency.

## Built with AlvorKit

| [ArenaRE](https://github.com/samuelmasse/ArenaRE) â€” The Elder Scrolls: Arena (`0`-diff DOS + 16:9 Vulkan 1.3)                                                | [DoomRE](https://github.com/samuelmasse/DoomRE) â€” Vanilla DOOM v1.9 (`0`-desync demos + Vulkan 1.3 + UDP)                                   |
| :------------------------------------------------------------------------------------------------------------------------------------------------------------- | :-------------------------------------------------------------------------------------------------------------------------------------------- |
| [![ArenaRE](https://raw.githubusercontent.com/samuelmasse/ArenaRE/main/docs/images/solitude-modern.png)](https://github.com/samuelmasse/ArenaRE)               | [![DoomRE](https://raw.githubusercontent.com/samuelmasse/DoomRE/main/docs/images/e1m1-modern.png)](https://github.com/samuelmasse/DoomRE)     |
| **[SuperRombadil](https://github.com/samuelmasse/SuperRombadil) â€” SNES emulator (8 coprocessors, `0 B/op`)**                                                 | **[Rombadil](https://github.com/samuelmasse/Rombadil) â€” Cycle-accurate NES emulator + 6502 toolchain**                                      |
| [![SuperRombadil](https://raw.githubusercontent.com/samuelmasse/SuperRombadil/main/docs/images/game-chrono.png)](https://github.com/samuelmasse/SuperRombadil) | [![Rombadil](https://raw.githubusercontent.com/samuelmasse/Rombadil/main/docs/images/game-smb3.png)](https://github.com/samuelmasse/Rombadil) |

- **[ArenaRE](https://github.com/samuelmasse/ArenaRE):** Complete reimplementation of _The Elder Scrolls: Arena_ (CD-ROM v1.07) with 0-diff Classic DOS TAS parity, live `F5`/`F6`/`F7` switching to a native-resolution 16:9 Vulkan 1.3 renderer and rebuilt UI, and dual YM3812 OPL2 / General MIDI audio.
- **[DoomRE](https://github.com/samuelmasse/DoomRE):** Bit-exact vanilla DOOM v1.9 reimplementation verified across all 132 official maps and 6 full-game DSDA TAS runs, with Classic `320x200` and Modern Hor+ Vulkan 1.3 renderers, OPL2 synthesis, and deterministic UDP lockstep multiplayer.
- **[SuperRombadil](https://github.com/samuelmasse/SuperRombadil):** Zero-allocation (`0 B/op`) SNES emulator implementing the 65C816 CPU, Modes 0-7 PPU, SPC700 + S-DSP audio, 8 enhancement chip families (`Super FX`, `SA-1`, `DSP-1/2/4`, `CX4`, `S-DD1`, `SPC7110`, `OBC-1`), and a Vulkan 1.3 couch UI.
- **[Rombadil](https://github.com/samuelmasse/Rombadil):** Cycle-accurate NES emulator passing `nestest` and Blargg PPU/APU/palette test suites with 20+ mappers (`MMC5`, `VRC6`, `Sunsoft 5B` expansion audio), `Blip` audio synthesis, Vulkan 1.3 couch UI, and standalone `rombadilasm` / `rombadil6502` tools.

## Quick start

Install the `.NET 11` SDK and a Vulkan 1.3 or OpenGL driver. `AlvorKit.slnx` is gitignored and generated from the project graph:

```powershell
# Generate AlvorKit.slnx and build
dotnet run --project scripts/AlvorKit.Script.Solution -- --repo-root .
dotnet build AlvorKit.slnx

# Run interactive engine demos
dotnet run --project demos/AlvorKit.UI.Blend.Demo.NoiseLab
dotnet run --project demos/AlvorKit.Ranges.Demo.Visualizer
dotnet run --project demos/AlvorKit.Engine.Demo.VulkanShaders
dotnet run --project demos/AlvorKit.OpenGL.Demo.AzureTentacle
```

## Documentation

| Guide                                                          | Topic                                                                                               |
| :------------------------------------------------------------- | :-------------------------------------------------------------------------------------------------- |
| [docs/Development.md](docs/Development.md)                     | Local Bindgen and MathsGen modes, linting, unit test coverage, native builds, and NuGet publishing. |
| [docs/AlvorSense.md](docs/AlvorSense.md)                       | Offscreen deterministic input, screenshots, and video recording harness.                            |
| [docs/AlvorBridge.md](docs/AlvorBridge.md)                     | Loopback HTTP/SSE inspection, live mutation, scoped Roslyn `eval`, and Debug hot patching.          |
| [docs/ECS.md](docs/ECS.md)                                     | Source-generated `Ent` components, arenas, indexed hooks, and bags.                                 |
| [docs/Maths.md](docs/Maths.md)                                 | Generated vectors, matrices, intervals, and OpenGL maths overloads.                                 |
| [docs/ProjectSplitModel.md](docs/ProjectSplitModel.md)         | Pure vs. frontend, menu, server, and executable package boundaries.                                 |
| [docs/GameScopeOrganization.md](docs/GameScopeOrganization.md) | Hierarchical `InjectorScopeGraph` lifetimes and loader conventions.                                 |
| [docs/Interception.md](docs/Interception.md)                   | Native CoreCLR profiler and exact-ABI managed method interception.                                  |
| [docs/Mocking.md](docs/Mocking.md)                             | Strict/loose mocks, partial mocks, and profiler-backed interception tests.                          |
| [docs/MenuAuthoring.md](docs/MenuAuthoring.md)                 | Reactive UI nodes, `Blend` widgets, and input leasing.                                              |
| [docs/WindowingAndDisplay.md](docs/WindowingAndDisplay.md)     | Display modes, monitor selection, VSync, FPS caps, and perf overlay.                                |
| [docs/InputAndControls.md](docs/InputAndControls.md)           | Rebindable `AlvorKit.Input` action contexts and `Controls.toml`.                                    |
| [bench/README.md](bench/README.md)                             | Shared `AlvorKit.Bench` runner for ECS, hashing, maths, and ranges.                                 |

## License

AlvorKit is licensed under the [MIT License](LICENSE).
