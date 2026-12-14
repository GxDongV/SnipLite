using SnipLite;
using SnipLite.Localization;
using SnipLite.Plugin.Abstractions;
using SnipLite.Plugins;

namespace SnipLiteChecks;

internal static partial class Program
{
    private static void StepUi()
    {
        LanguageService.Configure("zh-CN");
        var settings = new AppSettings { DetectWindows = false, DetectElements = false, ShowCrosshair = false };
        var screen = Screen.FromPoint(Cursor.Position).Bounds;
        using (AppTheme.Override(false))
        using (var form = new CaptureForm(screen, CaptureMode.Snip, settings, screen))
        {
            // Render only a plain test surface behind the toolbar, never save the desktop.
            var source = (Bitmap)typeof(CaptureForm).GetField("_screenshot", CaptureMembers)!.GetValue(form)!;
            using (var g = Graphics.FromImage(source)) g.Clear(Color.AliceBlue);
            form.Show();
            Application.DoEvents();
            var bar = (AnnotationBar)typeof(CaptureForm).GetField("_bar", CaptureMembers)!.GetValue(form)!;
            ExerciseSteps(form, form, form, bar, new Point(180, 150), "capture");
        }
        foreach (var theme in new[] { "light", "dark", "contrast" })
        {
            using var colors = AppTheme.Override(theme == "dark", highContrast: theme == "contrast");
            using var image = new PluginImage(new Bitmap(800, 540));
            using (var g = Graphics.FromImage(image.Image)) g.Clear(AppTheme.Current.Card);
            using var viewer = new PluginImagePreview(image, settings, (_, _) => { }, new FakeHost())
                { StartPosition = FormStartPosition.Manual, Location = new Point(-20000, -20000) };
            viewer.Show();
            Application.DoEvents();
            var toolbar = viewer.Controls.OfType<PreviewToolbar>().Single();
            var view = viewer.Controls.OfType<ZoomImageViewport>().Single();
            var box = view.ImageBounds;
            ExerciseSteps(viewer, toolbar, view, toolbar.Bar, new Point(box.Left + 70, box.Top + 80), theme);
        }
        foreach (var scale in new[] { 1f, 1.25f, 1.5f, 2f })
        {
            using var theme = AppTheme.Override(false);
            var bar = new AnnotationBar { Scale = scale, Tool = ToolKind.Step, ActiveWidth = 54 };
            bar.Steps.Next = 999;
            bar.Layout(new Rectangle(200, 200, 1400, 300), new Size(1920, 1080));
            var field = bar.ItemBounds("stepstart");
            var digits = StepNumberEditor.Digits(field, scale);
            using var font = new Font("Segoe UI", 14 * scale, GraphicsUnit.Pixel);
            Check(digits.Width >= TextRenderer.MeasureText("999", font, Size.Empty, TextFormatFlags.NoPadding).Width
                && field.Height == bar.ItemBounds("stepsize").Height, $"three digits at {scale}");
            using var sample = new Bitmap((int)(550 * scale), (int)(150 * scale));
            using var graphics = Graphics.FromImage(sample);
            graphics.Clear(AppTheme.Current.Window);
            for (int row = 0; row < 3; row++)
            {
                bar.Tool = row == 0 ? ToolKind.Step : ToolKind.Mosaic;
                bar.MosaicRectangle = row == 1;
                bar.Layout(new Rectangle(200, 200, 1400, 300), new Size(1920, 1080));
                var options = bar.OptionsBounds;
                using var frame = new Bitmap(1920, 1080, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
                using var g = Graphics.FromImage(frame);
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                g.Clear(AppTheme.Current.Window);
                bar.Render(g);
                using var strip = frame.Clone(options, frame.PixelFormat);
                graphics.DrawImageUnscaled(strip, 5, (int)((row * 50 + 3) * scale));
            }
            sample.Save(Path.Combine(AppContext.BaseDirectory, $"step-dpi-{scale * 100:0}.png"));
        }
    }

    private static void ExerciseSteps(Form form, Control toolbar, Control canvas, AnnotationBar bar, Point first, string name)
    {
        var shapes = (List<Shape>)form.GetType().GetField("_shapes", CaptureMembers)!.GetValue(form)!;
        var editor = bar.NumberEditor!;
        void Pump() { form.Refresh(); Application.DoEvents(); }
        void Key(Control control, Keys key)
        {
            control.GetType().GetMethod("ProcessCmdKey", CaptureMembers)!.Invoke(control, [new Message(), key]);
            Pump();
        }
        void Mouse(Control control, Point p, string method, int delta = 0)
        {
            control.GetType().GetMethod(method, CaptureMembers)!.Invoke(control,
                [new HandledMouseEventArgs(delta == 0 ? MouseButtons.Left : MouseButtons.None, 1, p.X, p.Y, delta)]);
        }
        void Click(Control control, Point p)
        {
            Mouse(control, p, "OnMouseDown");
            Mouse(control, p, "OnMouseUp");
            control.Capture = false;
            Pump();
        }
        Point Field()
        {
            var r = bar.ItemBounds("stepstart");
            return new Point(r.Left + r.Width / 2, r.Top + r.Height / 2);
        }
        void Input(string text)
        {
            Click(toolbar, Field());
            Check(editor.Focused && editor.Editing && editor.SelectionLength > 0, $"{name} inline focus");
            editor.SelectedText = text;
            Pump();
        }
        void Snapshot(string state)
        {
            using var frame = new Bitmap(form.Width, form.Height);
            form.DrawToBitmap(frame, new Rectangle(Point.Empty, frame.Size));
            var region = form == toolbar ? Rectangle.Inflate(bar.Bounds, 0, 2)
                : new Rectangle(0, 0, frame.Width,
                    Math.Min(frame.Height, canvas.Top + first.Y + 140));
            using var crop = frame.Clone(Rectangle.Intersect(new Rectangle(Point.Empty, frame.Size), region), frame.PixelFormat);
            crop.Save(Path.Combine(AppContext.BaseDirectory, $"step-{name}-{state}.png"));
        }
        Key(form, Keys.N);
        bar.ActiveWidth = 54;
        bar.Color = Color.FromArgb(20, 119, 209);
        Pump();
        Check(bar.Tool == ToolKind.Step && AnnotationBar.Hint("stepstart", false) == "序号（滚动调整）", "N and tip");
        Input("14");
        Snapshot("editing");
        Mouse(editor, new Point(3, 3), "OnMouseWheel", 120);
        Check(editor.Text == "15" && bar.Steps.Next == 1, "wheel over native input adjusts pending edit");
        Mouse(editor, new Point(3, 3), "OnMouseWheel", -120);
        Key(editor, Keys.Up);
        Check(editor.Text == "15", "arrow up");
        Key(editor, Keys.Down);
        Key(editor, Keys.Enter);
        Check(!editor.Editing && editor.Value == 14 && form.Visible, "Enter applies");
        var second = first + new Size(120, 0);
        Click(canvas, first);
        Check(shapes is [StepShape { Number: 14 }] && editor.Value == 15, $"{name} advance to 15");
        Snapshot("next");
        Input("1");
        Key(editor, Keys.Escape);
        Check(editor.Value == 15 && bar.Tool == ToolKind.Step, "Escape cancels edit only");
        Mouse(toolbar, Field(), "OnMouseWheel", 120);
        Check(editor.Value == 16, "wheel up");
        Mouse(toolbar, Field(), "OnMouseWheel", -120);
        Mouse(toolbar, bar.ItemBounds("stepsize").Location, "OnMouseWheel", 120);
        Check(editor.Value == 15, "wheel down and hit isolation");
        Input("3");
        Click(canvas, second);
        Check(shapes is [StepShape { Number: 14 }, StepShape { Number: 3 }] && editor.Value == 4, "blur starts smaller run");
        Key(form, Keys.Control | Keys.Z);
        Check(editor.Value == 3 && shapes.Count == 1, "undo restores manual next");
        Key(form, Keys.Control | Keys.Y);
        Check(editor.Value == 4 && shapes.Count == 2, "redo restores cursor");
        Click(canvas, first);
        Check(editor.Value == 14, "show selected step");
        Mouse(toolbar, Field(), "OnMouseWheel", 120);
        Check(shapes[0] is StepShape { Number: 15 } && bar.Steps.Next == 4, "wheel affects only selection");
        Mouse(toolbar, Field(), "OnMouseWheel", -120);
        Input("27");
        Key(editor, Keys.Enter);
        Check(shapes is [StepShape { Number: 27 }, StepShape { Number: 3 }] && bar.Steps.Next == 4, "isolated edit");
        Key(form, Keys.Control | Keys.Z);
        Check(shapes[0] is StepShape { Number: 14 }, "undo single edit");
        Key(form, Keys.Control | Keys.Y);
        Click(canvas, second);
        Key(form, Keys.Delete);
        Check(shapes.Count == 1 && editor.Value == 3, "delete latest");
        Key(form, Keys.Control | Keys.Z);
        Check(shapes.Count == 2 && editor.Value == 4, "undo delete");
        if (form == toolbar)
        {
            Click(canvas, first);
            Key(form, Keys.Control | Keys.Shift | Keys.C);
            Key(form, Keys.Control | Keys.Shift | Keys.V);
            Check(shapes[^1] is StepShape { Number: 4 } && bar.Steps.Next == 5, "copy uses cursor");
            Key(form, Keys.Control | Keys.Z);
        }
        Input("999");
        Key(editor, Keys.Enter);
        Mouse(toolbar, Field(), "OnMouseWheel", 120);
        Check(editor.Value == 999, "upper bound");
        Input("0");
        Key(editor, Keys.Enter);
        Check(editor.Value == 1, "lower bound");
        var sequence = bar.ItemBounds("stepsequence");
        Click(toolbar, new Point(sequence.Left + 10, sequence.Top + 10));
        var choices = (ListBox)Control.FromHandle(GetFocus())!;
        Check(choices.Items.Count == 5 && choices.Items[4]?.ToString() == "无序号", "fifth sequence option");
        SendLanguageListMessage(choices.Handle, 0x0100, (IntPtr)Keys.End, IntPtr.Zero);
        CloseChooser(choices, Keys.Enter);
        Pump();
        Check(bar.ItemBounds("stepstart").IsEmpty && StepShape.Label(10, StepSequence.None) == "", "no field or label");
        for (int i = 0; i < 6; i++)
        {
            bar.StepStyle = (StepStyle)(i % 3);
            bar.Fill = i < 3;
            Click(canvas, first + new Size(210 + 80 * i, 0));
            Check(shapes.Count == i + 3 && shapes[^1] is StepShape { Numbered: false } && bar.Steps.Next == 1, "unnumbered shape");
        }
        Snapshot("none");
        void Drag(Point start, Point end)
        {
            Mouse(canvas, start, "OnMouseDown");
            Mouse(canvas, end, "OnMouseMove");
            Mouse(canvas, end, "OnMouseUp");
            canvas.Capture = false;
            Pump();
        }
        var original = (StepShape)shapes[^1];
        var oldCenter = original.Center;
        var last = first + new Size(610, 0);
        var moved = last + new Size(0, 90);
        Drag(last, moved);
        Check(shapes.Count == 8 && ((StepShape)shapes[^1]).Center.Y > oldCenter.Y, "move unnumbered");
        var diameter = original.Width;
        var half = (int)Math.Round(diameter / 2);
        var corner = moved + new Size(half, half);
        Drag(corner, corner + new Size(20, 20));
        Check(shapes[^1].Width > diameter && bar.Steps.Next == 1 && bar.ActiveWidth > 54, "scale unnumbered");
        Key(form, Keys.Control | Keys.Z);
        Key(form, Keys.Control | Keys.Z);
        Check(((StepShape)shapes[^1]).Center == oldCenter && bar.Steps.Next == 1, "undo resize and move");
        var copy = shapes[^1].Clone();
        bar.Steps.Add(shapes, copy);
        Check(bar.Steps.Next == 1 && copy is StepShape { Numbered: false }, "unnumbered copy");
        bar.Steps.Remove(shapes, copy);
        bar.StepSequence = StepSequence.Chinese;
        bar.Steps.Restyle(shapes, (StepShape)shapes[^1], bar);
        Check(shapes[^1] is StepShape { Number: 1 } && bar.Steps.Next == 2, "assign on conversion");
        Key(form, Keys.M);
        bar.MosaicRectangle = true;
        Pump();
        Snapshot("mosaic");
        bar.MosaicRectangle = false;
        Pump();
        Snapshot("brush");
    }
}
