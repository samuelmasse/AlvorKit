# AlvorSense Agent Guide

AlvorSense is the repository's engine-native visual harness for AlvorKit games.
It runs a game through `AgentGlfwWindowHost` from `AlvorKit.Windowing.Agent`, keeps the process alive between
agent turns, and lets the agent drive exact update counts, exact delta times,
keyboard input, mouse input, text input, rendering, screenshots, and state
inspection without moving the user's real mouse or opening a visible game
window.

Use AlvorSense when a target game's normal startup path creates an
`AgentGlfwWindowHost` and the process can be run with
`ALVORKIT_WINDOWING_AGENT=1`. AlvorSense does not drive arbitrary native
windows, external applications, or real desktop input; verify those behaviors
manually or with purpose-built external tooling.

## Tool Location

Project:

```text
scripts/AlvorKit.Script.AlvorSense/AlvorKit.Script.AlvorSense.csproj
```

Run commands:

```powershell
dotnet run --project scripts\AlvorKit.Script.AlvorSense -- start --id <id> --project <project.csproj>
dotnet run --project scripts\AlvorKit.Script.AlvorSense -- start --id <id> --assembly <prebuilt-game.dll>
dotnet run --project scripts\AlvorKit.Script.AlvorSense -- send --id <id>
dotnet run --project scripts\AlvorKit.Script.AlvorSense -- list
dotnet run --project scripts\AlvorKit.Script.AlvorSense -- status --id <id>
dotnet run --project scripts\AlvorKit.Script.AlvorSense -- stop --id <id>
```

Session artifacts live under:

```text
out/alvorsense-sessions/<id>/
```

Each session directory contains `session.json`, `ready.json`, `stdout.log`,
`stderr.log`, `live-events.jsonl`, `requests/`, `responses/`, and any
screenshots or result files you choose to place there.

## Mental Model

AlvorSense has two layers:

- `AlvorKit.Windowing.Agent` is the automation-aware window host package.
- `scripts/AlvorKit.Script.AlvorSense` is the persistent agent-facing CLI that
  keeps a game process alive between turns.

The game owns time. When the agent sends `updates 50 0.001`, the game receives
exactly fifty update calls with exactly `0.001` seconds each. Nothing advances
while the agent is reading output, inspecting screenshots, or deciding what to
do next.

When visible behavior needs internal diagnosis, keep the AlvorSense target
alive and pair it with **AlvorBridge** as described in
[`AgentLiveDevelopment.md`](AgentLiveDevelopment.md) and
[`AlvorBridge.md`](AlvorBridge.md). AlvorSense remains the user-visible source
of truth before and after any internal inspection, `eval`, or hot `patch`.

Rendering is also explicit. Use `render` when a frame should be drawn, and
`screenshot <path.png>` when the agent needs visual evidence. The hidden render
surface is backed by the GLFW window handed to `AgentGlfwWindowHost`, so the
game can still use its normal OpenGL layer setup.

## Wiring A Game

Games should keep their normal creation path explicit. To make a game
AlvorSense-aware, create the GLFW API object/window yourself, then hand both to
`AgentGlfwWindowHost`:

```csharp
var glfw = new GlfwBackend();
if (!glfw.Init())
    throw new InvalidOperationException("Failed to initialize GLFW.");

glfw.WindowHint(GlfwWindowHint.ContextVersionMajor, 4);
glfw.WindowHint(GlfwWindowHint.ContextVersionMinor, 1);
glfw.WindowHint(GlfwWindowHint.OpenGLProfile, GlfwOpenGLProfile.CoreProfile);
glfw.WindowHint(GlfwWindowHint.OpenGLForwardCompat, true);
glfw.WindowHint(GlfwWindowHint.Visible, false);
var window = glfw.CreateWindow(900, 640, "Demo game", default, default);
if (window == default)
    throw new InvalidOperationException("Failed to create the GLFW window.");

glfw.MakeContextCurrent(window);
var gl = new GlLayer(new GlBackend(glfw.GetProcAddress));
using var host = new AgentGlfwWindowHost(glfw, window, gl);
using var loop = new WindowLoop(host);
var screen = new WindowScreen(loop);

screen.IsVisible = true;
loop.Update += Update;
loop.Render += Render;
loop.Run();
```

When `ALVORKIT_WINDOWING_AGENT` is absent, this runs as a normal GLFW window.
When the variable is present, the same game runs in agent mode and reads command
lines from standard input. Most consumers should keep GLFW creation shared and
switch only the host wrapper, not add demo-specific agent code.

