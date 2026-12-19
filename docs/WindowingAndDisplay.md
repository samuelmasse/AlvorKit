# Windowing, Display, And Performance Overlay Standard

Every full desktop AlvorKit game must implement the complete modern windowing,
display configuration, and live performance overlay contract described here.
Minimal demos and headless verifiers are exempt, though demos should still use
current `VSyncMode` APIs rather than legacy patterns.

## The Seven Pillars

### 1. Window Modes (No Exclusive Fullscreen)

Support three window states through `RootScreen` (`WindowState`):

- **Windowed (`WindowState.Normal`):** Resizable desktop window with native
  frame and drag/resize support.
- **Maximized (`WindowState.Maximized`):** Fills the monitor work area while
  keeping title bar and taskbar visible.
- **Borderless Fullscreen (`WindowState.Fullscreen`):** Undecorated window
  covering the target monitor at its native desktop resolution.

Do not add legacy exclusive fullscreen (FSE). On Windows 10/11 (DXGI flip
model / Direct Flip / Independent Flip), Linux compositors, and macOS,
borderless fullscreen achieves the same direct scanout and minimal latency as
exclusive fullscreen without mode-switch black screens, broken Alt-Tab,
multi-monitor layout shifts, or unintended display LUT/brightness changes.

Platform presentation behavior to keep in mind:

- **Windowed / Maximized:** Desktop compositors (such as Windows DWM) always
  composite the window onto the desktop with compositor VSync, so tearing does
  not occur even with `VSyncMode.Off`.
- **Borderless Fullscreen:** Enters direct scanout (Direct Flip on Windows 11)
  for lowest input latency; `VSyncMode.Off` allows direct tearing (effectively
  invisible at 240+ Hz when running well above refresh rate) while
  `VSyncMode.On` locks cleanly to display refresh.

`EngineShortcutsSetup` is opt-in per game and registers rebindable
`Engine.ToggleFullscreen` (default `Key.F11`) and `Engine.ToggleVSync`
(default `Key.F12`) actions in `RootInputActions`. Both can be customized in
code or rebound/unbound (`[]`) in `Controls.toml`. `WindowLoop` itself never
hardcodes display shortcuts.

### 2. Multi-Monitor Support And Resolution-Independent Persistence

- On first launch (or whenever no saved config exists), `RootLoop` centers the
  window on the primary monitor's work area at a sensible default proportion
  (`WindowConfigMath.CenterDefault`).
- Release executables (`src/<Game>`) resolve `new GameUserPaths("<Game>")`
  (`Documents/My Games/<Game>/`) and attach
  `new WindowConfigSetup(paths.WindowConfigPath)` to persist window mode,
  target monitor identity (`MonitorInfo`), normalized window bounds (stored as
  0..1 proportions of the monitor work area so changing displays or lowering
  desktop resolution keeps the window on-screen and proportionally sized),
  `VSyncMode`, `MaxFps`, and `BackgroundMaxFps` to `Window.toml`.
- Development executables (`scripts/<Game>.Dev`) omit `WindowConfigSetup` and
  `InputConfigSetup` so dev launches start predictably without overwriting
  release user preferences.
- Expose live monitor selection via `RootScreen.GetMonitors(...)` and
  `RootScreen.MonitorIndex`, working cleanly across Windowed, Maximized,
  and Borderless states.

### 3. Two-Way Presentation Sync (`VSyncMode`: `Off` / `On`)

Presentation synchronization is strictly two-way:

- `VSyncMode.Off`: Immediate presentation (`VK_PRESENT_MODE_IMMEDIATE_KHR` on
  Vulkan, `glfwSwapInterval(0)` on OpenGL) for lowest latency.
- `VSyncMode.On`: Vertical-blank synchronized FIFO presentation
  (`VK_PRESENT_MODE_FIFO_KHR` on Vulkan, `glfwSwapInterval(1)` on OpenGL) for
  tear-free 1:1 refresh pacing.

#### Why `VSyncMode.Fast` (Vulkan Mailbox) Is Excluded

Earlier iterations evaluated a third `Fast` mode backed by
`VK_PRESENT_MODE_MAILBOX_KHR`. Live hardware testing on Windows 11 (NVIDIA
RTX 4090, 4K 240 Hz QD-OLED) established that:

- Under Windows 11 Direct Flip in borderless fullscreen, NVIDIA's Vulkan driver
  throttles `MAILBOX` swapchains to exactly `2 x RefreshRate` (480.0 FPS on a
  240 Hz panel, with an alternating ~3.7 ms / 0.5 ms sawtooth), even when
  increasing swapchain image count to 4 — while windowed mode remains uncapped
  at 3,000+ FPS.
- OpenGL has no portable Mailbox equivalent, producing inconsistent behavior
  across backends and confusing UI semantics.

Two-way `Off` / `On` behaves consistently across Vulkan, OpenGL, drivers, and
window modes.

#### Implementation Invariants

