using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace SnipLite;

internal sealed class CaptureResult
{
    public required Bitmap Image { get; init; }

    /// <summary>Selection in physical screen coordinates.</summary>
    public required Rectangle Bounds { get; init; }

    public required CaptureAction Action { get; init; }
}

internal sealed partial class CaptureForm
{
    private void ExecuteAction(CaptureAction action, bool exit)
    {
        if (!_hasSelection || _finished) return;
        CommitText();
        if (action == CaptureAction.None) { if (exit) Cancel(); return; }
        var crop = Crop; if (crop.Width < 1 || crop.Height < 1) return;
        FinishSelection(crop, action, exit);
    }

    private Rectangle Crop =>
        Rectangle.Intersect(_selection, new Rectangle(0, 0, _virtual.Width, _virtual.Height));

    private Bitmap RenderComposite(Rectangle crop)
    {
        var image = new Bitmap(crop.Width, crop.Height, PixelFormat.Format32bppArgb);

        using var g = Graphics.FromImage(image);
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        if (!_recordingLive || !DrawLiveSource(g, Point.Empty))
            g.DrawImage(_screenshot, new Rectangle(0, 0, crop.Width, crop.Height), crop, GraphicsUnit.Pixel);
        _outputCursor?.Draw(g, new Point(_virtual.X + crop.X, _virtual.Y + crop.Y));
        DrawTranslationOverlay(g, new Point(-crop.X, -crop.Y));

        if (_shapes.Count > 0) DrawCaptureAnnotations(g, crop, Point.Empty);

        return image;
    }

    private void Copy() => ExecuteAction(CaptureAction.Copy, exit: true);

    private void SaveAs()
    {
        if (!_hasSelection) return;
        CommitText();

        var crop = Crop;
        if (crop.Width < 1 || crop.Height < 1) return;

        try
        {
            using var image = RenderComposite(crop);
            Services.SaveImageAs(this, image, _settings, playSound: true);
        }
        catch (Exception ex)
        {
            Toast.Show(UiText.T("保存失败：") + ex.Message);
        }
    }

    private void CopySelectionToClipboard()
    {
        var crop = Crop;
        if (crop.Width < 1 || crop.Height < 1) return;
        try
        {
            using var image = RenderComposite(crop);
            Services.CopyImage(image, _settings.CaptureBitmapClipboard, _settings);
        }
        catch (Exception ex) { AppLog.Write("自动复制截图失败", ex); Toast.Error(UiText.T("自动复制截图失败：") + ex.Message); }
    }

    private bool TryCopyAndExitAfterSelection()
    {
        if (!_hasSelection || !_settings.CopyAndExitAfterCapture || _ocrCapture || _qrCaptureOnly || _translationCapture)
            return false;
        var crop = Crop;
        if (crop.Width < 1 || crop.Height < 1) return false;
        ExecuteAction(CaptureAction.Copy, true);
        return true;
    }

    internal bool TryPinSelection()
    {
        if (_finished || _sizeEditorOpen || !_hasSelection || IsPickingRegion || _current is not null || _annotationDrag is not null || _dragMode != 0)
            return false;
        if (Crop.Width < 1 || Crop.Height < 1) return false;
        ExecuteAction(CaptureAction.Pin, exit: true);
        return true;
    }

    private void FinishSelection(Rectangle crop, CaptureAction action, bool exit)
    {
        if (_closeAfterRecording || OutputRequested is null) return;
        var bounds = crop;
        bounds.Offset(_virtual.Location);
        Bitmap image;
        try { image = RenderComposite(crop); }
        catch (Exception ex)
        {
            AppLog.Write("截图合成失败", ex);
            Toast.Error(UiText.T("截图输出失败：") + ex.Message);
            return;
        }
        // The output handler owns the rendered bitmap, including on failure.
        if (!OutputRequested(new CaptureResult { Image = image, Bounds = bounds, Action = action }) || !exit) return;
        if (!CloseRecordingPanel(Complete)) Complete();

        void Complete()
        {
            _finished = true;
            Close();
        }
    }

    private void Cancel()
    {
        if (_finished || CloseRecordingPanel(Cancel)) return;

        CommitText();
        _finished = true;
        Close();
    }
}
