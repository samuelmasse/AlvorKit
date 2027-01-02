namespace AlvorKit;

/// <summary>Builds isolated per-story dependencies combining real services, <see cref="RootScope"/> lookups, and dynamic mocks.</summary>
public class WorkbenchScopeBuilder : IDisposable
{
    private readonly RootScope? root;
    private readonly Injector injector = new();
    private readonly RootUnload storyUnload = new();
    private readonly Dictionary<Type, object> provided = [];
    private readonly List<IDisposable> ownedDisposables = [];

    /// <summary>Gets the isolated <see cref="InjectorScope"/> owned by this builder.</summary>
    public InjectorScope Scope => injector;

    /// <summary>Gets the per-story <see cref="RootUnload"/> invoked when this story scope disposes.</summary>
    public RootUnload Unload => storyUnload;

    /// <summary>Creates a standalone scope builder with no parent <see cref="RootScope"/>.</summary>
    public WorkbenchScopeBuilder() : this(null) { }

    /// <summary>Creates a per-story scope builder forwarding non-collectible root services from <paramref name="root"/>.</summary>
    public WorkbenchScopeBuilder(RootScope? root)
    {
        MockDynamic.Enable();
        this.root = root;
        injector.Handler(new WorkbenchScopeAutoHandler(this));
        provided[typeof(RootUnload)] = storyUnload;

        if (root != null)
            provided[typeof(RootScope)] = root;
    }

    /// <summary>Registers a real service instance for <typeparamref name="T"/> and its concrete runtime type.</summary>
    public WorkbenchScopeBuilder Provide<T>(T instance) where T : notnull
    {
        RegisterInstance(typeof(T), instance, false, true);
        return this;
    }

    /// <summary>Registers a real service instance for <paramref name="serviceType"/>.</summary>
    public WorkbenchScopeBuilder Provide(Type serviceType, object instance)
    {
        RegisterInstance(serviceType, instance, false, true);
        return this;
    }

    /// <summary>Registers an owned <see cref="IDisposable"/> instance to be disposed when this story scope tears down.</summary>
    public WorkbenchScopeBuilder ProvideOwned<T>(T instance) where T : class, IDisposable
    {
        RegisterInstance(typeof(T), instance, true, true);
        return this;
    }

    /// <summary>Creates, registers, and returns a loose dynamic mock for <typeparamref name="T"/>.</summary>
    public T MockLoose<T>() where T : class
    {
        var mock = Mock.CreateLoose<T>();
        RegisterInstance(typeof(T), mock, false, false);
        return mock;
    }

    /// <summary>Creates, registers, and returns a loose dynamic mock for <paramref name="serviceType"/>.</summary>
    public object MockLoose(Type serviceType)
    {
        var mock = Mock.Create(serviceType, MockBehavior.Loose);
        RegisterInstance(serviceType, mock, false, false);
        return mock;
    }

    /// <summary>Creates, registers, and returns a strict dynamic mock for <typeparamref name="T"/>.</summary>
    public T MockStrict<T>() where T : class
    {
        var mock = Mock.Create<T>();
        RegisterInstance(typeof(T), mock, false, false);
        return mock;
    }

    /// <summary>Wraps an existing instance in a partial mock, registers it for <typeparamref name="T"/>, and returns it.</summary>
    public T PartialMock<T>(T instance) where T : class
    {
        var partial = Mock.Partial(instance);
        RegisterInstance(typeof(T), partial, false, true);
        return partial;
    }

    /// <summary>Resolves or constructs <typeparamref name="T"/>, auto-mocking any unprovided mockable dependencies loosely.</summary>
    public T Auto<T>() where T : class => (T)Resolve(typeof(T), []);

    /// <summary>Resolves or constructs <paramref name="type"/>, auto-mocking any unprovided mockable dependencies loosely.</summary>
    public object Auto(Type type) => Resolve(type, []);

    /// <summary>Attempts to retrieve an already-registered service or mock of type <typeparamref name="T"/>.</summary>
    public bool TryGetProvided<T>([NotNullWhen(true)] out T? instance)
    {
        if (provided.TryGetValue(typeof(T), out var found))
        {
            instance = (T)found;
            return true;
        }

        instance = default;
        return false;
    }