- Initial graphics session sync state (`VulkanGraphicsSession`,
  `OpenGLGraphicsSession`) must match `GlfwWindowRuntime`, and
  `GlfwWindowRuntime` must always push its first `VSyncMode` assignment through
  to the presenter (`HasAppliedVSync`) so boot defaults never silently no-op.
- `WindowToggle.ApplyFocusVSync` enforces FIFO VSync temporarily while unfocused
  (when no background FPS cap already throttles the loop) without mutating the
  user's saved `VSyncMode`.
- Do not duplicate VSync persistence inside a game's own settings store when
  `WindowConfigSetup` is active — `WindowConfigSetup` is the single source of
  truth for window state, monitor, VSync, and FPS caps so release persistence,
  in-game menus, `F12`, and the Perf Overlay stay in sync.

### 4. Foreground And Background Frame Rate Limiting

Support independent foreground (`RootScreen.MaxFps`) and unfocused/background
(`RootScreen.BackgroundMaxFps`) caps via AlvorKit's hybrid `FramePacer` (coarse
sleep + spin-wait finish for tight frame pacing):

- `0` means uncapped in foreground and "match foreground" in background.
- Always enforce safe positive minimum floors: `WindowScreen.MinMaxFps` (`30`)
  and `WindowScreen.MinBackgroundMaxFps` (`15`), using
  `WindowScreen.NormalizeFpsCap` and `WindowScreen.StepFpsCap`. Stepping `+`
  from `0` jumps straight to `30` / `15` rather than `1 FPS`, preventing
  unresponsive UI lockouts.
- Provide both quick presets (`Off`, `60`, `120`, `144`, `Refresh`,
  `Refresh - 3*`) and direct numeric entry for exact FPS targets.

#### VRR vs. Fixed-Refresh Frame Capping Guidance

- **`Refresh - 3` (for example `237*` on 240 Hz) is only for VRR (G-SYNC /
  FreeSync).** It keeps frame delivery just inside the VRR ceiling so the panel
  never hits fixed refresh and triggers VSync latency or tearing.
- **With VRR off on a fixed-refresh panel, do not cap at `Refresh - 3`.** A
  3 Hz beat frequency (`240 - 237`) causes either 3 repeated frames per second
  under `VSync: On` (regular micro-judder) or a slowly drifting tear line
  scrolling 3 times per second under `VSync: Off`. Fixed-refresh users should
  choose `VSync: Off` + uncapped (or a high cap such as `2 x Refresh`) for
  lowest latency, or `VSync: On` + uncapped for tear-free 1:1 lock.

### 5. Safe Universal Out-Of-The-Box Defaults

`WindowScreen.ResolveOptimalDefaults()` returns `(VSyncMode.Off, 0, 30)`:
uncapped immediate presentation in the foreground and `30 FPS` when unfocused,
starting centered in windowed mode on first launch.

Do not attempt to auto-enable VRR caps (`Refresh - 3`) or force `VSync: On` by
default. Desktop OS APIs do not reliably expose end-to-end hardware VRR state
(driver toggle + monitor OSD + cable), and guessing wrong penalizes
fixed-refresh and OLED users with extra latency, 3 Hz beat judder, or VRR
brightness flicker. Safe universal defaults work cleanly on every display while
keeping `Borderless`, `VSync: On`, `237*`, and `Defaults` reset one click away.

### 6. Built-In Performance Overlay And Core UI Tooltips

Every full game wires `PerfOverlaySetup` into both release (`src/<Game>`) and
dev (`scripts/<Game>.Dev`) launchers:

- `RootPerf` + `RootEngine` automatically track wall frame time, 1% lows,
  min/max/jitter, CPU update/render time, GC collections, heap size, and
  per-frame allocation rate across Micro and Compact overlay modes.
- Register a game-specific `IPerfSection` via `RootPerf.AddSection` (and
  remove on unload) for domain diagnostics (up to 4 visible rows in Compact
  mode, ~46 characters each: active map/level/BSP, renderer mode, draw counts,
  Ent counts, coordinates).
- Attach concise tooltips to every custom perf row via
  `PerfRowBuffer.AddRow(text, tooltip)`. Core `AlvorKit.UI` tooltips
  (`UiTooltip`, `TooltipV`, `RootUiScript.TooltipSurfaceOrder = 100_000f`)
  render automatically above all game UI, modals, and overlays with zero
  per-game tooltip surface wiring. `RootBlendUi` registers Blend tooltip
  styling automatically.
- The Compact overlay includes live controls for window mode, monitor, VSync,
  Defaults reset, foreground FPS cap, and background FPS cap — every control
  carries a tooltip explaining its behavior.

#### Input, Focus, And Cursor Capture Coordination

