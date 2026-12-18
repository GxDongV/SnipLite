using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace SnipLite;

internal sealed record TranslationLanguage(string Code, string Name, string? NativeName = null)
{
    public string MenuLabel
    {
        get
        {
            var localized = UiText.T(Name);
            return NativeName is { } native && localized != native ? $"{localized} · {native}" : localized;
        }
    }
}

internal static class TranslationLanguages
{
    public static readonly TranslationLanguage[] All =
    {
        new("auto", "自动检测语言"),
        new("en", "英语", "English"), new("zh-CN", "中文简体", "中文简体"), new("zh-TW", "中文繁体", "中文繁體"),
        new("ja", "日语", "日本語"), new("ko", "韩语", "한국어"), new("fr", "法语", "Français"),
        new("de", "德语", "Deutsch"), new("es", "西班牙语", "Español"), new("ru", "俄语", "Русский"),
        new("it", "意大利语", "Italiano"), new("pt", "葡萄牙语", "Português")
    };

    public static string Normalize(string? code, bool allowAuto, string fallback)
    {
        var language = Find(code);
        return language is not null && (allowAuto || language.Code != "auto") ? language.Code : fallback;
    }

    public static string Name(string? code) => UiText.T(Find(code)?.Name ?? "未知语言");

    private static TranslationLanguage? Find(string? code)
    {
        var canonical = CanonicalCode(code);
        return All.FirstOrDefault(language => string.Equals(language.Code, canonical, StringComparison.OrdinalIgnoreCase));
    }

    private static string? CanonicalCode(string? code)
    {
        var normalized = code?.Trim().Replace('_', '-').ToLowerInvariant();
        return normalized switch
        {
            "zh" or "zh-hans" or "zh-sg" => "zh-CN",
            "zh-hant" or "zh-hk" or "zh-mo" => "zh-TW",
            _ when normalized?.StartsWith("zh-hans-", StringComparison.Ordinal) == true => "zh-CN",
            _ when normalized?.StartsWith("zh-hant-", StringComparison.Ordinal) == true => "zh-TW",
            _ => normalized?.StartsWith("zh-", StringComparison.Ordinal) == true ? normalized : normalized?.Split('-', 2)[0]
        };
    }
}

internal sealed record TranslationResult(string Text, string? DetectedLanguage);

internal enum TranslationProviderKind
{
    Google, Microsoft, Bing, MyMemory, DeepSeek, OpenAICompatible,
    OpenAI, Qwen, GLM, Kimi, Gemini, AzureOpenAI, Claude, Ollama, LMStudio
}

internal static class TranslationProviders
{
    public static readonly (TranslationProviderKind Kind, string Label)[] Choices =
    [
        .. AiProviders.All.Select(p => (p.Kind, p.Label)),
        (TranslationProviderKind.Bing, "必应网页翻译"),
        (TranslationProviderKind.Google, "Google"),
        (TranslationProviderKind.MyMemory, "MyMemory"),
        (TranslationProviderKind.Microsoft, "Microsoft Azure")
    ];

    internal static void ShowChoices(Button owner, TranslationProviderKind selected,
        Action<TranslationProviderKind> choose, int minimumWidth = 0, Action<ContextMenuStrip>? opening = null,
        bool configuredOnly = false)
    {
        var choices = configuredOnly ? Choices.Where(c => c.Kind == selected
            || AiProviders.Find(c.Kind)?.Store.IsConfigured != false).ToArray() : Choices;
        var standardStart = Array.FindIndex(choices, c => AiProviders.Find(c.Kind) == null);
        var groups = new Dictionary<int, string> { [standardStart] = UiText.T("普通翻译") };
        if (standardStart > 0) groups[0] = UiText.T("AI 翻译");
        FluentChooser.Show(owner, owner.ClientRectangle, choices.Select(c => UiText.T(c.Label)).ToArray(),
            Array.FindIndex(choices, c => c.Kind == selected), index => choose(choices[index].Kind),
            minimumWidth, opening, groupTitles: groups);
    }

    public static string Label(TranslationProviderKind kind)
        => UiText.T(Choices.FirstOrDefault(choice => choice.Kind == kind).Label ?? Choices.First(choice => choice.Kind == TranslationProviderKind.Bing).Label);

    public static ITranslationProvider Create(TranslationProviderKind kind) => kind switch
    {
        _ when AiProviders.Find(kind) is { } ai => new AiTranslationProvider(ai),
        TranslationProviderKind.Google => new GooglePublicTranslationProvider(),
        TranslationProviderKind.Microsoft => new MicrosoftTranslationProvider(),
        TranslationProviderKind.MyMemory => new MyMemoryTranslationProvider(),
        _ => BingWebTranslationProvider.Shared
    };
}

internal interface ITranslationProvider
{
    // A new identity on configuration changes isolates results without retaining credentials.
    Guid ConfigurationId => Guid.Empty;
    Task<TranslationResult> TranslateAsync(string text, string source, string target, CancellationToken cancellationToken,
        Action? beforeChunk = null);
}

