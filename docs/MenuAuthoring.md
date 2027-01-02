# Menu Authoring

This document describes the preferred shape for AlvorKit UI menu code. It is
based on the Craftdig menu style and should be used when creating or
significantly changing classes that build UI with `AlvorKit.UI`.

Menu code should read like the screen it builds. Optimize the declaration for
readable layout, clear ownership, and cohesive regions rather than short
methods or small files.

## Menu Class Shape

A menu class is a UI composition object: it receives dependencies and builds a
node subtree. Keep its layout together in `Create`.

- A class whose name ends in `Menu` must expose exactly one public method:
  `Create`.
- Do not add fields, properties, events, static constants, helper methods, or
  private members to a menu class.
- Constructor injection is allowed. Prefer primary constructors for injected
  collaborators such as style, app/session command surfaces, text formatting,
  input roots, or child menus.
- Name an injected app style collaborator `s`, regardless of the concrete
  style type. Inject `RootBlendUi bl` for the default toolkit or `AppBlendUi bl`
  for an app-owned toolkit. Use `bl.S` for standard recipes and `s` for app-specific recipes.
- `Create` may accept explicit props, like `Create(EntMut root,
AppInventoryRow row)`. Do not pass the owner, parent state object, or the
  main application state itself as a prop.
- Put all helper logic inside `Create` as local variables, local constants,
  anonymous callbacks, or local functions.
- Return `void` unless a caller needs a result. `Create` may return the created
  node or a handle when a caller uses it to manage the subtree, including
  retaining or removing recursive child branches. Make that purpose apparent
  at the consuming call sites; not every caller must consume the result.

Declarative menu `Create` methods are explicitly exempt from the fifty-line
method ceiling in [GameCodeDesign.md](AgentRules/GameCodeDesign.md). Keep
related controls together even when the layout method is longer. Do not
compress fluent chains or manufacture menu classes to satisfy that ceiling.
Procedural callbacks and local functions remain focused and subject to the
ordinary method limit. Source-file and line-width limits still apply.

Child menus follow the same shape. Non-menu collaborators extracted from menus,
such as geometry, tooltip text, or app command/state objects, may have normal
members, but they should not be named `Menu` unless they follow the menu rules.

## UI Tree Structure

Write menu code so the source layout mirrors the visible UI tree.

- Put `Node(...)` on its own line, followed by one indented fluent call per
  line. Apply the same one-call-per-line shape to configuration chains on
  existing nodes. Do this even when the whole chain fits within the preferred
  C# line width.
- Treat the `root` parameter as a mount parent owned by the caller. Do not
  mutate it for size, placement, color, layout, input, or styling.
- Create a top-level child node for the menu's own surface, such as
  `Node(root, out var panel)`, then mutate that child and put the menu's
  children under it. This lets the caller size and place the menu anywhere.
- If all visible children need to share one layout or surface, create that
  child container explicitly. Do not use the incoming `root` as that container.
- Use braces after parent `Node(..., out var child)` calls and indent their
  contents to show ownership of child nodes.
- Keep sibling groups in screen order, reading from top to bottom. Separate
  sibling controls and groups with blank lines.
- Give nodes descriptive names that identify their visible role.
- Make node creation visible in the menu tree. Do not hide simple controls or
  repeated leaves behind local functions like `Button(parent, ...)`; declare
  `Node(parent)` at the call site and use `.Mutate(...)` to apply style,
  behavior, or reusable component recipes.
- Prefer putting `.Mutate(...)` calls first in a node chain when that mutate
  establishes the node's general shape, surface, or component recipe. Follow it
  with local sizing, placement, text, callbacks, or one-off overrides. Put
  `.Mutate(...)` later only when it intentionally depends on those local values
  or is applying a final override.
- Keep small groups of nodes inline. Extract a subtree when its independent
  behavior, reuse, or recursion justifies a separate menu; a visible region
  alone does not require a class.
- Prefer `childMenu.Create(parent)` for child menus when the child should
  contribute its own top-level node to the parent layout.
- Create a caller-owned slot node only when the caller needs to size, align, or
  otherwise place the child menu's mounting area, then call
  `childMenu.Create(slot)`.
- Build visual elements as UI nodes. If a visualization needs pixel geometry,
  express it through node offsets, sizes, colors, and tooltip/selectable
  metadata rather than a separate manual drawing path.

