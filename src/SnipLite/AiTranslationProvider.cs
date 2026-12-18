using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;

namespace SnipLite;

internal sealed class AiTranslationProvider(AiProvider provider, HttpClient? client = null, AiConnection? credentials = null,
    Action<string>? diagnostic = null)
    : IPageTranslationProvider
{
    private readonly Guid? _draftId = credentials is null ? null : Guid.NewGuid();
    public Guid ConfigurationId => _draftId ?? provider.Store.ConfigurationId;

    public async Task<PageTranslation> TranslatePageAsync(string context, IReadOnlyList<string> texts,
        string source, string target, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (texts.Count == 0 || string.IsNullOrWhiteSpace(context)) return new([], 0);
        var config = credentials ?? provider.Store.Load() ?? throw new InvalidOperationException(AiProvider.SetupHint);
        var input = AiPageTranslation.Input(context, texts, source, target);
        var body = AiProviders.Request(provider, config, input, texts.Count);
        var started = Stopwatch.GetTimestamp();
        string outcome = "failed";
        int? received = null;
        try
        {
            var text = await AiProviders.CompleteAsync(config, client, provider.UsesResponses(config), body, token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            var page = AiPageTranslation.Parse(text, texts);
            received = texts.Count - page.Missing;
            outcome = page.Missing == 0 ? "complete" : "partial";
            return page;
        }
        catch (InvalidDataException)
        { outcome = "truncated"; throw new InvalidOperationException(UiText.T("译文被截断，请缩小选区。")); }
        catch (HttpRequestException ex) when (ex.StatusCode is { } status)
        { outcome = $"http-{(int)status}"; throw new InvalidOperationException(ErrorMessage((int)status)); }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        { outcome = "cancelled"; throw; }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        { outcome = "timeout"; throw new InvalidOperationException(UiText.T("翻译请求超时，请检查网络后重试。")); }
        catch (HttpRequestException)
        { outcome = "network-error"; throw new InvalidOperationException(UiText.T("无法连接翻译服务，请检查网络后重试。")); }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException or ArgumentException or KeyNotFoundException)
        { outcome = "invalid-response"; throw new InvalidOperationException(UiText.T("翻译服务返回了无效结果，请稍后重试。")); }
        finally
        {
            // Explicit allowlist: never log endpoint, key, request/response text or raw exceptions.
            var summary = $"AI translation provider={provider.Kind} mode={(credentials == null ? "page" : "test")} " +
                $"status={outcome} segments={texts.Count} valid={received?.ToString() ?? "-"} " +
                $"elapsedMs={Stopwatch.GetElapsedTime(started).TotalMilliseconds:F0}";
            if (diagnostic != null) diagnostic(summary);
            else if (client == null) AppLog.Write(summary);
        }
    }

    private string ErrorMessage(int code) => $"{UiText.T(provider.Label)} ({code}) " + UiText.T(code switch
    {
        401 or 403 => "请检查 API Key 和访问权限。",
        402 => "账户余额不足。",
        429 => "请求过于频繁，请稍后再试。",
        400 or 404 or 422 => "请检查模型和请求参数。",
        _ => "翻译服务暂时不可用，请稍后重试。"
    });
}
