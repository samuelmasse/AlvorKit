# Portability, Configuration, And Build Isolation Policy

## Scope

Read this policy before changing filesystem paths, retail game discovery,
user-data paths, environment variables, CLI argument parsing, configuration
TOML files, or build/test execution workflows across AlvorKit and inheriting
game repositories.

## CORE-PORTABLE-001: Zero Machine-Specific Paths Or Ad-Hoc Config

Never commit hardcoded absolute filesystem paths—including Windows drive paths
(`[A-Za-z]:\` or `[A-Za-z]:/`), UNC paths, or Unix user-home paths
(`/home/<user>/`, `/Users/<user>/`)—in `src/`, `scripts/`, `tools/`, `config/`,
`tests/`, or documentation.

- **Allowed escape hatch:** Only true domain necessities (such as retail binary
  embedded internal build paths or pure path-syntax unit tests) may use an
  inline `// portable-path-allow: <reason>` comment on the same or preceding
  line.
- **User-owned paths:** Inject `GameUserPaths` (created once per game as
  `new GameUserPaths("<GameName>")`). Never construct `"My Games"` paths by
  hand or wrap `GameUserPaths` in a game-local `AppUserPaths` class.
- **Retail game data:** Resolve retail data via `SteamLibraryLocator.ResolveGameData`
  in exact order: `RootGameDataConfig.GameData` (`--game-data` / `<GAME>_GAME_DATA` /
  `Config.toml`) → `GameUserPaths.GameDataDirectory` → `SteamLibraryLocator`
  (Steam registry + `libraryfolders.vdf` + `appmanifest_<appId>.acf`). Do not
  probe hardcoded drive letters or GOG folders.
- **No raw environment reads in game `src/`:** Bind configuration through
  `AlvorKit.Config` (`ConfigBuilder` + scope-native config records). Use
  `// portable-env-allow: <reason>` only for low-level process/boot plumbing.

## Scope-Native Configuration And CLI

Use `AlvorKit.Config` (`ConfigBuilder`, `RootConfigHandler`, `GameLauncher`,
`TomlConfigStore<T>`) for startup configuration and CLI parsing:

- Define small, modular config records in the owning project with their real
  scope attribute and prefix (`[Root] RootLaunchConfig`, `[Root] RootGameDataConfig`,
  `[App] AppAssetConfig`, `[World] WorldLaunchConfig`, `[Server] ServerConfig`).
- Property names derive 1-to-1 mechanical names: `StartMap` ↔ `Config.toml`
  `StartMap` (**PascalCase**) ↔ `<PREFIX>_START_MAP` ↔ `--start-map`.
- **Namespacing (`[ConfigSection]`):** Keep `[Root]` records and primary game
  flags unsectioned and short; apply `[ConfigSection("Threading")]` (explicit
  opt-in) on subsystem records with generic property names or dedicated files so
  TOML (`[Threading]`), env (`<PREFIX>_THREADING_*`), and CLI (`--threading-*`)
  stay collision-free. Use `AddOptionalTomlFileFor<TConfig>` for standalone
  subsystem files like `Threading.toml` so they keep flat keys while rejecting
  unrelated keys.
- **Layered precedence:**
  - Desktop Release: Defaults → `My Games/<Game>/Config.toml` → `<LaunchDir>/Config.toml`
    → `--config <path>` → `<GAME>_*` env → CLI flags.
  - Desktop `.Dev`: Defaults → `--config <path>` → `<GAME>_*` env → CLI flags
    (isolated from personal `My Games/<Game>/` configs).
  - Dedicated Server: Defaults → Machine (`%ProgramData%\<App>\Server.toml` |
    `/etc/<app>/Server.toml`) → User (`%APPDATA%\<App>\Server.toml` |
    `~/.config/<app>/Server.toml`) → `<LaunchDir>/Server.toml` → `<Cwd>/Server.toml`
    → `<RootPath>/Server.toml` → `--config <path>` → `<APP>_*` env → CLI flags.
- **Commented PascalCase TOMLs:** Use `TomlConfigStore<T>` for mutable TOML
  files (`Settings.toml`, `Threading.toml`, etc.) so headers, inline `#`
  comments, `# Reference:` footers, and atomic boot generation stay uniform.

## Lock-Free Builds, Runs, And Tests

- `AlvorKit\build\AlvorKit.RunSnapshot.targets` automatically stages Windows
  executables and test assemblies into immutable `bin\<Proj>\<Config>~<hash>\`
  snapshots with an unchanging Win32 trampoline at `bin\<Proj>\<Config>\<Proj>.exe`
  and `VSTest` redirection, preventing `MSB3027`/`MSB3021` locks against
  running apps or tests.
- When running concurrent builds across agents or workspaces that share
  `AlvorKit`/`decomp-eng`, invoke `dotnet` through `scripts/AlvorKit.Script.Build`
  (`Local\AlvorBuildLock`) so overlapping builds serialize cleanly on one hot
  incremental `obj\` cache.
- `AlvorKit\src\Directory.Build.props` disables `.nupkg` packing on normal
  builds; pass `-p:PackAlvorKit=true` only when explicitly packaging NuGet
  artifacts.