Example:

```csharp
[App]
public class AppExampleMenu(
    AppStyle s,
    AppSession session,
    AppChildMenu childMenu)
{
    public void Create(EntMut root, AppExampleView view)
    {
        Node(root, out var panel)
            .Mutate(s.PanelList);
        {
            Node(panel, out var header)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeV((0, 40));
            {
                Node(header)
                    .Mutate(s.Heading)
                    .TextF(() => session.Title);
            }

            childMenu.Create(panel, view.Child);
        }
    }
}
```

## Callbacks And Local Helpers

Prefer the smallest readable scope.

- Use anonymous methods or lambdas for callbacks that are used once, especially
  short `OnUpdateF`, `OnPressF`, `IsDisabledF`, `TextF`, `OffsetF`, and `SizeF`
  logic. Place simple behavior beside the control it affects.
- Use a named local function for actual reuse or a distinct operation whose
  meaningful name improves the layout. Do not extract a single-use callback
  merely because its body is long or multiline, or name it `Update` or
  `Refresh` just to repeat what the callback registration already says.
- Declare local constants and local variables close to the node or helper that
  uses them.
- Avoid hoisting values to the top of `Create` unless they are shared by most
  of the menu.
- Capture local state inside `Create` when the menu needs ephemeral UI state,
  such as expansion, selection, or a previous input flag.
- Give local state and longer behavior clear names so readers can connect
  controls to their effects without tracing unrelated code.

Prefer:

```csharp
button.Mutate()
    .OnUpdateF(() =>
    {
        if (scaleUpAction.WasRepeated)
            uiScale.ScaleUp();
    });
```

over a one-use local function whose name only repeats the callback registration.

For keyboard and gamepad menu navigation, mark menu roots and modal overlays
with `.IsFocusScopeV(true)`. `UiFocus` automatically leases the standard `Ui`
input context (`Ui.Navigate`, `Ui.Confirm`, `Ui.Cancel`, `Ui.NextFocus`,
`Ui.PrevFocus`) while a focus scope is active and leases `TextEntry` while a
text field is editing. Format on-screen shortcut hints via `RootInputPrompts`
rather than hardcoded key strings.

Use `OnRefreshF` for data and child structure needed before layout:

```csharp
var tree = branchMenu.Create(content, 0);
content.Mutate()
    .RefreshIntervalV(TimeSpan.FromMilliseconds(200))
    .OnRefreshF(() => tree.Set(diagnostics.Sample()));
```

Refresh runs automatically before the first visible layout and when the node
or an ancestor becomes enabled again. A positive interval repeats the work
while visible, measured in UI update time. Zero disables periodic refreshes.
Preparation and drawing do not advance that clock. A long update causes one
refresh, without replaying missed intervals.

Set `node.RefreshCountFV = 1` to request an additional refresh, such as when
replacing an open popup's options. Counts are decremented before each call.
A pending count coalesces with first-visibility or periodic work; larger counts
request additional passes. Newly created descendants and requests on earlier
nodes are prepared before layout completes. Hidden nodes retain requests until
visible again. Do not invoke refresh callbacks manually during construction.

`OnUpdateF` remains the once-per-tick callback for input and behavior that needs
resolved geometry. Refresh never invokes it. Detached, deleted, or disabled
subtrees are ineligible for later update or input callbacks, even if the last
layout still contains them. Mount and remove children through `UiSyntax` so
attachment tracking stays current; direct span edits may reorder siblings but
must not replace the tree's membership.

For a changing collection, use a dedicated child container and keyed views:

```csharp
var children = NodesFor<AllocLayer, AppAllocationRow>(
    childrenRoot, row => row.Layer, parent => Create(parent, depth + 1));

return new UiView<AppAllocationRow>(branch, next =>
{
    allocation = next;
    children.Set(next.Children);
});
```

`UiView<T>` is an ordinary mounted handle with `Root` and `Set(T)`, not an
injected service. Its setter applies initial or replacement data synchronously.
`NodesFor` retains the same view for each surviving key, updates its data,
orders the existing nodes, and detaches removed keys. Expansion and other
captured interaction state survive changes. The parent must contain only the
collection's children, and keys must be unique within each `Set`. Storage is
reused once capacity is sufficient; a new key creates a new view.

## State And Dependencies

Menus are not application state. Keep the boundary crisp.

