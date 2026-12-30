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

AlvorKit is an AI-native C# / .NET 11 game engine and runtime toolkit built on Vulkan 1.3, OpenGL, build-time Slang shaders, source-generated ECS and UI, and native agent automation tooling across Windows, Linux, and macOS.

It separates pure game simulation from Vulkan, OpenGL, audio, and windowing frontends through explicit dependency scopes, so games and emulators built on AlvorKit can run headlessly at thousands of tics per second and be driven, inspected, evaluated, and hot-patched live by humans or coding agents.

| `AlvorKit.UI.Blend` + `AlvorKit.FastNoise2.Graph` (`NoiseLab`)        | `AlvorKit.Ranges` interactive allocator visualizer (`0 B` managed op) |
| :-------------------------------------------------------------------- | :-------------------------------------------------------------------- |
| ![Noise Lab Terrain Demo](docs/images/noiselab-terrain.png)           | ![Ranges Allocator Visualizer](docs/images/ranges-visualizer.png)     |
| **Vulkan 1.3 + build-time Slang shaders (SPIR-V, Metal, WGSL, DXIL)** | **3D skeletal `.glb` animation + `AlvorKit.UI.Blend` inspector**      |
| ![Vulkan Slang Shaders Demo](docs/images/vulkan-shaders-sunset.png)   | ![Azure Tentacle Demo](docs/images/azure-tentacle.png)                |

## Built for AI-assisted development

Most game engines treat interactive rendering and live state as an opaque desktop window that only a human with a mouse can test. AlvorKit builds deterministic offscreen control and white-box runtime inspection directly into the engine loop.

### AlvorSense (deterministic offscreen visual harness)

`AlvorKit.Windowing.Agent` and `AlvorKit.Script.AlvorSense` run any AlvorKit game or demo offscreen in a persistent background session with silent audio and zero interference with your real mouse or desktop windows.

- **Exact simulated time:** Send `updates 50 0.016` and the game executes exactly 50 fixed updates of `0.016` seconds, then pauses cleanly while you inspect frames or logs.
- **Full input simulation:** Inject keyboard, mouse move/click/drag/wheel, text, clipboard, file drops, and synthetic gamepads.
- **Screenshots and frame-locked video:** Capture PNG screenshots or record synchronized H.264/MP4 (+ AAC audio), lossless FFV1 MKV (+ PCM), or GIF video through `AlvorKit.Video` alongside a frame-indexed `.events.jsonl` timeline.

See [docs/AlvorSense.md](docs/AlvorSense.md) for commands and session workflows.

### AlvorBridge (live white-box inspection, eval, and hot patching)

`AlvorKit.Bridge`, `AlvorKit.Bridge.Generator`, `AlvorKit.Engine.Bridge`, and `AlvorKit.Script.AlvorBridge` expose a loopback HTTP/SSE server and an embedded web Deck UI (`Scopes`, `Ents`, `Spatial`, `UI Debug`, `GPU`, `Perf`, `Actions`, `Snapshots`, `Diff`, `Logs`) on every `.Dev` client while staying stripped out of release `WinExe` builds.

- **Live inspection and mutation:** Browse active scopes, `Ents`, GPU layers, UI trees, and perf timings, or mutate components and invoke game-registered actions on the fly.
- **Scoped Roslyn C# `eval`:** Compile and run arbitrary C# snippets injected directly into any live scope (`WorldScope`, `LevelScope`, etc.), including an out-of-band frozen lane when a frame stalls.
- **Debug Edit-and-Continue hot patching:** Apply Roslyn EnC method-body deltas to a running game at a frame safe-point (`POST /api/patch`) after verifying exact PE and PDB SHA-256 hashes.

See [docs/AlvorBridge.md](docs/AlvorBridge.md) and [docs/AgentLiveDevelopment.md](docs/AgentLiveDevelopment.md).

### Pure simulation vs. frontend scope isolation

AlvorKit organizes application lifetimes through `InjectorScopeGraph` (`Root -> App -> World -> Level`) with symmetric loaders and unloaders. Pure packages hold rules, ECS `Ents`, physics, and state without referencing Vulkan, OpenGL, audio, windowing, or UI. Frontends attach cleanly on top. That split lets regression suites and agents run full deterministic simulations headlessly before ever opening a graphics device.

See [docs/ProjectSplitModel.md](docs/ProjectSplitModel.md) and [docs/GameScopeOrganization.md](docs/GameScopeOrganization.md).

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
| **CoreCLR interception & mocking** | `AlvorKit.Interception`, `AlvorKit.Interception.CoreClr`, `AlvorKit.Mocking.*`                                    | Native C++ CoreCLR profiler (`native/interception-profiler`) enabling zero-allocation exact-ABI `calli` interception of concrete, static, constructor, field, and struct targets in live optimized processes, backing strict/loose test mocking without interfaces.                                                          |
| **Native bindings pipeline**       | `AlvorKit.Script.Bindgen`, `AlvorKit.Script.NativeBuild`, `AlvorKit.Script.BindingAbi`                            | Automated C-header (Clang), OpenGL XML, and Vulkan XML binding generators plus cross-platform native builds for 12 C/C++ libraries (`glfw`, `vulkan`, `moltenvk`, `opengl`, `slang`, `freetype`, `miniaudio`, `fastnoise2`, `ffmpeg`, `nfde`, `trampoline`, `interception-profiler`) published via NuGet Trusted Publishing. |

## Built with AlvorKit

- **[Rombadil](https://github.com/samuelmasse/Rombadil):** Cycle-accurate NES emulator in C# on AlvorKit with Blend UI ROM library, controller bridge, save states, and expansion-audio mappers.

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
