namespace SnipLite;

/// <summary>Shared OCR, translation, rendering and request lifetime for F1 and image previews.</summary>
internal sealed class ImageTranslation
{
    internal TranslationPanel Panel { get; }
    internal Bitmap? Layer => Panel.Visible && !Panel.ShowOriginal ? _translationLayer : null;
    private readonly Action _invalidate;
    private string? _translationInput;
    private IReadOnlyList<TranslationBlock> _translationBlocks = Array.Empty<TranslationBlock>();
    private Bitmap? _translationSnapshot;
    private Bitmap? _translationLayer;
    private CancellationTokenSource? _translationCancellation;
    private CancellationTokenSource? _translationOcrCancellation;
    private int _translationRequest;
    private ITranslationProvider _translationProvider;
    private readonly Dictionary<(string Text, string Source, string Target), TranslationResult> _translationCache = new();

    internal ImageTranslation(AppSettings settings, float scale, InterfaceTypography typography,
        Action invalidate, Func<Task> retry, ITranslationProvider? provider = null)
    {
        _invalidate = invalidate;
        _translationProvider = provider ?? TranslationProviders.Create(settings.TranslationProvider);
        Panel = new TranslationPanel(scale, settings.TranslationSourceLanguage, settings.TranslationTargetLanguage,
            settings.Accent, settings.TranslationProvider, typography) { Visible = false };
        Panel.ProviderRequested += SwitchTranslationProvider;
        Panel.LanguagesChanged += swapped =>
        {
            settings.TranslationSourceLanguage = Panel.SourceLanguage;
            settings.TranslationTargetLanguage = Panel.TargetLanguage;
            settings.Save();
            if (!string.IsNullOrWhiteSpace(_translationInput)) _ = TranslateRecognizedTextAsync();
        };
        Panel.ViewChanged += invalidate;
        Panel.RetryRequested += () => _ = string.IsNullOrWhiteSpace(_translationInput)
            ? retry() : TranslateRecognizedTextAsync(force: true);
    }

    private bool IsCurrent(int request) => request == _translationRequest && !Panel.IsDisposed && Panel.Visible;