- Application or domain state should live outside `Menus`, usually in an app
  state/session/command object.
- Menus may depend on a narrow app/session command surface and call methods on
  it.
- App/domain code should not depend on menu classes or the UI package unless it
  is root-level orchestration that exists specifically to mount the UI.
- A root load/orchestration state may create the app scope and install app
  state, menus, UI roots, and shortcuts.
- Avoid passing "something above" into a menu. Prefer explicit props or an
  injected command/session collaborator.
- Reuse the injected menu composer to create multiple subtrees. Keep each
  mounted subtree's expansion, visibility, selection, and refresh state in
  `Create` locals captured by callbacks.
- When a menu needs sampled or derived data, let an injected collaborator
  gather it and expose plain values. Data needed only by the UI belongs with
  the UI and is sampled by its refresh lifecycle. Keep sampling,
  formatting, and interaction state separate; do not create a mutable object
  per row that owns all three just to back a label or tree branch.
- Preserve surviving row nodes when a dynamic collection changes so local
  interaction state survives additions and removals. Respect the toolkit's
  keyed child collection for this instead of implementing reconciliation in
  each menu. Borrowed sample spans must be consumed synchronously during Set,
  before the next sample; retain scalar values for text callbacks.

## Dynamic Text And Refresh

- Format changing text through `RootText` inside `TextF` and `TooltipF`
  callbacks. Use `TextV` for literals and existing stable strings.
- Consume returned `ReadOnlySpan<char>` values immediately. Never retain a
  `RootText` span across callbacks or frames, or turn it into a string just to
  feed it back to the UI.
- Keep numeric values in sampled data instead of cached display strings.
  Repeated sampling should reuse collection storage once capacity is
  sufficient. Choose a refresh cadence that fits the display rather than
  recomputing the underlying data each time a text callback runs.
- Keep single-use formatting at the relevant `TextF` or `TooltipF` callback,
  including straightforward multiline formatting. Several lines alone do not
  justify a local function. Extract one for actual reuse or substantial logic
  when the name and separation make the menu easier to read.
- Extract a formatting collaborator when it removes actual shared logic
  across menus. One shared method can justify a small collaborator; method
  count or tooltip length alone does not. Accept plain data and return
  transient text, and keep single-use formatting local even when a shared
  formatter already exists.

```csharp
Node(panel)
    .Mutate(s.Label)
    .TextF(() => text.Format("{0:N0} items", inventory.Count));
```

## Styling And Measures

Use style objects for visual language, not for every number.

- `AppStyle` or an equivalent style class should own reusable colors, fonts,
  spacing tokens, and component recipes such as panel, button, label, swatch,
  tooltip, or modal styling.
- Menus use one app-specific style surface, injected as `s`. Put
  feature-specific recipes on that style with clear names, such as
  `s.AllocationRow` and `s.AllocationNumberCell`. With Blend, standard recipes
  come from `bl.S`; the app style composes those recipes rather than
  inheriting `BlendStyle`. Do not introduce another injected style wrapper
  merely to group a feature's recipes.
- Local layout decisions belong in the menu that owns the layout. Prefer
  inline values for sizing, spacing, placement, colors, and draw order when
  the call makes their meaning clear. Do not introduce one-use constants just
  to name those numbers, such as `fpsOrder` for `CreateOverlay(5)`.
- Use a local constant when its name explains a non-obvious choice or keeps
  related values consistent. Keep it near the nodes or helpers that use it.
- Keep one-off sizing, placement, and text visible in the layout. Extract style
  recipes for repeated patterns; avoid one-use helpers that hide a few
  straightforward node declarations.
- If a measure is reused across several unrelated menus or is part of a shared
  component recipe, it can move into style.
- If a number only describes one menu's geometry, animation, breakpoint, or
  label fit rule, keep it local.

## Blend Integration

AlvorKit.UI owns layout, input dispatch, and UI trees. AlvorKit.UI.Blend adds
styles, controls, and embedded Inter fonts. Both libraries work with ordinary
windowing and graphics objects. AlvorKit.UI.Generator supplies the fluent
component syntax at compile time.

For an engine host, install `UiSetup` from `AlvorKit.Engine.UI` at startup.
Menus can then inject `RootBlendUi` from `AlvorKit.Engine.UI.Blend`. The
injector creates one toolkit on first use. `RootUi` supplies input, scale, and
the sprite writer. `RootInter` shares the engine's Inter faces, and `RootGl`
owns the default control textures.

