using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace SnipLite;

internal sealed class CaptureResult
{
    public required Bitmap Image { get; init; }

    /// <summary>Selection in physical screen coordinates.</summary>
    public required Rectangle Bounds { get; init; }

    public required CaptureAction Action { get; init; }
    internal bool CreateNewPin { get; init; }
}

internal sealed partial class CaptureForm
{
    private void ExecuteAction(CaptureAction action, bool exit)
    {
        if (!_hasSelection || _finished) return;
        CommitText();
        if (action == CaptureAction.None) { if (exit) Cancel(); return; }
        var crop = Crop; if (crop.Width < 1 || crop.Height < 1) return;
        FinishSelection(crop, action, exit || (_pinSource != null && action == CaptureAction.Pin));
    }

    private Rectangle Crop =>
        Rectangle.Intersect(_selection, SelectionLimits);

    private Bitmap RenderComposite(Rectangle crop)
    {
        if (_pinSource != null) return RenderPinComposite(crop);
        // Start from the exact frozen pixels. Drawing the whole desktop through
        // Graphics.DrawImage can allocate another screen-sized conversion buffer.
        var image = _recordingLive
            ? new Bitmap(crop.Width, crop.Height, PixelFormat.Format32bppArgb)
            : _screenshot.Clone(crop, PixelFormat.Format32bppArgb);
        try
        {
            if (!_recordingLive && _outputCursor is null && _shapes.Count == 0 &&
                (_translation?.Layer is null || crop != _translationCrop))
                return image;

            using var g = Graphics.FromImage(image);
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            if (_recordingLive && !DrawLiveSource(g, Point.Empty))
                g.DrawImage(_screenshot, new Rectangle(Point.Empty, crop.Size), crop, GraphicsUnit.Pixel);
            _outputCursor?.Draw(g, new Point(_virtual.X + crop.X, _virtual.Y + crop.Y));
            DrawTranslationOverlay(g, new Point(-crop.X, -crop.Y));
            if (_shapes.Count > 0) DrawCaptureAnnotations(g, crop, Point.Empty);
            return image;
        }
        catch
        {
            image.Dispose();
            throw;
        }
    }

    private void Copy() => ExecuteAction(CaptureAction.Copy, exit: _pinSource == null);

    internal event Action<Bitmap, Rectangle>? SavedAs;
    internal Func<IWin32Window, Bitmap, AppSettings, bool, bool> SaveImageAs = Services.SaveImageAs;
    private bool CloseAfterSave => _pinSource == null && _settings.CloseCaptureAfterSave;

    private void SaveAs()
    {
        if (!_hasSelection || _finished || _saveDialogOpen) return;
        CommitText();

        var crop = Crop;
        if (crop.Width < 1 || crop.Height < 1) return;

        try
        {
            using var image = RenderComposite(crop);
            _saveDialogOpen = true;
            try { if (!SaveImageAs(this, image, _settings, true)) return; }
            finally { _saveDialogOpen = false; }
            crop.Offset(_virtual.Location);
            SavedAs?.Invoke(image, crop);
            if (CloseAfterSave) CompleteCapture();
        }
        catch (Exception ex)
        {
            Toast.Error(UiText.T("保存失败：") + ex.Message);
        }
    }

    internal Action<Bitmap, bool, AppSettings?> CopyPreview = Services.CopyImage;

    private void CopySelectionToClipboard()
    {
        var crop = Crop;
        if (crop.Width < 1 || crop.Height < 1) return;
        try
        {
            using var image = RenderComposite(crop);
            CopyPreview(image, _settings.CaptureBitmapClipboard, _settings);
        }
        catch (Exception ex) { AppLog.Write("自动复制截图失败", ex); Toast.Error(UiText.T("自动复制截图失败：") + ex.Message); }
    }

    internal bool TryPinSelection()
    {
        if (_finished || _sizeEditorOpen || !_hasSelection || IsPickingRegion || _current is not null || _annotationDrag is not null || _dragMode != 0)
            return false;
        if (Crop.Width < 1 || Crop.Height < 1) return false;
        ExecuteAction(CaptureAction.Pin, exit: true);
        return true;
    }

    private void FinishSelection(Rectangle crop, CaptureAction action, bool exit, bool createNewPin = false)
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
        if (!OutputRequested(new CaptureResult { Image = image, Bounds = bounds, Action = action, CreateNewPin = createNewPin }) || !exit) return;
        CompleteCapture();
    }

    private void CompleteCapture()
    {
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
