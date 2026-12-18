namespace AlvorKit;

/// <summary>
/// Binds prepared concrete and receiver-free operations to executable
/// interception routes.
/// </summary>
internal interface IMockOperationBackend
{
    /// <summary>Gets the provider name used in capability diagnostics.</summary>
    string Name { get; }

    /// <summary>Ensures interceptable concrete methods on a mocked type are prepared when a live backend is active.</summary>
    void PrepareMockType(Type type, bool includeVirtuals);

    /// <summary>Prepares concrete or static methods directly called by a capture delegate.</summary>
    void PrepareCapture(Delegate capture);

    /// <summary>Formats an actionable failure if a capture expression targeted an unintercepted concrete call.</summary>
    string? DiagnoseMissedCapture(Delegate capture);

    /// <summary>Binds one validated interception operation.</summary>
    TDelegate BindInterception<TDelegate>(
        MockInterceptionSiteDescriptor site,
        MemberInfo operation,
        TDelegate original)
        where TDelegate : Delegate;
}