## Start A Session

Start launches the target project, enforces `ALVORKIT_WINDOWING_AGENT=1` and
`ALVORKIT_AUDIO_SILENT=1` for the target process, waits until the game prints
its generated command usage, and then writes JSON containing the session id,
session directory, ready flag, and host process id.

For background agent work, launch interactive AlvorKit games and development
clients through AlvorSense (or with `ALVORKIT_WINDOWING_AGENT=1` and
`ALVORKIT_AUDIO_SILENT=1` set) rather than running an unisolated desktop
process directly. An unisolated process can still claim cursor capture, warp
the desktop pointer, or open hardware audio even when started from a hidden
shell.

```powershell
dotnet run --project scripts\AlvorKit.Script.AlvorSense -- start --id demo `
    --project demos\AlvorKit.Script.AlvorSense.Demo\AlvorKit.Script.AlvorSense.Demo.csproj `
    --env ALVORSENSE_DEMO_RESULT_PATH=out\alvorsense-sessions\demo\result.json
```

Forward command-line arguments to the target game with repeated `--arg <value>`
options or after a trailing `--` separator:

```powershell
dotnet run --project scripts\AlvorKit.Script.AlvorSense -- start --id demo `
    --project path\to\Game.csproj -- --example-flag --seed 42
```

Prefer passing `--id` even for quick exploration. A stable id makes follow-up
`send`, `stop`, screenshot paths, result paths, and chat handoffs obvious. If
you omit `--id`, run `list` and use the newest returned id for later commands.

Useful options:

- `--id <id>` chooses a stable session id.
- `--project <project.csproj>` selects the target game project.
- `--editable-project <project.csproj>` creates and launches an immutable Debug
  PE/PDB baseline with `DOTNET_MODIFIABLE_ASSEMBLIES=debug` and
  `ALVORKIT_BRIDGE_PATCH_MANIFEST` for AlvorBridge hot patching.
- `--assembly <game.dll>` launches an already-built managed game assembly
  instead of running a project. Use this for exact prebuilt artifacts.
- `--workdir <dir>` sets the target working directory. The default is the
  current directory.
- `--env NAME=VALUE` passes an extra environment variable to the target. Repeat
  it for multiple variables. `ALVORKIT_WINDOWING_AGENT` and
  `ALVORKIT_AUDIO_SILENT` are managed by AlvorSense and rejected if passed via
  `--env`.
- `--arg <value>` or `-- <target-args...>` forwards command-line arguments to
  the target process in order.
- `--allow-audio` opts the target into real audio output instead of silencing
  AlvorKit audio. Use this only when explicitly requested by the user.
- `--timeout <seconds>` controls startup, send, or stop waits. The default is
  30 seconds.

AlvorSense silences AlvorKit miniaudio output by default so agent-driven game
runs do not play through the user's speakers. Keep audio silent in background
agent sessions unless the user explicitly asks to hear the target, in which
case pass `--allow-audio` on `start`.

For high-DPI visual matching, pass
`--env ALVORKIT_WINDOWING_AGENT_MONITOR_SCALE=2` or another positive scale.
This changes the simulated monitor scale reported by `RootScreen.MonitorScale`
while preserving the screenshot's physical client size.

## Running Over SSH

AlvorSense can be controlled over SSH when the remote Linux machine has an
active graphical user session. Inherit `DISPLAY`, `WAYLAND_DISPLAY`,
`XAUTHORITY`, `XDG_RUNTIME_DIR`, and the D-Bus session address from that user
session rather than hard-coding them. Report the missing graphical session if
those values cannot be discovered.

Run `start` from the game root with `--workdir .`. Redirect all three standard
streams so the detached host does not keep the SSH channel open, then read the
start response from its file:

```sh
dotnet run --project path/to/AlvorKit/scripts/AlvorKit.Script.AlvorSense -- \
    start --id demo --project path/to/Game.csproj --workdir . \
    >out/alvorsense-start.json 2>out/alvorsense-start.err </dev/null
