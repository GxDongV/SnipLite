using System.Drawing.Imaging;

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
        Bar.Status = UiText.T(ocr ? "正在识别文字…  Esc 返回标注" : "正在识别二维码 / 条码…  Esc 取消");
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
                Bar.Status = UiText.T(Bar.OcrCopyVisible ? "拖动选字 · Ctrl+A 全选 · Ctrl+C 复制 · Esc 返回编辑" : "未识别到文字，按 Esc 返回后调整选区");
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

    // Adjacent tiles overlap so a line crossing a boundary can be read in full.
    // Each glyph belongs to the tile containing its center in the non-overlapping core.
    private async Task<OcrDocument> ReadTextAsync(Bitmap image, CancellationToken token)
    {
        const int stride = 3072;
        const int overlap = 128;
        // Keep one model for the entire image even if preferences change between tiles.
        var model = _settings.OcrModel;
        if (image.Height <= 4096) return await Services.RecognizeTextAsync(image, model, token);
        var characters = new List<RecognizedCharacter>();
        for (var y = 0; y < image.Height; y += stride)
        {
            token.ThrowIfCancellationRequested();
            var top = Math.Max(0, y - overlap);
            var bottom = Math.Min(image.Height, y + stride + overlap);
            using var tile = image.Clone(new Rectangle(0, top, image.Width, bottom - top), PixelFormat.Format32bppArgb);
            var part = await Services.RecognizeTextAsync(tile, model, token);
            var first = true;
            foreach (var character in part.Characters)
            {
                var bounds = character.Bounds;
                bounds.Offset(0, top);
                var center = bounds.Y + bounds.Height / 2;
                if (center < y || center >= y + stride) continue;
                var prefix = first && characters.Count > 0 ? Environment.NewLine : character.Prefix;
                characters.Add(character with { Bounds = bounds, Prefix = prefix });
                first = false;
            }
        }
        return OcrDocument.FromCharacters(characters);
    }

    private void CopyRecognition()
    {
        var text = _code ?? (_anchor < 0 || _end < 0 ? _document?.Text : _document?.GetText(_anchor, _end));
        if (string.IsNullOrEmpty(text)) return;
        try { Clipboard.SetText(text); Bar.ResultCopied = true; }
        catch { Bar.ResultCopied = false; Toast.Error(UiText.T("复制失败，请重试")); }
        _toolbar.Invalidate();
    }
}
