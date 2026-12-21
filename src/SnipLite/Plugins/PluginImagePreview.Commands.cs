namespace SnipLite.Plugins;

internal sealed partial class PluginImagePreview
{
    private void LoadStyle(Shape shape)
    {
        Bar.Color = shape.Color;
        Bar.Fill = shape.Fill;
        if (shape is TextShape text)
        {
            Bar.FontFamily = text.FontFamily;
            Bar.FontSize = text.FontSize;
            Bar.Bold = text.Bold;
            Bar.Italic = text.Italic;
            return;
        }
        if (shape is StepShape step) { Bar.LoadStep(step, 1); return; }
        if (shape is not MarkerShape { TextRuns: not null }) Bar.ActiveWidth = shape.Width;
        if (shape is ArrowShape arrow) Bar.ArrowStyle = arrow.Style;
        if (shape is MosaicShape mosaic) { Bar.MosaicBlock = mosaic.Block; Bar.MosaicRectangle = mosaic.Rectangular; }
        if (shape is MarkerShape marker)
        {
            Bar.MarkerOpacity = marker.Opacity;
            Bar.MarkerMode = marker.Mode;
            RefreshTextMarker();
        }
        if (shape is EraserShape eraser) Bar.EraserRectangle = eraser.Rectangular;
    }

    private void SetTool(ToolKind tool)
    {
        EndCrop();
        ClearRecognitionResults();
        _selected = null;
        if (Bar.Tool == ToolKind.Marker) _markerColor = Bar.Color;
        else _penColor = Bar.Color;
        Bar.Tool = tool == Bar.Tool ? ToolKind.None : tool;
        RefreshTextMarker();
        Bar.Color = Bar.Tool == ToolKind.Marker ? _markerColor : _penColor;
        _viewport.Focus();
        RefreshEditor();
    }

