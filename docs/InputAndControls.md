# Input And Control Bindings Guide

`AlvorKit.Input` is the centralized, data-driven, zero-allocation input action
and control binding architecture shared across AlvorKit and all desktop games.

## Architecture Layers

| Package                             | Responsibility                                                                                                                                                                                                                                                                                                  |
| :---------------------------------- | :-------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `AlvorKit.Windowing`                | Hardware-level `Keyboard` (latched press/release, modifiers, hanging-key protection, OS layout labels), `Mouse` (latched press/release, wheel, delta), `Gamepads` (16 slots, connection edges, `GamepadInfo` + glyph detection, raw joystick escape hatch), `WindowInput` (clipboard, cursor).                  |
| `AlvorKit.Windowing.Glfw`           | GLFW 3.4 backend with embedded `gamecontrollerdb.txt` mappings, trigger `[0..1]` normalization, and `glfwGetKeyName` layout queries.                                                                                                                                                                            |
| `AlvorKit.Windowing.Agent`          | AlvorSense automation host with synthetic keyboard, mouse, and `gamepad connect/disconnect/button/axis` commands.                                                                                                                                                                                               |
| `AlvorKit.Input`                    | Pure, engine-free action engine: `InputActions`, prioritized `InputContext` leases, `DigitalAction` / `AxisAction` / `Vector2Action`, chords, standalone modifiers, multi-step sequences, composites, SOCD, deadzones, presets, `InputPromptFormatter`, `InputRebindCapture`, and headless `ControlsMenuState`. |
| `AlvorKit.Engine.Root`              | `GameUserPaths` resolving `Documents/My Games/<Game>/` (`Window.toml`, `Controls.toml`, `Settings.toml`, `Saves/`).                                                                                                                                                                                             |
| `AlvorKit.Engine.Frontend`          | Root facades (`RootInputActions`, `RootInputPrompts`, `RootControlsMenu`) and `InputConfigStore` TOML serializer/parser.                                                                                                                                                                                        |
| `AlvorKit.Engine.Loop`              | `InputConfigSetup` (load, materialize, reconcile, live-reload, atomic save of `Controls.toml`) and opt-in `EngineShortcutsSetup` (`Engine.ToggleFullscreen` / `Engine.ToggleVSync`).                                                                                                                            |
| `AlvorKit.UI` / `AlvorKit.UI.Blend` | `UiInputMap` (`Ui.*` actions for keyboard + gamepad focus navigation), `UiFocus` automatic `Ui` and `TextEntry` context leasing, `BlendControlsMenu` + `BlendControlsCaptureModal` (and `RootBlendControlsMenu` in `AlvorKit.Engine.UI.Blend`).                                                                 |

## Standard Context Priority Ladder

Higher `InputPriority` values evaluate first and consume matched inputs before
lower contexts run:

| Priority | Constant                      | Typical Use                                                                                     |
| :------- | :---------------------------- | :---------------------------------------------------------------------------------------------- |
| `1000`   | `InputPriority.RebindCapture` | Press-to-bind capture (`BlockAll`)                                                              |
| `900`    | `InputPriority.TextEntry`     | Active text boxes, chat, search, inline numeric edits (`BlockKeyboard`)                         |
| `800`    | `InputPriority.Modal`         | Dropdowns and modal dialogs                                                                     |
| `700`    | `InputPriority.Ui`            | `UiFocus` navigation (`Ui.Navigate`, `Ui.Confirm`, `Ui.Cancel`, `Ui.NextFocus`, `Ui.PrevFocus`) |
| `600`    | `InputPriority.PauseMenu`     | Pause/title screen actions                                                                      |
| `500`    | `InputPriority.Debug`         | Developer overlays and freecam                                                                  |
| `400`    | `InputPriority.ActiveTool`    | Build modes, designation tools, automaps                                                        |
| `300`    | `InputPriority.CommandBar`    | Hotbars and contextual palettes                                                                 |
| `200`    | `InputPriority.Gameplay`      | Base movement, camera, combat, interaction                                                      |
| `100`    | `InputPriority.Engine`        | Opt-in engine shortcuts (`Engine.ToggleFullscreen`, `Engine.ToggleVSync`, `Engine.PerfOverlay`) |

## Defining Actions And Querying Them

Register contexts and actions during startup or scope loading, cache the lightweight
struct handles (`DigitalAction`, `AxisAction`, `Vector2Action`), and read them in
`Update` with zero heap allocations:

