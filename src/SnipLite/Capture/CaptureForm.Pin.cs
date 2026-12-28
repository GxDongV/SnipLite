using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using SnipLite.Plugins;

namespace SnipLite;

internal sealed partial class CaptureForm
{
    // Borrowed from the owner until the editor closes. Only the preview uses desktop coordinates.
    private readonly Bitmap? _pinSource;
    private Rectangle _pinFrame;
    private Rectangle _pinDragStart;
    private Point _pinToolbarStart;
    private PinLayout? _pinLayout;
    private sealed record PinLayout(Rectangle Frame, Rectangle Selection, bool Handles, Rectangle Main,
        Rectangle Options, Rectangle Message, Rectangle Badge, Rectangle Translation, Rectangle Comparison);
    private Rectangle SelectionLimits => _pinSource == null ? new Rectangle(Point.Empty, _virtual.Size) : _pinFrame;

    private PluginHostServices? _pinPlugins;

    internal void BindPinPlugins(PluginHostServices host)
    {
        _pinPlugins = host;
        void RefreshButtons()
        {
            PluginButtons = host.ImageButtons;
            Invalidate();
        }
        RefreshButtons();
        host.ImageButtonsChanged += RefreshButtons;
        Disposed += (_, _) => host.ImageButtonsChanged -= RefreshButtons;
    }

    private void InitializePinFrame(Rectangle frame)
    {
        frame.Offset(-_virtual.X, -_virtual.Y);
        _pinFrame = frame;
        // Clip the HWND before Show so even its very first frame cannot cover the desktop.
        Region = new Region(frame);
        _bar.EditingPin = true;
        Text = UiText.T("标注贴图");
        using var graphics = Graphics.FromImage(_screenshot);
        graphics.Clear(Color.Black);
        graphics.InterpolationMode = _settings.PinSmoothScaling ? InterpolationMode.HighQualityBicubic : InterpolationMode.NearestNeighbor;
        graphics.PixelOffsetMode = PixelOffsetMode.Half;
        var preview = new Rectangle(Point.Empty, frame.Size);
        ZoomImageViewport.DrawVisible(graphics, _pinSource!, preview, preview);

        var menu = SnipMenu.Create(_settings.CreateInterfaceFont());
        var update = SnipMenu.Item(UiText.T("更新原贴图"), () => TryPinSelection(), iconId: "pin");
        menu.Items.Add(update);
        menu.Items.Add(SnipMenu.Item(UiText.T("另贴一张"), () =>
        {
            CommitText();
            FinishSelection(Crop, CaptureAction.Pin, exit: false, createNewPin: true);
        }, iconId: "pin"));
        var cancel = SnipMenu.Item(UiText.T("取消"), Cancel, iconId: "close");
        menu.Items.Add(cancel);
        void ApplyMenuHints()
        {
            update.Text = UiText.T(_settings.Hints.Pin ? "更新原贴图（Ctrl+T）" : "更新原贴图");
            cancel.ShortcutKeyDisplayString = _settings.Hints.Pin ? "Esc" : "";
        }
        ApplyMenuHints();
        menu.Opening += (_, _) => ApplyMenuHints();
        ContextMenuStrip = menu;
    }

    // Window regions affect both painting and native hit testing. Keep the gaps between rows open.
    private void UpdatePinRegion()
    {
        var comparison = TranslationVisible ? Controls.OfType<TranslationComparison>().FirstOrDefault(c => c.Visible) : null;
        var layout = new PinLayout(_pinFrame, _selection, _settings.CaptureAnchors && !_ocrMode && !_recognitionBusy,
            _bar.MainBounds, _bar.OptionsBounds, _bar.MessageBounds, _selectionSizeBadge,
            TranslationVisible ? _translationPanel!.Bounds : Rectangle.Empty, comparison?.Bounds ?? Rectangle.Empty);
        if (layout == _pinLayout) return;
        _pinLayout = layout;
        var region = new Region(Rectangle.Inflate(_pinFrame, 1, 1));
        if (layout.Handles)
            foreach (var anchor in Anchors(_selection))
                region.Union(SelectionHandleBounds(anchor));
        void Include(Rectangle bounds, float radius)
        {
            if (bounds.Width <= 0 || bounds.Height <= 0) return;
            using var path = FluentDrawing.Rounded(bounds, radius * Ui);
            region.Union(path);
        }
        Include(layout.Main, 8);
        Include(layout.Options, 8);
        Include(layout.Message, 8);
        Include(layout.Badge, 6);
        Include(layout.Translation, 8);
        Include(layout.Comparison, 8);
        Region = region;
        Invalidate();
    }

