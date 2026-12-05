namespace AlvorKit;

/// <summary>Validates bridge options, binds a loopback listener, and writes per-session discovery manifests.</summary>
internal static class BridgeListener
{
    /// <summary>Validates session naming, loopback port range, and discovery path options.</summary>
    internal static void Validate(BridgeHostOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.Name))
            throw new ArgumentException("AlvorBridge session name must not be empty.", nameof(options));

        if (options.Port < 0 || options.Port > IPEndPoint.MaxPort)
            throw new ArgumentOutOfRangeException(nameof(options), "AlvorBridge port must be between 0 and 65535.");

        if (options.PortCount <= 0)
            throw new ArgumentOutOfRangeException(nameof(options), "AlvorBridge port count must be positive.");

        if (options.Port == 0 && options.PortCount != 1)
            throw new ArgumentOutOfRangeException(nameof(options), "Ephemeral port selection requires PortCount == 1.");

        if (options.Port > 0 && options.Port + options.PortCount - 1 > IPEndPoint.MaxPort)
            throw new ArgumentOutOfRangeException(nameof(options), "AlvorBridge port range exceeds 65535.");

        if (string.IsNullOrWhiteSpace(options.DiscoveryDirectory))
            throw new ArgumentException("AlvorBridge discovery directory must not be empty.", nameof(options));
    }

    /// <summary>Binds either one exact/ephemeral loopback port or the first available port in a sequential range.</summary>
    internal static TcpListener Bind(int startPort, int portCount)
    {
        if (startPort == 0 || portCount == 1)
        {
            var single = new TcpListener(IPAddress.Loopback, startPort);
            single.Start();
            return single;
        }

        for (var offset = 0; offset < portCount; offset++)
        {
            var candidate = new TcpListener(IPAddress.Loopback, startPort + offset);

            try
            {
                candidate.Start();
                return candidate;
            }
            catch (SocketException exception) when (exception.SocketErrorCode == SocketError.AddressAlreadyInUse)
            {
                candidate.Stop();
            }
        }

        throw new IOException($"All AlvorBridge ports {startPort}..{startPort + portCount - 1} are in use.");
    }

    /// <summary>Atomically writes a session discovery manifest file to disk.</summary>
    internal static void WriteManifest(BridgeSessionManifest manifest)
    {
        var tempPath = manifest.ManifestPath + ".tmp";
        var json = JsonSerializer.Serialize(manifest, BridgeJson.Manifest);
        File.WriteAllText(tempPath, json, Encoding.UTF8);
        File.Move(tempPath, manifest.ManifestPath, true);
    }
}
