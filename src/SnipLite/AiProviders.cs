using System.ClientModel;
using System.ClientModel.Primitives;
using System.Net.Http;
using Microsoft.Extensions.AI;
using OpenAI;
using ChatCompletionOptions = OpenAI.Chat.ChatCompletionOptions;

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

    private static OpenAIClient Client(AiProvider provider, AiConnection config, HttpClient? transport)
    {
        if (!provider.ValidServer(config)) throw new InvalidOperationException(AiProvider.SetupHint);
        var options = new OpenAIClientOptions
        {
            Endpoint = new Uri(config.BaseUrl),
            RetryPolicy = new ClientRetryPolicy(0),
            Transport = new HttpClientPipelineTransport(transport ?? SharedClient),
            NetworkTimeout = TimeSpan.FromSeconds(90)
        };
        // The SDK requires a nonempty credential even for unauthenticated loopback servers.
        return new OpenAIClient(new ApiKeyCredential(config.Key.Length == 0 ? "local" : config.Key), options);
    }

    internal static async Task<string[]> ListModelsAsync(AiProvider provider, AiConnection config, HttpClient? transport, CancellationToken token)
    {
        var models = Client(provider, config, transport).GetOpenAIModelClient();
        var result = await models.GetModelsAsync(token).ConfigureAwait(false);
        return result.Value.Select(m => m.Id).Where(id => !string.IsNullOrWhiteSpace(id) && !id.Any(char.IsControl))
            .Distinct(StringComparer.Ordinal).Order(StringComparer.OrdinalIgnoreCase).ToArray();
    }

#pragma warning disable OPENAI001 // Responses SDK surface is experimental in OpenAI 2.14.
    internal static IChatClient Connect(AiProvider provider, AiConnection config, HttpClient? transport)
    {
        if (!provider.Valid(config)) throw new InvalidOperationException(AiProvider.SetupHint);
        var client = Client(provider, config, transport);
        return provider.UsesResponses(config)
            ? client.GetResponsesClient().AsIChatClient(config.Model)
            : client.GetChatClient(config.Model).AsIChatClient();
    }

    internal static ChatOptions Options(AiProvider provider, AiConnection config, string input, int count)
    {
        if (provider == DeepSeek) return DeepSeekOptions(input, count);
        var options = new ChatOptions { ResponseFormat = Microsoft.Extensions.AI.ChatResponseFormat.Json };
        if (provider.UsesResponses(config))
            options.RawRepresentationFactory = _ => new OpenAI.Responses.CreateResponseOptions { StoredOutputEnabled = false };
        if (provider.Kind == TranslationProviderKind.Ollama)
            options.RawRepresentationFactory = _ => new ChatCompletionOptions { ReasoningEffortLevel = new("none") };
        if (provider.UsesResponses(config) || provider.Kind is TranslationProviderKind.Claude or TranslationProviderKind.LMStudio or TranslationProviderKind.Ollama)
        {
            var ids = Enumerable.Range(1, count).Select(i => i.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            var schema = System.Text.Json.JsonSerializer.SerializeToElement(new
            {
                type = "object", properties = ids.ToDictionary(id => id, _ => new { type = "string" }),
                required = ids, additionalProperties = false
            });
            options.AdditionalProperties = new() { ["strict"] = true };
            options.ResponseFormat = Microsoft.Extensions.AI.ChatResponseFormat.ForJsonSchema(schema, "translation");
        }
        return options;
    }

    internal static string Output(ChatResponse response, bool responses)
    {
        if (responses)
        {
            // Responses exposes completion on the envelope, not Chat's finish_reason.
            if (response.RawRepresentation is not OpenAI.Responses.ResponseResult result) throw new System.Text.Json.JsonException();
            if (result.Status == OpenAI.Responses.ResponseStatus.Incomplete) throw new InvalidDataException();
            if (result.Status != OpenAI.Responses.ResponseStatus.Completed) throw new System.Text.Json.JsonException();
        }
        else
        {
            if (response.FinishReason == ChatFinishReason.Length) throw new InvalidDataException();
            if (response.FinishReason != ChatFinishReason.Stop) throw new System.Text.Json.JsonException();
        }
        var messages = response.Messages.Where(m => m.Role == ChatRole.Assistant && !string.IsNullOrWhiteSpace(m.Text)).ToArray();
        if (messages.Length != 1 || !responses && response.Messages.Count != 1) throw new System.Text.Json.JsonException();
        return messages[0].Text;
    }
#pragma warning restore OPENAI001

    private static ChatOptions DeepSeekOptions(string input, int count)
    {
        var budget = Math.Clamp(2L * System.Text.Encoding.UTF8.GetByteCount(input) + 16L * count, 1024, 384000);
        if (input.Length / 4L + budget + 1024 > 1_000_000)
            throw new InvalidOperationException(UiText.T("文本过长，请缩小选区。"));
        return new ChatOptions
        {
            ResponseFormat = Microsoft.Extensions.AI.ChatResponseFormat.Json,
            RawRepresentationFactory = _ =>
            {
                var raw = new ChatCompletionOptions();
#pragma warning disable SCME0001 // DeepSeek-specific SDK extension fields. Covered by DeepSeekChecks.
                raw.Patch.Set("$.thinking"u8, BinaryData.FromString("""{"type":"disabled"}"""));
                raw.Patch.Set("$.max_tokens"u8, (int)budget);
#pragma warning restore SCME0001
                return raw;
            }
        };
    }
}
