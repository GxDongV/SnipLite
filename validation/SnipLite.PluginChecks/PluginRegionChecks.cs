using SnipLite;
using SnipLite.Plugins;

namespace SnipLiteChecks;

internal static partial class Program
{
    private static void PluginRegionChecks()
    {
        var settings = new AppSettings
        {
            DetectWindows = true, DetectElements = false, ShowCrosshair = false, AutoMagnifier = false,
            CopyAfterCapture = true, CopyAndExitAfterCapture = true, KeepResponsive = true
        };
        var host = new PluginHostServices(settings, (_, _) => throw new InvalidOperationException("unexpected plugin output"));
        var display = Screen.FromPoint(Cursor.Position).Bounds;
        var desktop = SystemInformation.VirtualScreen;
        var window = new Rectangle(display.Left + 120, display.Top + 120, 360, 260);
        using var target = new Form
        {
            FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual,
            Bounds = window, TopMost = true, ShowInTaskbar = false
        };
        target.Show();
        // DWM may still report the previous foreground window during the first paint.
        var ready = Environment.TickCount64 + 1500;
        do
        {
            Application.DoEvents();
            if (new DesktopTargets().NativeAt(new Point(window.Left + 140, window.Top + 110), false).Window == target.Handle) break;
            Thread.Sleep(20);
        } while (Environment.TickCount64 < ready);
        var point = new Point(window.Left + 140 - desktop.Left, window.Top + 110 - desktop.Top);

        Rectangle? Select(Action<CaptureForm> interact, CancellationToken token = default)
        {
            Exception? failure = null;
            using var timer = new System.Windows.Forms.Timer { Interval = 80 };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                var dialog = Application.OpenForms.Cast<Form>().LastOrDefault(f => f.Modal);
                try
                {
                    var capture = (CaptureForm)dialog!;
                    capture.OutputRequested += _ => throw new InvalidOperationException("unexpected capture output");
                    interact(capture);
                    Check(capture.DialogResult != DialogResult.None || !capture.Visible, "plugin selection completes without annotation");
                }
                catch (Exception ex)
                {
                    failure = ex;
                    dialog?.Close();
                }
            };
            timer.Start();
            var result = host.SelectRegionAsync(token).GetAwaiter().GetResult();
            if (failure != null) throw failure;
            return result;
        }

        static void Mouse(CaptureForm form, string method, Point p, int delta = 0) =>
            typeof(CaptureForm).GetMethod(method, CaptureMembers)!.Invoke(form,
                [new MouseEventArgs(delta == 0 ? MouseButtons.Left : MouseButtons.None, 1, p.X, p.Y, delta)]);
        static Rectangle Hover(CaptureForm form) =>
            (Rectangle)typeof(CaptureForm).GetField("_hoverTarget", CaptureMembers)!.GetValue(form)!;
        static void Key(CaptureForm form, Keys key) =>
            typeof(CaptureForm).GetMethod("ProcessCmdKey", CaptureMembers)!.Invoke(form, [new Message(), key]);

        Check(Select(form =>
        {
            var local = window;
            local.Offset(-desktop.Left, -desktop.Top);
            var full = display;
            full.Offset(-desktop.Left, -desktop.Top);
            Mouse(form, "OnMouseMove", point);
            Check(Hover(form) == local, $"plugin shortcut detects the window beneath the overlay: {Hover(form)} expected {local}, target {target.Bounds}, screen {display}");
            Mouse(form, "OnMouseWheel", point, 60);
            Check(Hover(form) == local, "a partial notch does not jump to fullscreen");
            Mouse(form, "OnMouseWheel", point, 60);
            Check(Hover(form) == full, "window detection alone can expand to the current display");
            Mouse(form, "OnMouseWheel", point, 240);
            Mouse(form, "OnMouseWheel", point, -120);
            Check(Hover(form) == local, "one reverse notch restores the window after overscrolling");
            Mouse(form, "OnMouseDown", point);
            Mouse(form, "OnMouseUp", point);
        }) == window, "smart click returns physical bounds with copy-and-exit enabled");

        settings.DetectElements = true;
        if (PluginHostServices.RegionSelectionError(display) is null)
        {
            Check(Select(form =>
            {
                settings.DisableCaptureWheel = true;
                Mouse(form, "OnMouseMove", point);
                var original = Hover(form);
                Mouse(form, "OnMouseWheel", point, 120);
                Check(Hover(form) == original, "disabled capture wheel leaves the target unchanged");
                settings.DisableCaptureWheel = false;
                Mouse(form, "OnMouseWheel", point, 120 * 8);
                Mouse(form, "OnMouseDown", point);
                Mouse(form, "OnMouseUp", point);
            }) == display, "smart click accepts the full monitor with element detection enabled");
        }
        settings.DetectElements = false;
        settings.DetectWindows = false;
        Check(Select(form =>
        {
            Mouse(form, "OnMouseDown", point);
            Mouse(form, "OnMouseUp", point + new Size(20, 30));
            Check(form.Visible && form.SelectedPluginRegion is null, "small plugin region permits retry");
            Mouse(form, "OnMouseDown", point);
            Mouse(form, "OnMouseUp", point + new Size(140, 100));
        }) == new Rectangle(window.Left + 140, window.Top + 110, 140, 100), "manual drag returns physical bounds");
        Check(Select(form => Key(form, Keys.Escape)) is null, "Escape cancels plugin selection");
        using var cancellation = new CancellationTokenSource();
        try
        {
            Select(_ => cancellation.Cancel(), cancellation.Token);
            Check(false, "plugin cancellation should throw");
        }
        catch (OperationCanceledException ex)
        {
            Check(ex.CancellationToken == cancellation.Token, "plugin cancellation closes the shared picker");
        }
    }
}
