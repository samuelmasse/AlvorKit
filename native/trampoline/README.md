# AlvorKit Run-Snapshot Trampoline

Minimal, zero-CRT Windows x64 launcher stub used by `build/AlvorKit.RunSnapshot.targets`.

Two variants are compiled from `src/trampoline.c` into `build/trampoline/`:

- `alvor-trampoline-console.exe` (`/SUBSYSTEM:CONSOLE`): used for `Exe` projects.
- `alvor-trampoline-windows.exe` (`/SUBSYSTEM:WINDOWS`, `-DALVOR_TRAMPOLINE_WINDOWS`): used for `WinExe` projects so double-clicking never flashes a console window while terminal invocations still preserve `ParentConsoleAttacher`, stdout/stderr, and exit codes.

## Behavior

1. Reads the single-line snapshot folder name from `<LaunchDir>\.current`.
2. Sets `ALVOR_LAUNCH_DIR=<LaunchDir>` so config lookup finds `<ExeDir>/Config.toml`.
3. Launches `<ParentDir>\<Snapshot>\<ExeName>` with the exact original argument tail and inherited handles.
4. Waits for the child process to exit and returns its exit code.
5. If `.current` moved to a newer snapshot while the process was running, deletes the superseded snapshot directory best-effort on exit.
