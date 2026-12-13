namespace SnipLite;

internal sealed partial class CaptureForm
{
    private ImageTranslation? _translation;
    private TranslationPanel? _translationPanel => _translation?.Panel;
    private Rectangle _translationCrop;
    private bool TranslationVisible => _translationPanel is { Visible: true };

    private void EnsureTranslationPanel()
    {
        if (_translation is not null) return;
        _translation = new ImageTranslation(_settings, Ui, _bar.Typography, () => Invalidate(_selection), TranslateSelectionAsync);
        _translation.Panel.MenuOpening += menu =>
        {
            _optionMenus.Add(menu);
            menu.Closed += (_, _) => _optionMenus.Remove(menu);
        };
        Controls.Add(_translation.Panel);
    }

    private async Task TranslateSelectionAsync()
    {
        if (!_hasSelection || _recognitionBusy || _ocrMode || _finished) return;
        CommitText();
        ClearQrResult();
        var crop = Crop;
        if (crop.Width < 1 || crop.Height < 1) return;
        EnsureTranslationPanel();
        _translationCrop = crop;
        _translation!.Panel.BringToFront();
        _bar.TranslationMode = true;
        _bar.Status = "";
        _showMagnifier = false;
        var work = _translation.StartAsync(() => _screenshot.Clone(crop, System.Drawing.Imaging.PixelFormat.Format32bppArgb),
            Services.RecognizeTextAsync);
        Invalidate();
        await work;
        if (!IsDisposed && !_finished) { UpdateCursor(); Invalidate(); }
    }

    private void DrawTranslationOverlay(Graphics graphics, Point offset)
    {
        if (Crop == _translationCrop && _translation?.Layer is { } layer)
            graphics.DrawImageUnscaled(layer, _translationCrop.X + offset.X, _translationCrop.Y + offset.Y);
    }

    private void LayoutTranslationPanel()
    {
        if (!TranslationVisible) return;
        var bounds = new Rectangle(_bar.MainBounds.Left, _bar.AttachedPanelTop, _bar.MainBounds.Width, _translationPanel!.Height);
        if (_translationPanel.Bounds != bounds) _translationPanel.Bounds = bounds;
    }

    private void RefreshTranslationSelection()
    {
        if (!TranslationVisible) return;
        if (!_hasSelection) CloseTranslation();
        else if (Crop != _translationCrop) _ = TranslateSelectionAsync();
    }

    private void CloseTranslation()
    {
        if (!TranslationVisible) return;
        _translation!.Close();
        _bar.TranslationMode = false;
        _bar.AttachedPanelHeight = 0;
        Focus(); UpdateCursor(); Invalidate();
    }
}
