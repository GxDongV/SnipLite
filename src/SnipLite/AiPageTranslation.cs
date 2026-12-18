using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SnipLite;

internal sealed record PageTranslation(TranslationResult[] Results, int Missing);

internal interface IPageTranslationProvider : ITranslationProvider
{
    Task<PageTranslation> TranslatePageAsync(string context, IReadOnlyList<string> texts,
        string source, string target, CancellationToken token);

    async Task<TranslationResult> ITranslationProvider.TranslateAsync(string text, string source, string target, CancellationToken cancellationToken,
        Action? beforeChunk)
        => (await TranslatePageAsync(text, [text], source, target, cancellationToken).ConfigureAwait(false)).Results[0];
}

// The same numbered text contract is used for configuration tests and real images.
// No image data, rectangles or window metadata cross the provider boundary.
internal static partial class AiPageTranslation
{
    internal static readonly string Prompt = ReadPrompt();
    internal static readonly JsonSerializerOptions DataOptions = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private static string ReadPrompt()
    {
        using var reader = new StreamReader(typeof(AiPageTranslation).Assembly.GetManifestResourceStream("SnipLite.AiTranslationPrompt.txt")!);
        return reader.ReadToEnd().Trim();
    }

    internal static string Input(string context, IReadOnlyList<string> texts, string source, string target)
    {
        var segments = new Dictionary<string, string>(texts.Count);
        for (int i = 0; i < texts.Count; i++)
            segments.Add((i + 1).ToString(CultureInfo.InvariantCulture), texts[i]);
        return JsonSerializer.Serialize(new { source, target, context, segments }, DataOptions);
    }

    [GeneratedRegex(@"\{(?:[0-9]+|[A-Za-z_]\w*)(?:[:,][^{}\r\n]*)?\}|%[sdif]")]
    private static partial Regex Placeholders();

    private static IEnumerable<string> Tokens(string value) =>
        Placeholders().Matches(value).Select(m => m.Value).Order(StringComparer.Ordinal);

    internal static PageTranslation Parse(string content, IReadOnlyList<string> texts)
    {
        using var doc = JsonDocument.Parse(content, new JsonDocumentOptions { MaxDepth = 4 });
        if (doc.RootElement.ValueKind != JsonValueKind.Object) throw new JsonException();
        var seen = new bool[texts.Count];
        var values = new string?[texts.Count];
        foreach (var entry in doc.RootElement.EnumerateObject())
        {
            if (!int.TryParse(entry.Name, NumberStyles.None, CultureInfo.InvariantCulture, out int id)
                || id < 1 || id > texts.Count || entry.Name[0] == '0') continue;
            int i = id - 1;
            // EnumerateObject preserves duplicates. Never let a later value silently win.
            if (seen[i]) { values[i] = null; continue; }
            seen[i] = true;
            if (entry.Value.ValueKind != JsonValueKind.String) continue;
            var value = entry.Value.GetString();
            if (!string.IsNullOrWhiteSpace(value) && Tokens(texts[i]).SequenceEqual(Tokens(value)))
                values[i] = value;
        }
        int missing = values.Count(v => v is null);
        if (missing == texts.Count) throw new JsonException();
        return new(texts.Select((original, i) => new TranslationResult(values[i] ?? original, null)).ToArray(), missing);
    }
}