    private static void TranslatePinShapes(List<Shape> shapes, Rectangle from, Rectangle to)
    {
        var dx = to.X - from.X;
        var dy = to.Y - from.Y;
        foreach (var shape in shapes)
        {
            // Step scaling uses its destination box as the new diameter. A pin move only shifts its center.
            if (shape is StepShape step) step.Center.Offset(dx, dy);
            else AnnotationGeometry.Transform(shape, shape, from, to);
        }
    }

    private void MoveEditingPin(int dx, int dy)
    {
        var next = _pinDragStart;
        next.X = Math.Clamp(next.X + dx, 0, _virtual.Width - next.Width);
        next.Y = Math.Clamp(next.Y + dy, 0, _virtual.Height - next.Height);
        if (next == _pinFrame) return;
        var delta = next.Location - (Size)_pinFrame.Location;
        TranslatePinShapes(_shapes, _pinFrame, next);
        _pinFrame = next;
        _selection.Offset(delta);
        _bar.TextMarker.MoveCrop(delta);
        if (TranslationVisible) _translationCrop.Offset(delta);
        // The pixels and the selection moved together. The cached ink is still valid.
        _annotationCrop.Offset(delta);
        _annotationBounds.Offset(delta);
        _bar.ManualLocation = _pinToolbarStart + new Size(next.X - _pinDragStart.X, next.Y - _pinDragStart.Y);
        if (Owner is PinForm pin) pin.MoveDuringEdit(delta);
        LayoutCaptureToolbar();
        Invalidate();
    }

    private Size PinDisplaySize(Size size) => new(
        Math.Clamp((int)Math.Round(size.Width * (double)_pinFrame.Width / _pinSource!.Width), 1, _pinFrame.Width),
        Math.Clamp((int)Math.Round(size.Height * (double)_pinFrame.Height / _pinSource.Height), 1, _pinFrame.Height));

    private Rectangle SourceCrop(Rectangle crop)
    {
        var image = _pinSource!;
        int X(int x) => (int)Math.Round((x - _pinFrame.Left) * (double)image.Width / _pinFrame.Width);
        int Y(int y) => (int)Math.Round((y - _pinFrame.Top) * (double)image.Height / _pinFrame.Height);
        var left = Math.Clamp(X(crop.Left), 0, image.Width - 1);
        var top = Math.Clamp(Y(crop.Top), 0, image.Height - 1);
        return Rectangle.FromLTRB(left, top, Math.Clamp(X(crop.Right), left + 1, image.Width),
            Math.Clamp(Y(crop.Bottom), top + 1, image.Height));
    }

    private Bitmap RenderPinComposite(Rectangle crop)
    {
        var source = SourceCrop(crop);
        var result = _pinSource!.Clone(source, PixelFormat.Format32bppArgb);
        try
        {
            if (_shapes.Count == 0 && _translation?.Layer == null) return result;
            using var graphics = Graphics.FromImage(result);
            var output = new Rectangle(Point.Empty, source.Size);
            if (_translation?.Layer is { } translation && _translationCrop == crop)
                ZoomImageViewport.DrawVisible(graphics, translation, output, output);
            if (_shapes.Count == 0) return result;
            // The eraser clears only the transparent annotation layer. Keep mosaic sampling in preview space.
            using var layer = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppPArgb);
            using (var ink = Graphics.FromImage(layer))
            {
                ink.SmoothingMode = SmoothingMode.AntiAlias;
                ink.ScaleTransform(source.Width / (float)crop.Width, source.Height / (float)crop.Height);
                ink.TranslateTransform(-crop.X, -crop.Y);
                AnnotationRenderer.RenderShapes(ink, _screenshot, _shapes, null, _pinFrame.Location);
            }
            graphics.DrawImageUnscaled(layer, Point.Empty);
            return result;
        }
        catch { result.Dispose(); throw; }
    }
}
