# macOS OpenGL Decision

## Status

Decided on November 30, 2026. AlvorKit will stay on Apple's built-in OpenGL 4.1
Core Profile on macOS rather than adopting a third-party OpenGL-to-Metal
translation layer.

## Context

- AlvorKit generates Desktop OpenGL 4.6 Core bindings
  ([bindgen.yml](../native/opengl/conf/bindgen.yml)) with no native OpenGL
  runtime package; `GlBackend` loads entry points through `glfw.GetProcAddress`
  ([native/opengl/README.md](../native/opengl/README.md)).
- [GlfwOpenGLHost.cs](../src/AlvorKit.Engine.OpenGL/GlfwOpenGLHost.cs)
  requests a forward-compatible OpenGL 4.1 Core Profile context on all platforms
  by default, matching Apple's OpenGL 4.1 Core ceiling on macOS. Consuming games
  that want newer desktop OpenGL features can request a higher version explicitly
  (for example `new GlfwOpenGLHost(4, 6)`), giving up macOS OpenGL compatibility.
- AlvorKit shaders use `#version 330` / `#version 330 core`, and current engine
  and game renderers rely on Desktop OpenGL entry points that do not exist in
  OpenGL ES 3.0 (for example `glGetBufferSubData` in
  [SharedVertexBuffer.cs](../src/AlvorKit.Engine.OpenGL/Buffers/SharedVertexBuffer.cs),
  `glClearDepth`, `glDrawBuffer`, `glProgramUniform*`, `glFramebufferTexture`,
  multi-draw, texture buffers, and base-vertex draws).
- AlvorKit's native package matrix targets both `osx-arm64` (`macos-26`) and
  `osx-x64` (`macos-26-intel`)
  ([native-packages.yml](../.github/workflows/native-packages.yml)).
- On Apple Silicon, Apple's `OpenGL.framework` (`AGXGLDriver`) already translates
  OpenGL 4.1 onto Metal internally. As of macOS 26 (Tahoe), Apple removed legacy
  Carbon `AGL` and announced macOS 26 as the final Intel release, while
  `OpenGL.framework` / `NSOpenGLContext` remains present.

## Decision

Continue using Apple's system OpenGL 4.1 driver through GLFW's native Cocoa
context on macOS. Address specific macOS driver bugs through targeted
investigations and platform-scoped fixes (such as
[SharedVertexBufferInvestigation.md](SharedVertexBufferInvestigation.md)) rather
than replacing the macOS OpenGL driver stack.

## Rationale

### Engine usage fits within OpenGL 4.1 Core

AlvorKit's OpenGL runtime guarantees OpenGL 4.1 Core and does not rely on
OpenGL 4.2–4.6 features (compute shaders, SSBOs, DSA, `glBufferStorage`, or
multi-draw indirect). Shipping a third-party translation stack today would add
substantial build, packaging, windowing, and runtime costs without unlocking
features that engine code uses. Games needing modern GPU features and Slang
cross-platform can target `AlvorKit.Engine.Vulkan` (with bundled MoltenVK on
macOS), or opt into `new GlfwOpenGLHost(4, 6)` on Windows/Linux.

### Alternatives evaluated

- **Google ANGLE (Metal backend) — rejected.** ANGLE's Metal backend is mature,
  supports both `osx-arm64` and `osx-x64`, and integrates cleanly with GLFW 3.4
  (`GLFW_EGL_CONTEXT_API` and `GLFW_ANGLE_PLATFORM_TYPE_METAL`). However, it is
  strictly an **OpenGL ES** implementation (GLES 2.0/3.0 complete, 3.1 partial).
  It rejects Desktop OpenGL and `#version 330 core` shaders, lacks Desktop GL
  APIs AlvorKit already calls, and would require downgrading AlvorKit's graphics
  contract to GLES 3.0 plus adding a shader translation pipeline and a Chromium
  `depot_tools`/GN/Ninja build (~15–30 MB per architecture).
- **Mesa Zink + KosmicKrisp (or MoltenVK) — deferred.** Mesa's Zink
  (OpenGL-on-Vulkan) over LunarG's KosmicKrisp (Vulkan 1.4-conformant
  Vulkan-on-Metal driver merged into Mesa 26.0) is the only credible path to
  true Desktop OpenGL 4.6 Core on Apple Silicon while keeping `AlvorKit.OpenGL`,
  `GlLayer`, and Desktop GLSL intact. It is premature right now because of four
  costs:
  - **Windowing / WSI glue:** Upstream Mesa lacks a drop-in Cocoa `NSWindow` EGL
    backend equivalent to `NSOpenGLContext`, requiring custom GLFW/EGL/`CAMetalLayer`
    integration and ongoing ownership of resize, Retina scaling, and VSync.
  - **Double-translation overhead:** Every call traverses
    `OpenGL -> Zink -> Vulkan -> Metal`, adding CPU overhead and Metal PSO
    compilation latency unless carefully cached.
  - **Build and distribution weight:** Building Mesa with Zink and KosmicKrisp
    pulls in Meson, LLVM 20+, `libclc`, `spirv-tools`, and
    `spirv-llvm-translator`, significantly increasing CI complexity, NuGet
    payload size, and macOS code-signing/notarization work.
  - **Platform floor:** KosmicKrisp supports Apple Silicon and macOS 26+
    (Metal 4) only; keeping Intel (`osx-x64`) or older macOS support would also
    require MoltenVK.
- **Direct OpenGL-to-Metal community layers (MGL / MooGL) — rejected.** Direct
  single-hop layers avoid Vulkan and LLVM, but lack Khronos conformance, have
  incomplete OpenGL 4.6 state-machine coverage, require custom GLFW/linking, and
  carry high maintenance risk. Trading known Apple 4.1 quirks for an immature
  translator is a net regression.
- **MoltenGL — rejected.** Proprietary and limited to OpenGL ES 2.0.

## Consequences

- `AlvorKit.OpenGL` keeps zero native runtime binaries, and GLFW continues using
  its native macOS context on both `osx-arm64` and `osx-x64`.
- AlvorKit's built-in OpenGL engine and 2D backends stay within OpenGL 4.1 Core
  so macOS remains supported by default; individual games may opt into higher
  versions with `new GlfwOpenGLHost(major, minor)` on Windows/Linux.
- Because `GlBackend` resolves every command through a single `getProcAddress`
  delegate, adopting a different macOS GL provider later remains localized to
  window/context setup and native packaging rather than `AlvorKit.OpenGL` or
  `GlLayer`.

## Revisit Triggers

Re-evaluate this decision if either of the following happens:

1. **AlvorKit adopts OpenGL 4.3–4.6 features** (compute shaders, SSBOs, DSA,
   `glBufferStorage`, multi-draw indirect) and chooses to keep OpenGL /
   `GlLayer` as its single graphics API across platforms -> evaluate **Mesa Zink
   - KosmicKrisp** with an Apple Silicon and macOS 26+ baseline.
2. **Apple announces removal of `OpenGL.framework`** or breaks `NSOpenGLContext`
   irreparably -> weigh **Mesa Zink + KosmicKrisp** against adding a modern
   backend (such as Vulkan over KosmicKrisp/MoltenVK or a thin RHI targeting
   Metal directly) to avoid long-term double-translation overhead.
