namespace AlvorKit;

using System;
using System.Collections;
using System.Collections.Generic;

/// <summary>Value-equatable immutable array wrapper for Roslyn incremental generator models.</summary>
internal readonly struct EquatableArray<T>(T[]? items) : IEquatable<EquatableArray<T>>, IEnumerable<T>
    where T : IEquatable<T>
{
    private readonly T[]? items = items;

    /// <summary>Gets the number of elements stored in this array.</summary>
    public int Length => items == null ? 0 : items.Length;

    /// <summary>Gets the element at <paramref name="index"/>.</summary>
    public T this[int index] => (items ?? [])[index];

    /// <inheritdoc/>
    public bool Equals(EquatableArray<T> other)
    {
        var left = items;
        var right = other.items;

        if (ReferenceEquals(left, right))
            return true;

        var leftLen = left == null ? 0 : left.Length;
        var rightLen = right == null ? 0 : right.Length;

        if (leftLen != rightLen)
            return false;

        for (var i = 0; i < leftLen; i++)
        {
            if (!left![i].Equals(right![i]))
                return false;
        }

        return true;
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is EquatableArray<T> other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        if (items == null || items.Length == 0)
            return 0;

        unchecked
        {
            var hash = 17;

            for (var i = 0; i < items.Length; i++)
                hash = (hash * 31) + items[i].GetHashCode();

            return hash;
        }
    }

    /// <inheritdoc/>
    public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)(items ?? [])).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
