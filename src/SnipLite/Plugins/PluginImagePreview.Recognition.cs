namespace SnipLite.Plugins;

internal sealed partial class PluginImagePreview
{
    private ImageTranslation? _translation;

    private Task TranslateImageAsync()
    {
        if (!Bar.TranslationMode)
        {
            EndCrop();
            ClearRecognitionResults();
            _viewport.Focus();
        }
        if (_translation is null)
        {
            _translation = new ImageTranslation(_settings, DeviceDpi / 96f, Bar.Typography,
                _viewport.Invalidate, TranslateImageAsync, _translationProvider);
            _translation.Panel.DockInPreview(() => EditCommand("close"));
            _translation.Panel.UpdateShortcutHints(_settings.Hints.Recognition);
            _translation.Panel.ComparisonArea = () => Rectangle.Intersect(_viewport.Bounds,
                new Rectangle(_viewport.Left + _viewport.ImageBounds.Left, _viewport.Top + _viewport.ImageBounds.Top,
                    _viewport.ImageBounds.Width, _viewport.ImageBounds.Height));
            _translation.Panel.ComparisonViewport = () => _viewport.Bounds;
            _viewport.ViewChanged += _translation.Panel.ArrangeComparison;
            _viewport.LocationChanged += (_, _) => _translation.Panel.ArrangeComparison();
            _viewport.SizeChanged += (_, _) => _translation.Panel.ArrangeComparison();
            Controls.Add(_translation.Panel);
            Controls.SetChildIndex(_translation.Panel, Controls.GetChildIndex(_viewport) + 1);
        }
        Bar.TranslationMode = true;
        RefreshEditor();
        return _translation.StartAsync(CloneCurrent, ReadTextAsync);
    }

    private void RefreshTextMarker()
    {
        if (!Bar.MarkingText)
        {
            Bar.TextMarker.Cancel();
            _viewport.Cursor = Cursors.Default;
            return;
        }
        _ = Bar.TextMarker.EnsureAsync(_retained, _settings.OcrModel, CloneCurrent, RefreshEditor);
    }

    private CancellationTokenSource? _recognition;
    private OcrDocument? _document;
    private string? _code;
    private int _anchor = -1;
    private int _end = -1;
    private bool _selecting;

    private int CharacterAt(Point point, bool nearest) => _document?.HitTest(
        new PointF(point.X - _retained.X, point.Y - _retained.Y), nearest, (float)(3 / _viewport.Zoom)) ?? -1;

    private void ExitRecognition()
    {
        CloseTranslation();
        ClearRecognitionResults();
    }

    private void CloseTranslation()
    {
        if (!Bar.TranslationMode) return;
        _translation?.Close();
        Bar.TranslationMode = false;
    }

    // OCR/QR use the annotation row. Translation has its own row and image layer.
    private void ClearRecognitionResults()
    {
        _recognition?.Cancel();
        _recognition = null;
        _document = null;
        _code = null;
        _anchor = _end = -1;
        _selecting = Bar.OcrMode = Bar.OcrCopyVisible = Bar.ResultCopyVisible = Bar.ResultCopied = false;
        Bar.Status = "";
    }

    private async Task RecognizeAsync(bool ocr)
    {
        CloseTranslation();
        SetTool(ToolKind.None);
        using var cancellation = new CancellationTokenSource();
        _recognition = cancellation;
        Bar.OcrMode = ocr;
        Bar.SetStatus(() => _settings.Hints.Recognizing(ocr));
        RefreshEditor();
        try
        {
            using var image = Composite();
            if (ocr)
            {
                var document = await ReadTextAsync(image, cancellation.Token);
                if (IsDisposed || cancellation.IsCancellationRequested) return;
                _document = document;
                Bar.OcrCopyVisible = document.Characters.Count > 0;
                Bar.SetStatus(() => _settings.Hints.TextSelection(Bar.OcrCopyVisible));
            }
            else
            {
                var code = await Task.Run(() => Services.DecodeQr(image), cancellation.Token);
                if (IsDisposed || cancellation.IsCancellationRequested) return;
                _code = code;
                Bar.ResultCopyVisible = !string.IsNullOrEmpty(code);
                Bar.Status = code ?? UiText.T("未检测到二维码 / 条码，请调整选区后重试");
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        catch (Exception error)
        {
            if (!IsDisposed && !cancellation.IsCancellationRequested) Bar.Status = UiText.T("识别失败：") + error.Message;
        }
        finally
        {
            if (ReferenceEquals(_recognition, cancellation)) _recognition = null;
            if (!IsDisposed && !cancellation.IsCancellationRequested) RefreshEditor();
        }
    }

    private Task<OcrDocument> ReadTextAsync(Bitmap image, CancellationToken token) =>
        Services.ReadImageTextAsync(image, _settings.OcrModel, token);

    private void CopyRecognition()
    {
        var text = _code ?? (_anchor < 0 || _end < 0 ? _document?.Text : _document?.GetText(_anchor, _end));
        if (string.IsNullOrEmpty(text)) return;
        try { Clipboard.SetText(text); Bar.ResultCopied = true; }
        catch { Bar.ResultCopied = false; Toast.Error(UiText.T("复制失败，请重试")); }
        _toolbar.Invalidate();
    }
}
