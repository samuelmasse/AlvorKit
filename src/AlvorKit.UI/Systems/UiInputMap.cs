namespace AlvorKit;

/// <summary>Standard rebindable UI navigation actions registered on an <see cref="InputActions"/> instance.</summary>
public class UiInputMap
{
    /// <summary>Standard input context name for UI focus navigation and menus.</summary>
    public const string ContextName = "Ui";

    private readonly InputContext context;
    private readonly Vector2Action navigate;
    private readonly Vector2Action scroll;
    private readonly DigitalAction confirm;
    private readonly DigitalAction cancel;
    private readonly DigitalAction nextFocus;
    private readonly DigitalAction prevFocus;
    private readonly DigitalAction pagePrev;
    private readonly DigitalAction pageNext;

    /// <summary>Gets the prioritized UI navigation context.</summary>
    public InputContext Context => context;

    /// <summary>Gets the 2D directional navigation action (arrows, D-pad, and left thumbstick).</summary>
    public Vector2Action Navigate => navigate;

    /// <summary>Gets the 2D UI scroll action (gamepad right thumbstick).</summary>
    public Vector2Action Scroll => scroll;

    /// <summary>Gets the confirm/activate action (Enter, Keypad Enter, and Gamepad A).</summary>
    public DigitalAction Confirm => confirm;

    /// <summary>Gets the cancel/back action (Escape and Gamepad B).</summary>
    public DigitalAction Cancel => cancel;

    /// <summary>Gets the forward tab-order focus action (Tab).</summary>
    public DigitalAction NextFocus => nextFocus;

    /// <summary>Gets the reverse tab-order focus action (Shift+Tab).</summary>
    public DigitalAction PrevFocus => prevFocus;

    /// <summary>Gets the previous tab/page action (Gamepad LB).</summary>
    public DigitalAction PagePrev => pagePrev;

    /// <summary>Gets the next tab/page action (Gamepad RB).</summary>
    public DigitalAction PageNext => pageNext;

    /// <summary>Registers or binds to the standard <c>Ui</c> context and actions on <paramref name="actions"/>.</summary>
    public UiInputMap(InputActions actions)
    {
        context = actions.DefineContext(ContextName, InputPriority.Ui, InputBlockPolicy.PassThrough, false);
        var navOptions = InputActionOptions.DefaultMove with { ModifierMatch = InputModifierMatch.Exact };

        navigate = actions.DefineVector2(
            ContextName,
            "Navigate",
            "Navigate",
            ContextName,
            InputPlayerRouting.AnyPlayer,
            navOptions,
            InputBinding.Arrows(),
            InputBinding.DPad(),
            InputBinding.Stick(GamepadStick.Left));
        scroll = actions.DefineVector2(
            ContextName,
            "Scroll",
            "Scroll",
            ContextName,
            InputPlayerRouting.AnyPlayer,
            navOptions,
            InputBinding.Stick(GamepadStick.Right));
        confirm = actions.DefineDigital(
            ContextName,
            "Confirm",
            "Confirm",
            InputBinding.Key(Keys.Enter),
            InputBinding.Key(Keys.KeypadEnter),
            InputBinding.Gamepad(GamepadButtons.A));
        cancel = actions.DefineDigital(
            ContextName,
            "Cancel",
            "Cancel",
            InputBinding.Key(Keys.Escape),
            InputBinding.Gamepad(GamepadButtons.B));
        nextFocus = actions.DefineDigital(
            ContextName,
            "NextFocus",
            "Next Focus",
            InputBinding.Key(Keys.Tab));
        prevFocus = actions.DefineDigital(
            ContextName,
            "PrevFocus",
            "Previous Focus",
            InputBinding.Key(Keys.Tab, InputModifierMask.Shift));
        pagePrev = actions.DefineDigital(
            ContextName,
            "PagePrev",
            "Previous Page",
            InputBinding.Gamepad(GamepadButtons.LeftBumper),
            InputBinding.Key(Keys.LeftBracket));
        pageNext = actions.DefineDigital(
            ContextName,
            "PageNext",
            "Next Page",
            InputBinding.Gamepad(GamepadButtons.RightBumper),
            InputBinding.Key(Keys.RightBracket));
    }
}