```csharp
actions.DefineContext("Gameplay", InputPriority.Gameplay);
var move = actions.DefineVector2("Gameplay", "Move", "Move",
    InputBinding.Wasd(),
    InputBinding.Stick(GamepadStick.Left));
var jump = actions.DefineDigital("Gameplay", "Jump", "Jump",
    InputBinding.Key(Keys.Space),
    InputBinding.Gamepad(GamepadButtons.A));
var crouch = actions.DefineDigital("Gameplay", "Crouch", "Crouch", "Gameplay", 0,
    InputActionOptions.DefaultHold with { Behavior = InputBehaviorMode.Toggle },
    InputBinding.Modifier(InputModifierMask.Control),
    InputBinding.Gamepad(GamepadButtons.B));
var quickSave = actions.DefineDigital("Gameplay", "QuickSave", "Quick Save",
    InputBinding.Key(Keys.S, InputModifierMask.Control));
var bookmark = actions.DefineDigital("Gameplay", "BookmarkA", "Bookmark A",
    InputBinding.Sequence(InputStep.Key(Keys.K, InputModifierMask.Control), InputStep.Key(Keys.A)));
```

### Modifiers, Chords, And Sequences

- **Standalone modifier buttons:** `InputBinding.Modifier(InputModifierMask.Control)`
  (or `Shift` / `Alt` / `Super`, or side-specific `InputBinding.Key(Keys.LeftControl)`).
- **Modifier chords:** `InputBinding.Key(Keys.S, InputModifierMask.Control)` (`"Ctrl+Key.S"`),
  `InputBinding.Mouse(MouseButton.Left, InputModifierMask.Shift)` (`"Shift+Mouse.Left"`),
  `InputBinding.Gamepad(GamepadButtons.A, GamepadButtons.LeftBumper)` (`"Pad.LB+Pad.A"`).
- **Multi-step sequences:** `InputBinding.Sequence(step1, step2)` (`"Ctrl+Key.K, Key.A"`).
- **Modifier matching:** Discrete actions (`DefaultDigital`) use `Exact` matching so
  `Ctrl+Key.D1` never triggers plain `Key.D1` (and releasing `Ctrl` first keeps `D1`
  hanging so plain `D1` still does not spuriously fire). Continuous actions
  (`DefaultHold`, `DefaultMove`) use `Permissive` matching so holding `Shift` (sprint)
  never blocks `WASD`. Players can override this per binding in `Controls.toml` with
  `{ Input = "Key.A", Modifiers = "Exact" }` or `Modifiers = "Permissive"`.

### Physical Keys vs. Layout Characters (AZERTY / QWERTZ / Dvorak)

- `Key.W` is a **physical key position** (standard for movement like `WASD`). On a
  French AZERTY keyboard, `Key.W` is automatically the physical `Z` key, and
  `RootInputPrompts` queries `glfwGetKeyName` so on-screen prompts show `[Z]` instead
  of `[W]`. Generated `Controls.toml` files annotate non-QWERTY physical keys with a
  helpful comment (`# physical layout: W->Z`).
- `Char.A` / `Char.Z` is a **layout-resolved character** for mnemonic shortcuts like
  `"Ctrl+Char.A"` (Select All) or manual TOML editing by printed keycap letter.

## `Controls.toml` Format

Release builds materialize `Documents/My Games/<Game>/Controls.toml` on first launch,
merge newly added game actions without overwriting user edits, preserve unknown/mod
actions, and write atomically. All player-facing config filenames, sections, and keys
use **PascalCase**, with per-action metadata comments (name, shape, optional axis
labels from `.WithLabels("left", "right")`, and modifier matching), optional
`[Players]` routing for local multiplayer games only (omitted for single-player
games), `[Settings]` below, and a complete commented reference at the bottom:

```toml
# Gameplay controls
[Actions.Gameplay]
BookmarkA = ["Ctrl+Key.K, Key.A"]
Crouch = { Bindings = ["Ctrl", "Pad.B"], Mode = "Toggle" }
Jump = ["Key.Space", "Pad.A"]
Move = [
    { Up = "Key.W", Down = "Key.S", Left = "Key.A", Right = "Key.D" },
    "Pad.LeftStick",
]
QuickSave = ["Ctrl+Key.S"]

# Display and overlay shortcuts
[Actions.Engine]
PerfOverlay = ["Key.F3"]
ToggleFullscreen = ["Key.F11"]
ToggleVSync = []

# General input settings
[Settings]
GlyphStyle = "Auto"
MouseSensitivity = [1, 1]
MouseInvertX = false
MouseInvertY = false
GamepadSensitivity = [1, 1]
GamepadInvertX = false
GamepadInvertY = false
LeftStickDeadzone = [0.15, 0.95]
RightStickDeadzone = [0.15, 0.95]
DeadzoneMode = "Radial"
TriggerThreshold = [0.35, 0.2]
GamepadLookCurve = 2
GamepadLookSpeed = 360
RepeatDelay = 0.36
RepeatInterval = 0.13
SequenceTimeout = 1.5
```