When an app chooses its own graphics lifetime or appearance, declare the
toolkit in the game's menu project and inject `AppBlendUi` in its menus.
This example uses app-owned textures and a 12-pixel chip font.

```csharp
[App]
public class AppBlendUi(RootUi ui, RootInter fonts, AppGl gl)
    : BlendUi(ui, fonts, gl, BlendPalette.Default, new BlendMetrics { ChipFontSize = 12 });
```

The toolkit constructs one style and its reusable builders. Keep app-specific
recipes in a separate injected collaborator:

```csharp
[App]
public class AppStyle(AppBlendUi bl)
{
    public void AllocationRow(EntMut node) => node.Mutate()
        .Mutate(bl.S.HorizontalRow)
        .SizeWeightTypeV(SizeWeightType.Self)
        .SizeV((0, 34));
}
```

Menus inject the chosen toolkit as `bl` and, when needed, `AppStyle s`. Use
its shared builders directly through `bl.ScrollView.Create`, `bl.Fields`,
`bl.Dropdown.Create`, and `bl.Tooltip.Create`.

Each created control owns its mounted state. A dropdown popup returns a
`BlendDropdownHandle`, which is an ordinary UI object passed through child
menus' `Create` parameters:

```csharp
var popup = bl.Dropdown.Create(popupLayer);
settingsMenu.Create(content, popup);
bl.Tooltip.Create(tooltipLayer);
```

The child passes that handle to `bl.Fields.DropdownField`. Fields sharing
a handle share one open popup; separate handles have independent state. Keep
the popup layer above content and the tooltip layer above the popup in the UI
tree. Do not store mounted popup state on the injected toolkit or app style.

## UI Surfaces And Scaling

Install `UiSetup` once. Inject `RootUi ui` into a state that owns window-wide
UI and mount its nodes on `ui.Default.Root`. Each state removes its own nodes
when it unloads. For a menu used on several surfaces, pass the selected
surface's root or a mount node into its `Create` method.

Use `ui.Surfaces` when one window needs UI regions with
different physical scales or viewport origins. A surface owns an independent
`UiRoot`, converts mouse input into its local coordinates, clips drawing to its
physical viewport, and activates the matching `UiScale` and
`UiContext` while its callbacks run.

```csharp
game = ui.Surfaces.Create(
    () => new Box2(gameViewport.Min, gameViewport.Max),
    scale: 1f,
    order: 10f);

tools = ui.Surfaces.Create(
    () => userScale.Value,
    order: 20f);

Node(game.Root, out var gameMount);
gameMenu.Create(gameMount);

Node(tools.Root, out var toolsMount);
toolsMenu.Create(toolsMount);
```

The viewport and scale functions are resolved each frame. Changing their
values relayouts the existing trees; do not rebuild a menu merely because its
surface scale changed. Higher-order surfaces draw later and receive the first
chance to handle input, while transparent space falls through to lower
surfaces. Dispose app-owned surfaces when their owning state unloads.

Surface disposal invalidates its root and all child Ents, including detached
nodes, and releases retained callbacks. The runtime owns the default tree and
any remaining surfaces. In the engine, `UiSetup` registers its disposal with
`RootUnload` so state and script teardown can still access the trees.

### Standalone hosts

Construct `UiRuntime` with a live canvas, input from the same window, the
sprite batch writer, and an initial pixel scale. Connect `Update` to the
window's logical update event so controls receive transient input.

```csharp
using var ui = new UiRuntime(new WindowCanvas(window), new Keyboard(window),
    new Mouse(window), batch.Writer, 1f);
window.Update += ui.Update;
var blend = new BlendUi(ui, fonts, gl);
Node(ui.Default.Root)
    .Mutate(blend.S.Button)
    .TextV("Apply")
    .OnClickF(Apply);
```

Construct `BlendFonts` with the host's font-opening function. Its owner packs
the faces before rendering and disposes them before their font context. On
each render, iterate `ui.Surfaces.Span` in order. Set the physical viewport
from `surface.CurrentViewport` (top-left origin), begin the sprite batch with
`surface.Size`, call `ui.Draw(surface)`, and end the batch. Enable alpha
blending for the pass. Disconnect `window.Update` before disposing the
runtime if the window outlives it.

