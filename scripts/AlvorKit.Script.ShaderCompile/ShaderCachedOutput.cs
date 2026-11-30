namespace AlvorKit;

/// <summary>Recorded compiled artifact emitted for one shader entry.</summary>
internal record ShaderCachedOutput(string RelativeOutputPath, string LogicalPath, ShaderDeliveryMode Delivery);
