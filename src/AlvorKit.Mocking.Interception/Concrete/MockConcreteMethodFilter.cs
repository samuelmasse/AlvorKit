namespace AlvorKit;

/// <summary>
/// Filters concrete and static methods eligible for automatic <see cref="InterceptionDispatchPlan"/>
/// installation and formats actionable failure diagnostics.
/// </summary>
internal static class MockConcreteMethodFilter
{
    private static readonly MockBackendIdentity BackendIdentity = new(MockBackendKind.Interception, 1);

    /// <summary>Collects eligible concrete instance methods walking from <paramref name="type"/> up to object.</summary>
    internal static List<MethodInfo> CollectInstanceCandidates(
        Type type,
        bool includeVirtuals,
        ConcurrentDictionary<MethodInfo, ulong> installedSlots,
        ConcurrentDictionary<MethodInfo, string> failedReasons)
    {
        const BindingFlags flags =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly;
        var candidates = new List<MethodInfo>();

        for (Type? current = type;
            current != null && current != typeof(object) && current != typeof(ValueType);
            current = current.BaseType)
        {
            if (current.IsGenericType || current.Module.Assembly.IsDynamic)
                continue;

            MethodInfo[] declared = current.GetMethods(flags);

            for (int index = 0; index < declared.Length; index++)
            {
                MethodInfo method = declared[index];

                if (!includeVirtuals && method.IsVirtual && !method.IsFinal)
                    continue;

                if (installedSlots.ContainsKey(method) || failedReasons.ContainsKey(method))
                    continue;

                if (IsEligibleMethod(method))
                    candidates.Add(method);
            }
        }

        return candidates;
    }

    /// <summary>Returns whether a method has a supported IL body and signature for ExactDispatch.</summary>
    internal static bool IsEligibleMethod(MethodInfo method)
    {
        Type? declaring = method.DeclaringType;

        if (declaring == null || declaring.IsValueType || declaring.IsGenericType || method.IsGenericMethod)
            return false;

        if (method.IsAbstract || method.Module.Assembly.IsDynamic)
            return false;

        if (!method.IsStatic && IsObjectOrRecordContractMethod(method))
            return false;

        const MethodImplAttributes unsupportedImpl =
            MethodImplAttributes.InternalCall | MethodImplAttributes.Native
            | MethodImplAttributes.Runtime | MethodImplAttributes.Unmanaged;

        if ((method.MethodImplementationFlags & unsupportedImpl) != 0 || method.GetMethodBody() == null)
            return false;

        MockOperationKind kind = method.IsStatic
            ? MockOperationKind.StaticMethod
            : MockOperationKind.InstanceMethod;
        return MockSignatureValidator.Validate(method, BackendIdentity, kind).IsSupported;
    }

    /// <summary>Returns whether a method referenced inside a capture delegate is a user/application target.</summary>
    internal static bool IsCaptureAutoTarget(MethodInfo method)
    {
        Type? declaring = method.DeclaringType;

        if (declaring == null)
            return false;

        string? assemblyName = declaring.Assembly.GetName().Name;

        if (assemblyName == null)
            return false;

        if (assemblyName.StartsWith("System.", StringComparison.Ordinal)
            || assemblyName == "System"
            || assemblyName == "mscorlib"
            || assemblyName == "netstandard"
            || assemblyName.StartsWith("Microsoft.", StringComparison.Ordinal)
            || assemblyName is "AlvorKit.Mocking" or "AlvorKit.Mocking.Emit"
                or "AlvorKit.Mocking.Dynamic" or "AlvorKit.Mocking.Interception"
                or "AlvorKit.Interception" or "AlvorKit.Interception.CoreClr")
        {
            return false;
        }

        return true;
    }

    /// <summary>Formats a concise diagnostic describing why automatic dispatch installation failed.</summary>
    internal static string FormatInstallFailure(MethodInfo method, Exception exception)
    {
        string moduleName = method.Module.Assembly.GetName().Name ?? method.Module.Name;

        if (exception is UnauthorizedAccessException
            || (exception is COMException com && com.HResult == unchecked((int)0x80070005)))
        {
            return $"module '{moduleName}' is not in ALVORKIT_INTERCEPTION_MODULES.";
        }

        return exception.Message;
    }

    /// <summary>Produces an actionable diagnostic when a capture lambda missed an unintercepted concrete call.</summary>
    internal static string? DiagnoseMissedCapture(
        List<MethodInfo> referenced,
        bool hasLiveBackend,
        ConcurrentDictionary<MethodInfo, string> failedReasons)
    {
        for (int index = 0; index < referenced.Count; index++)
        {
            MethodInfo method = referenced[index];

            if (!IsCaptureAutoTarget(method))
                continue;

            bool isNonVirtualOrStatic = method.IsStatic || !method.IsVirtual || method.IsFinal;

            if (!isNonVirtualOrStatic && !hasLiveBackend)
                continue;

            string name = $"{method.DeclaringType?.Name}.{method.Name}";

            if (!hasLiveBackend)
            {
                return $"Cannot intercept concrete method '{name}' because no live Interception backend is active. " +
                    "Import AlvorKit.Mocking.Interception.targets (or run via AlvorKit.Script.TestInterception) " +
                    "and call MockInterception.Enable(InterceptionProfiler.Connect()).";
            }

            if (failedReasons.TryGetValue(method, out string? reason))
                return $"Concrete method '{name}' could not be intercepted: {reason}";

            if (method.IsGenericMethod || method.DeclaringType?.IsGenericType == true)
            {
                return $"Concrete non-virtual generic method or generic-type method '{name}' is not supported " +
                    "by ExactDispatch yet. Make the member virtual, extract an interface, or use a real instance.";
            }
        }

        return null;
    }

    private static bool IsObjectOrRecordContractMethod(MethodInfo method)
    {
        if (method.GetBaseDefinition().DeclaringType == typeof(object))
            return true;

        if (method.Name == "<Clone>$")
            return true;

        if (method.IsSpecialName
            && method.Name == "get_EqualityContract"
            && method.ReturnType == typeof(Type)
            && method.GetParameters().Length == 0)
        {
            return true;
        }

        if (!method.IsDefined(typeof(CompilerGeneratedAttribute), false))
            return false;

        if (method.Name == "PrintMembers")
            return true;

        ParameterInfo[] parameters = method.GetParameters();
        return method.Name == "Equals"
            && parameters.Length == 1
            && parameters[0].ParameterType == method.DeclaringType;
    }
}