## Splitting Menus

Keep related screen layout together. Split a menu when substantial independent
behavior, actual reuse, or recursion makes the boundary useful. A recursive
tree branch, a reusable picker, or a separate interactive dialog can justify a
child menu.

Do not automatically extract each header, footer, toolbar, or label group.
Those regions often read better together in one screen declaration. Do not
split solely to shorten a layout method or keep a file artificially small.

Non-visual concerns with independent ownership or actual reuse belong in
collaborators rather than child menus:

- geometry calculations
- formatting shared by menus
- domain view/projection objects
- command/session state
- reusable styling on the app's style surface

After a split, the parent menu should mostly describe layout and child menu
placement. The child menu should still have one public `Create` method and no
other members.

## Naming And Scope

Follow the local app's scope and prefix.

- In app-specific demos or games, prefer the app prefix, such as `AppMenu`,
  `AppHeaderMenu`, `AppStyle`, and `AppSession`.
- Use the app scope attribute for app services and menus, such as `[App]`.
- Use root-scope services only for root orchestration and engine-level roots.
- Do not mix a feature prefix, like `RangeAllocator`, into menu class names
  once the project has an app prefix.

## Safe Layout Combinators And Semantic Keys

`AlvorKit.UI` provides atomic layout combinators in `UiLayoutExtensions` and
`UiSyntax` to prevent sizing footguns when composing or overriding style
recipes.

UI nodes default to `SizeRelative = (1, 1)`, and many Blend or app button
recipes set `SizeRelativeV((1, 0))` for full-width rows. Overriding only
`.SizeV((120, 32))` on such a node leaves the inherited `SizeRelative` active,
stretching the control across its parent list and pushing siblings off-screen.
Prefer the atomic combinators so fixed, fill, and proportional intent is
unambiguous:

- `.FixedSizeV(Vec2 size)` sets `SizeWeightTypeV(SizeWeightType.Self)`,
  `SizeRelativeV((0, 0))`, and `SizeV(size)` together, guaranteeing inherited
  relative sizing is cleared.
- `.FillWidthV(float height)` sets `SizeWeightTypeV(SizeWeightType.Self)`,
  `SizeRelativeV((1, 0))`, and `SizeV((0, height))`, clearing any prior fixed
  width.
- `.FillHeightV(float width)` sets `SizeWeightTypeV(SizeWeightType.Self)`,
  `SizeRelativeV((0, 1))`, and `SizeV((width, 0))`, clearing any prior fixed
  height.
- `.FlexFillV()` sets `SizeWeightTypeV(SizeWeightType.Proportional)` and
  `SizeRelativeV((0, 0))` so the node absorbs proportional weighted space.
- `.Spacer()` configures a non-interactive proportional spacer (`FlexFillV()`,
  `SizeV((0, 0))`, non-selectable, non-scrollable, non-focusable, and
  non-silent-focusable). `UiSyntax.Spacer(parent)` (and
  `UiSyntax.Spacer(parent, out var spacer)`) creates and attaches one in a
  single call.

Attach `.UiKeyV("...")` (backed by `UiKeyFV` in `IUiTraverseComponents`) to
meaningful interactive controls, tabs, and containers when automated tests,
Workbench stories, or agent tooling need a stable selector:

- `UiKeyV` is an optional string key distinct from the internal numeric `Ent`
  `UiId`, and independent of localized or dynamic label text.
- `AlvorBridge` (`click-id`, `/api/scopes/{id}/ui/audit`), `AlvorSense`
  (`click-id`), and Workbench drivers resolve nodes directly by `UiKeyFV` and
  include the key in audit node paths.

```csharp
Node(footer, out var row)
    .Mutate(bl.S.HorizontalRow)
    .FillWidthV(36);
{
    Node(row)
        .Mutate(s.Button)
        .FixedSizeV((120, 36))
        .UiKeyV("new-world-back")
        .TextV("Back")
        .OnClickF(onBack);

    Spacer(row);

    Node(row)
        .Mutate(s.PrimaryButton)
        .FixedSizeV((140, 36))
        .UiKeyV("new-world-begin")
        .TextV("Begin")
        .OnClickF(onBegin);
}
```

## Mockable And Snapshot-Friendly Menu Dependencies

Design menu constructors so screens can mount cleanly both in the full game
and in standalone Menu Workbench stories:

