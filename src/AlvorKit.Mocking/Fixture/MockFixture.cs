using System.Runtime.ExceptionServices;

namespace AlvorKit;

/// <summary>
/// Holds declared mocks, provided instances, auto-created dependencies, and constructed systems under test
/// produced by <see cref="Mock.Init(object)"/> or <see cref="Mock.Auto{TSut}()"/>.
/// </summary>
public class MockFixture
{
    private readonly List<DependencyEntry> declared = [];
    private readonly Dictionary<Type, object> autoMocks = [];
    private readonly Dictionary<Type, object> suts = [];
    private readonly MockBehavior defaultUndeclaredBehavior;

    /// <summary>Creates an empty fixture with the requested fallback behavior for undeclared dependencies.</summary>
    internal MockFixture(MockBehavior defaultUndeclaredBehavior) =>
        this.defaultUndeclaredBehavior = defaultUndeclaredBehavior;

    /// <summary>Gets the mock or provided instance registered or auto-created for <typeparamref name="T"/>.</summary>
    public T Get<T>() where T : class => (T)Get(typeof(T));

    /// <summary>Gets the mock or provided instance registered or auto-created for <paramref name="type"/>.</summary>
    public object Get(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);

        if (TryResolveDeclared(type, null, out object? existing))
        {
            if (existing == null)
                throw new MockException($"Provided dependency for '{type.Name}' is null.");

            return existing;
        }

        if (autoMocks.TryGetValue(type, out object? cached))
            return cached;

        object created = Mock.Create(type, defaultUndeclaredBehavior);
        autoMocks[type] = created;
        return created;
    }

    /// <summary>Gets the constructed system under test for <typeparamref name="T"/>.</summary>
    public T GetSut<T>() where T : class
    {
        if (suts.TryGetValue(typeof(T), out object? existing))
            return (T)existing;

        T created = Create<T>(defaultUndeclaredBehavior);
        suts[typeof(T)] = created;
        return created;
    }

    /// <summary>Constructs one instance of <typeparamref name="T"/> using this fixture's dependency pool.</summary>
    public T Create<T>() where T : class => Create<T>(defaultUndeclaredBehavior);

    /// <summary>
    /// Constructs one instance of <typeparamref name="T"/> using this fixture's dependency pool
    /// and the specified fallback behavior for undeclared dependencies.
    /// </summary>
    public T Create<T>(MockBehavior undeclaredBehavior) where T : class =>
        (T)Create(typeof(T), undeclaredBehavior);

    /// <summary>Registers a declared mock or provided value into this fixture's dependency pool.</summary>
    internal void RegisterDeclared(Type type, string name, object? value) =>
        declared.Add(new(type, NormalizeMemberName(name), value));

    /// <summary>Registers a constructed system under test for lookup via <see cref="GetSut{T}"/>.</summary>
    internal void RegisterSut(Type type, object instance) => suts[type] = instance;

    /// <summary>Constructs an instance of <paramref name="sutType"/> by injecting resolved dependencies.</summary>
    internal object Create(Type sutType, MockBehavior undeclaredBehavior)
    {
        ArgumentNullException.ThrowIfNull(sutType);

        if (sutType.IsAbstract || sutType.IsInterface)
            throw new MockException($"Cannot construct abstract or interface SUT type '{sutType.FullName}'.");

        ConstructorInfo constructor = SelectConstructor(sutType);
        ParameterInfo[] parameters = constructor.GetParameters();
        var arguments = new object?[parameters.Length];

        for (int index = 0; index < parameters.Length; index++)
            arguments[index] = ResolveParameter(sutType, parameters[index], undeclaredBehavior);

        try
        {
            return constructor.Invoke(arguments);
        }
        catch (TargetInvocationException exception) when (exception.InnerException != null)
        {
            ExceptionDispatchInfo.Capture(exception.InnerException).Throw();
            throw;
        }
    }

    private object? ResolveParameter(Type sutType, ParameterInfo parameter, MockBehavior undeclaredBehavior)
    {
        Type paramType = parameter.ParameterType;
        string? paramName = parameter.Name;

        if (TryResolveDeclared(paramType, paramName, out object? found))
            return found;

        if (parameter.HasDefaultValue)
            return parameter.DefaultValue;

        if (IsAutoMockable(paramType))
        {
            if (autoMocks.TryGetValue(paramType, out object? cached))
                return cached;

            object created = Mock.Create(paramType, undeclaredBehavior);
            autoMocks[paramType] = created;
            return created;
        }

        if (paramType.IsValueType)
            return Activator.CreateInstance(paramType);

        throw new MockException(
            $"Cannot auto-create parameter '{paramName}' of non-mockable type '{paramType.Name}' " +
            $"for SUT '{sutType.Name}'. Add a [Provide] field or call Use(...) for it.");
    }

    private bool TryResolveDeclared(Type targetType, string? parameterName, out object? value)
    {
        if (TryFindBestMatch(targetType, parameterName, exact: true, out value))
            return true;

        return TryFindBestMatch(targetType, parameterName, exact: false, out value);
    }

    private bool TryFindBestMatch(Type targetType, string? parameterName, bool exact, out object? value)
    {
        int matchCount = 0;
        int matchedIndex = -1;
        string? normalizedParam = parameterName != null ? NormalizeMemberName(parameterName) : null;

        for (int index = 0; index < declared.Count; index++)
        {
            DependencyEntry entry = declared[index];
            bool typeMatches = exact ? entry.Type == targetType : targetType.IsAssignableFrom(entry.Type);

            if (!typeMatches)
                continue;

            matchCount++;
            matchedIndex = index;

            if (normalizedParam != null && string.Equals(entry.Name, normalizedParam, StringComparison.OrdinalIgnoreCase))
            {
                value = entry.Value;
                return true;
            }
        }

        if (matchCount == 1)
        {
            value = declared[matchedIndex].Value;
            return true;
        }

        if (matchCount > 1)
        {
            throw new MockException(
                $"Multiple declared dependencies match type '{targetType.Name}' for parameter '{parameterName}'. " +
                "Name each field to match its constructor parameter name.");
        }

        value = null;
        return false;
    }

    private static ConstructorInfo SelectConstructor(Type sutType)
    {
        ConstructorInfo[] constructors = sutType.GetConstructors(BindingFlags.Public | BindingFlags.Instance);

        if (constructors.Length == 0)
            constructors = sutType.GetConstructors(BindingFlags.NonPublic | BindingFlags.Instance);

        if (constructors.Length == 0)
            throw new MockException($"SUT type '{sutType.FullName}' has no accessible instance constructor.");

        ConstructorInfo best = constructors[0];
        int bestCount = best.GetParameters().Length;

        for (int index = 1; index < constructors.Length; index++)
        {
            int count = constructors[index].GetParameters().Length;

            if (count > bestCount)
            {
                best = constructors[index];
                bestCount = count;
            }
        }

        return best;
    }

    private static bool IsAutoMockable(Type type) =>
        (type.IsInterface || type.IsClass)
        && type != typeof(string)
        && type != typeof(object)
        && !type.IsArray
        && !typeof(Delegate).IsAssignableFrom(type);

    private static string NormalizeMemberName(string name) =>
        name.Length > 1 && name[0] == '_' ? name[1..] : name;

    private readonly record struct DependencyEntry(Type Type, string Name, object? Value);
}
