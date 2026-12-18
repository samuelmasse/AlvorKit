namespace AlvorKit;

/// <summary>Custom ref struct payload used to verify ref-struct argument interception.</summary>
public readonly ref struct ConcreteTokenSpan
{
    private readonly ReadOnlySpan<char> _text;

    /// <summary>Creates a token view over a character span.</summary>
    public ConcreteTokenSpan(ReadOnlySpan<char> text) => _text = text;

    /// <summary>Gets the character count of the token.</summary>
    public int Length => _text.Length;
}

/// <summary>Interface implemented non-virtually on a concrete class.</summary>
public interface IConcreteClock
{
    /// <summary>Returns the current tick count.</summary>
    int NowTick();
}

/// <summary>Base concrete dependency with a non-virtual method.</summary>
public class ConcreteBaseService
{
    /// <summary>Non-virtual method inherited by derived concrete dependencies.</summary>
    public int BaseScale(int value) => value * 2;
}

/// <summary>Classic concrete non-virtual dependency class (no virtuals, no interfaces required).</summary>
public class ConcreteInventoryStore(int initialStock) : ConcreteBaseService, IConcreteClock
{
    private int _stock = initialStock;
    private int _slotValue;
    private int _refTarget = 42;
    private int _originalCalls;

    /// <summary>Gets how many real non-mocked calls ran on this instance.</summary>
    public int OriginalCalls => _originalCalls;

    /// <summary>Public event raised when stock changes.</summary>
    public event EventHandler<int>? StockChanged;

    /// <summary>Internal event raised when audited.</summary>
    internal event EventHandler? Audited;

    /// <summary>Non-virtual property.</summary>
    public int Stock
    {
        get
        {
            _originalCalls++;
            return _stock;
        }
        set
        {
            _originalCalls++;
            _stock = value;
        }
    }

    /// <summary>Non-virtual indexer.</summary>
    public int this[int index]
    {
        get
        {
            _originalCalls++;
            return _slotValue + index;
        }
        set
        {
            _originalCalls++;
            _slotValue = value + index;
        }
    }

    /// <summary>Final interface implementation method.</summary>
    public int NowTick()
    {
        _originalCalls++;
        return 1000;
    }

    /// <summary>Non-virtual method returning a computed value.</summary>
    public int ComputeTotal(int unitPrice, int count)
    {
        _originalCalls++;
        return unitPrice * count;
    }

    /// <summary>Non-virtual void method.</summary>
    public void Reserve(string sku, int quantity)
    {
        _ = sku;
        _originalCalls++;
        _stock -= quantity;
    }

    /// <summary>Non-virtual method with in, ref, and out parameters.</summary>
    public int Adjust(in int delta, ref int running, out int snapshot)
    {
        _originalCalls++;
        running += delta;
        snapshot = running * 10;
        return running;
    }

    /// <summary>Non-virtual method accepting a span and ref struct.</summary>
    public int Measure(ReadOnlySpan<int> values, ConcreteTokenSpan token)
    {
        _originalCalls++;
        return values.Length + token.Length;
    }

    /// <summary>Non-virtual method returning a managed reference.</summary>
    public ref int RefSlot()
    {
        _originalCalls++;
        return ref _refTarget;
    }

    /// <summary>Non-virtual method returning a readonly managed reference.</summary>
    public ref readonly int ReadonlyRefSlot()
    {
        _originalCalls++;
        return ref _refTarget;
    }

    /// <summary>Non-virtual method invoking another non-virtual method on this instance.</summary>
    public int DoubleComputed(int unitPrice, int count) => ComputeTotal(unitPrice, count) * 2;

    /// <summary>Non-virtual method that throws in its real implementation.</summary>
    public int Explode(int code)
    {
        _originalCalls++;
        throw new InvalidOperationException($"Boom:{code}");
    }

    /// <summary>Non-virtual generic method (unsupported by callee-side exact dispatch).</summary>
    public T GenericEcho<T>(T value) => value;

    /// <summary>Raises the public StockChanged event directly on a real instance.</summary>
    public void FireRealStockChanged(int value) => StockChanged?.Invoke(this, value);

    /// <summary>Raises the internal Audited event directly on a real instance.</summary>
    internal void FireRealAudited() => Audited?.Invoke(this, EventArgs.Empty);
}

/// <summary>Sealed concrete dependency class.</summary>
public sealed class SealedPricingEngine
{
    /// <summary>Computes a sealed non-virtual quote.</summary>
    public int Quote(int weight, int distance) => weight * distance;
}

/// <summary>Record class with concrete domain method and compiler-synthesized Equals/GetHashCode/ToString.</summary>
public record ConcreteOrderRecord(string Id, int Quantity)
{
    /// <summary>Non-virtual method on a record class.</summary>
    public int CalculateFee(int rate) => Quantity * rate;
}

/// <summary>Static helper with non-virtual static methods.</summary>
public static class ConcreteStaticClock
{
    /// <summary>Returns a real deterministic value unless mocked inside a session.</summary>
    public static int ReadEpoch(int offset) => 500 + offset;

    /// <summary>Static void notification.</summary>
    public static void RecordPing(string label)
    {
        _ = label;
    }
}

/// <summary>Classic SUT taking concrete non-virtual dependencies directly via constructor injection.</summary>
public class ConcreteCheckoutService(ConcreteInventoryStore store, SealedPricingEngine pricing)
{
    private readonly ConcreteInventoryStore _store = store;
    private readonly SealedPricingEngine _pricing = pricing;

    /// <summary>Executes checkout using both concrete dependencies and static clock.</summary>
    public int PlaceOrder(string sku, int count, int weight, int distance)
    {
        int subtotal = _store.ComputeTotal(10, count);
        int shipping = _pricing.Quote(weight, distance);
        _store.Reserve(sku, count);
        return subtotal + shipping;
    }

    /// <summary>Places a timestamped order combining concrete and static calls.</summary>
    public int PlaceTimedOrder(string sku, int count)
    {
        int total = _store.ComputeTotal(5, count);
        int epoch = ConcreteStaticClock.ReadEpoch(1);
        _store.Reserve(sku, count);
        return total + epoch;
    }
}
