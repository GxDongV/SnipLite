using System.Security.Cryptography;

namespace SnipLite.Plugins;

/// <summary>Materializes the official plugin for the file-based plugin loader.</summary>
internal static class BundledScrollPlugin
{
    internal const string Id = "sniplite.scroll-capture";
    internal const string CaptureCommand = Id + "/capture";
    internal static string CacheRoot => Path.Combine(Path.GetDirectoryName(PluginManager.UserDirectory)!, "BundledPlugins", Id);
    private const string ResourcePrefix = "SnipLite.Bundled.ScrollCapture.";
    private static readonly (string Resource, string Path)[] Files =
    [
        ("dll", "SnipLite.ScrollCapture.dll"),
        ("deps.json", "SnipLite.ScrollCapture.deps.json"),
        ("plugin.json", "plugin.json"),
        ("icon.png", "assets/scroll-capture.png")
    ];

    private static Stream Open(string resource) =>
        typeof(BundledScrollPlugin).Assembly.GetManifestResourceStream(ResourcePrefix + resource)
        ?? throw new InvalidDataException($"Missing bundled plugin resource: {resource}");

    internal static PluginManifest Manifest()
    {
        using var reader = new StreamReader(Open("plugin.json"));
        return PluginManifest.Parse(reader.ReadToEnd());
    }

    internal static Bitmap Icon()
    {
        using var stream = Open("icon.png");
        return PluginIcon.Load(stream);
    }

    internal static string Prepare(string cacheRoot)
    {
        using var fingerprint = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var files = Files.Select(file =>
        {
            using var source = Open(file.Resource);
            var hash = SHA256.HashData(source);
            fingerprint.AppendData(hash);
            return (file.Path, file.Resource, source.Length, Hash: hash);
        }).ToArray();

        Directory.CreateDirectory(cacheRoot);
        var key = Convert.ToHexString(fingerprint.GetHashAndReset());
        var destination = Path.Combine(cacheRoot, key);
        bool Matches(string directory) => files.All(file =>
        {
            var path = Path.Combine(directory, file.Path);
            if (!File.Exists(path) || new FileInfo(path).Length != file.Length) return false;
            using var existing = File.OpenRead(path);
            return SHA256.HashData(existing).AsSpan().SequenceEqual(file.Hash);
        });

        foreach (var candidate in Directory.EnumerateDirectories(cacheRoot, key + "*"))
            if (Matches(candidate)) return candidate;

        // Stage files before making a complete directory visible. A damaged cache
        // can be bypassed even when another process still holds a file open.
        var nonce = Guid.NewGuid().ToString("N");
        var staging = Path.Combine(cacheRoot, ".extract-" + nonce);
        if (Directory.Exists(destination)) destination += "-" + nonce;
        Directory.CreateDirectory(staging);
        try
        {
            foreach (var file in files)
            {
                var path = Path.Combine(staging, file.Path);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                using var source = Open(file.Resource);
                using var output = File.Create(path);
                source.CopyTo(output);
            }
            try { Directory.Move(staging, destination); }
            catch (IOException) when (Matches(destination)) { }
            return destination;
        }
        finally
        {
            if (Directory.Exists(staging)) Directory.Delete(staging, recursive: true);
        }
    }
}