- Prefer plain view-data snapshots (for example `DimensionRenderSnapshot`) or
  small, cohesive read and command interfaces over monolithic concrete
  orchestrators.
- Keep simulation, world generation, filesystem I/O, and background worker
  coordination behind narrow collaborators rather than pulling multi-service
  runtime controllers directly into a `*Menu` constructor.
- Menus with narrow dependencies mount directly inside `WorkbenchScopeBuilder`
  using `AlvorKit.Mocking.Dynamic` loose auto-mocking, letting stories supply
  only the exact values or callbacks a screen exercises with minimal
  boilerplate.
- Never add workbench-only branches, mock flags, or story hooks inside shipped
  `*Menu` classes; keep fixtures and mock overrides in the dev-only Workbench
  project.

## Visual Design And Verification Loop

When creating or modifying any player-facing menu, follow this loop before
reporting work complete:

1. **Inspect Existing Shipped Menus First:** Before designing or editing UI,
   inspect the game's canonical visual reference gallery (the Menu Workbench
   `gallery` contact sheet) or capture 2–3 shipped menu screenshots and view
   them with `read_file`. Match the established ornament weight, spacing
   density, palette restraint, and typography.
2. **Copy And Aesthetic Restraint (Anti-Slop):** Use plain, understated domain
   copy (`New World`, `Advanced`, `Begin`, `Reset`, `Generating World`). Never
   invent cheesy buzzwords (`World Forge`, `Forging`) or expose internal
   parameter counts (`Advanced (29)`). Do not invent off-theme icons, neon
   colors, or decorative clutter unless explicitly requested. Verify that every
   non-ASCII rune exists in the target font (`UI_MISSING_GLYPH`).
3. **Zero-Error Layout Audit Gate:** Run `ui-audit` (`AlvorBridge` or
   `AlvorSense`) or Menu Workbench `verify` across at least one standard
   viewport (`1600x900@1`) and one tight viewport (`1280x720@1` or
   `1920x1080@1.5`). The resident workbench daemon automatically hot-reloads
   dirty `.cs` files before `verify`, `gallery`, and `mount` and resets
   pointer/focus state off-canvas before each story. Zero hard audit errors
   (`UI_PARENT_OVERFLOW`, `UI_TEXT_CLIPPED_X`, `UI_TEXT_CLIPPED_Y`,
   `UI_MISSING_GLYPH`, `UI_FLOATING_COLLISION`, `UI_UNEXPECTED_SCROLL`) are
   allowed. Mark primary forms that must fit without scrolling at `1280×720`
   with `.NoScrollOverflowV(true)` or story `expectNoScrollOverflow: true`.
   Review warnings (`0.75–1.5px` `UI_PARENT_OVERFLOW` bleed,
   `UI_ZERO_SIZE_DRAWABLE`, `UI_RELATIVE_PLUS_FIXED`,
   `UI_OFFSCREEN_FOCUSABLE`) and resolve genuine layout defects. Failing or
   warning tiles emit companion `<tile>__annotated.png` files (and highlighted
   boxes on `contact-sheet.png`) for one-shot visual triage.
4. **Visual Proof Before Handoff:** Always inspect rendered screenshots of
   every affected screen and interactive state via `read_file` before reporting
   the task complete.

## Living Workflow And Mandatory Tooling Feedback

> **Leading Principle:** This UI authoring workflow — Menu Workbench, story
> fixtures, `AlvorKit.Mocking.Dynamic` (and optional
> `AlvorKit.Mocking.Interception`), the automated layout auditor, inline
> `AlvorSense` UI commands, `AlvorBridge` UI endpoints, and the `alv.local`
> live dashboard — is **not set in stone**. It is designed to evolve
> continuously from real agent and engineer experience.

- Whenever UI work hits friction — slow reloads, awkward fixture setup,
  missing or noisy audit rules, clunky story authoring, hard-to-reach
  interactive states, or a sense that a fundamentally different design would
  make UI iteration faster or cleaner — **proactively propose concrete tweaks,
  tooling upgrades, or alternative designs**.
- Every agent completing a UI authoring task must include a brief
  **UI Workflow Feedback** note at the end of its handoff summarizing:
  1. What worked smoothly in the UI toolchain.
  2. What felt slow, awkward, or limiting.
  3. One or two concrete tooling or workflow improvements, if any.
