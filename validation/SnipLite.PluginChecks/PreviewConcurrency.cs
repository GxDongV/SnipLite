using System.Runtime.InteropServices;
using SnipLite;
using SnipLite.Plugins;

namespace SnipLiteChecks;

internal static partial class Program
{
    private static void CheckPreviewAnnotations(PluginImagePreview form, ToolStrip tools, ZoomImageViewport view,
        TranslationPanel panel, ImageTranslation session, Func<(bool Translated, bool Marked)> exported)
    {
        var options = form.Controls.OfType<PreviewToolbar>().Single();
        var original = session.Layer;
        void Click(string name) => tools.Items[name]!.PerformClick();
        void Output(bool translated, bool marked)
        {
            Click("copy");
            Check(exported() == (translated, marked), $"translation={translated} annotation={marked}");
        }
        Click("step");
        view.SetZoom(1);
        view.AutoScrollPosition = Point.Empty;
        Application.DoEvents();
        Check(options.Bottom == panel.Top && panel.Bottom == view.Top && options.Height > 0 && panel.Visible,
            "annotation and translation rows do not overlap");
        options.Bar.ActiveWidth = 60;
        var at = view.ImageBounds.Location + new Size(500, 155);
        foreach (var method in new[] { "OnMouseDown", "OnMouseUp" })
            typeof(Control).GetMethod(method, CaptureMembers)!.Invoke(view,
                [new MouseEventArgs(MouseButtons.Left, 1, at.X, at.Y, 0)]);
        Check(options.Bar.Steps.Next == 2 && options.Bar.TranslationMode && session.Layer == original,
            "drawing preserves translation and increments only the step");
        Output(true, true);
        Click("undo");
        Output(true, false);
        Click("redo");
        Output(true, true);
        Application.DoEvents();
        using (var snapshot = new Bitmap(form.ClientSize.Width, form.ClientSize.Height))
        {
            using var g = Graphics.FromImage(snapshot);
            var dc = g.GetHdc();
            try { Check(PrintWindow(form.Handle, dc, 3), "viewer with translation and annotation"); }
            finally { g.ReleaseHdc(dc); }
            snapshot.Save(Path.Combine(AppContext.BaseDirectory, "viewer-translation-step.png"));
        }
        panel.Controls.OfType<FluentToolbarButton>().Single(b => b.Tag is "对照").PerformClick();
        Click("pen");
        Check(panel.Comparing && panel.Visible && options.Bar.Tool == ToolKind.Pen, "comparison coexists with pen");
        Output(false, true);
        panel.Controls.OfType<FluentToolbarButton>().Single(b => b.Tag is "原位翻译").PerformClick();
        Click("pen");
        Check(options.Bar.Tool == ToolKind.None && session.Layer == original, "leaving a tool keeps the layer");
        Output(true, true);
    }

    [DllImport("user32.dll")] private static extern void keybd_event(byte key, byte scan, uint flags, nint extra);

    private static void CheckPreviewHotkey(PluginHostServices host, PluginManager manager, PluginImagePreview viewer)
    {
        using var keys = new HotkeyHost();
        var tools = viewer.Controls.OfType<ToolStrip>().Single();
        var step = (ToolStripButton)tools.Items["step"]!;
        step.PerformClick();
        var options = viewer.Controls.OfType<PreviewToolbar>().Single();
        options.Bar.Steps.Next = 14;
        CaptureForm? capture = null;
        void Open()
        {
            if (manager.BlocksScreenshots || capture != null) return;
            var settings = new AppSettings { DetectElements = false, DetectWindows = false, ShowCrosshair = false, ConfirmEscape = false };
            capture = new CaptureForm(SystemInformation.VirtualScreen, CaptureMode.Snip, settings,
                showFrozenCursor: !manager.IsRunning);
            host.ShowScreenshot(capture);
        }
        void CheckCapture()
        {
            var deadline = Environment.TickCount64 + 4000;
            while (capture is null && Environment.TickCount64 < deadline) { Application.DoEvents(); Thread.Sleep(10); }
            Application.DoEvents();
            Check(capture is { Visible: true, Enabled: true } && viewer.Visible, "hotkey opened a separate capture");
            typeof(CaptureForm).GetMethod("ProcessCmdKey", CaptureMembers)!.Invoke(capture, [new Message(), Keys.Escape]);
            Application.DoEvents();
            Check(capture!.IsDisposed && viewer.Visible && viewer.Enabled && !viewer.IsDisposed, "Escape only closes capture");
            Check(step.Checked && options.Bar.Steps.Next == 14, "viewer retains tool and number");
            capture = null;
        }
        host.ScreenshotRequested += Open;
        try
        {
            typeof(PluginImagePreview).GetMethod("ProcessCmdKey", CaptureMembers)!.Invoke(viewer, [new Message(), Keys.F1]);
            CheckCapture();
        }
        finally
        {
            host.ScreenshotRequested -= Open;
            capture?.Dispose();
        }
        var fallback = !keys.TryRegister(Keys.F1, "preview check", Open, out _);
        if (fallback && !keys.TryRegister(Keys.Control | Keys.Shift | Keys.F1, "preview check", Open, out var error)) throw error;
        Console.WriteLine($"Preview modal={viewer.Modal}, hotkey={(fallback ? "Ctrl+Shift+F1" : "F1")}");
        try
        {
            if (fallback)
            {
                keybd_event((byte)Keys.LControlKey, 0, 0, 0);
                keybd_event((byte)Keys.LShiftKey, 0, 0, 0);
            }
            keybd_event((byte)Keys.F1, 0, 0, 0);
            keybd_event((byte)Keys.F1, 0, 2, 0);
        }
        finally
        {
            if (fallback)
            {
                keybd_event((byte)Keys.LShiftKey, 0, 2, 0);
                keybd_event((byte)Keys.LControlKey, 0, 2, 0);
            }
        }
        try { CheckCapture(); }
        finally { capture?.Dispose(); }
    }
}
