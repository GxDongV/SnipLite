using System.Net.Http;
using System.Security.Cryptography;

namespace SnipLite;

internal readonly record struct InstallerProgress(long Bytes, long? Total, bool Verifying = false);

internal static class ReleaseUpdates
{
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(30) };

    public static async Task<(string Tag, Version Version)> CheckAsync()
    {
        using var response = await Client.GetAsync(AppInfo.ReleasesUrl + "/latest", HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();
        var prefix = AppInfo.ReleasesUrl + "/tag/";
        var url = response.RequestMessage?.RequestUri?.AbsoluteUri;
        if (url is null || !url.StartsWith(prefix, StringComparison.Ordinal))
            throw new InvalidDataException("GitHub did not return a release tag.");
        var tag = url[prefix.Length..];
        if (!tag.StartsWith('v') || !Version.TryParse(tag[1..], out var version) || version.Build < 0)
            throw new InvalidDataException("Unrecognized release version.");
        return (tag, version);
    }

    internal static string InstallerName(string tag) => $"SnipLite-{tag[1..]}-win-x64-setup.exe";

    internal static async Task<long> DownloadAsync(string tag, string destination, IProgress<InstallerProgress> progress,
        CancellationToken cancellation, HttpClient? client = null)
    {
        client ??= Client;
        var file = InstallerName(tag);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(TimeSpan.FromMinutes(10));
        var token = timeout.Token;
        var url = $"{AppInfo.ReleasesUrl}/download/{tag}/";
        var sums = await client.GetStringAsync(url + "SHA256SUMS.txt", token).ConfigureAwait(false);
        var expected = sums.Split('\n').Select(line => line.Trim().Split(' ', 2))
            .FirstOrDefault(parts => parts.Length == 2 && parts[1].Trim() == file)?[0];
        if (expected is null || expected.Length != 64)
            throw new InvalidDataException("Missing installer checksum.");

        var temporary = destination + "." + Guid.NewGuid().ToString("N") + ".part";
        long bytes = 0;
        try
        {
            using var response = await client.GetAsync(url + file, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            await using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 81920, useAsync: true))
            {
                await using var input = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
                var total = response.Content.Headers.ContentLength;
                var buffer = new byte[81920];
                long nextReport = 0;
                int count;
                while ((count = await input.ReadAsync(buffer, token).ConfigureAwait(false)) != 0)
                {
                    await output.WriteAsync(buffer.AsMemory(0, count), token).ConfigureAwait(false);
                    bytes += count;
                    var now = Environment.TickCount64;
                    if (now < nextReport) continue;
                    progress.Report(new(bytes, total));
                    nextReport = now + 100;
                }
                if (total.HasValue && total != bytes)
                    throw new InvalidDataException("Incomplete installer download.");
                progress.Report(new(bytes, bytes, Verifying: true));
                output.Position = 0;
                var actual = Convert.ToHexString(await SHA256.HashDataAsync(output, token).ConfigureAwait(false));
                if (!actual.Equals(expected, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Installer checksum mismatch.");
            }
            token.ThrowIfCancellationRequested();
            File.Move(temporary, destination, overwrite: true);
            return bytes;
        }
        finally { File.Delete(temporary); }
    }
}
