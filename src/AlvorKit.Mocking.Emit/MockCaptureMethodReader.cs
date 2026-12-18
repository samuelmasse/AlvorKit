namespace AlvorKit;

/// <summary>Reads method definitions directly referenced by one capture delegate IL body.</summary>
internal static class MockCaptureMethodReader
{
    private static readonly Dictionary<ushort, OpCode> Opcodes = CreateOpcodes();

    /// <summary>
    /// Returns the outermost target method invoked by a capture delegate (either the delegate's own method for a
    /// method-group delegate, or the final call instruction inside a capture lambda).
    /// </summary>
    internal static MethodInfo? ReadOutermostTarget(Delegate capture, Func<MethodInfo, bool> isTarget)
    {
        if (!IsCompilerGenerated(capture.Method))
            return isTarget(capture.Method) ? capture.Method : null;

        List<MethodInfo> calls = ReadCalls(capture, callInstructionsOnly: true);

        for (int index = calls.Count - 1; index >= 0; index--)
        {
            MethodInfo candidate = calls[index];

            if (candidate.IsSpecialName && candidate.Name is "op_Implicit" or "op_Explicit")
                continue;

            if (isTarget(candidate))
                return candidate;
        }

        return null;
    }

    /// <summary>Returns distinct method definitions referenced by IL call or token instructions in a delegate.</summary>
    internal static List<MethodInfo> Read(Delegate capture)
    {
        if (!IsCompilerGenerated(capture.Method))
            return [capture.Method];

        return ReadCalls(capture, callInstructionsOnly: false);
    }

    private static List<MethodInfo> ReadCalls(Delegate capture, bool callInstructionsOnly)
    {
        var methods = new List<MethodInfo>();
        MethodBody? body = capture.Method.GetMethodBody();
        byte[]? il = body?.GetILAsByteArray();

        if (il == null)
            return methods;

        Type[] typeArguments = capture.Method.DeclaringType?.GetGenericArguments() ?? Type.EmptyTypes;
        Type[] methodArguments = capture.Method.IsGenericMethod
            ? capture.Method.GetGenericArguments()
            : Type.EmptyTypes;

        for (int offset = 0; offset < il.Length;)
        {
            OpCode opcode = ReadOpcode(il, ref offset);

            bool match = callInstructionsOnly
                ? opcode == OpCodes.Call || opcode == OpCodes.Callvirt
                : opcode.OperandType is OperandType.InlineMethod or OperandType.InlineTok;

            if (match)
            {
                int token = BitConverter.ToInt32(il, offset);
                TryAddMethod(capture.Method.Module, token, typeArguments, methodArguments, methods, !callInstructionsOnly);
            }

            offset += OperandSize(opcode.OperandType, il, offset);
        }

        return methods;
    }

    private static bool IsCompilerGenerated(MethodInfo method) =>
        method.IsDefined(typeof(CompilerGeneratedAttribute), false)
        || (method.DeclaringType?.IsDefined(typeof(CompilerGeneratedAttribute), false) == true);

    private static OpCode ReadOpcode(byte[] il, ref int offset)
    {
        ushort value = il[offset++];

        if (value == 0xfe)
            value = (ushort)(0xfe00 | il[offset++]);

        return Opcodes[value];
    }

    private static int OperandSize(OperandType operandType, byte[] il, int offset) => operandType switch
    {
        OperandType.InlineNone => 0,
        OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
        OperandType.InlineVar => 2,
        OperandType.InlineI
            or OperandType.InlineBrTarget
            or OperandType.InlineField
            or OperandType.InlineMethod
            or OperandType.InlineSig
            or OperandType.InlineString
            or OperandType.InlineTok
            or OperandType.InlineType
            or OperandType.ShortInlineR => 4,
        OperandType.InlineI8 or OperandType.InlineR => 8,
        OperandType.InlineSwitch => 4 + (BitConverter.ToInt32(il, offset) * 4),
        _ => throw new InvalidOperationException($"Unknown IL operand type '{operandType}'."),
    };

    private static void TryAddMethod(
        Module module,
        int token,
        Type[] typeArguments,
        Type[] methodArguments,
        List<MethodInfo> methods,
        bool deduplicate)
    {
        try
        {
            if (module.ResolveMethod(token, typeArguments, methodArguments) is MethodInfo method
                && (!deduplicate || !methods.Contains(method)))
            {
                methods.Add(method);
            }
        }
        catch (ArgumentException)
        {
        }
    }

    private static Dictionary<ushort, OpCode> CreateOpcodes()
    {
        var result = new Dictionary<ushort, OpCode>();

        foreach (FieldInfo field in typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            if (field.GetValue(null) is OpCode opcode)
                result[(ushort)opcode.Value] = opcode;
        }

        return result;
    }
}