`WindowLoop` automatically releases active pointer capture (`CursorMode.Disabled`
/ `CursorMode.Captured`) whenever the window loses focus and keeps the cursor
unlocked when focus returns (such as Alt-Tabbing back or clicking/dragging the
title bar or resize border) until the user explicitly clicks inside the client
area or presses a non-system gameplay key. The re-capturing mouse click is
absorbed so returning to an FPS or 3D viewport does not fire a weapon or trigger
a world action, `Mouse.Delta` stays zero while capture is deferred, and
`Mouse.IsCursorCaptured` reports whether capture is actively engaged.

Games with captured mouse look or global key handlers must coordinate cleanly
with the interactive overlay:

1. **Cursor capture & gameplay input:** Release `CursorMode.Disabled` and pause
   gameplay click/key input whenever `perf.IsCapturingInput` is true so users
   can click buttons or type exact FPS caps without moving the camera or firing
   weapons.
2. **Menu / screen keyboard guards:** Ignore menu navigation and `Escape`
   handlers while `perf.IsCapturingInput` is true.
3. **Raw mouse click guards:** On screens that advance or dismiss on any click,
   check `ui.Mouse.Hovered == default` so clicking an overlay control does not
   trigger the underlying screen.
4. **Hotkey suppression:** Acquire `actions.TextEntryContext` during custom
   text entry, chat composition, or save naming (built-in UI fields and
   `PerfOverlayWindowState` lease `TextEntryContext` automatically, and
   `InputRebindCapture` leases `RebindCaptureContext`). Both automatically
   suppress `Engine.PerfOverlay`, `Engine.ToggleFullscreen`, and
   `Engine.ToggleVSync` without manual boolean flags.

### 7. Game-Owned Rendering Controls And Dual Menu Access

Keep presentation settings cleanly separated from game-owned rendering quality
settings:

| Owner                                    | Persisted In                                             | Examples                                                                                           |
| :--------------------------------------- | :------------------------------------------------------- | :------------------------------------------------------------------------------------------------- |
| AlvorKit (`WindowConfigSetup`)           | `Documents/My Games/<Game>/Window.toml` (release only)   | Window mode, monitor, normalized bounds, `VSyncMode`, `MaxFps`, `BackgroundMaxFps`                 |
| AlvorKit (`InputConfigSetup`)            | `Documents/My Games/<Game>/Controls.toml` (release only) | All action bindings, Hold/Toggle modes, presets, mouse/gamepad sensitivity, deadzones, glyph style |
| Game (`AppUserSettings` / profile store) | `Documents/My Games/<Game>/Settings.toml`                | Internal `RenderScale` (25..200%), FOV, gamma/brightness, renderer mode, audio levels              |

Rendering quality guidelines:

- **Internal Render Scale (`25..200%`):** Scale only the 3D scene pass via an
  offscreen scene render target while keeping HUD, menus, and text rendered at
  native `canvas.Size`. On OpenGL, ensure intermediate shadow/effect passes
  that unbind `DrawFramebuffer` run before the scaled scene target or rebind
  the scene target afterward, and verify backbuffer-sampling effects (such as
  refraction or post-process copies) read from the bound scaled scene target.
- **Accessible everywhere:** Expose all display and rendering controls in both
  the title/boot settings screen and the in-game pause/options menu.

## Full-Game Wiring Checklist

1. **Release launcher (`src/<Game>/Program.cs`):** Resolve
   `var paths = new GameUserPaths("<Game>");` and pass `new UiSetup()`,
   `new EngineShortcutsSetup()`, `new PerfOverlaySetup(...)`,
   `new WindowConfigSetup(paths.WindowConfigPath)`, and
   `new InputConfigSetup(paths.ControlsConfigPath)`.
2. **Dev launcher (`scripts/<Game>.Dev/Program.cs`):** Pass `new UiSetup()`,
   `new EngineShortcutsSetup()`, `new PerfOverlaySetup(...)`, and
   `new BridgeSetup(...)`. Do not pass `WindowConfigSetup` or `InputConfigSetup`.
3. **Single owner for windowing and controls state:** Read and mutate
   `RootScreen` and `RootInputActions` directly from settings menus; do not
   mirror or re-persist windowing or keybind settings in the game's own
   settings file.
4. **Settings UI parity (title + in-game):** Expose Window Mode (Windowed /
   Maximized / Borderless), Monitor, VSync (`Off` / `On`), Max FPS (presets +
   exact entry, floor `30`), Background FPS (presets + exact entry, floor
   `15`), Defaults reset, plus game-specific video options (Render Scale, FOV,
   etc.).
5. **Perf overlay integration:** Register an `IPerfSection` with row tooltips,
   wire `perf.IsCapturingInput` for cursor capture release, lease
   `actions.TextEntryContext` for any custom text box, and guard raw screen
   clicks with `ui.Mouse.Hovered == default`.
6. **Smooth sub-tick camera look (fixed-tick 3D games):** When simulation runs
   at a fixed tick rate (30/35 Hz) while rendering uncapped, advance
   previous-tick look angles by committed mouse deltas or keep camera look
   interpolated cleanly so high-refresh displays (144–240+ Hz) do not exhibit
   tick-rate sawtooth snapping.
