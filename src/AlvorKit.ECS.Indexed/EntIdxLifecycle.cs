namespace AlvorKit;

internal abstract class EntIdxLifecycle : IComponent, IEntInternalComponent
{
    public static EntComponent Component => new(typeof(EntIdxLifecycleCallbacks), typeof(EntIdxLifecycle), false);
}