cat out/alvorsense-start.json
```

Use later `send`, `status`, and `stop` calls with the returned session id.
Screenshots and other session artifacts remain under
`out/alvorsense-sessions/<id>/` on the target and can be retrieved over SSH.
Always stop the session when finished and verify that its host process exited.

## Send Commands

`send` writes a batch of command lines to the running game and then appends
`state` automatically unless the batch exits the target. The response is JSON.
Commands can come from standard input, `--command <line>`, `--file <path>`, the
legacy `--commands <path>` file option, or a single trailing command line after
the options.
The important fields are:

- `ok`: whether the expected state line or exit was observed.
- `commandCount`: number of command lines accepted from the request.
- `stateLine`: latest captured state line for the request, when available.
- `outputLines`: target stdout lines produced by this batch.
- `processExited`: whether the game has exited.
- `exitCode`: target exit code when available.
- `error`: failure text when the batch timed out or the host failed.

Example:

```powershell
@'
render
screenshot out\alvorsense-sessions\demo\00-start.png
'@ | dotnet run --project scripts\AlvorKit.Script.AlvorSense -- send --id demo
```

If you want to send one command from PowerShell, pipe it too:

```powershell
'render' | dotnet run --project scripts\AlvorKit.Script.AlvorSense -- send --id demo
```

Or pass the one-liner directly:

```powershell
dotnet run --project scripts\AlvorKit.Script.AlvorSense -- send --id demo render
dotnet run --project scripts\AlvorKit.Script.AlvorSense -- send --id demo --command "update 0.016"
```

AlvorSense ignores blank command lines and lines starting with `#`, so command
files can include short notes.

Malformed target commands do not terminate the target game loop. The target
writes an `ALVORSENSE_COMMAND_ERROR ...` line, and the foreground JSON response
sets `ok` to `false` with the same message in `error`.

## List And Status

Use `list` when you need to recover a generated id or see recent sessions:

```powershell
dotnet run --project scripts\AlvorKit.Script.AlvorSense -- list
```

Use `status` when you know the id and want an agent-readable session summary:

```powershell
dotnet run --project scripts\AlvorKit.Script.AlvorSense -- status --id demo
```

Both commands read only persisted session files. They do not send input to the
target game.

## Discovery Manifest And Live Event Stream

When an AlvorSense session becomes ready, the CLI writes a per-user discovery
manifest so external viewers and dashboards (including the unified always-on
agent dashboard at `http://alv.local`) can discover active sessions without
coupling to the game process:

```text
%LocalAppData%\AlvorKit\AlvorSense\<sessionId>.json
```

Each discovery manifest records `sessionId`, `name`, `repoRoot`, `sessionDir`,
`processId`, `startedUtc`, `eventsLogPath`, and an optional
`latestScreenshotPath` updated as screenshots are captured. Manifests are
removed on `stop`, and entries whose recorded host PID has exited are pruned
automatically.

`start` also injects `ALVORSENSE_SESSION_ID` and `ALVORSENSE_EVENTS_LOG`
(pointing to `out/alvorsense-sessions/<id>/live-events.jsonl`) into the target
process environment:

- `AgentGlfwWindowHost` appends one UTF-8 JSON object per line (`AgentLiveEvent`:
  `kind`, `label`, `query`, `uiKey`, `x`, `y`, `path`, `timestampUtc`) to
  `live-events.jsonl` for automation actions and captures (`updates`, `click`,
  `drag`, `mouse-down`, `move`, `screenshot`, `ui-tree`, `click-text`,
  `hover-text`, `click-id`, `ui-audit`).
- When an `IAgentLiveEventSink` is registered (wired automatically by
  `BridgeSetup` on `.Dev` games), the same events are also forwarded into
  AlvorBridge's Server-Sent Events stream (`frame` and `interaction` events),
  and AlvorBridge advertises the matching `ALVORSENSE_SESSION_ID` in its own
  discovery manifest so viewers can correlate both streams.

## Command Reference

Common commands:

- `help` or `--help`: print generated command usage.
- `update <dt>`: run one update with exact delta seconds.
- `update <dt> <mouseDx> <mouseDy>`: pan the mouse, then run one update.
- `updates <count> <dt>`: run many exact updates.
- `updates <count> <dt> <mouseDx> <mouseDy>`: pan the mouse every update.
- `step <dt>`: run one update and one render.
- `render`: draw one frame.
- `render <dt>`: render with an explicit render delta.
- `screenshot <path.png>`: render and save a PNG.
- `record-start <path> [--fps <n>] [--profile review|lossless|gif] [--codec <name>] [--bitrate <bps>] [--stride <n>] [--audio]`: start deterministic video recording (infers `lossless` FFV1 RGB + PCM S16LE for `.mkv`, `review` high-bitrate H.264/MP4 + AAC for `.mp4`, or `gif` for `.gif`) and write a synchronized `<path>.events.jsonl` sidecar timeline. Frame capture locks to every simulated update tick (including inside `updates`), keeping video and offline audio strictly in sync.
- `record-mark <label...> [--kind <kind>] [--data <text>]`: stamp a frame-indexed event into the active recording's `.events.jsonl` sidecar.
- `record-stop`: flush the video/audio trailer and print exact frame counts, durations, A/V sync delta, and marker count (also auto-finalized on `quit`/`exit`).
- `state`: print simulated time, update count, render count, and mouse position.
- `input-state`: print focus, mouse position, held keys, held mouse buttons, and pending text.
- `quit` or `exit`: exit the agent command loop.

