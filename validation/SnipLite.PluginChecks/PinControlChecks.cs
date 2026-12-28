using SnipLite;
using SnipLite.Plugins;
using SnipLite.Localization;

namespace SnipLiteChecks;

internal static partial class Program
{
    private static void PinControlChecks()
    {
        LanguageService.Configure("zh-CN");
        var settings = new AppSettings { HistoryImageLimit = 1, PinAutoOcr = false, FlashNewPin = false, ExitCaptureOnDeactivate = true };
        static void Shot(Form form, string name)
        {
            using var bmp = new Bitmap(form.ClientSize.Width, form.ClientSize.Height);
            RenderDialog(form, bmp);
            bmp.Save(Path.Combine(AppContext.BaseDirectory, name + ".png"));
        }
        foreach (var dark in new[] { true, false })
        {
            using var theme = AppTheme.Override(dark);
            using var dialog = new CaptureRegionForm(settings, new Size(1280, 640), new Size(1920, 1080));
            dialog.Show();
            Application.DoEvents();
            var inputs = Descendants(dialog).OfType<NumericUpDown>().ToArray();
            var choice = Descendants(dialog).OfType<FluentButton>().Single(b => b.DropDown);
            Check(inputs.Length == 2 && choice.Text == "像素尺寸", "free pixel inputs");
            choice.PerformClick();
            Application.DoEvents();
            var list = (ListBox)Control.FromHandle(GetFocus())!;
            Check(list.Items.Count == AspectRatios.Presets.Length + 2, "common ratios available");
            list.SelectedIndex = 2 + Array.IndexOf(AspectRatios.Presets, new Size(16, 9));
            CloseChooser(list, Keys.Enter);
            Check(dialog.RegionSize == new Size(1280, 720), "16:9 applies to existing selection");
            Shot(dialog, "region-" + (dark ? "dark" : "light"));
            inputs[1].Value = 900;
            Check(dialog.RegionSize == new Size(1600, 900), "height adjusts width");
            inputs[0].Value = 800;
            Check(dialog.RegionSize == new Size(800, 450), "width adjusts height");
            Check(AspectRatios.Constrain(new Size(1600, 800), new Size(1, 1), new Size(1920, 1080), false) == new Size(1080, 1080), "square respects bounds");
            dialog.Close();
        }

        CheckSelectionRatios();
        var copied = 0;
        var newPins = 0;
        var host = new PluginHostServices(settings, (image, createPin) =>
        {
            if (createPin) { newPins++; return; }
            Check(image.Image.Size == new Size(480, 300), "copy uses host without creating a new pin");
            copied++;
        });
        var area = Screen.PrimaryScreen!.WorkingArea;
        var center = new Point(area.Left + area.Width / 2, area.Top + area.Height / 2);
        const string original = "\t\"D:\\中文 目录\\image.png\"\r\n  第二行  ";
        using (var initial = new PinForm(new Bitmap(480, 300), center, settings: settings, previewHost: host, sourceText: original))
        {
            initial.Show();
            initial.Close();
        }
        using (var session = SessionHistory.Save(PinForm.Snapshot(new CaptureHistory(), 42)))
            PinForm.RestoreHistory(session.Read(), settings.PinHistoryLimit);
        Check(PinForm.RestoreLast(settings, host), "text pin survives worker restart");
        using var pin = Application.OpenForms.OfType<PinForm>().Single();
        var ocr = typeof(PinForm).GetField("_ocrDocument", CaptureMembers)!;
        var recognized = new OcrDocument([new RecognizedWord("识别结果", new RectangleF(0, 0, 120, 24), 0)]);
        var menu = pin.ContextMenuStrip!.Items.Cast<ToolStripItem>().ToList();
        var copyAll = menu.Single(item => item.Text == UiText.T("复制全部文字"));
        Check(menu[menu.IndexOf(copyAll) - 1].Text == UiText.T("复制图像"), "copy all text follows copy image");
        string? written = null;
        pin.WriteClipboardText = value => written = value;
        var notifications = Toast.Preferences;
        try
        {
            Toast.Configure(new AppSettings { ShowToast = false });
            copyAll.PerformClick();
            Check(written == original && ocr.GetValue(pin) == null, "copy the restored original without OCR");
            written = null;
            ocr.SetValue(pin, recognized);
            WithModifiers(Keys.Shift, () => typeof(PinForm).GetMethod("HandleGesture", CaptureMembers)!
                .Invoke(pin, [PointerGesture.RightClick]));
            Check(written == original, "the copy gesture prefers the original over cached OCR");
        }
        finally { Toast.Configure(notifications); }
        using (var g = Graphics.FromImage(pin.Image)) g.Clear(Color.SteelBlue);
        pin.Show();
        Application.DoEvents();
        var start = pin.Bounds;
        static void MouseAt(Control c, string action, Point point)
        {
            typeof(Control).GetMethod(action, CaptureMembers)!.Invoke(c,
                [new MouseEventArgs(MouseButtons.Left, 1, point.X, point.Y, 0)]);
        }
        void Resize(Point pointer, Size movement, Cursor expected, Rectangle bounds)
        {
            MouseAt(pin, "OnMouseMove", pointer);
            Check(pin.Cursor == expected, $"edge cursor at {pointer}");
            MouseAt(pin, "OnMouseDown", pointer);
            typeof(PinForm).GetMethod("ResizePin", CaptureMembers)!.Invoke(pin,
                [pin.PointToScreen(pointer) + movement]);
            MouseAt(pin, "OnMouseUp", pointer);
            Check(pin.Bounds == bounds, $"anchored edge resize {bounds} vs {pin.Bounds}");
        }
        foreach (var x in new[] { -1, 0, 1 })
        foreach (var y in new[] { -1, 0, 1 })
        {
            if (x == 0 && y == 0) continue;
            Point Edge() => new(2 + (pin.Width - 5) * (x + 1) / 2, 2 + (pin.Height - 5) * (y + 1) / 2);
            var cursor = x == 0 ? Cursors.SizeNS : y == 0 ? Cursors.SizeWE :
                x == y ? Cursors.SizeNWSE : Cursors.SizeNESW;
            Resize(Edge(), new Size(x * 48, y * 30), cursor,
                new Rectangle(start.X - 24 * (1 - x), start.Y - 15 * (1 - y), 528, 330));
            Resize(Edge(), new Size(-x * 48, -y * 30), cursor, start);
        }
        var grip = new Point(pin.Width - 5, pin.Height - 5);
        MouseAt(pin, "OnMouseMove", grip);
        Check(pin.Cursor == Cursors.SizeNWSE, "corner advertises diagonal resize");
        Shot(pin, "pin-controls");
        using (var view = new Bitmap(pin.Width, pin.Height))
        {
            pin.DrawToBitmap(view, pin.ClientRectangle);
            Check(Enumerable.Range(2, 16).All(x => Enumerable.Range(2, 16).All(y =>
                view.GetPixel(pin.Width - x, pin.Height - y).ToArgb() == Color.SteelBlue.ToArgb())),
                "no grip drawn over the lower right corner");
        }
        MouseAt(pin, "OnMouseDown", grip);
        typeof(PinForm).GetMethod("ResizePin", CaptureMembers)!.Invoke(pin,
            [pin.PointToScreen(grip) + new Size(96, 60)]);
        MouseAt(pin, "OnMouseUp", grip);
        Check(pin.Size == new Size(576, 360) && pin.Location == start.Location, $"grip scales at fixed origin: {start} -> {pin.Bounds}");
        var before = pin.HistoryPng;
        var old = pin.Image;
        old.SetPixel(30, 40, Color.FromArgb(83, 100, 120, 140));
        void Edit()
        {
            var inset = pin.LogicalToDeviceUnits(18);
            var pencil = new Point(inset, inset);
            MouseAt(pin, "OnMouseDown", pencil);
            MouseAt(pin, "OnMouseUp", pencil);
            Application.DoEvents();
        }
        using var outside = new Form { StartPosition = FormStartPosition.Manual, TopMost = true,
            FormBorderStyle = FormBorderStyle.None, Bounds = new Rectangle(area.X + 12, area.Y + 12, 90, 60) };
        outside.Show();
        Application.DoEvents();
        Edit();
        CaptureForm Editor() => Application.OpenForms.OfType<CaptureForm>().Single();
        var editor = Editor();
        var type = typeof(CaptureForm);
        T Field<T>(string field) => (T)type.GetField(field, CaptureMembers)!.GetValue(editor)!;
        void Key(Keys key) => type.GetMethod("ProcessCmdKey", CaptureMembers)!.Invoke(editor, [new Message(), key]);
        var screen = SystemInformation.VirtualScreen;
        var frame = pin.Bounds;
        frame.Offset(-screen.X, -screen.Y);
        Check(!Application.OpenForms.OfType<PluginImagePreview>().Any() && editor.Owner == pin
            && Field<Rectangle>("_selection") == frame && !Field<AnnotationBar>("_bar").MainBounds.IsEmpty,
            "pin opens a preselected F1 overlay at its current display location");
        Check(editor.ContextMenuStrip!.Items[0].Text == UiText.T("更新原贴图（Ctrl+T）"), "menu identifies original pin");
        var bar = Field<AnnotationBar>("_bar");
        var probe = outside.PointToScreen(new Point(15, 15));
        Check(editor.Region != null && !editor.Region.IsVisible(editor.PointToClient(probe)) &&
            WindowFromPoint(probe) == outside.Handle, "the desktop outside the pin remains reachable");
        outside.Activate();
        Application.DoEvents();
        Check(!editor.IsDisposed && editor.Visible, "using another window leaves pin edits open");
        editor.Activate();
        Application.DoEvents();
        outside.Hide();
        Check(!bar.DragHandle.IsEmpty && bar.ItemBounds("copy").Right <= bar.ItemBounds("finish").Left
            && bar.ItemBounds("finish").Right == bar.Items.Max(item => item.Rect.Right),
            "pin toolbar always offers a handle and a final check after copy");
        Check(Field<Bitmap>("_screenshot").Size == frame.Size, "editing a pin does not capture the desktop");
        using (var selection = new Bitmap(frame.Width + 48, frame.Height + 48))
        {
            using var graphics = Graphics.FromImage(selection);
            graphics.Clear(Color.White);
            var offset = new Point(24 - frame.Left, 24 - frame.Top);
            graphics.TranslateTransform(offset.X, offset.Y);
            type.GetMethod("DrawSelection", CaptureMembers)!.Invoke(editor, [graphics, true]);
            foreach (var anchor in AnnotationGeometry.Anchors(frame))
            {
                var square = (Rectangle)type.GetMethod("SelectionHandleBounds", CaptureMembers)!.Invoke(editor, [anchor])!;
                square.Offset(offset);
                var inside = Rectangle.Inflate(square, -1, -1);
                var clean = square.Width == square.Height;
                for (var y = square.Top - 3; y < square.Bottom + 3; y++)
                for (var x = square.Left - 3; x < square.Right + 3; x++)
                {
                    var pixel = selection.GetPixel(x, y).ToArgb();
                    if (square.Contains(x, y))
                        clean &= pixel == (inside.Contains(x, y) ? settings.CaptureAnchorColor : settings.Accent.ToArgb());
                    else clean &= pixel == Color.White.ToArgb() || pixel == settings.Accent.ToArgb();
                }
                Check(clean, $"pin handle at {anchor} has an even square border without a dark halo");
            }
            selection.Save(Path.Combine(AppContext.BaseDirectory, "pin-selection.png"));
        }
        foreach (var scale in new[] { 1f, 1.25f, 1.5f, 2f })
        {
            var compact = new AnnotationBar { EditingPin = true, AllowDrag = true, Scale = scale,
                ButtonOrder = ["copy", "pin", "save"] };
            compact.Layout(new Rectangle(40, 100, 200, 200), new Size((int)(427 * scale), (int)(760 * scale)));
            var copy = compact.ItemBounds("copy");
            var check = compact.ItemBounds("finish");
            Check(copy.Y == check.Y && check.Left > copy.Right && compact.Items.Last().Id == "finish",
                "copy and done stay together when toolbar wraps");
        }
        using (var strip = new Bitmap(bar.MainBounds.Width, bar.MainBounds.Height))
        {
            using var graphics = Graphics.FromImage(strip);
            graphics.TranslateTransform(-bar.MainBounds.Left, -bar.MainBounds.Top);
            bar.Render(graphics);
            strip.Save(Path.Combine(AppContext.BaseDirectory, "pin-toolbar.png"));
        }
        var beforePoint = pin.Image.GetPixel(100, 75);
        var mosaic = new MosaicShape { Rectangular = true, Rect = new Rectangle(frame.X, frame.Y, 10, 10), Block = 23 };
        Field<List<Shape>>("_shapes").Add(mosaic);
        using (var composite = (Bitmap)type.GetMethod("RenderComposite", CaptureMembers)!.Invoke(editor, [frame])!)
            Check(composite.GetPixel(2, 2).ToArgb() == Color.SteelBlue.ToArgb(),
                "edge mosaic samples only source pixels within the pin");
        Field<List<Shape>>("_shapes").Clear();
        Key(Keys.N);
        var at = frame.Location + new Size(120, 90);
        MouseAt(editor, "OnMouseDown", at);
        MouseAt(editor, "OnMouseUp", at);
        Check(Field<List<Shape>>("_shapes").Count == 1, "annotation added");
        Edit();
        Check(Editor() == editor && Field<List<Shape>>("_shapes").Count == 1, "reactivation keeps edits");
        Key(Keys.N);
        editor.Update();
        Check(bar.Tool == ToolKind.None, "toggle the active tool off to move");
        void Drag(Point point, Size delta)
        {
            MouseAt(editor, "OnMouseDown", point);
            MouseAt(editor, "OnMouseMove", point + delta);
            MouseAt(editor, "OnMouseUp", point + delta);
            Application.DoEvents();
        }
        var stepWidth = Field<List<Shape>>("_shapes").Single().Width;
        var move = new Size(35, 22);
        var originalBar = bar.MainBounds;
        Drag(frame.Location + new Size(220, 140), move);
        frame.Offset(move.Width, move.Height);
        Check(pin.Location == frame.Location + (Size)screen.Location && frame == Field<Rectangle>("_selection")
            && bar.MainBounds.Location == originalBar.Location + move, "drag moves pin, selection and toolbar together");
        Check(Field<List<Shape>>("_shapes") is [StepShape step] && step.Center == at + move && step.Width == stepWidth,
            "ink travels with the pin without scaling");
        Key(Keys.Control | Keys.Z);
        Check(Field<List<Shape>>("_shapes").Count == 0 && Field<Rectangle>("_selection") == frame,
            "undo after move changes the drawing without moving the pin");
        Key(Keys.Control | Keys.Y);
        Check(Field<List<Shape>>("_shapes") is [StepShape redo] && redo.Center == at + move, "redo at new position");
        var barOnly = new Size(21, 12);
        var toolbarAt = bar.MainBounds.Location;
        Drag(bar.DragHandle.Location + new Size(8, 8), barOnly);
        Check(bar.MainBounds.Location == toolbarAt + barOnly && Field<Rectangle>("_selection") == frame
            && pin.Location == frame.Location + (Size)screen.Location, "toolbar can be positioned independently");
        var follow = new Size(-28, -15);
        var vacated = new Point(frame.Right - 7, frame.Top + frame.Height / 2);
        Drag(at + move, follow);
        frame.Offset(follow.Width, follow.Height);
        Check(bar.MainBounds.Location == toolbarAt + barOnly + follow && Field<Rectangle>("_selection") == frame
            && pin.Location == frame.Location + (Size)screen.Location,
            "dragging over existing ink moves the pin and preserves the user-positioned toolbar offset");
        Check(!editor.Region!.IsVisible(vacated) && WindowFromPoint(editor.PointToScreen(vacated)) != editor.Handle,
            "the old pin position does not intercept clicks after moving");
        Key(Keys.Control | Keys.C);
        Check(copied == 1 && pin.Image == old && editor.Visible, "copy does not apply or close");
        var savedAs = false;
        editor.SaveImageAs = (_, _, _, _) => savedAs = true;
        Key(Keys.Control | Keys.S);
        Check(savedAs && editor.Visible && pin.Image == old, "close after saving a screenshot leaves pin editing open");
        editor.ContextMenuStrip!.Items[1].PerformClick();
        Check(newPins == 1 && editor.Visible && pin.Image == old, "pin as new retains original and current edits");
        var finish = bar.ItemBounds("finish").Location + new Size(8, 8);
        Check(WindowFromPoint(editor.PointToScreen(finish)) == editor.Handle, "the check is clickable after dragging");
        MouseAt(editor, "OnMouseDown", finish);
        Application.DoEvents();
        Check(pin.Location == frame.Location + (Size)screen.Location && pin.Region == null,
            "finish leaves the original pin at the dragged location");
        Check(editor.IsDisposed && pin.Visible && pin.Image != old && pin.Image.Size == new Size(480, 300)
            && pin.Size == new Size(576, 360), "apply back at source resolution and keep display scale");
        Check(pin.Image.GetPixel(100, 75) != beforePoint && pin.Image.GetPixel(10, 10).ToArgb() == Color.SteelBlue.ToArgb(),
            "annotations map back to source coordinates without pin controls");
        Check(pin.Image.GetPixel(30, 40).A == 83, "untouched pixels keep their source alpha");
        Check(before != null && !before.SequenceEqual(pin.HistoryPng!), "edit persists in pin history");
        Check(ocr.GetValue(pin) == null && PinForm.Snapshot(new CaptureHistory(), null).Pins.Single().SourceText == null,
            "editing discards previous OCR and original text from history");
        try
        {
            Toast.Configure(new AppSettings { ShowToast = false });
            ocr.SetValue(pin, recognized);
            copyAll.PerformClick();
            Check(written == recognized.Text, "copy after editing uses the current image's OCR");
            ocr.SetValue(pin, new OcrDocument([]));
            written = null;
            copyAll.PerformClick();
            Check(written == null, "empty OCR leaves clipboard unchanged");
        }
        finally { Toast.Configure(notifications); }
        var edited = pin.Image;
        Edit();
        editor = Editor();
        Key(Keys.Escape);
        Check(editor.IsDisposed && pin.Image == edited, "Escape keeps last saved edit");
        Edit();
        editor = Editor();
        MouseAt(editor, "OnMouseDown", new Point(frame.Right - 1, frame.Bottom - 1));
        MouseAt(editor, "OnMouseUp", new Point(frame.Right - 1 + 50, frame.Bottom - 1 + 50));
        Check(Field<Rectangle>("_selection") == frame, "selection cannot escape the pin");
        MouseAt(editor, "OnMouseDown", frame.Location + new Size(1, 1));
        MouseAt(editor, "OnMouseUp", frame.Location + new Size(289, 169));
        Check(Field<Rectangle>("_selection").Size == new Size(288, 192), "dragging F1 handles crops the pin");
        Key(Keys.Enter);
        Application.DoEvents();
        Check(pin.Image.Size == new Size(240, 160) && pin.Size == new Size(288, 192)
            && editor.IsDisposed && PinForm.OpenCount == 1 && pin.Location == frame.Location + (Size)screen.Location + new Size(288, 168),
            "crop stays where the selection was completed");
        pin.Close();
        Check(PinForm.RestoreLast(settings, host), "edited pin restored from history");
        Application.DoEvents();
        var restored = Application.OpenForms.OfType<PinForm>().Single();
        Check(restored.Image.Size == new Size(240, 160), "cropped history restored");
        var item = restored.ContextMenuStrip!.Items.Cast<ToolStripItem>().Single(i => i.Text == UiText.T("标注贴图"));
        item.PerformClick();
        Application.DoEvents();
        var restoredViewer = Editor();
        Check(restoredViewer.Visible, "restored pin opens F1 from menu");
        restored.Close();
        Check(restoredViewer.IsDisposed, "closing pin releases the editor");

        using var longPin = new PinForm(new Bitmap(320, 6000), center, settings: settings, previewHost: host);
        longPin.Image.SetPixel(150, 5990, Color.Orange);
        longPin.Show();
        typeof(PinForm).GetMethod("Reset", CaptureMembers)!.Invoke(longPin, null);
        typeof(PinForm).GetMethod("EditPin", CaptureMembers)!.Invoke(longPin, null);
        Application.DoEvents();
        editor = Editor();
        var fitted = Field<Rectangle>("_selection");
        Check(fitted.Width < longPin.Width && fitted.Height <= area.Height, "panned long pin fits entirely in the editor");
        Check(TrayContext.TryPinActiveCapture(editor), "F3 confirms the active pin editor");
        Check(longPin.Image.Size == new Size(320, 6000) && longPin.Image.GetPixel(150, 5990).ToArgb() == Color.Orange.ToArgb(),
            "a fitted preview retains off-screen source pixels");
        longPin.Close();
    }

