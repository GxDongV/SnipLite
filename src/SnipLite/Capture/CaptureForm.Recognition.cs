namespace SnipLite;

internal sealed partial class CaptureForm
{
    private OcrDocument? _ocrDocument;
    private readonly OcrCompletion _ocrCompletion;
    private bool _ocrMode;
    private bool _recognitionBusy;
    private int _recognitionVersion;
    private CancellationTokenSource? _recognitionCancellation;
    private int _ocrAnchor = -1;
    private int _ocrEnd = -1;
    private bool _selectingText;
    private Rectangle _ocrCrop;
    private string? _qrText;
    private bool _qrStatusVisible;

    private void RefreshTextMarker()
    {
        if (!_bar.MarkingText || !_hasSelection || _finished)
        {
            _bar.TextMarker.Cancel();
            return;
        }
        var crop = Crop;
        Bitmap SnapshotSource()
        {
            // A live editor can change underneath us. Recognize one frame per explicit selection of the mode.
            if (_recordingLive)
            {
                lock (_liveGate)
                    if (_liveSource is not null) return (Bitmap)_liveSource.Clone();
            }
            if (_pinSource != null) return _pinSource.Clone(SourceCrop(crop), System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            return _screenshot.Clone(crop, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        }
        _ = _bar.TextMarker.EnsureAsync(crop, _settings.OcrModel, SnapshotSource,
            () => { UpdateCursor(); Invalidate(); });
    }

    private async Task RecognizeSelectionAsync(bool ocr)
    {
        if (!_hasSelection || _recognitionBusy || _ocrMode || _finished) return;
        CommitText();
        ClearQrResult();
        var crop = Crop;
        if (crop.Width < 1 || crop.Height < 1) return;
        using var image = RenderComposite(crop);
        using var cancellation = new CancellationTokenSource();
        _recognitionCancellation = cancellation;
        var version = ++_recognitionVersion;
        _recognitionBusy = true;
        _ocrMode = ocr;
        _ocrCrop = crop;
        _ocrDocument = null;
        _ocrAnchor = _ocrEnd = -1;
        _showMagnifier = false;
        UpdateCrosshair();
        _bar.OcrMode = ocr;
        if (ocr) _bar.TextMarker.Cancel();
        _bar.OcrCopyVisible = false;
        _bar.ResultCopied = false;
        _bar.SetStatus(() => ocr ? UiText.T("正在识别文字…  Esc 返回标注") : UiText.T("正在识别二维码 / 条码…  Esc 取消"));
        UpdateCursor();
        Invalidate();
        try
        {
            if (ocr)
            {
                var document = _pinSource == null
                    ? await Services.RecognizeTextAsync(image, _settings.OcrModel, cancellation.Token)
                    : await Services.ReadImageTextAsync(image, _settings.OcrModel, cancellation.Token);
                if (IsDisposed || version != _recognitionVersion) return;
                _recognitionBusy = false;
                _ocrDocument = document.MapTo(image.Size, crop.Size);
                _bar.OcrCopyVisible = document.Characters.Count > 0;
                _bar.SetStatus(() => document.Characters.Count == 0
                    ? UiText.T("未识别到文字，按 Esc 返回后调整选区")
                    : UiText.T("拖动选字 · Ctrl+A 全选 · Ctrl+C 复制 · Esc 返回编辑"));
                if (_bar.OcrCopyVisible && CompleteOcr(_ocrCompletion, document.Text,
                    () => CopyOcrText(allIfUnselected: true))) Cancel();
            }
            else
            {
                var text = await Task.Run(() => Services.DecodeQr(image), cancellation.Token);
                if (IsDisposed || version != _recognitionVersion) return;
                ShowInlineQr(text);
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        catch (Exception ex)
        {
            if (IsDisposed || version != _recognitionVersion) return;
            _recognitionBusy = false;
            _qrStatusVisible = !ocr;
            _bar.SetStatus(() => UiText.T("识别失败：") + ex.Message);
            Toast.Error(_bar.Status);
        }
        finally
        {
            if (ReferenceEquals(_recognitionCancellation, cancellation)) _recognitionCancellation = null;
            if (!IsDisposed && version == _recognitionVersion)
            {
                UpdateCursor();
                Invalidate();
            }
        }
    }

    internal static bool CompleteOcr(OcrCompletion mode, string text, Func<bool> copy)
    {
        if (mode == OcrCompletion.Show || string.IsNullOrWhiteSpace(text)) return false;
        return copy() && mode == OcrCompletion.CopyAndExit;
    }

    private void ExitRecognition()
    {
        _recognitionVersion++;
        CancelRecognition();
        _recognitionBusy = _ocrMode = _selectingText = false;
        Capture = false;
        _ocrDocument = null;
        _ocrAnchor = _ocrEnd = -1;
        _bar.OcrMode = false;
        RefreshTextMarker();
        _bar.OcrCopyVisible = false;
        _bar.ResultCopied = false;
        _bar.Status = "";
        UpdateCursor();
        Invalidate();
    }

    private void CancelRecognition()
    {
        _recognitionCancellation?.Cancel();
        _recognitionCancellation = null;
    }

    private void ShowInlineQr(string? text)
    {
        _recognitionBusy = false;
        _qrStatusVisible = true;
        _qrText = string.IsNullOrEmpty(text) ? null : text;
        _bar.SetStatus(() => _qrText ?? UiText.T("未检测到二维码 / 条码，请调整选区后重试"));
        _bar.ResultCopyVisible = _qrText is not null;
        _bar.ResultCopied = false;
        UpdateCursor(); Invalidate();
    }
    private void ClearQrResult()
    {
        if (!_qrStatusVisible) return;
        _qrStatusVisible = false;
        _qrText = null; _bar.ResultCopyVisible = false; _bar.ResultCopied = false; _bar.Status = "";
        Invalidate();
    }
    private void CopyInlineQr()
    {
        if (string.IsNullOrEmpty(_qrText)) return;
        try { Clipboard.SetText(_qrText); _bar.ResultCopied = true; }
        catch { _bar.ResultCopied = false; Toast.Error(UiText.T("复制失败，请重试")); }
        Invalidate();
    }

    private bool CopyOcrText(bool allIfUnselected = false)
    {
        _bar.ResultCopied = false;
        var copyAll = allIfUnselected && (_ocrAnchor < 0 || _ocrEnd < 0);
        var text = copyAll ? _ocrDocument?.Text ?? "" : _ocrDocument?.GetText(_ocrAnchor, _ocrEnd) ?? "";
        if (text.Length == 0)
        {
            _bar.SetStatus(() => UiText.T("请先拖动选择文字，或按 Ctrl+A 全选"));
        }
        else
        {
            try
            {
                Clipboard.SetText(text);
                _bar.ResultCopied = true;
                var fullRange = copyAll || Math.Min(_ocrAnchor, _ocrEnd) == 0
                    && Math.Max(_ocrAnchor, _ocrEnd) == _ocrDocument!.Characters.Count - 1;
                _bar.SetStatus(() => fullRange ? UiText.T("已复制全部文字 · Esc 返回标注")
                    : UiText.T("已复制选中文字，可继续划词 · Esc 返回标注"));
            }
            catch { _bar.SetStatus(() => UiText.T("复制失败，请重试")); }
        }
        Invalidate();
        return _bar.ResultCopied;
    }

    private void DrawOcrSelection(Graphics g)
    {
        if (!_ocrMode || _ocrDocument is null) return;
        _ocrDocument.DrawSelection(g, _ocrCrop.Location, _ocrAnchor, _ocrEnd, _bar.Accent, Ui);
    }
}