UI inspection, semantic interaction, and audit commands (active whenever an
`IAgentUiLocator` is registered on `IAgentWindowHost`):

- `ui-tree [--visible-only]`: print a concise indented hierarchy of live UI nodes from the registered UI locator (`--visible-only` omits hidden or out-of-viewport nodes).
- `click-text <text> [--exact] [--index <n>]`: locate a visible interactive UI control by label text (substring by default, `--exact` for an exact trimmed match, zero-based `--index <n>` defaulting to `0`), move the pointer to its center, and perform a one-frame left click.
- `hover-text <text> [--exact] [--index <n>]`: locate a visible UI control by label text, move the pointer to its center, and step two hover update frames.
- `click-id <key>`: locate a visible UI control by its stable semantic key assigned via `.UiKeyV(...)` (`UiKeyFV`) and perform a one-frame left click.
- `ui-audit [--fail-on-error]`: run the live UI layout, typography, glyph, overlap, and focusability audit and print the compact report; pass `--fail-on-error` to report a recoverable `ALVORSENSE_COMMAND_ERROR` (setting `ok` to `false`) when any hard audit errors are detected.

On `.Dev` games using `BridgeSetup` from `AlvorKit.Engine.Bridge`, `BridgeSetup`
automatically detects an `IAgentWindowHost` (including `AgentGlfwWindowHost`),
registers `IAgentUiLocator` (`BridgeAgentUiLocator`) and `IAgentLiveEventSink`
(`BridgeAgentLiveEventSink`), wires `BridgeAgentUiInputDriver` back into
AlvorBridge, and detaches those hooks cleanly on unload. No extra game-specific
wiring is needed to enable inline UI commands in `.Dev` clients.

Input commands:

- `key <name> down`: press a key.
- `key <name> repeat`: inject a key repeat.
- `key <name> up`: release a key.
- `mouse <button> down`: press a mouse button.
- `mouse <button> up`: release a mouse button.
- `move <x> <y>`: set absolute mouse position in client coordinates.
- `pan <dx> <dy>`: move the mouse relative to its current position.
- `wheel <dx> <dy>`: inject mouse wheel movement.
- `text <value>`: inject text input.
- `clipboard <value>`: set clipboard text exposed by the window host.
- `gamepad connect <slot> [xbox|playstation|nintendo|generic] [name]`: connect a synthetic gamepad on `slot` (`0..15`).
- `gamepad disconnect <slot>`: disconnect a synthetic gamepad.
- `gamepad button <slot> <name> down|up`: press or release a standard `GamepadButtons` button (for example `A`, `B`, `LeftBumper`, `DPadDown`, `Start`).
- `gamepad axis <slot> <axis> <value>`: set a `GamepadAxis` value (`LeftX`, `LeftY`, `RightX`, `RightY` in `[-1, 1]`; `LeftTrigger`, `RightTrigger` in `[0, 1]`).

Use AlvorKit-owned enum names for keys, mouse buttons, and gamepad inputs, such
as `D`, `W`, `Space`, `Left`, `Right`, `A`, and `LeftX`. Names are case-insensitive,
so `key D down` and `key d down` both press `Keys.D`.

## Stop A Session

Stop sends `quit`, waits for the target to exit, and returns any final output.
Use it when the session is finished so the process releases files and writes any
normal shutdown result.

```powershell
dotnet run --project scripts\AlvorKit.Script.AlvorSense -- stop --id demo
```

If the game writes a structured result on normal exit, set that result path with
`--env` at session start and inspect it after `stop`.

## Observe, Think, Act

AlvorSense is interactive. Prefer one long-lived game session over repeatedly
restarting the target. Start once, observe, send a batch, inspect the result,
and continue from the same session until the task is solved or the game reaches
an unrecoverable state.

