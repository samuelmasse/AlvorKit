namespace AlvorKit;

internal static partial class Capture
{
    /// <summary>Runs one value-returning setup or verification capture operation.</summary>
    internal static MockCapturedInvocation Run<T>(
        CaptureOperation operation,
        Func<T> invoke)
        where T : allows ref struct
    {
        ArgumentNullException.ThrowIfNull(invoke);
        MockGenericCallsite.Prepare(invoke);
        MockRuntimeBackendRegistry.ExplicitOperation?.PrepareCapture(invoke);

        return RunPrepared(operation, null, () => invoke(), invoke);
    }

    /// <summary>
    /// Runs one value-returning capture for an expected receiver-free kind.
    /// </summary>
    internal static MockCapturedInvocation Run<T>(
        CaptureOperation operation,
        MockInvocationOperationKind expectedOperationKind,
        Func<T> invoke)
        where T : allows ref struct
    {
        ArgumentNullException.ThrowIfNull(invoke);
        MockGenericCallsite.Prepare(invoke);
        MockRuntimeBackendRegistry.ExplicitOperation?.PrepareCapture(invoke);
        return RunPrepared(
            operation,
            expectedOperationKind,
            () => invoke(),
            invoke);
    }

    private static void ValidateSingleInvocation(Delegate diagnosticDelegate)
    {
        if (Context.InvocationCount != 1
            || Context.Instance == null
            || Context.Method == null
            || Context.Args == null)
        {
            var detail = Context.InvocationCount == 0
                ? MockRuntimeBackendRegistry.ExplicitOperation?.DiagnoseMissedCapture(diagnosticDelegate)
                : null;

            if (detail != null)
                throw new MockException(detail);

            throw new MockException(
                $"Failed to capture one mocked call for {Context.Operation.ToString().ToLowerInvariant()}.");
        }
    }

    private static void ValidateDisambiguation(CaptureContext first, Delegate diagnosticDelegate)
    {
        ValidateSingleInvocation(diagnosticDelegate);

        if (first.Method != Context.Method
            || !ReferenceEquals(first.Instance, Context.Instance))
        {
            throw new MockException(
                "Matcher disambiguation must replay the same mocked receiver and method.");
        }

        if (FirstMatchers.Count != SecondMatchers.Count)
        {
            throw new MockException(
                $"Matcher capture changed from {FirstMatchers.Count} to " +
                $"{SecondMatchers.Count} matchers between passes.");
        }

        ValidateIndexedDisambiguation();
    }
}
