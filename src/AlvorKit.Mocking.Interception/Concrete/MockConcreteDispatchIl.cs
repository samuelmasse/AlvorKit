namespace AlvorKit;

/// <summary>
/// Emits the IL body of an exact callee-side dispatch handler invoked directly by
/// <see cref="InterceptionDispatchPlan"/> via native <c>calli</c>.
/// </summary>
internal static class MockConcreteDispatchIl
{
    private static readonly MethodInfo GetStaticReceiverMethod =
        typeof(MockConcreteMethodRegistry).GetMethod(
            nameof(MockConcreteMethodRegistry.GetStaticReceiver),
            BindingFlags.Static | BindingFlags.NonPublic)!;
    private static readonly MethodInfo PushBypassMethod =
        typeof(MockConcreteBypass).GetMethod(
            nameof(MockConcreteBypass.Push),
            BindingFlags.Static | BindingFlags.NonPublic)!;
    private static readonly MethodInfo PopBypassMethod =
        typeof(MockConcreteBypass).GetMethod(
            nameof(MockConcreteBypass.Pop),
            BindingFlags.Static | BindingFlags.NonPublic)!;

    /// <summary>Emits one complete exact callee-dispatch method body.</summary>
    internal static void Emit(
        ILGenerator il,
        MethodInfo operation,
        FieldBuilder targetMethodField,
        FieldBuilder slotIdField,
        MockTypedTrampolineArtifact trampoline)
    {
        bool isStatic = operation.IsStatic;
        Type returnType = operation.ReturnType;
        bool hasResult = returnType != typeof(void);
        bool isManagedReference = MockManagedReferenceAbi.IsSupported(returnType);
        int parameterOffset = isStatic ? 0 : 1;
        int totalArguments = operation.GetParameters().Length + parameterOffset;

        LocalBuilder continuation = il.DeclareLocal(typeof(MockDispatchContinuation));
        LocalBuilder? result = hasResult && !isManagedReference ? il.DeclareLocal(returnType) : null;
        LocalBuilder? factory = isManagedReference
            ? il.DeclareLocal(MockManagedReferenceAbi.FactoryType(returnType))
            : null;
        LocalBuilder? alias = isManagedReference ? il.DeclareLocal(returnType) : null;
        LocalBuilder? staticReceiver = isStatic ? il.DeclareLocal(typeof(object)) : null;
        LocalBuilder bypassToken = il.DeclareLocal(typeof(int));

        Label dispatch = il.DefineLabel();
        Label runOriginal = il.DefineLabel();
        Label originalTracked = il.DefineLabel();
        Label originalUntracked = il.DefineLabel();

        if (isStatic)
        {
            il.Emit(OpCodes.Ldsfld, slotIdField);
            il.Emit(OpCodes.Call, GetStaticReceiverMethod);
            il.Emit(OpCodes.Stloc, staticReceiver!);
            il.Emit(OpCodes.Ldloc, staticReceiver!);
            il.Emit(OpCodes.Brtrue, dispatch);
            il.Emit(OpCodes.Br, originalUntracked);
        }

        il.MarkLabel(dispatch);
        EmitPrefixCall(
            il, operation, targetMethodField, trampoline.Prefix,
            result, factory, staticReceiver, parameterOffset, continuation);
        il.Emit(OpCodes.Brtrue, runOriginal);

        EmitHandledReturn(
            il, operation, trampoline.Finalizer, result, factory, alias, continuation, parameterOffset);

        il.MarkLabel(runOriginal);
        il.Emit(OpCodes.Ldloc, continuation);
        il.Emit(OpCodes.Brtrue, originalTracked);

        il.MarkLabel(originalUntracked);
        EmitUntrackedOriginal(
            il, operation, slotIdField, isStatic, totalArguments, bypassToken, alias ?? result);

        il.MarkLabel(originalTracked);
        EmitTrackedOriginal(
            il, operation, slotIdField, isStatic, totalArguments, parameterOffset,
            trampoline.Finalizer, bypassToken, result, alias, continuation);
    }

    private static void EmitPrefixCall(
        ILGenerator il,
        MethodInfo operation,
        FieldBuilder targetMethodField,
        MethodInfo prefix,
        LocalBuilder? result,
        LocalBuilder? factory,
        LocalBuilder? staticReceiver,
        int parameterOffset,
        LocalBuilder continuation)
    {
        il.Emit(OpCodes.Ldsfld, targetMethodField);

        if (staticReceiver == null)
            il.Emit(OpCodes.Ldarg_0);
        else il.Emit(OpCodes.Ldloc, staticReceiver);

        if (operation.ReturnType != typeof(void))
            il.Emit(OpCodes.Ldloca, factory ?? result!);

        MockInterceptionWrapperCompletionIl.EmitOperationArguments(il, operation, parameterOffset);
        il.Emit(OpCodes.Ldloca, continuation);
        il.Emit(OpCodes.Call, prefix);
    }

