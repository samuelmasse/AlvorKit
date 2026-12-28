# Input And Controls Policy

## Scope

This policy applies to all AlvorKit engine, UI, demo, template, and inheriting
game code that handles user input, hotkeys, camera controls, menu navigation,
controller support, input prompts, or persisted settings and save paths.

Read the canonical guide in [`../InputAndControls.md`](../InputAndControls.md)
before implementing or changing control bindings.

## Mandatory Invariant

### CORE-INPUT-001: Centralized Rebindable Input And User Paths

Every desktop AlvorKit game and interactive `RootLoop` application must route
all player-facing gameplay, menu, camera, tool, debug, and engine-shortcut
actions through `AlvorKit.Input` (`RootInputActions` / `InputActions`).

1. **No hardcoded raw gameplay or menu key checks:**
   - Do not bind gameplay, camera, menu, or shortcut actions by polling raw
     `RootKeyboard.IsKeyDown`/`IsKeyPressed`, `RootMouse.IsButtonPressed`, or
     `RootGamepads` directly.
   - Raw `RootKeyboard` / `RootMouse` access is permitted only for:
     - text-editing widgets (`BlendTextEdit`, chat/search text boxes) reading
       `keyboard.Text`,
     - pointer hover, drag, hit-testing, and cursor placement (`mouse.Position`
       / `ui.Mouse.Position`),
     - interactive press-to-bind capture (`InputRebindCapture`),
     - low-level `AlvorKit.Windowing` / raw-API demos explicitly testing the
       windowing layer.
2. **Standing `Documents/My Games/<Game>/` user-data standard (PascalCase):**
   - Every full desktop AlvorKit game persists its user configuration and saves
     under `Documents/My Games/<Game>/` via `GameUserPaths`, using **PascalCase**
     for all player-facing filenames, folders, and TOML/JSON/INI keys and
     sections:
     - `Window.toml` via `WindowConfigSetup(paths.WindowConfigPath)`
     - `Controls.toml` via `InputConfigSetup(paths.ControlsConfigPath)`
     - `Settings.toml` (game-owned video, audio, accessibility settings)
     - `Saves/` (save slots and profiles)
   - Release executables (`src/<Game>`) wire both `WindowConfigSetup` and
     `InputConfigSetup` using `GameUserPaths`.
   - Development launchers (`scripts/<Game>.Dev`) and repository demos omit
     `WindowConfigSetup` and `InputConfigSetup` so they run **defaults-only in
     memory** and never pollute `Documents/My Games/`.
3. **Zero forced bindings & opt-in engine shortcuts:**
   - `WindowLoop` never hardcodes `F11`, `F12`, `F3`, or `Escape`.
   - `EngineShortcutsSetup()` is opt-in per game; it defaults to
     `Engine.ToggleFullscreen = ["Key.F11"]` and
     `Engine.ToggleVSync = ["Key.F12"]`, both overridable in code and
     rebindable or explicitly unbindable (`[]`) in `Controls.toml`.
   - `PerfOverlaySetup` registers `Engine.PerfOverlay` (default `["Key.F3"]`)
     and formats its badge dynamically via `RootInputPrompts`.
4. **Device design rules (KBM + Trackpad required; Gamepad opt-in):**
   - Every desktop game must play cleanly on **Keyboard + Mouse** AND
     **Keyboard + Laptop Trackpad** (never require middle-click, simultaneous
     left+right click, or high-precision wheel clicks without a keyboard
     alternative or explicit rebindable action).
   - **Gamepad / controller support is opt-in per genre.** Decide intentionally
     whether a game benefits from controllers; when enabled, add gamepad
     bindings alongside KBM bindings on the same actions (no separate hardcoded
     controller input layer) and support auto-switching glyphs (`Auto`, `Xbox`,
     `PlayStation`, `Nintendo`, `Generic`).
5. **Context priorities & automatic suppression:**
   - Model game modes with prioritized `InputContext` leases
     (`InputPriority.Gameplay`, `ActiveTool`, `PauseMenu`, `Ui`, `Modal`,
     `TextEntry`, `RebindCapture`).
   - Acquire `actions.TextEntryContext` during any custom text entry (or let
     `UiFocus.SetTextEditing` lease it automatically). Never add manual
     `SuppressHotkey` boolean flags.
6. **Layout awareness & dynamic prompts:**
   - Bind positional controls with physical `Key.*` tokens (ergonomic `WASD`
     automatically plays as `ZQSD` on AZERTY) and mnemonic shortcuts with
     `Char.*` where appropriate (`Ctrl+Char.A`).
   - Display controls in HUDs, tooltips, and tutorials through
     `RootInputPrompts` (`FormatPrimary` / `FormatTemplate`), never hardcoded
     strings like `"[E] Interact"` or `"[Space] Jump"`.
7. **Zero-allocation hot paths & pure package separation:**
   - Query `DigitalAction`, `AxisAction`, and `Vector2Action` value handles in
     `Update`/`Frame` with zero per-frame allocations.
   - Pure packages (`<Game>.Core`, `<Game>.World`, `<Game>.Protocol`) must not
     reference `AlvorKit.Input` or `AlvorKit.Windowing`; pass plain intent
     structs or numeric inputs from frontend/player layers into simulation.
8. **Controls menu UX contract (`ControlsMenuState` / `BlendControlsMenu` / custom UIs):**
   - Separate Keyboard & Mouse and Controller screens with smart initial open
     only (never auto-switch screens on mouse/keyboard/gamepad activity once
     open; provide a manual 1-click toggle between screens).
   - Route capture to the active screen (`KeyboardMouse` vs `GamepadAll`), keep
     lists device-pure, and use 3-layer progressive disclosure (Layer 1 clean
     multi-chip rows + basic settings, Layer 2 Action Modal + Advanced Tuning,
     Layer 3 per-binding options + `InputBindingCatalog`) so 100% of
     `Controls.toml` stays editable in UI.