    /// <summary>Runs story unload hooks, disposes owned resources, and clears cached references for GC unloading.</summary>
    public void Dispose()
    {
        storyUnload.Run();

        for (var i = ownedDisposables.Count - 1; i >= 0; i--)
            ownedDisposables[i].Dispose();

        ownedDisposables.Clear();
        provided.Clear();
    }

    internal bool TryResolveForHandler(Type type, [NotNullWhen(true)] out object? instance)
    {
        if (provided.TryGetValue(type, out instance))
            return true;

        if (TryResolveFromRoot(type, out instance))
            return true;

        if (CanAutoConstruct(type))
        {
            instance = Resolve(type, []);
            return true;
        }

        instance = null;
        return false;
    }

    private object Resolve(Type type, HashSet<Type> stack)
    {
        if (provided.TryGetValue(type, out var existing))
            return existing;

        if (TryResolveFromRoot(type, out var rootService))
            return rootService;

        if (!stack.Add(type))
            throw new InvalidOperationException($"Circular dependency detected while constructing '{type.FullName}'.");

        try
        {
            if (type.IsInterface || type.IsAbstract)
            {
                var mock = Mock.Create(type, MockBehavior.Loose);
                provided[type] = mock;
                return mock;
            }

            var ctor = SelectConstructor(type);

            if (ctor == null)
            {
                var mock = Mock.Create(type, MockBehavior.Loose);
                provided[type] = mock;
                return mock;
            }

            var parameters = ctor.GetParameters();
            var args = new object?[parameters.Length];

            for (var i = 0; i < parameters.Length; i++)
                args[i] = ResolveParameter(parameters[i], stack);

            var created = ctor.Invoke(args);
            provided[type] = created;
            return created;
        }
        finally
        {
            stack.Remove(type);
        }
    }

    private object? ResolveParameter(ParameterInfo parameter, HashSet<Type> stack)
    {
        var paramType = parameter.ParameterType;

        if (provided.TryGetValue(paramType, out var existing))
            return existing;

        if (TryResolveFromRoot(paramType, out var rootService))
            return rootService;

        if (paramType.IsInterface || paramType.IsAbstract)
            return Resolve(paramType, stack);

        if (paramType.IsClass && paramType != typeof(string) && !paramType.IsArray && !typeof(Delegate).IsAssignableFrom(paramType))
            return Resolve(paramType, stack);

        if (parameter.HasDefaultValue)
            return parameter.DefaultValue;

        if (paramType == typeof(string))
            return string.Empty;

        return paramType.IsValueType ? Activator.CreateInstance(paramType) : null;
    }

    private bool TryResolveFromRoot(Type type, [NotNullWhen(true)] out object? instance)
    {
        if (root == null || type.Assembly.IsCollectible)
        {
            instance = null;
            return false;
        }

        if (root.TryGetExisting(type, out instance))
            return true;

        if (HasRootAttribute(type))
        {
            instance = root.Get(type);
            return true;
        }

        instance = null;
        return false;
    }

    private void RegisterInstance(Type serviceType, object instance, bool owned, bool registerConcreteAlias)
    {
        provided[serviceType] = instance;

        var runtimeType = instance.GetType();

        if (registerConcreteAlias && runtimeType != serviceType)
            provided.TryAdd(runtimeType, instance);

        if (owned && instance is IDisposable disposable)
            ownedDisposables.Add(disposable);
    }

    private static bool CanAutoConstruct(Type type) =>
        type.IsInterface
        || type.IsAbstract
        || (type.IsClass && type != typeof(string) && !type.IsArray && !typeof(Delegate).IsAssignableFrom(type));

    private static ConstructorInfo? SelectConstructor(Type type)
    {
        var ctors = type.GetConstructors(BindingFlags.Public | BindingFlags.Instance);

        if (ctors.Length == 0)
            return null;

        var best = ctors[0];

        for (var i = 1; i < ctors.Length; i++)
        {
            if (ctors[i].GetParameters().Length > best.GetParameters().Length)
                best = ctors[i];
        }

        return best;
    }

    private static bool HasRootAttribute(Type type)
    {
        foreach (var attr in type.GetCustomAttributes(false))
        {
            if (attr is RootAttribute)
                return true;
        }

        return false;
    }
}