/// <summary>Google's public web endpoint, not the credentialed Cloud Translation API.</summary>
internal sealed class GooglePublicTranslationProvider : ITranslationProvider
{
    private readonly HttpClient _client;
    public GooglePublicTranslationProvider(HttpClient? client = null) => _client = client ?? TranslationChunks.Client;

    public async Task<TranslationResult> TranslateAsync(string text, string source, string target, CancellationToken cancellationToken,
        Action? beforeChunk = null)
    {
        if (string.IsNullOrWhiteSpace(text)) throw new InvalidOperationException(UiText.T("没有识别到可翻译的文字，请调整选区后重试。"));
        source = TranslationLanguages.Normalize(source, true, "en");
        target = TranslationLanguages.Normalize(target, false, "zh-CN");
        cancellationToken.ThrowIfCancellationRequested();
        if (source == target) return new(text, source);
        try
        {
            return await TranslationChunks.TranslateAsync(TranslationChunks.SplitText(text), async chunk =>
            {
                var url = "https://translate.googleapis.com/translate_a/single?client=gtx&dt=t&ie=UTF-8&oe=UTF-8"
                    + $"&sl={Uri.EscapeDataString(source)}&tl={Uri.EscapeDataString(target)}&q={Uri.EscapeDataString(chunk)}";
                using var response = await _client.GetAsync(url, cancellationToken).ConfigureAwait(false);
                if (response.StatusCode == HttpStatusCode.TooManyRequests)
                    throw new InvalidOperationException(UiText.T("翻译请求过于频繁，请稍后重试。"));
                if (!response.IsSuccessStatusCode)
                    throw new InvalidOperationException(UiText.T("翻译服务暂时不可用，请稍后重试。"));
                var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                return ParseResponse(json);
            }, beforeChunk, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        { throw new InvalidOperationException(UiText.T("翻译请求超时，请检查网络后重试。")); }
        catch (HttpRequestException)
        { throw new InvalidOperationException(UiText.T("无法连接翻译服务，请检查网络后重试。")); }
        catch (JsonException)
        { throw new InvalidOperationException(UiText.T("翻译服务返回了无法读取的结果，请稍后重试。")); }
    }

    internal static TranslationResult ParseResponse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Array || root.GetArrayLength() == 0 || root[0].ValueKind != JsonValueKind.Array)
            throw new InvalidOperationException(UiText.T("翻译服务返回了无效结果，请稍后重试。"));
        var text = new StringBuilder();
        foreach (var segment in root[0].EnumerateArray())
            if (segment.ValueKind == JsonValueKind.Array && segment.GetArrayLength() > 0 && segment[0].ValueKind == JsonValueKind.String)
                text.Append(segment[0].GetString());
        if (text.Length == 0) throw new InvalidOperationException(UiText.T("翻译服务未返回译文，请稍后重试。"));
        var detected = root.GetArrayLength() > 2 && root[2].ValueKind == JsonValueKind.String ? root[2].GetString() : null;
        return new(text.ToString(), detected);
    }
}

internal static class TranslationChunks
{
    // Stateless providers can share a connection pool. Bing keeps a separate session.
    internal static readonly HttpClient Client = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
    {
        Timeout = TimeSpan.FromSeconds(12), MaxResponseContentBufferSize = 1_048_576
    };

    internal static async Task<TranslationResult> TranslateAsync(IEnumerable<(string Text, string Separator)> chunks,
        Func<string, Task<TranslationResult>> translate, Action? beforeChunk, CancellationToken token)
    {
        var translated = new StringBuilder();
        string? detected = null;
        foreach (var (chunk, separator) in chunks)
        {
            token.ThrowIfCancellationRequested();
            if (chunk.Length > 0)
            {
                beforeChunk?.Invoke();
                var result = await translate(chunk).ConfigureAwait(false);
                translated.Append(result.Text);
                detected ??= result.DetectedLanguage;
            }
            translated.Append(separator);
        }
        return new(translated.ToString(), detected);
    }

    // Keep short paragraphs intact; split unusually long ones at whitespace and never inside a surrogate pair.
    internal static IEnumerable<(string Text, string Separator)> SplitText(string text, int chunkSize = 600)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(chunkSize, 2);
        var offset = 0;
        while (offset < text.Length)
        {
            var end = Math.Min(offset + chunkSize, text.Length);
            if (end < text.Length)
            {
                var split = end;
                while (split > offset + chunkSize / 2 && !char.IsWhiteSpace(text[split - 1])) split--;
                if (split > offset + chunkSize / 2) end = split;
                if (char.IsHighSurrogate(text[end - 1])) end--;
            }
            var raw = text[offset..end];
            var trimmed = raw.TrimEnd();
            var trailing = raw[trimmed.Length..];
            yield return (trimmed, trailing);
            offset = end;
        }
    }
}