    private void EditCommand(string id)
    {
        var tool = id switch
        {
            "rect" => ToolKind.Rectangle, "ellipse" => ToolKind.Ellipse, "arrow" => ToolKind.Arrow, "step" => ToolKind.Step,
            "pen" => ToolKind.Pen, "marker" => ToolKind.Marker, "text" => ToolKind.Text,
            "mosaic" => ToolKind.Mosaic, "eraser" => ToolKind.Eraser, _ => ToolKind.None
        };
        if (tool != ToolKind.None) { SetTool(tool); return; }
        Bar.DockedCommandHeight = _tools.Height;
        var saved = false;
        void Change(Action<Shape> apply)
        {
            if (_selected is not null)
            {
                if (!saved) Record();
                saved = true;
                apply(_selected);
                _overlayKey = null;
            }
            RefreshEditor();
        }
        void Restyle() => Change(shape =>
        {
            if (shape is not TextShape text) return;
            text.Bold = Bar.Bold;
            text.Italic = Bar.Italic;
            text.FontFamily = Bar.FontFamily;
            text.FontSize = Bar.FontSize;
        });
        switch (id)
        {
            case "undo": Restore(_undo, _redo); return;
            case "redo": Restore(_redo, _undo); return;
            case "pin": Publish(true); return;
            case "close":
                if (Bar.MarkingText && Bar.Status.Length == 0) SetTool(ToolKind.None);
                else { ExitRecognition(); RefreshEditor(); }
                return;
            case "translate":
                if (Bar.TranslationMode) { ExitRecognition(); RefreshEditor(); }
                else _ = TranslateImageAsync();
                return;
            case "ocr": case "qr":
                if (Bar.OcrMode && id == "ocr") { ExitRecognition(); RefreshEditor(); }
                else _ = RecognizeAsync(id == "ocr");
                return;
            case "resultcopy": case "ocrtextcopy": CopyRecognition(); return;
            case "fill": Bar.Fill = !Bar.Fill; Change(shape => shape.Fill = Bar.Fill); return;
            case "bold": Bar.Bold = !Bar.Bold; Restyle(); return;
            case "italic": Bar.Italic = !Bar.Italic; Restyle(); return;
            case "fontfamily": AnnotationOptions.ShowFontPicker(_toolbar, Bar, null, Restyle); return;
            case "fontsize": AnnotationOptions.ShowSizePicker(_toolbar, Bar, null, Restyle); return;
            case "stepstart": Bar.NumberEditor?.Begin(); return;
            case "stepstyle": case "stepsequence":
                AnnotationOptions.ShowStepOption(_toolbar, Bar, id, null, () =>
                    Change(shape => { if (shape is StepShape step) Bar.Steps.Restyle(_shapes, step, Bar); }));
                return;
            case "arrowstyle":
                AnnotationOptions.ShowArrowPicker(_toolbar, Bar, null, _input.Image,
                    style => Change(shape => ((ArrowShape)shape).Style = style));
                return;
            case "width": case "stepsize":
                AnnotationOptions.ShowWidthPicker(_toolbar, Bar, id, null,
                    value => Change(shape => shape.Width = value), _viewport);
                return;
            case "moderect": case "modebrush": case "modetext":
                Bar.SetAreaMode(id);
                RefreshTextMarker();
                _selected = null;
                RefreshEditor();
                return;
            case "opacity": Change(shape => ((MarkerShape)shape).Opacity = Bar.MarkerOpacity); return;
            case "strength": Change(shape => ((MosaicShape)shape).Block = Bar.MosaicBlock); return;
            case "colorcur":
                using (var dialog = new ColorDialog { FullOpen = true, Color = Bar.Color, AnyColor = true })
                {
                    if (dialog.ShowDialog(this) != DialogResult.OK) return;
                    Bar.Color = dialog.Color;
                }
                break;
            default:
                if (!id.StartsWith("color", StringComparison.Ordinal) || !int.TryParse(id.AsSpan(5), out var index)
                    || (uint)index >= AnnotationBar.Palette.Length) return;
                Bar.Color = AnnotationBar.Palette[index];
                break;
        }
        Change(shape => shape.Color = Bar.Color);
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Space) _viewport.SpaceHeld = false;
        base.OnKeyUp(e);
    }

    private bool HandleEditKey(Keys key)
    {
        if (_textBox is not null)
        {
            if (key == Keys.Escape) { CloseText(); _viewport.Focus(); return true; }
            if (key == (Keys.Control | Keys.Enter)) { CommitText(); _viewport.Focus(); return true; }
            if (key != (Keys.Control | Keys.S)) return false;
            CommitText();
        }
        if (_draft is not null)
        {
            if (key == Keys.Escape) { CancelGesture(); _viewport.Capture = false; }
            return true;
        }
        if (key == Keys.Escape && (Bar.TranslationMode || Bar.Status.Length > 0)) { ExitRecognition(); RefreshEditor(); return true; }
        if (key == (Keys.Control | Keys.A) && _document is not null)
        {
            _anchor = 0;
            _end = _document.Characters.Count - 1;
            Bar.ResultCopied = false;
            RefreshEditor();
            return true;
        }
        if (key == (Keys.Control | Keys.C) && (Bar.OcrMode || _code is not null)) { CopyRecognition(); return true; }
        if (key == Keys.Escape && _selected is StepShape) { _selected = null; RefreshEditor(); return true; }
        if (key == Keys.Escape && Bar.Tool != ToolKind.None) { SetTool(ToolKind.None); return true; }
        if (key == (Keys.Control | Keys.Z)) { RunAction(() => EditCommand("undo")); return true; }
        if (key is (Keys.Control | Keys.Y) or (Keys.Control | Keys.Shift | Keys.Z)) { RunAction(() => EditCommand("redo")); return true; }
        if (key == Keys.Space) { _viewport.SpaceHeld = true; return true; }
        if (key == Keys.Delete && _selected is not null)
        {
            Record();
            Bar.Steps.Remove(_shapes, _selected);
            _selected = null;
            RefreshEditor();
            return true;
        }
        var id = key switch
        {
            Keys.R => "rect", Keys.E => "ellipse", Keys.A => "arrow", Keys.N => "step", Keys.P => "pen", Keys.H => "marker",
            Keys.T => "text", Keys.M => "mosaic", Keys.X => "eraser", Keys.Control | Keys.T => "pin", _ => null
        };
        if (id is null) return false;
        RunAction(() => EditCommand(id));
        return true;
    }
}
