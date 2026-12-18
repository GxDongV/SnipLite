using System.Net.Http;
using System.Text.Json;

namespace SnipLite;

// Provider settings stay together in a per-provider encrypted store. Never log the API key.
internal sealed class AiConnection(string key, string model, string baseUrl, bool responses = false)
{
    public string Key { get; } = key;
    public string Model { get; } = model;
    public string BaseUrl { get; } = baseUrl;
    // The default preserves existing Chat Completions profiles.
    public bool Responses { get; } = responses;
}

internal sealed class AiProvider(TranslationProviderKind kind, string label, string fileName, string? baseUrl,
    string[]? models = null, string? localAddress = null)
{
    internal TranslationProviderKind Kind => kind;
    internal string Label => label;
    internal string? BaseUrl => baseUrl;
    internal string? LocalAddress => localAddress;
    internal string[] Models { get; } = models ?? [];
    internal TranslatorSecretStore<AiConnection> Store { get; } = new(fileName, "无法读取 AI 密钥，请重新配置。");
    internal static string SetupHint => UiText.T("请在首选项 → 常规中配置 AI 翻译。");
    internal bool UsesResponses(AiConnection config) => Kind is TranslationProviderKind.OpenAI or TranslationProviderKind.AzureOpenAI
        || Kind == TranslationProviderKind.OpenAICompatible && config.Responses;

    internal bool Valid(AiConnection config) => ValidServer(config)
        && !string.IsNullOrWhiteSpace(config.Model) && !config.Model.Any(char.IsControl)
        && (Models.Length == 0 || Models.Contains(config.Model));

    internal bool ValidServer(AiConnection config) =>
        AcceptsAddress(config.BaseUrl) && (config.Key is { Length: > 0 } ? config.Key.All(c => c is >= '!' and <= '~')
            : config.Key == "" && IsLocal(config.BaseUrl));

    internal static readonly string[] QwenRegions = ["cn-beijing", "ap-southeast-1", "cn-hongkong", "us-east-1", "ap-northeast-1"];

    internal string ResolveAddress(string value, string? region = null)
    {
        if (BaseUrl != null) return BaseUrl;
        var id = value.Trim().TrimEnd('/');
        if (id.Length == 0 || !id.All(c => char.IsAsciiLetterOrDigit(c) || c == '-')) return id;
        return Kind switch
        {
            TranslationProviderKind.AzureOpenAI => $"https://{id}.openai.azure.com/openai/v1",
            TranslationProviderKind.Qwen when region != null => $"https://{id}.{region}.maas.aliyuncs.com/compatible-mode/v1",
            _ => id
        };
    }

    internal bool AcceptsAddress(string value)
    {
        if (!TryEndpoint(value, out var endpoint)) return false;
        if (BaseUrl != null) return BaseUrl == value;
        if (LocalAddress != null) return endpoint!.IsLoopback;
        return Kind switch
        {
            TranslationProviderKind.AzureOpenAI => endpoint!.Host.EndsWith(".openai.azure.com", StringComparison.Ordinal)
                && endpoint.AbsolutePath.TrimEnd('/') == "/openai/v1" && endpoint.Scheme == Uri.UriSchemeHttps,
            TranslationProviderKind.Qwen => endpoint!.AbsolutePath.TrimEnd('/') == "/compatible-mode/v1"
                && (endpoint.Host.EndsWith(".maas.aliyuncs.com", StringComparison.Ordinal)
                    || endpoint.Host is "dashscope.aliyuncs.com" or "dashscope-intl.aliyuncs.com" or "dashscope-us.aliyuncs.com"),
            _ => Kind == TranslationProviderKind.OpenAICompatible
        };
    }

    internal static bool IsLocal(string value) => TryEndpoint(value, out var endpoint) && endpoint!.IsLoopback;

    internal static bool TryEndpoint(string? value, out Uri? endpoint)
    {
        return Uri.TryCreate(value, UriKind.Absolute, out endpoint)
            && (endpoint.Scheme == Uri.UriSchemeHttps || endpoint.Scheme == Uri.UriSchemeHttp && endpoint.IsLoopback)
            && endpoint.UserInfo.Length == 0 && endpoint.Query.Length == 0 && endpoint.Fragment.Length == 0
            && !endpoint.AbsolutePath.TrimEnd('/').EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase)
            && !endpoint.AbsolutePath.TrimEnd('/').EndsWith("/responses", StringComparison.OrdinalIgnoreCase);
    }
}

internal static class AiProviders
{
    internal static readonly AiProvider DeepSeek = new(TranslationProviderKind.DeepSeek, "DeepSeek",
        "deepseek-translator.dat", "https://api.deepseek.com", ["deepseek-flash", "deepseek-v4-pro"]);
    internal static readonly AiProvider Compatible = new(TranslationProviderKind.OpenAICompatible, "OpenAI 兼容",
        "compatible-translator.dat", null);
    internal static readonly AiProvider[] All =
    [
        DeepSeek,
        new(TranslationProviderKind.OpenAI, "OpenAI", "openai-translator.dat", "https://api.openai.com/v1"),
        new(TranslationProviderKind.Qwen, "通义千问", "qwen-translator.dat", null),
        new(TranslationProviderKind.GLM, "智谱 GLM", "glm-translator.dat", "https://open.bigmodel.cn/api/paas/v4"),
        new(TranslationProviderKind.Kimi, "Kimi", "kimi-translator.dat", "https://api.moonshot.cn/v1"),
        new(TranslationProviderKind.Gemini, "Google Gemini", "gemini-translator.dat", "https://generativelanguage.googleapis.com/v1beta/openai"),
        new(TranslationProviderKind.AzureOpenAI, "Azure OpenAI", "azure-openai-translator.dat", null),
        new(TranslationProviderKind.Claude, "Claude", "claude-translator.dat", "https://api.anthropic.com/v1"),
        new(TranslationProviderKind.Ollama, "Ollama", "ollama-translator.dat", null, localAddress: "http://127.0.0.1:11434/v1"),
        new(TranslationProviderKind.LMStudio, "LM Studio", "lmstudio-translator.dat", null, localAddress: "http://127.0.0.1:1234/v1"),
        Compatible
    ];
    internal static AiProvider? Find(TranslationProviderKind kind) => Array.Find(All, p => p.Kind == kind);

