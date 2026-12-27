using SnipLite;
using SnipLite.Plugins;
using SnipLite.Plugin.Abstractions;

namespace SnipLiteChecks;

internal static partial class Program
{
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool PrintWindow(nint hwnd, nint dc, uint flags);

    private static void WindowUi(bool includeFrames)
    {
        static void Settle()
        {
            var until = Environment.TickCount64 + 310;
            do { Application.DoEvents(); Thread.Sleep(10); } while (Environment.TickCount64 < until);
        }
        void Shot(Form form, string file)
        {
            using var image = new Bitmap(form.ClientSize.Width, form.ClientSize.Height);
            using var g = Graphics.FromImage(image);
            var dc = g.GetHdc();
            try { Check(PrintWindow(form.Handle, dc, 3), "render client without overlapping windows"); }
            finally { g.ReleaseHdc(dc); }
            image.Save(Path.Combine(AppContext.BaseDirectory, $"window-{file}.png"));
            if (!includeFrames || file.EndsWith("contrast")) return;
            var work = Screen.FromControl(form).WorkingArea;
            var padding = new Size(Math.Min(12, (work.Width - form.Width) / 2), Math.Min(20, (work.Height - form.Height) / 2));
            if (padding.Width < 0 || padding.Height < 0) return;
            form.Location = new Point(work.Left + (work.Width - form.Width) / 2, work.Top + (work.Height - form.Height) / 2);
            var area = Rectangle.Inflate(form.Bounds, padding.Width, padding.Height);
            using var backdrop = new Form
            {
                ShowInTaskbar = false, FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual,
                Bounds = area, BackColor = Color.FromArgb(154, 175, 202), TopMost = true
            };
            backdrop.Show();
            backdrop.Bounds = area;
            form.TopMost = true;
            form.Activate();
            form.BringToFront();
            Settle();
            if (Form.ActiveForm != form || !backdrop.Bounds.Contains(area))
            {
                Console.WriteLine($"Skipped frame {file}, active={Form.ActiveForm == form}, backdrop={backdrop.Bounds}, area={area}");
                return;
            }
            using var frame = new Bitmap(area.Width, area.Height);
            using (var canvas = Graphics.FromImage(frame))
                canvas.CopyFromScreen(area.Location, Point.Empty, area.Size);
            frame.Save(Path.Combine(AppContext.BaseDirectory, $"window-frame-{file}.png"));
        }
        static void Exercise(FluentWindow form)
        {
            var title = form.TitleBar;
            int Hit(int x, int y)
            {
                var p = form.PointToScreen(new Point(x,y));
                return (int)SendLanguageListMessage(form.Handle, 0x84, 0, (p.X & 65535) | (p.Y << 16));
            }
            Check(title.Top == 0 && title.Width == form.ClientSize.Width, "caption spans client");
            Check(Hit(120, title.Height / 2) == 2 && Hit(130, 1) == 12, "caption and top resize edge");
            Check(Hit(title.Maximize.Left + 12, title.Height / 2) == 9, "native Snap target");
            SendLanguageListMessage(form.Handle, 0xa0, 9, 0);
            Check(title.Maximize.Hot, "maximize hover");
            SendLanguageListMessage(form.Handle, 0x2a2, 0, 0);
            Check(!title.Maximize.Hot, "maximize hover cleared");
            Check(title.Controls.OfType<Button>().All(b => !string.IsNullOrEmpty(b.AccessibleName) && title.ClientRectangle.Contains(b.Bounds)), "buttons accessible");
            var initial = form.Bounds;
            void ClickMaximize(int x)
            {
                SendLanguageListMessage(form.Handle, 0xa1, 9, 0);
                SendLanguageListMessage(form.Handle, 0x202, 0, x | ((title.Height / 2) << 16));
            }
            ClickMaximize(100);
            Check(!form.Capture && form.WindowState == FormWindowState.Normal, "release away cancels");
            ClickMaximize(title.Maximize.Left + 12);
            Settle();
            var client = form.RectangleToScreen(form.ClientRectangle);
            var work = Screen.FromControl(form).WorkingArea;
            Check(form.WindowState == FormWindowState.Maximized && work.Contains(client) && title.Maximize.RestoredGlyph,
                $"maximized fits {client} within {work} ({form.WindowState})");
            title.Minimize.PerformClick();
            Settle();
            Check(form.WindowState == FormWindowState.Minimized, "minimize");
            form.RestoreAndActivate();
            Settle();
            Check(form.WindowState == FormWindowState.Maximized, "restore previous maximized state");
            ClickMaximize(title.Maximize.Left + 12);
            Settle();
            Check(form.WindowState == FormWindowState.Normal && form.Bounds == initial, $"restore {form.Bounds} vs {initial}");
            title.CloseButton.PerformClick();
            Check(form.IsDisposed, "caption close");
        }
        foreach (var mode in new[] { "light", "dark", "contrast" })
        {
            using var theme = AppTheme.Override(mode == "dark", highContrast: mode == "contrast");
            using (var gallery = new UiGallery())
            {
                gallery.Show();
                Settle();
                gallery.Allow.Checked = false;
                gallery.Apply.PerformClick();
                Check(!gallery.Feedback.Enabled && gallery.Status.Text.Length == 0, "disabled actions");
                gallery.Allow.Checked = true;
                gallery.Apply.PerformClick();
                gallery.Feedback.PerformClick();
                Settle();
                var card = gallery.Status.Parent!;
                Check(gallery.Status.Text.Contains("SnipLite") && card.ClientRectangle.Contains(gallery.Status.Bounds)
                    && gallery.Status.Left >= card.Controls[0].Right, "gallery result aligned");
                Shot(gallery, "gallery-" + mode);
                gallery.Size = gallery.MinimumSize;
                gallery.Status.Text = new string('宽', 80);
                Settle();
                Check(card.ClientRectangle.Contains(gallery.Status.Bounds) && gallery.Status.Top >= card.Controls[0].Bottom
                    && gallery.Status.Height > gallery.Status.Font.Height, "gallery stacked multiline result");
            }
            var settings = new AppSettings { DisplayLanguage = "zh-CN" };
            var result = new TaskCompletionSource<(string, Version)>();
            using (var prefs = new PreferencesForm(settings, 6) { CheckRelease = () => result.Task, TopMost = true })
            {
                prefs.Show();
                Settle();
                var status = (Label)prefs.Controls.Find("updateStatus", true).Single();
                var card = status.Parent!;
                var caption = card.Controls.OfType<Label>().First();
                var check = Descendants(prefs).OfType<FluentButton>().Single(b => b.Text == "检查更新");
                void Fits(string step)
                {
                    Check(card.ClientRectangle.Contains(status.Bounds) && !status.Bounds.IntersectsWith(caption.Bounds)
                        && status.Width > 0 && status.Height >= status.Font.Height,
                        $"{step} {caption.Bounds} {status.Bounds} in {card.ClientRectangle}");
                }
                check.PerformClick();
                Application.DoEvents();
                Check(status.Text.Contains("正在检查"), "pending message");
                Fits("pending");
                result.SetResult(("v0.1.0", new Version(0, 1, 0)));
                Settle();
                Check(status.Text == "已是最新版本" && status.Left >= caption.Right, "result in value column");
                var progress = prefs.Controls.Find("updateProgress", true).Single();
                Check(!progress.Visible, "no progress for current version");
                Fits("latest");
                Shot(prefs, "update-" + mode);
                var normal = prefs.Size;
                prefs.Size = prefs.MinimumSize;
                result = new();
                check.PerformClick();
                result.SetResult(("v99.0.0 preview build 1234 for Windows x64", new Version(99,0,0)));
                Settle();
                Fits("narrow");
                Check(progress.Visible && progress.Text == "0%" && progress.Parent!.ClientRectangle.Contains(progress.Bounds),
                    "new release shows an empty progress bar even at minimum width");
                prefs.Size = normal;
                Application.DoEvents();
                Fits("wide");
                result = new();
                check.PerformClick();
                result.SetException(new InvalidOperationException("Simulated offline response"));
                Settle();
                Check(status.Text == "检查更新失败，请重试" && check.Enabled, "failure is visible and retry enabled");
                Fits("failed");
                Check(!progress.Visible, "a failed recheck clears previous progress");
                result = new();
                check.PerformClick();
                result.SetResult(("v99.0.0", new Version(99, 0, 0)));
                Settle();
                CheckInstallerProgress(prefs, () => Shot(prefs, "download-" + mode));
                prefs.SelectTab(0);
                Settle();
                Shot(prefs, "preferences-" + mode);
                Exercise(prefs);
            }
            using var input = new PluginImage(new Bitmap(780, 470));
            using (var g = Graphics.FromImage(input.Image))
            {
                g.Clear(AppTheme.Current.Card);
                var bar = new AnnotationBar { Tool = ToolKind.Step, ActiveWidth = 68, Color = Color.DodgerBlue };
                for (int i = 0; i < 3; i++)
                {
                    bar.Steps.Next = i + 1;
                    bar.StepStyle = (StepStyle)i;
                    bar.StartShape(new Point(285 + i * 105, 235), 1).Render(g, input.Image);
                }
            }
            using var viewer = new PluginImagePreview(input, settings, (_, _) => { }, new FakeHost(), "SnipLite.png");
            viewer.Show();
            Settle();
            var tools = viewer.Controls.OfType<ToolStrip>().Single();
            Check(tools.Top == viewer.TitleBar.Bottom, $"viewer commands {tools.Bounds} below title {viewer.TitleBar.Bounds}");
            tools.Items["step"]!.PerformClick();
            Settle();
            Shot(viewer, "viewer-" + mode);
            Exercise(viewer);
        }
    }
}