## Dynamic Prompts & Rebinding Menus

- **Prompts:** Inject `RootInputPrompts` and call `prompts.FormatPrimary("Gameplay.Jump")`
  or `prompts.FormatTemplate("Press [{Gameplay.Interact}] to open")`. Cache formatted
  labels keyed by `(actions.Revision, actions.Devices.ActiveDevice, glyphStyle)` in hot
  draw loops to stay zero-allocation.
- **Separated KBM & Controller screens (no auto-switching):** Controls menus use
  smart initial open only (opening via gamepad lands on Controller; opening via KBM
  lands on Keyboard & Mouse) and **never** auto-flip screens on pointer or key input
  afterward, so players can configure controller bindings, deadzones, triggers, and
  curves with a mouse. Each screen exposes a symmetric 1-click switch button
  (`Controller` ↔ `Keyboard & Mouse`), filters device-pure actions, and routes
  press-to-bind capture strictly to the active screen's device (`KeyboardMouse` vs.
  `GamepadAll` including raw joysticks).
- **3-layer progressive disclosure ("onion"):** Layer 1 shows plain labels, unlimited
  binding chips (`[Key x] [+]`), expandable 1D/2D composite sub-rows, and basic
  everyday settings. Layer 2 opens a per-action modal (`Input Type`, bindings,
  `+ Add Binding`, `+ Pick Input`, `Advanced Action Options`, `Unbind All`,
  `Reset Action`) and an `Advanced Settings` tuning panel. Layer 3 opens per-binding
  options (`Physical Key.*` vs. `Printed Char.*`, `Modifier Side`, `Modifiers`,
  `Sequence` step builder, `Input Catalog`, and analog `Scale`/`Invert`/`Deadzone`/`Curve`).
  Local multiplayer `[Players]` routing appears only when `actions.PlayerCount > 1`.
- **Bespoke-themed menus:** Inject `RootControlsMenu` (`ControlsMenuState`) for
  category/search/modified filtering, live press-to-bind capture (including `LT`/`LB`
  chords, analog sticks, and raw joysticks), step-aware conflict detection
  (`ResolveReplaceConflicts`, `ResolveSwapConflict`, `ResolveAllowShared`), composite
  and sequence editing, `InputBindingCatalog`, per-action/per-binding options,
  `SwapBindingsBetweenActions`, presets, and resets while rendering with your game's
  custom UI theme.
- **Blend menus:** Inject `RootBlendControlsMenu` (or construct `BlendControlsMenu`)
  and call `controlsMenu.Mount(contentNode, overlayNode)` for a complete drop-in Blend
  controls panel with separated KBM/Controller screens, 3-layer modals, and capture overlay.

## Full-Game Wiring Checklist

1. **Release launcher (`src/<Game>/Program.cs`):**
   ```csharp
   var paths = new GameUserPaths("<Game>");
   RootLoop.Run<RootLoadState>(
       new GlfwOpenGLHost(),
       new UiSetup(),
       new EngineShortcutsSetup(),
       new PerfOverlaySetup(),
       new WindowConfigSetup(paths.WindowConfigPath),
       new InputConfigSetup(paths.ControlsConfigPath));
   ```
2. **Dev launcher (`scripts/<Game>.Dev/Program.cs`):**
   Pass `new UiSetup()`, `new EngineShortcutsSetup()`, `new PerfOverlaySetup()`, and
   `new BridgeSetup("<Game>")`. Omit `WindowConfigSetup` and `InputConfigSetup` so dev
   runs stay defaults-only and never modify `Documents/My Games/<Game>/`.
3. **Register actions once** in a dedicated game input registration service (e.g.
   `GameControls` / `AppInput`) before gameplay and menus read them.
4. **Lease contexts cleanly:** Acquire `PauseMenu` / `ActiveTool` / `Modal` leases in
   owning states and dispose them on unload. `UiFocus` automatically leases `Ui` while
   any `IsFocusScopeV(true)` menu is active and leases `TextEntry` while editing text.
5. **Test keyboard + mouse AND trackpad** (plus controller if opted in for the genre),
   and use `RootInputPrompts` for every displayed key/button hint.
