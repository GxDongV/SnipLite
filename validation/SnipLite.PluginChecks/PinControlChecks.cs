using SnipLite;
using SnipLite.Plugins;
using SnipLite.Localization;

namespace SnipLiteChecks;

internal static partial class Program
{
    private static void PinControlChecks()
    {
        LanguageService.Configure("zh-CN");
        var settings = new AppSettings { HistoryImageLimit = 1, PinAutoOcr = false, FlashNewPin = false };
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
        var screenshot = 0;
        var host = new PluginHostServices(settings, (image, createPin) =>
        {
            if (createPin) { newPins++; return; }
            Check(image.Image.Size == new Size(480, 300), "copy uses host without creating a new pin");
            copied++;
        });
        host.ScreenshotRequested += () => screenshot++;
        var area = Screen.PrimaryScreen!.WorkingArea;
        var center = new Point(area.Left + area.Width / 2, area.Top + area.Height / 2);
        using var pin = new PinForm(new Bitmap(480, 300), center, settings: settings, previewHost: host);
        using (var g = Graphics.FromImage(pin.Image)) g.Clear(Color.SteelBlue);
        pin.Show();
        Application.DoEvents();
        var start = pin.Bounds;
        static void MouseAt(Control c, string action, Point point)
        {
            typeof(Control).GetMethod(action, CaptureMembers)!.Invoke(c,
                [new MouseEventArgs(MouseButtons.Left, 1, point.X, point.Y, 0)]);
        }
        var grip = new Point(pin.Width - 5, pin.Height - 5);
        MouseAt(pin, "OnMouseMove", grip);
        Check(pin.Cursor == Cursors.SizeNWSE, "three-line grip advertises diagonal resize");
        Shot(pin, "pin-controls");
        MouseAt(pin, "OnMouseDown", grip);
        typeof(PinForm).GetMethod("ResizePin", CaptureMembers)!.Invoke(pin,
            [pin.PointToScreen(grip) + new Size(96, 60)]);
        MouseAt(pin, "OnMouseUp", grip);
        Check(pin.Size == new Size(576, 360) && pin.Location == start.Location, $"grip scales at fixed origin: {start} -> {pin.Bounds}");
        var before = pin.HistoryPng;
        var old = pin.Image;
        void Edit()
        {
            MouseAt(pin, "OnMouseDown", new Point(11, 11));
            MouseAt(pin, "OnMouseUp", new Point(11, 11));
            Application.DoEvents();
        }
        Edit();
        var editor = Application.OpenForms.OfType<PluginImagePreview>().Single();
        var tools = editor.Controls.OfType<ToolStrip>().Single();
        var ids = tools.Items.OfType<ToolStripButton>().Select(t => t.Name).ToHashSet();
        using (var input = new SnipLite.Plugin.Abstractions.PluginImage(new Bitmap(150, 150)))
        using (var standard = host.CreatePreview(input))
        {
            var standardTools = standard.Controls.OfType<ToolStrip>().Single();
            Check(ids.SetEquals(standardTools.Items.OfType<ToolStripButton>().Select(t => t.Name))
                && ids.IsSupersetOf(["copy", "save", "crop", "ocr", "translate", "qr", "pin", "step", "undo", "redo"]),
                "pin and standard preview use the same complete toolbar");
        }
        var view = editor.Controls.OfType<ZoomImageViewport>().Single();
        Check(view.ContextMenuStrip?.Items[0].Text == UiText.T("更新原贴图（Ctrl+T）"), "context menu identifies the original pin");
        void Key(PluginImagePreview viewer, Keys key) =>
            typeof(PluginImagePreview).GetMethod("ProcessCmdKey", CaptureMembers)!.Invoke(viewer, [new Message(), key]);
        Key(editor, Keys.F1);
        Check(screenshot == 1, "viewer forwards capture shortcut to host");
        tools.Items["step"]!.PerformClick();
        view.SetZoom(1);
        var at = view.ImageBounds.Location + new Size(120, 90);
        MouseAt(view, "OnMouseDown", at);
        MouseAt(view, "OnMouseUp", at);
        Check(tools.Items["undo"]!.Enabled, "annotation added");
        Edit();
        Check(Application.OpenForms.OfType<PluginImagePreview>().Single() == editor && tools.Items["undo"]!.Enabled,
            "reopening the same pin retains edits in the existing viewer");
        Shot(editor, "pin-viewer");
        Key(editor, Keys.Control | Keys.C);
        Check(copied == 1 && pin.Image == old && editor.Visible, "copy does not apply or close");
        view.ContextMenuStrip!.Items[1].PerformClick();
        Check(newPins == 1 && editor.Visible && pin.Image == old, "pin as new retains original and current edits");
        Key(editor, Keys.Control | Keys.T);
        Application.DoEvents();
        Check(editor.IsDisposed && pin.Visible && pin.Image != old && pin.Image.Size == new Size(480, 300)
            && pin.Size == new Size(576, 360), "apply back at source resolution and keep display scale");
        Check(before != null && !before.SequenceEqual(pin.HistoryPng!), "edit persists in pin history");
        var edited = pin.Image;
        Edit();
        Application.OpenForms.OfType<PluginImagePreview>().Single().Close();
        Check(pin.Image == edited, "cancel keeps last saved edit");
        Edit();
        var cropViewer = Application.OpenForms.OfType<PluginImagePreview>().Single();
        var cropTools = cropViewer.Controls.OfType<ToolStrip>().Single();
        cropTools.Items["crop"]!.PerformClick();
        cropViewer.Controls.OfType<CropToolbar>().Single().Selection!.SetSize(new Size(240, 160));
        cropTools.Items["pin"]!.PerformClick();
        Application.DoEvents();
        Check(pin.Image.Size == new Size(240, 160) && pin.Size == new Size(288, 192)
            && cropViewer.IsDisposed && PinForm.OpenCount == 1, "crop updates source and scaled window in place");
        pin.Close();
        Check(PinForm.RestoreLast(settings, host), "edited pin restored from history");
        Application.DoEvents();
        var restored = Application.OpenForms.OfType<PinForm>().Single();
        Check(restored.Image.Size == new Size(240, 160), "cropped history restored");
        var item = restored.ContextMenuStrip!.Items.Cast<ToolStripItem>().Single(i => i.Text == UiText.T("标注贴图"));
        item.PerformClick();
        Application.DoEvents();
        var restoredViewer = Application.OpenForms.OfType<PluginImagePreview>().Single();
        Check(restoredViewer.Visible, "restored pin can open the same viewer from menu");
        restored.Close();
        Check(restoredViewer.IsDisposed, "closing pin releases the viewer");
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
