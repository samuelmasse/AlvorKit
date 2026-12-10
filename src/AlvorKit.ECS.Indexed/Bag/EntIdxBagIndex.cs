namespace AlvorKit;

internal abstract class EntIdxBagIndex<N> : IComponent, IEntInternalComponent
{
    public static EntComponent Component => new(typeof(int), typeof(EntIdxBagIndex<N>), false);
}

internal abstract class EntIdxGatedBagIndex<N, TGate> : IComponent, IEntInternalComponent
{
    public static EntComponent Component => new(typeof(int), typeof(EntIdxGatedBagIndex<N, TGate>), false);
}
