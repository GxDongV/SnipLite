namespace SnipLite;

/// <summary>One local OCR result for the unannotated crop in this editor.</summary>
internal sealed class TextMarkerSession
{
    private Rectangle _crop;
    private OcrModelKind _model;
    private CancellationTokenSource? _pending;
    private OcrDocument? _document;
    private int _anchor, _end;
    private bool _failed;

    internal string Status => _pending != null ? UiText.T("正在识别文字…")
        : _failed || _document?.Characters.Count == 0 ? UiText.T("无法划词，请改用涂抹或框选") : "";

    internal void Cancel()
    {
        var request = _pending;
        _pending = null;
        request?.Cancel();
        _failed = false;
    }

    internal void MoveCrop(Point delta) => _crop.Offset(delta);

    internal void Clear()
    {
        Cancel();
        _document = null;
    }

    internal async Task EnsureAsync(Rectangle crop, OcrModelKind model, Func<Bitmap> snapshot, Action refresh)
    {
        if (_crop != crop || _model != model) Clear();
        if (_pending != null || _document != null || crop.Width <= 0 || crop.Height <= 0) return;
        _crop = crop;
        _model = model;
        _failed = false;
        using var request = new CancellationTokenSource();
        _pending = request;
        try
        {
            using var image = snapshot();
            var document = await Services.ReadImageTextAsync(image, model, request.Token);
            if (!request.IsCancellationRequested) _document = document.MapTo(image.Size, crop.Size);
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        catch (Exception error)
        {
            if (request.IsCancellationRequested) return;
            _failed = true;
            AppLog.Write("Text marker recognition failed.", error);
        }
        finally
        {
            if (ReferenceEquals(_pending, request))
            {
                _pending = null;
                refresh();
            }
        }
    }

    private int CharacterAt(Point point, float tolerance = 0, bool nearest = false) =>
        _document?.HitTest(new PointF(point.X - _crop.X, point.Y - _crop.Y), nearest, tolerance) ?? -1;

    internal Cursor CursorAt(Point point, float tolerance) => _pending != null ? Cursors.AppStarting
        : CharacterAt(point, tolerance) >= 0 ? Cursors.IBeam : Cursors.Default;

    internal MarkerShape? Begin(Point point, float tolerance, AnnotationBar bar)
    {
        _anchor = _end = CharacterAt(point, tolerance);
        if (_anchor < 0) return null;
        return new MarkerShape { Color = bar.Color, Opacity = bar.MarkerOpacity, TextRuns = Runs() };
    }

    internal RectangleF Extend(MarkerShape draft, Point point)
    {
        var end = CharacterAt(point, nearest: true);
        if (end < 0 || end == _end) return RectangleF.Empty;
        var before = draft.TextBounds;
        _end = end;
        draft.TextRuns = Runs();
        return RectangleF.Union(before, draft.TextBounds);
    }

    private RectangleF[] Runs() => BuildRuns(_document!, _crop, _anchor, _end);

    internal static RectangleF[] BuildRuns(OcrDocument document, Rectangle crop, int anchor, int end)
    {
        var runs = new List<RectangleF>();
        var run = RectangleF.Empty;
        var previous = RectangleF.Empty;
        void Flush()
        {
            if (run.IsEmpty) return;
            var padding = Math.Clamp(run.Height * .06f, .5f, 2f);
            run.Inflate(padding, padding);
            run.Offset(crop.Location);
            var clipped = RectangleF.Intersect(run, crop);
            if (clipped.Width > 0 && clipped.Height > 0) runs.Add(clipped);
            run = RectangleF.Empty;
        }

        for (var i = Math.Min(anchor, end); i <= Math.Max(anchor, end); i++)
        {
            var character = document.Characters[i];
            var box = character.Bounds;
            if (box.Width <= 0 || box.Height <= 0) continue;
            // Keep ordinary word spacing, but never bridge rows or wide column gaps.
            var overlap = Math.Min(previous.Bottom, box.Bottom) - Math.Max(previous.Top, box.Top);
            var gap = Math.Max(box.Left - previous.Right, previous.Left - box.Right);
            var height = Math.Min(previous.Height, box.Height);
            if (character.Prefix.Contains('\n') || overlap < height * .5f || gap > height * .65f) Flush();
            run = run.IsEmpty ? box : RectangleF.Union(run, box);
            previous = box;
        }
        Flush();
        return runs.ToArray();
    }
}