    private static readonly HttpClient SharedClient = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
    {
        Timeout = TimeSpan.FromSeconds(90), MaxResponseContentBufferSize = 8 * 1024 * 1024
    };

    private static async Task<JsonDocument> SendAsync(AiConnection config, HttpClient? transport,
        string path, object? body, CancellationToken token)
    {
        using var request = new HttpRequestMessage(body == null ? HttpMethod.Get : HttpMethod.Post,
            config.BaseUrl.TrimEnd('/') + path);
        request.Headers.Authorization = new("Bearer", config.Key.Length == 0 ? "local" : config.Key);
        if (body != null)
        {
            // Send a known content length for compatible servers without chunked request support.
            request.Content = new ByteArrayContent(JsonSerializer.SerializeToUtf8Bytes(body, AiPageTranslation.DataOptions));
            request.Content.Headers.ContentType = new("application/json");
        }
        using var response = await (transport ?? SharedClient).SendAsync(request, token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        using var stream = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
        return await JsonDocument.ParseAsync(stream, cancellationToken: token).ConfigureAwait(false);
    }

    internal static async Task<string[]> ListModelsAsync(AiProvider provider, AiConnection config, HttpClient? transport, CancellationToken token)
    {
        if (!provider.ValidServer(config)) throw new InvalidOperationException(AiProvider.SetupHint);
        using var result = await SendAsync(config, transport, "/models", null, token).ConfigureAwait(false);
        return result.RootElement.GetProperty("data").EnumerateArray().Select(m => m.GetProperty("id").GetString())
            .OfType<string>().Where(id => !string.IsNullOrWhiteSpace(id) && !id.Any(char.IsControl))
            .Distinct(StringComparer.Ordinal).Order(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    internal static object Request(AiProvider provider, AiConnection config, string input, int count)
    {
        if (!provider.Valid(config)) throw new InvalidOperationException(AiProvider.SetupHint);
        var messages = new[] { new { role = "system", content = AiPageTranslation.Prompt }, new { role = "user", content = input } };
        var responses = provider.UsesResponses(config);
        object format = new { type = "json_object" };
        if (responses || provider.Kind is TranslationProviderKind.Claude or TranslationProviderKind.LMStudio or TranslationProviderKind.Ollama)
        {
            var ids = Enumerable.Range(1, count).Select(i => i.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            var schema = new
            {
                type = "object", properties = ids.ToDictionary(id => id, _ => new { type = "string" }),
                required = ids, additionalProperties = false
            };
            const string name = "translation";
            if (responses)
                return new { model = config.Model, input = messages, store = false,
                    text = new { format = new { type = "json_schema", name, strict = true, schema } } };
            format = new { type = "json_schema", json_schema = new { name, strict = true, schema } };
        }

        var body = new Dictionary<string, object> { ["model"] = config.Model, ["messages"] = messages, ["response_format"] = format };
        if (provider.Kind == TranslationProviderKind.Ollama) body["reasoning_effort"] = "none";
        if (provider == DeepSeek)
        {
            var budget = Math.Clamp(2L * System.Text.Encoding.UTF8.GetByteCount(input) + 16L * count, 1024, 384000);
            if (input.Length / 4L + budget + 1024 > 1_000_000)
                throw new InvalidOperationException(UiText.T("文本过长，请缩小选区。"));
            body["thinking"] = new { type = "disabled" };
            body["max_tokens"] = budget;
        }
        return body;
    }

    internal static async Task<string> CompleteAsync(AiConnection config, HttpClient? transport, bool responses,
        object body, CancellationToken token)
    {
        using var document = await SendAsync(config, transport, responses ? "/responses" : "/chat/completions",
            body, token).ConfigureAwait(false);
        var root = document.RootElement;
        if (responses)
        {
            var status = root.GetProperty("status").GetString();
            if (status == "incomplete") throw new InvalidDataException();
            if (status != "completed") throw new JsonException();
            var message = root.GetProperty("output").EnumerateArray().Single(item => item.GetProperty("type").GetString() == "message");
            if (message.GetProperty("role").GetString() != "assistant") throw new JsonException();
            return string.Concat(message.GetProperty("content").EnumerateArray().Select(part =>
                part.GetProperty("type").GetString() == "output_text" ? part.GetProperty("text").GetString() : throw new JsonException()));
        }

        var choice = root.GetProperty("choices").EnumerateArray().Single();
        var reason = choice.GetProperty("finish_reason").GetString();
        if (reason == "length") throw new InvalidDataException();
        var reply = choice.GetProperty("message");
        if (reason != "stop" || reply.GetProperty("role").GetString() != "assistant") throw new JsonException();
        return reply.GetProperty("content").GetString() ?? throw new JsonException();
    }
}
