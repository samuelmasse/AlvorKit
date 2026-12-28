namespace AlvorKit;

internal static class EntReg
{
    internal const int PageBits = 12;
    internal const int PageSize = 1 << PageBits;
    internal const int PageMask = PageSize - 1;
    internal const int PageLiveWords = PageSize >> 6;

    internal static readonly object Lock = new();
    internal static readonly List<EntField> Fields = [];
    internal static readonly List<EntComponentView> ComponentViews = [];
    internal static readonly ConcurrentBag<int> FreePages = [];
    internal static readonly ConcurrentBag<int> FreeAllocators = [];
    internal static readonly EntPageFieldMap PageFields = new();
    internal static readonly EntPageFieldMap PageRefFields = new();

    internal static EntRegView View = new();
    internal static List<EntStorageView> Storage = [];
    internal static int NextPage = 1;
    internal static int NextAllocator = 1;
    // Allocator zero owns individually disposed EntPtrs; scoped arenas start at index one.
    internal static EntAllocator[] Allocators = [new(0)];
    internal static int[] PageAllocators = [-1];
    internal static int[][] PageGenerations = [[1]];
    internal static ulong[][] PageLiveBits = [new ulong[PageLiveWords]];

    /// <summary>Copies <paramref name="source"/> into a larger array and publishes it with release semantics.</summary>
    internal static void Grow<T>(ref T[] source, int size)
    {
        var grown = new T[size];
        source.AsSpan().CopyTo(grown);
        Volatile.Write(ref source, grown);
    }
}

internal class EntRegView
{
    internal int PageBits => EntReg.PageBits;
    internal int PageSize => EntReg.PageSize;
    internal int PageMask => EntReg.PageMask;

    internal List<EntStorageView> Storage => EntReg.Storage;
    internal List<EntField> Fields => EntReg.Fields;
    internal List<EntComponentView> ComponentViews => EntReg.ComponentViews;

    internal int NextPage => EntReg.NextPage;
    internal ConcurrentBag<int> FreePages => EntReg.FreePages;

    internal EntAllocator[] Allocators => EntReg.Allocators;
    internal ConcurrentBag<int> FreeAllocators => EntReg.FreeAllocators;

    internal int[] PageAllocators => EntReg.PageAllocators;
    internal int[][] PageGenerations => EntReg.PageGenerations;
    internal ulong[][] PageLiveBits => EntReg.PageLiveBits;

    internal EntPageFieldMap PageFields => EntReg.PageFields;
    internal EntPageFieldMap PageRefFields => EntReg.PageRefFields;
}