    private static void CheckSelectionRatios()
    {
        var settings = new AppSettings { DetectWindows = false, DetectElements = false, CopyAfterCapture = false,
            ExitCaptureOnDeactivate = false, ConfirmEscape = false };
        Check(!settings.KeepSelectionAspectRatio, "free resize by default");
        var ratio = new Size(16, 9);
        var limits = new Rectangle(0, 0, 1200, 900);
        var start = new Rectangle(300, 200, 480, 270);
        for (int handle = 0; handle < 8; handle++)
        foreach (var delta in new[] { new Point(45, 10), new Point(-38, -54), new Point(3000, 2500), new Point(-3000, -2500) })
        {
            var locked = AspectRatios.Resize(limits, start, handle, delta.X, delta.Y, ratio, false);
            var shift = AspectRatios.Resize(limits, start, handle, delta.X, delta.Y, Size.Empty, true);
            Check(limits.Contains(locked) && locked.Width >= 1 && locked.Height >= 1 && Math.Abs(locked.Width * 9 - locked.Height * 16) <= 12,
                $"ratio within screen on handle {handle} at {delta}: {locked}");
            Check(shift == locked, "Shift preserves drag start ratio");
        }
        using var capture = new CaptureForm(SystemInformation.VirtualScreen, CaptureMode.Snip, settings,
            new Rectangle(SystemInformation.VirtualScreen.Location + new Size(start.Location), start.Size));
        capture.Show();
        Application.DoEvents();
        var type = typeof(CaptureForm);
        void Call(string name, params object[] args) => type.GetMethod(name, CaptureMembers)!.Invoke(capture, args);
        void Lock(bool enabled)
        {
            using var timer = new System.Windows.Forms.Timer { Interval = 100 };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                var dialog = Application.OpenForms.OfType<CaptureRegionForm>().Single();
                try
                {
                    Check(dialog.SelectedRatio == capture.SelectionRatio, "size dialog restores active ratio");
                    typeof(CaptureRegionForm).GetMethod("ChooseRatio", CaptureMembers)!.Invoke(dialog,
                        [enabled ? 2 + Array.IndexOf(AspectRatios.Presets, ratio) : 0]);
                    ((Button)dialog.AcceptButton!).PerformClick();
                }
                finally { if (dialog.DialogResult == DialogResult.None) dialog.Close(); }
            };
            timer.Start();
            Call("EditSelectionSize");
        }
        Lock(true);
        Check(capture.SelectionRatio == ratio, "confirm locks ratio even when size is unchanged");
        Call("Undo");
        Check(capture.SelectionRatio.IsEmpty, "undo restores unlocked selection");
        Call("Redo");
        Check(capture.SelectionRatio == ratio, "redo restores exact ratio");
        Rectangle Drag()
        {
            type.GetField("_dragStartSelection", CaptureMembers)!.SetValue(capture, start);
            type.GetField("_dragStartCursor", CaptureMembers)!.SetValue(capture, Point.Empty);
            type.GetField("_cursor", CaptureMembers)!.SetValue(capture, new Point(80, 0));
            Call("ResizeSelection", 4);
            return (Rectangle)type.GetField("_selection", CaptureMembers)!.GetValue(capture)!;
        }
        Check(Drag().Size == new Size(560, 315), "locked edge resizes proportionally");
        Lock(false);
        Check(Drag().Size == new Size(560, 270), "pixel mode unlocks selection");
        settings.KeepSelectionAspectRatio = true;
        Check(Drag().Size == new Size(560, 315), "preferences can lock ordinary selections");
        capture.Close();
        using var form = new PreferencesForm(settings);
        form.Show();
        form.SelectTab(2);
        Descendants(form).OfType<FluentButton>().Single(b => b.Text == "行为").PerformClick();
        Application.DoEvents();
        Check(Descendants(form).Any(c => c.Text == "拖动选区时保持宽高比" || c.AccessibleName == "拖动选区时保持宽高比"), "capture behavior toggle visible");
    }
}
