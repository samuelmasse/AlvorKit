namespace AlvorKit;

/// <summary>Root test scope attribute used by AlvorKit.Bridge.Test.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
public class BridgeTestRootAttribute : InjectorAttribute;
