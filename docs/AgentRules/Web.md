# Web UI Policy

## Scope

Read this policy before creating or editing any browser UI, TypeScript, React,
Vite, CSS, or embedded HTML page in AlvorKit or an inheriting repository.

## Standard Stack

All maintained browser UIs use one consistent stack:

- **React 19** (`react`, `react-dom`) with functional components and hooks.
- **TypeScript** with `"strict": true`, `"noUncheckedIndexedAccess": true`,
  `"noUnusedLocals": true`, and `"noUnusedParameters": true`.
- **Vite** (`@vitejs/plugin-react`) for dev and production builds.
- **Prettier 3** for consistent formatting across `.ts`, `.tsx`, `.css`, and
  project config files.

Zero-framework vanilla HTML/CSS/JS applications and hand-edited multi-kiloline
HTML monoliths are banned for new and migrated UIs.

## Embedded Single-File Bundles

When a browser UI is embedded inside a .NET library (such as `AlvorKit.Bridge`
serving a single `EmbeddedResource`), bundle the Vite output with
`vite-plugin-singlefile` into the target resource path:

- Keep the emitted bundle deterministic, LF-terminated, free of trailing
  whitespace, and compliant with the host's `Content-Security-Policy` (no
  external CDN URLs, no `eval`).
- Commit the built single-file resource so plain `dotnet build` and game builds
  do not require Node.js.
- Enforce bundle freshness in `AlvorKit.Script.Lint` and CI by rebuilding with
  `npm run check` and verifying the committed bundle is up to date.

## Code Shape & Size Discipline

These principles mirror [CSharp.md](CSharp.md):

- **Short, focused files:** Keep every authored `.ts`, `.tsx`, and `.css` file
  under `src/` at or below **250 lines** with one primary component, hook, or
  focused module per file.
- **Line length:** Prefer wrapping around **120 characters**, with a hard
  authored maximum of **140 characters** (`170` in automated EditorConfig
  checks).
- **Strict typing:** Never use `any`, `@ts-ignore`, or unverified `as` casts.
  Model API payloads and UI state explicitly under `src/types/`.
- **Thin declarative components:** Keep HTTP/SSE calls in `src/api/`, reusable
  stateful subscriptions in `src/hooks/`, pure formatting/math/canvas logic in
  `src/lib/`, and modular CSS in `src/styles/`.
- **Flat control flow:** Prefer guard clauses for loading, empty, and error
  states. Derive render state directly instead of syncing state in `useEffect`.

## Required Scripts & Verification

Every web project must declare `typecheck`, `build`, `format`, `format:check`,
and `check` (`npm run typecheck && npm run build && npm run format:check`) in
`package.json` with a committed `package-lock.json`. Run `npm run check` before
finishing any UI change.