Keep the chat user oriented while using the harness:

- Share important screenshots in chat with Markdown image links so the user can
  see what the agent sees.
- Briefly explain the meaningful input/update batches being sent, such as
  "holding D for 15 updates, then W for 109 updates" or "clicking the yellow
  button and dragging the slider right."
- Do not paste every command line when it would be noisy; summarize key actions,
  exact update counts, screenshot names, and the observed result.
- Mention when a run is still the same live session and when a restart is truly
  necessary.

Recommended loop:

1. `render` and `screenshot` the initial frame.
2. Share the screenshot in chat and describe the visible state.
3. Send a focused input or update batch.
4. Capture again.
5. Share the new screenshot when it changes the decision or proves progress.
6. Continue from the observed state in the same session.
7. Stop only after a final screenshot proves success.

Example movement batch:

```powershell
@'
key D down
input-state
updates 15 0.016
key D up
render
screenshot out\alvorsense-sessions\demo\01-moved.png
'@ | dotnet run --project scripts\AlvorKit.Script.AlvorSense -- send --id demo
```

Example mouse batch:

```powershell
@'
move 750 160
mouse Left down
update 0.016
mouse Left up
update 0.016
render
screenshot out\alvorsense-sessions\demo\02-clicked.png
'@ | dotnet run --project scripts\AlvorKit.Script.AlvorSense -- send --id demo
```

The `update` command always needs a delta time. For one-frame clicks, drags, and
button releases, use a small explicit delta such as `update 0.016`; do not send
bare `update`.

Example drag batch:

```powershell
@'
move 690 307
mouse Left down
updates 20 0.016 10 0
mouse Left up
update 0.016
render
screenshot out\alvorsense-sessions\demo\03-dragged.png
'@ | dotnet run --project scripts\AlvorKit.Script.AlvorSense -- send --id demo
```

## Scope

Use AlvorSense when:

- The target is an AlvorKit game using `AgentGlfwWindowHost`.
- You need exact update counts and exact delta times.
- You want screenshots without moving the real cursor.
- You want the game paused naturally while the agent thinks.
- You want deterministic input and time owned by the windowing layer.

Do not use AlvorSense as a replacement for unit tests, lint, coverage, or
non-visual command-line verification. It is for visual and interactive behavior
where seeing the frame matters.

## Visible macOS Window Automation

When OS-level behavior requires a visible native window, activate the game and
confirm that it is frontmost and focused before sending a synthetic click. Keep
activation and the click as separate automation steps: a click sent while macOS
is bringing the application forward can be consumed by activation or arrive
before GLFW has focus.

Treat momentary black frames during activation as ambiguous. Wait for a stable
frame and confirm a scene change through persistent UI or game state before
diagnosing hit testing, rendering, or navigation. Reproduce at least one click
after focus is confirmed; if that works, the earlier failure was desktop
automation timing rather than an engine input defect.

## Practical Gotchas

- A session is not useful until `start` reports readiness. If `send` times out,
  read the session `stderr.log` first.
- `send --id <id> render` is accepted as a one-line command. For multi-line
  batches, prefer stdin, repeated `--command`, or `--file`.
- If a screenshot command succeeds but the file is missing, first confirm the
  response `ok` value and command output, then prefer an explicit path under
  `out/`.
- If a command is malformed, the response should contain
  `ALVORSENSE_COMMAND_ERROR` in `outputLines`, set `ok` to `false`, and keep the
  target process alive.
- Put screenshots and result files under `out/alvorsense-sessions/<id>/` or
  another ignored `out/` directory.
- Use `updates` for held movement and `update` for one-frame mouse clicks.
- If held movement seems wrong, send `input-state` after the `key down` command
  to verify focus and the currently held key before changing route timing.
- Capture after each meaningful input group; stdout state is useful, but visual
  proof should come from screenshots.
- If a target exits unexpectedly, inspect the JSON response, `stdout.log`, and
  `stderr.log`.
- Always `stop` sessions you start. Check for leftover processes if a smoke run
  is interrupted.

## Demo Practice Target

The AlvorSense demo is an interactive practice target wired through
`AgentGlfwWindowHost`:

```text
demos/AlvorKit.Script.AlvorSense.Demo/
```

Read `AGENT_GOAL.md` as the puzzle instructions and use `SOLUTION.md` only as a
reference after solving or when validating the harness itself.
