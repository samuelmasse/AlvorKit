namespace AlvorKit;

/// <summary>
/// Root-scoped host configuring the theme, style overrides, or custom renderer for the engine's tooltip surface.
/// </summary>
[Root]
public class UiTooltipHost(RootRoboto roboto)
{
    private UiTooltipTheme theme = UiTooltipTheme.CreateSlate(roboto.Font);
    private bool hasExplicitTheme;
    private Action<EntMut, UiSurface, UiTooltip>? customBuilder;
    private Func<UiTooltip, UiTooltipTheme>? themeResolver;
    private Func<EntMut, UiTooltip, bool>? frameDrawer;

    /// <summary>Raised whenever the tooltip renderer configuration changes and the tooltip surface should rebuild.</summary>
    public event Action? Changed;

    /// <summary>Gets the active visual theme used by the built-in tooltip renderer.</summary>
    public UiTooltipTheme Theme => theme;

    /// <summary>Gets the optional custom tooltip tree builder overriding the built-in tooltip renderer.</summary>
    public Action<EntMut, UiSurface, UiTooltip>? CustomBuilder => customBuilder;

    /// <summary>Gets the optional custom tooltip frame drawer invoked before the built-in border draw.</summary>
    public Func<EntMut, UiTooltip, bool>? FrameDrawer => frameDrawer;

    /// <summary>
    /// Resolves the effective tooltip theme for <paramref name="tip"/>, honoring any active theme resolver.
    /// </summary>
    public UiTooltipTheme ResolveTheme(UiTooltip tip) =>
        themeResolver != null ? themeResolver(tip) : theme;

    /// <summary>Applies an explicit tooltip theme and uses the built-in tooltip renderer.</summary>
    public void SetTheme(UiTooltipTheme value)
    {
        theme = value;
        hasExplicitTheme = true;
        customBuilder = null;
        Changed?.Invoke();
    }

    /// <summary>Applies a toolkit default theme (such as Blend UI) when no explicit theme or custom renderer is active.</summary>
    public void ApplyDefaultTheme(UiTooltipTheme value)
    {
        if (hasExplicitTheme || customBuilder != null)
            return;

        theme = value;
        Changed?.Invoke();
    }

    /// <summary>
    /// Installs per-target theme resolution and optional custom frame drawing on the built-in tooltip renderer.
    /// </summary>
    public void SetStyleOverrides(
        Func<UiTooltip, UiTooltipTheme>? themeResolver,
        Func<EntMut, UiTooltip, bool>? frameDrawer)
    {
        this.themeResolver = themeResolver;
        this.frameDrawer = frameDrawer;
        Changed?.Invoke();
    }

    /// <summary>
    /// Clears any per-target theme resolver and custom frame drawer installed via <see cref="SetStyleOverrides"/>.
    /// </summary>
    public void ResetStyleOverrides()
    {
        if (themeResolver == null && frameDrawer == null)
            return;

        themeResolver = null;
        frameDrawer = null;
        Changed?.Invoke();
    }

    /// <summary>Replaces the built-in tooltip layout with a custom tree mounted onto the top-most tooltip surface.</summary>
    public void SetCustomRenderer(Action<EntMut, UiSurface, UiTooltip> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        customBuilder = builder;
        Changed?.Invoke();
    }

    /// <summary>Restores the built-in tooltip renderer using the active <see cref="Theme"/>.</summary>
    public void ResetRenderer()
    {
        if (customBuilder == null)
            return;

        customBuilder = null;
        Changed?.Invoke();
    }
}
