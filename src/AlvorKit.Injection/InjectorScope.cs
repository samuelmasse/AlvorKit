namespace AlvorKit;

/// <summary>
/// Base class for root and nested injector scopes.
/// </summary>
public abstract partial class InjectorScope
{
    /// <summary>
    /// Mutable state backing this scope, assigned by the root injector or by a parent scope.
    /// </summary>
    internal InjectorScopeState? State { get; set; } = null;

    /// <summary>
    /// Creates a child scope with its own scoped service cache and attribute gate.
    /// </summary>
    public T Scope<T>() where T : InjectorScope
    {
        ValidateInitialized(State);
        lock (State.Root)
        {
            var type = typeof(T);
            var constructor = GetConstructor(State.Root, type);
            var attributeType = GetAttributeType(State.Root, type);
            ValidateAttributeType(type, attributeType);

            var scope = (T)constructor.Invoke([]);
            scope.State = new(State.Root, State, attributeType, scope);
            scope.Add(scope);

            return scope;
        }
    }

    /// <summary>
    /// Adds an inclusion regex; once any include exists, services must match one include from this scope or an ancestor.
    /// </summary>
    public void Include(Regex pattern)
    {
        ValidateInitialized(State);
        lock (State.Root)
        {
            State.Include(pattern);
        }
    }

    /// <summary>
    /// Adds a custom dependency construction handler to this scope.
    /// </summary>
    public void Handler(InjectorCustomHandler handler)
    {
        ValidateInitialized(State);
        lock (State.Root)
        {
            State.Handler(handler);
        }
    }

    /// <summary>
    /// Gets or creates the cached service instance for <paramref name="type"/> in the nearest valid scope.
    /// </summary>
    public object Get(Type type)
    {
        ValidateInitialized(State);
        lock (State.Root)
        {
            return State.Get(type);
        }
    }

    /// <summary>
    /// Gets or creates the cached service instance for <typeparamref name="T"/> in the nearest valid scope.
    /// </summary>
    public T Get<T>()
    {
        ValidateInitialized(State);
        lock (State.Root)
        {
            return (T)State.Get(typeof(T));
        }
    }

    /// <summary>
    /// Gets an already-cached service instance for <paramref name="type"/> in this scope or an ancestor without constructing it.
    /// </summary>
    public bool TryGetExisting(Type type, [NotNullWhen(true)] out object? instance)
    {
        ValidateInitialized(State);
        lock (State.Root)
            return State.TryGetExisting(type, out instance);
    }

    /// <summary>
    /// Gets an already-cached service instance for <typeparamref name="T"/> in this scope or an ancestor without constructing it.
    /// </summary>
    public bool TryGetExisting<T>([NotNullWhen(true)] out T? instance)
    {
        if (TryGetExisting(typeof(T), out var found))
        {
            instance = (T)found;
            return true;
        }

        instance = default;
        return false;
    }

    /// <summary>
    /// Creates a new instance of <paramref name="type"/> without caching the constructed instance.
    /// </summary>
    public object New(Type type)
    {
        ValidateInitialized(State);
        lock (State.Root)
        {
            return State.New(type);
        }
    }

    /// <summary>
    /// Creates a new instance of <typeparamref name="T"/> without caching the constructed instance.
    /// </summary>
    public T New<T>()
    {
        ValidateInitialized(State);
        lock (State.Root)
        {
            return (T)State.New(typeof(T));
        }
    }

    /// <summary>
    /// Registers an already-created instance in this scope. Unmarked types take the registering scope's lifetime;
    /// types with an injector attribute must match the scope.
    /// </summary>
    public void Add(object instance)
    {
        ValidateInitialized(State);
        lock (State.Root)
        {
            State.Add(instance);
        }
    }

    /// <summary>Adds an observer that receives weak-ownership inputs for subsequently created instances.</summary>
    public void Observe(IInjectorInstanceObserver observer)
    {
        ArgumentNullException.ThrowIfNull(observer);
        ValidateInitialized(State);
        lock (State.Root)
        {
            if (!State.Root.InstanceObservers.Contains(observer))
                State.Root.InstanceObservers.Add(observer);
        }
    }

    /// <summary>Stops sending instance-ownership notifications to an observer.</summary>
    public void StopObserving(IInjectorInstanceObserver observer)
    {
        ArgumentNullException.ThrowIfNull(observer);
        ValidateInitialized(State);
        lock (State.Root)
            State.Root.InstanceObservers.Remove(observer);
    }

    /// <summary>
    /// Captures all service instances currently cached in this scope without triggering lazy construction.
    /// </summary>
    public InjectorScopeInstance[] SnapshotInstances()
    {
        ValidateInitialized(State);
        lock (State.Root)
            return State.SnapshotInstances();
    }

}

/// <summary>
/// Base class for scopes that construct services marked with <typeparamref name="T"/> and accept supplied unmarked instances.
/// </summary>
public class InjectorScope<T> : InjectorScope where T : InjectorAttribute;
