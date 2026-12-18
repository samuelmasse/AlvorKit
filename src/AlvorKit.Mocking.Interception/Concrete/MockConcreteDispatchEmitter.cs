namespace AlvorKit;

/// <summary>
/// Emits collectible exact static dispatch methods whose signatures match the native
/// <see cref="InterceptionDispatchPlan"/> <c>calli</c> ABI for concrete and static methods.
/// </summary>
internal class MockConcreteDispatchEmitter
{
    private static readonly ConditionalWeakTable<Module, MockConcreteDispatchEmitter> Caches = [];
    private static readonly MockBackendIdentity Backend = new(MockBackendKind.Interception, 1);
    private static readonly ConstructorInfo AccessConstructor =
        typeof(System.Runtime.CompilerServices.IgnoresAccessChecksToAttribute).GetConstructor([typeof(string)])!;
    private static int nextTypeId;

    private readonly Lock emitLock = new();
    private readonly HashSet<string> accessibleAssemblies = [];
    private readonly AssemblyBuilder assembly;
    private readonly ModuleBuilder module;

    private MockConcreteDispatchEmitter(Assembly sourceAssembly)
    {
        string name = $"AlvorKit.Mocking.ConcreteDispatch.{Guid.NewGuid():N}";
        assembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName(name), AssemblyBuilderAccess.RunAndCollect);
        GrantAccess(typeof(MockConcreteDispatchEmitter).Assembly);
        GrantAccess(typeof(MockInterceptionOperationRuntime).Assembly);
        GrantAccess(sourceAssembly);
        module = assembly.DefineDynamicModule(name);
    }

    /// <summary>Emits and prepares one exact handler function pointer for a concrete or static method.</summary>
    internal static nint EmitAndPrepare(MethodInfo operation, ulong slotId)
    {
        MockConcreteDispatchEmitter emitter = Caches.GetValue(
            operation.Module,
            static sourceModule => new(sourceModule.Assembly));
        return emitter.EmitCore(operation, slotId);
    }

    private nint EmitCore(MethodInfo operation, ulong slotId)
    {
        lock (emitLock)
        {
            GrantMethodAccess(operation);
            MockOperationKind operationKind = operation.IsStatic
                ? MockOperationKind.StaticMethod
                : MockOperationKind.InstanceMethod;
            MockTypedTrampolineArtifact trampoline = MockTypedTrampolineCache.GetOrCreate(
                operation, Backend, operationKind);

            TypeBuilder type = module.DefineType(
                $"ConcreteDispatch_{Interlocked.Increment(ref nextTypeId)}",
                TypeAttributes.Public | TypeAttributes.Abstract | TypeAttributes.Sealed);
            FieldBuilder targetMethodField = type.DefineField(
                "TargetMethod", typeof(MethodInfo), FieldAttributes.Public | FieldAttributes.Static);
            FieldBuilder slotIdField = type.DefineField(
                "SlotId", typeof(ulong), FieldAttributes.Public | FieldAttributes.Static);

            MethodBuilder dispatch = type.DefineMethod(
                "Dispatch",
                MethodAttributes.Public | MethodAttributes.Static | MethodAttributes.HideBySig,
                CallingConventions.Standard);
            SetSignature(dispatch, operation);
            DefineParameters(dispatch, operation);
            MockConcreteDispatchIl.Emit(
                dispatch.GetILGenerator(), operation, targetMethodField, slotIdField, trampoline);

            Type generated = type.CreateType()!;
            generated.GetField("TargetMethod")!.SetValue(null, operation);
            generated.GetField("SlotId")!.SetValue(null, slotId);
            MethodInfo compiled = generated.GetMethod("Dispatch", BindingFlags.Public | BindingFlags.Static)!;
            RuntimeHelpers.PrepareMethod(compiled.MethodHandle);
            return compiled.MethodHandle.GetFunctionPointer();
        }
    }

    private void GrantMethodAccess(MethodInfo operation)
    {
        if (operation.DeclaringType != null)
            GrantTypeAccess(operation.DeclaringType);

        GrantTypeAccess(operation.ReturnType);
        GrantModifierAccess(operation.ReturnParameter);

        foreach (ParameterInfo parameter in operation.GetParameters())
        {
            GrantTypeAccess(parameter.ParameterType);
            GrantModifierAccess(parameter);
        }
    }

    private void GrantAccess(Assembly targetAssembly)
    {
        string? name = targetAssembly.GetName().Name;

        if (name == null || !accessibleAssemblies.Add(name))
            return;

        assembly.SetCustomAttribute(new CustomAttributeBuilder(AccessConstructor, [name]));
    }

    private void GrantModifierAccess(ParameterInfo parameter)
    {
        foreach (Type modifier in parameter.GetRequiredCustomModifiers())
            GrantTypeAccess(modifier);

        foreach (Type modifier in parameter.GetOptionalCustomModifiers())
            GrantTypeAccess(modifier);
    }

    private void GrantTypeAccess(Type type)
    {
        GrantAccess(type.Assembly);

        if (type.HasElementType)
            GrantTypeAccess(type.GetElementType()!);

        foreach (Type argument in type.GetGenericArguments())
            GrantTypeAccess(argument);
    }

    private static void SetSignature(MethodBuilder dispatch, MethodInfo operation)
    {
        ParameterInfo[] parameters = operation.GetParameters();
        int offset = operation.IsStatic ? 0 : 1;
        var types = new Type[parameters.Length + offset];
        var required = new Type[types.Length][];
        var optional = new Type[types.Length][];

        if (!operation.IsStatic)
        {
            types[0] = operation.DeclaringType!;
            required[0] = [];
            optional[0] = [];
        }

        for (int index = 0; index < parameters.Length; index++)
        {
            ParameterInfo parameter = parameters[index];
            types[index + offset] = parameter.ParameterType;
            required[index + offset] = parameter.GetRequiredCustomModifiers();
            optional[index + offset] = parameter.GetOptionalCustomModifiers();
        }

        dispatch.SetSignature(
            operation.ReturnType,
            operation.ReturnParameter.GetRequiredCustomModifiers(),
            operation.ReturnParameter.GetOptionalCustomModifiers(),
            types,
            required,
            optional);
    }

    private static void DefineParameters(MethodBuilder dispatch, MethodInfo operation)
    {
        dispatch.DefineParameter(0, operation.ReturnParameter.Attributes, operation.ReturnParameter.Name);
        int offset = operation.IsStatic ? 0 : 1;

        if (!operation.IsStatic)
            dispatch.DefineParameter(1, ParameterAttributes.None, "__receiver");

        ParameterInfo[] parameters = operation.GetParameters();

        for (int index = 0; index < parameters.Length; index++)
        {
            ParameterInfo parameter = parameters[index];
            ParameterBuilder defined = dispatch.DefineParameter(
                index + offset + 1, parameter.Attributes, parameter.Name);
            CopyScopedMetadata(parameter, defined);
        }
    }

    private static void CopyScopedMetadata(ParameterInfo source, ParameterBuilder destination)
    {
        foreach (CustomAttributeData attribute in source.GetCustomAttributesData())
        {
            if (attribute.AttributeType.FullName != "System.Runtime.CompilerServices.ScopedRefAttribute"
                || attribute.ConstructorArguments.Count != 0
                || attribute.NamedArguments.Count != 0)
            {
                continue;
            }

            destination.SetCustomAttribute(new CustomAttributeBuilder(attribute.Constructor, []));
        }
    }
}