    internal async Task StartAsync(Func<Bitmap> snapshot, Func<Bitmap, CancellationToken, Task<OcrDocument>> read)
    {
        CancelTranslation();
        ClearTranslationImages();
        _translationInput = null;
        _translationBlocks = [];
        Panel.SetOriginal("");
        Panel.SetBusy(() => UiText.T("正在识别…"));
        Panel.Visible = true;
        _invalidate();
        var request = ++_translationRequest;
        using var cancellation = new CancellationTokenSource();
        _translationOcrCancellation = cancellation;
        Bitmap? image = null;
        try
        {
            image = snapshot();
            var document = await read(image, cancellation.Token);
            if (!IsCurrent(request)) return;
            _translationSnapshot = image;
            image = null;
            _translationInput = document.Text;
            _translationBlocks = TranslationOverlay.GetBlocks(document);
            Panel.SetOriginal(document.Text);
            if (string.IsNullOrWhiteSpace(document.Text))
                Panel.SetError(() => UiText.T("未识别到文字，请调整选区。"));
            else await TranslateRecognizedTextAsync();
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        catch
        {
            if (IsCurrent(request)) Panel.SetError(() => UiText.T("识别失败，请重试或调整选区。"));
        }
        finally
        {
            image?.Dispose();
            if (ReferenceEquals(_translationOcrCancellation, cancellation)) _translationOcrCancellation = null;
        }
    }

    private void SwitchTranslationProvider(TranslationProviderKind provider)
    {
        if (!Panel.Visible || Panel.Provider == provider) return;
        if (provider == TranslationProviderKind.Microsoft && !MicrosoftTranslatorCredentials.HasKey())
        {
            Panel.SetStatus(() => UiText.T("请在首选项 → 常规 → 配置微软密钥"));
            return;
        }
        _translationProvider = TranslationProviders.Create(provider);
        Panel.SetProvider(provider);
        _translationCache.Clear();
        // An OCR request may still be running. It will use the newly selected provider when it completes.
        if (!string.IsNullOrWhiteSpace(_translationInput)) _ = TranslateRecognizedTextAsync();
    }

    private async Task TranslateRecognizedTextAsync(bool force = false)
    {
        if (!Panel.Visible || string.IsNullOrWhiteSpace(_translationInput)) return;
        _translationCancellation?.Cancel();
        using var cancellation = new CancellationTokenSource();
        _translationCancellation = cancellation;
        var request = ++_translationRequest;
        var source = Panel.SourceLanguage; var target = Panel.TargetLanguage;
        var provider = _translationProvider;
        var blocks = _translationBlocks.Count > 0 ? _translationBlocks : new[] { new TranslationBlock(_translationInput, new(0, 0, 1, 1), 1) };
        _translationLayer?.Dispose(); _translationLayer = null;
        Panel.SetBusy(() => UiText.T("正在翻译…")); _invalidate();
        Exception? firstFailure = null;
        try
        {
            if (_translationInput.Length > 12_000 || blocks.Count > 80)
                throw new InvalidOperationException(UiText.T("文字较多，请缩小选区后翻译。"));
            using var workers = new SemaphoreSlim(2, 2);
            var completed = 0;
            var results = await Task.WhenAll(blocks.Select(async block =>
            {
                await workers.WaitAsync(cancellation.Token);
                try
                {
                    var key = (block.Text, source, target);
                    if (force || !_translationCache.TryGetValue(key, out var result))
                    {
                        result = await provider.TranslateAsync(block.Text, source, target, cancellation.Token);
                        cancellation.Token.ThrowIfCancellationRequested();
                        if (_translationCache.Count >= 80) _translationCache.Clear();
                        _translationCache[key] = result;
                    }
                    completed++;
                    if (IsCurrent(request)) Panel.SetProgress(completed, blocks.Count);
                    return result;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    firstFailure ??= ex;
                    cancellation.Cancel();
                    throw;
                }
                finally { workers.Release(); }
            }));
            if (!IsCurrent(request) || cancellation.IsCancellationRequested) return;
            if (_translationSnapshot is not null)
            {
                using var snapshot = new Bitmap(_translationSnapshot);
                var layer = await Task.Run(() => TranslationOverlay.Render(snapshot, blocks, results, cancellation.Token));
                if (!IsCurrent(request) || cancellation.IsCancellationRequested) { layer.Dispose(); return; }
                _translationLayer = layer;
            }
            Panel.SetResult(new(string.Join(Environment.NewLine, results.Select(r => r.Text)), results.FirstOrDefault(r => r.DetectedLanguage is not null)?.DetectedLanguage));
            _invalidate();
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested && firstFailure is null) { }
        catch (Exception ex)
        {
            if (IsCurrent(request))
            {
                var error = firstFailure ?? ex;
                Panel.SetError(() => error is InvalidOperationException ? error.Message : UiText.T("翻译失败，请检查网络后重试。"));
            }
        }
        finally { if (ReferenceEquals(_translationCancellation, cancellation)) _translationCancellation = null; }
    }

    private void CancelTranslation()
    {
        _translationRequest++;
        _translationCancellation?.Cancel(); _translationCancellation = null;
        _translationOcrCancellation?.Cancel(); _translationOcrCancellation = null;
        if (!Panel.IsDisposed) Panel.CloseMenus();
    }

    private void ClearTranslationImages()
    {
        _translationLayer?.Dispose(); _translationLayer = null;
        _translationSnapshot?.Dispose(); _translationSnapshot = null;
    }

    internal void Close()
    {
        CancelTranslation();
        ClearTranslationImages();
        if (!Panel.IsDisposed) Panel.Visible = false;
        _translationInput = null;
        _translationBlocks = [];
        _translationCache.Clear();
    }
}
