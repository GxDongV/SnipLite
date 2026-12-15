using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using Sdcb.SimdPaddleOCR;
using Sdcb.SimdPaddleOCR.Models.ChineseV6Tiny;

namespace SnipLite;

/// <summary>Optional local data only. Never load the downloaded assembly as executable code.</summary>
internal sealed class EnhancedOcrModel(string directory)
{
    private static readonly EnhancedOcrModel Downloaded = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SnipLite", "OCR", "Small-1.0.0"));
    private static readonly EnhancedOcrModel Bundled = new(Path.Combine(AppContext.BaseDirectory, "OCR", "Small-1.0.0"));
    internal static EnhancedOcrModel Local => Bundled.Installed ? Bundled : Downloaded;
    internal const string PackageName = "SnipLite-OCR-Small-1.0.0.zip";
    internal const string Url = AppInfo.ReleasesUrl + "/download/ocr-models-v1/" + PackageName;
    private const int PackageSize = 26142425;
    private const string PackageHash = "E05E17B225EF30DE54BFE61D89B55B9C47DE7AE42F6EF3076199E660AEFDAFB4";
    private static readonly (string Name, int Size, string Hash)[] Assets =
    [
        ("det.onnx", 9880512, "D73E0058B7A8086BBD57F3D10B8BCD4FF95363F67E06E2762B5E814FE9C9410E"),
        ("rec.onnx", 21159378, "5435FD747C9E0EFE15A96D0B378D5BD157E9492ED8FD80EDF08F30D02FA24634"),
        ("dict.txt", 93655, "769E7FA79BB297B5F18D8DBD149E364A45BC61F2B3F574E5EA836F0B261C23A6")
    ];

    internal static OcrModelKind DefaultModel { get; } = Bundled.Installed ? OcrModelKind.Small : OcrModelKind.Tiny;
    private volatile bool _invalid;
    internal bool Installed => !_invalid && Assets.All(asset =>
        new FileInfo(Path.Combine(directory, asset.Name)) is { Exists: true } file && file.Length == asset.Size);

    internal async Task DownloadAsync(IProgress<int> progress, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromMinutes(5));
        using var client = new HttpClient();
        using var response = await client.GetAsync(Url, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        using var stream = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
        await InstallAsync(stream, progress, timeout.Token).ConfigureAwait(false);
    }

    internal async Task InstallAsync(Stream source, IProgress<int>? progress, CancellationToken token)
    {
        var stage = Directory.CreateDirectory(Path.Combine(directory, Guid.NewGuid().ToString("N")));
        try
        {
            using var package = File.Create(Path.Combine(stage.FullName, "model.zip"));
            var buffer = new byte[81920];
            var lastPercent = 0;
            while (true)
            {
                var count = await source.ReadAsync(buffer, token).ConfigureAwait(false);
                if (count == 0) break;
                if (package.Position + count > PackageSize) throw new InvalidDataException();
                await package.WriteAsync(buffer.AsMemory(0, count), token).ConfigureAwait(false);
                var percent = (int)(package.Position * 99 / PackageSize);
                if (percent != lastPercent) progress?.Report(lastPercent = percent);
            }
            package.Position = 0;
            if (package.Length != PackageSize ||
                Convert.ToHexString(await SHA256.HashDataAsync(package, token).ConfigureAwait(false)) != PackageHash)
                throw new InvalidDataException();
            package.Position = 0;
            using var archive = new ZipArchive(package, ZipArchiveMode.Read);
            foreach (var asset in Assets)
            {
                var entry = archive.GetEntry(asset.Name) ?? throw new InvalidDataException();
                if (entry.Length != asset.Size) throw new InvalidDataException();
                using var input = entry.Open();
                using var output = File.Create(Path.Combine(stage.FullName, asset.Name));
                await input.CopyToAsync(output, token).ConfigureAwait(false);
                output.Position = 0;
                if (Convert.ToHexString(await SHA256.HashDataAsync(output, token).ConfigureAwait(false)) != asset.Hash)
                    throw new InvalidDataException();
            }
            token.ThrowIfCancellationRequested();
            foreach (var asset in Assets)
                File.Move(Path.Combine(stage.FullName, asset.Name), Path.Combine(directory, asset.Name), true);
            _invalid = false;
            progress?.Report(100);
        }
        finally { stage.Delete(true); }
    }

    internal async Task<PaddleOcrAll> LoadAsync(PaddleOcrOptions options, CancellationToken token)
    {
        using var detection = Open(0);
        using var recognition = Open(1);
        using var dictionary = Open(2);
        using var orientation = ChineseV6TinyModels.Default.Classification!.OpenRead();
        return await PaddleOcrAll.LoadAsync(detection, orientation, recognition, dictionary, options, token).ConfigureAwait(false);
    }

    private FileStream Open(int index)
    {
        var asset = Assets[index];
        var file = File.OpenRead(Path.Combine(directory, asset.Name));
        try
        {
            if (file.Length != asset.Size || Convert.ToHexString(SHA256.HashData(file)) != asset.Hash)
                throw new InvalidDataException();
            file.Position = 0;
            return file;
        }
        catch { file.Dispose(); _invalid = true; throw; }
    }
}
