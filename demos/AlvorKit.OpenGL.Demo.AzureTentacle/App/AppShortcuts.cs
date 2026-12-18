namespace AlvorKit;

/// <summary>Maps demo input actions onto animation and camera commands.</summary>
[App]
public class AppShortcuts
{
    private readonly AppSession session;
    private readonly DigitalAction releaseCamera;
    private readonly DigitalAction previousAnimation;
    private readonly DigitalAction nextAnimation;

    public AppShortcuts(RootInputActions actions, AppSession session)
    {
        this.session = session;
        actions.DefineContext("Demo", InputPriority.Gameplay);
        releaseCamera = actions.DefineDigital("Demo", "ReleaseCamera", "Release Camera", InputBinding.Key(Keys.Escape));
        previousAnimation = actions.DefineDigital(
            "Demo", "PrevAnimation", "Previous Animation", InputBinding.Key(Keys.Left), InputBinding.Key(Keys.Up));
        nextAnimation = actions.DefineDigital(
            "Demo", "NextAnimation", "Next Animation", InputBinding.Key(Keys.Right), InputBinding.Key(Keys.Down));
    }

    public void Update()
    {
        if (session.CameraCaptured && releaseCamera.WasPressed)
            session.ReleaseCamera();

        var previous = previousAnimation.WasPressed;
        var next = nextAnimation.WasPressed;

        if (previous && !next)
            session.SelectPreviousAnimation();
        else if (next && !previous)
            session.SelectNextAnimation();
    }
}