    private static void EmitHandledReturn(
        ILGenerator il,
        MethodInfo operation,
        MethodInfo finalizer,
        LocalBuilder? result,
        LocalBuilder? factory,
        LocalBuilder? alias,
        LocalBuilder continuation,
        int parameterOffset)
    {
        if (factory == null)
        {
            if (result != null)
                il.Emit(OpCodes.Ldloc, result);

            il.Emit(OpCodes.Ret);
            return;
        }

        Label tracked = il.DefineLabel();
        il.Emit(OpCodes.Ldloc, continuation);
        il.Emit(OpCodes.Brtrue, tracked);
        il.Emit(OpCodes.Ldloc, factory);
        il.Emit(OpCodes.Callvirt, MockInterceptionWrapperCompletionIl.FactoryInvoke(operation.ReturnType));
        il.Emit(OpCodes.Ret);

        il.MarkLabel(tracked);
        Label returned = il.BeginExceptionBlock();
        il.Emit(OpCodes.Ldloc, factory);
        il.Emit(OpCodes.Callvirt, MockInterceptionWrapperCompletionIl.FactoryInvoke(operation.ReturnType));
        il.Emit(OpCodes.Stloc, alias!);
        il.Emit(OpCodes.Leave, returned);
        il.BeginCatchBlock(typeof(Exception));
        MockInterceptionWrapperCompletionIl.EmitThrown(
            il, operation, finalizer, null, alias, continuation, parameterOffset);
        il.Emit(OpCodes.Rethrow);
        il.EndExceptionBlock();

        MockInterceptionWrapperCompletionIl.EmitReturned(
            il, operation, finalizer, null, alias, continuation, parameterOffset);
        il.Emit(OpCodes.Ldloc, alias!);
        il.Emit(OpCodes.Ret);
    }

    private static void EmitUntrackedOriginal(
        ILGenerator il,
        MethodInfo operation,
        FieldBuilder slotIdField,
        bool isStatic,
        int totalArguments,
        LocalBuilder bypassToken,
        LocalBuilder? storage)
    {
        EmitPushBypass(il, slotIdField, isStatic, bypassToken);
        Label done = il.BeginExceptionBlock();
        EmitDirectOriginalCall(il, operation, totalArguments, storage);
        il.Emit(OpCodes.Leave, done);
        il.BeginFinallyBlock();
        il.Emit(OpCodes.Ldloc, bypassToken);
        il.Emit(OpCodes.Call, PopBypassMethod);
        il.EndExceptionBlock();

        if (storage != null)
            il.Emit(OpCodes.Ldloc, storage);

        il.Emit(OpCodes.Ret);
    }

    private static void EmitTrackedOriginal(
        ILGenerator il,
        MethodInfo operation,
        FieldBuilder slotIdField,
        bool isStatic,
        int totalArguments,
        int parameterOffset,
        MethodInfo finalizer,
        LocalBuilder bypassToken,
        LocalBuilder? result,
        LocalBuilder? alias,
        LocalBuilder continuation)
    {
        LocalBuilder? storage = alias ?? result;
        EmitPushBypass(il, slotIdField, isStatic, bypassToken);
        Label outerDone = il.BeginExceptionBlock();
        Label innerDone = il.BeginExceptionBlock();
        EmitDirectOriginalCall(il, operation, totalArguments, storage);
        il.Emit(OpCodes.Leave, innerDone);
        il.BeginCatchBlock(typeof(Exception));
        MockInterceptionWrapperCompletionIl.EmitThrown(
            il, operation, finalizer, result, alias, continuation, parameterOffset);
        il.Emit(OpCodes.Rethrow);
        il.EndExceptionBlock();
        il.Emit(OpCodes.Leave, outerDone);
        il.BeginFinallyBlock();
        il.Emit(OpCodes.Ldloc, bypassToken);
        il.Emit(OpCodes.Call, PopBypassMethod);
        il.EndExceptionBlock();

        MockInterceptionWrapperCompletionIl.EmitReturned(
            il, operation, finalizer, result, alias, continuation, parameterOffset);

        if (storage != null)
            il.Emit(OpCodes.Ldloc, storage);

        il.Emit(OpCodes.Ret);
    }

    private static void EmitPushBypass(
        ILGenerator il, FieldBuilder slotIdField, bool isStatic, LocalBuilder bypassToken)
    {
        il.Emit(OpCodes.Ldsfld, slotIdField);

        if (isStatic)
            il.Emit(OpCodes.Ldnull);
        else il.Emit(OpCodes.Ldarg_0);

        il.Emit(OpCodes.Call, PushBypassMethod);
        il.Emit(OpCodes.Stloc, bypassToken);
    }

    private static void EmitDirectOriginalCall(
        ILGenerator il, MethodInfo operation, int totalArguments, LocalBuilder? storage)
    {
        for (int index = 0; index < totalArguments; index++)
            il.Emit(OpCodes.Ldarg, index);

        il.Emit(OpCodes.Call, operation);

        if (storage != null)
            il.Emit(OpCodes.Stloc, storage);
    }
}
