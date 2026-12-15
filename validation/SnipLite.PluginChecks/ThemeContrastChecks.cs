using SnipLite;
using SnipLite.Plugin.Abstractions;
using SnipLite.Plugins;

namespace SnipLiteChecks;

internal static partial class Program
{
    private static void ThemeContrastChecks()
    {
        var settings = new AppSettings { Accent = Color.White };
        using var prefs = new PreferencesForm(settings, 1);
        prefs.Show();
        var swatch = Descendants(prefs).OfType<FluentButton>().Single(b => b.Tag is "color-swatch");
        using var input = new PluginImage(new Bitmap(300, 160));
        using var viewer = new PluginImagePreview(input, settings, (_, _) => { }, new FakeHost());
        var type = typeof(PluginImagePreview);
        var tools = (AnnotationBar)type.GetProperty("Bar", CaptureMembers)!.GetValue(viewer)!;
        tools.Color = Color.Yellow;
        type.GetMethod("StartText", CaptureMembers)!.Invoke(viewer, [null]);
        var editor = (TextBox)type.GetField("_textBox", CaptureMembers)!.GetValue(viewer)!;
        foreach (var dark in new[] { false, true })
        {
            using var theme = AppTheme.Override(dark);
            var p = AppTheme.Current;
            foreach (bool taskbarDark in new[] { false, true })
            {
                using var taskbarTheme = AppTheme.Override(dark, taskbarDark);
                var background = new ThemePalette(taskbarDark, taskbarDark).Window;
                using var icon = TrayIcons.Create(new AppSettings { TrayIconStyle = "Color", Accent = background });
                using var pixels = icon.ToBitmap();
                var solid = (from y in Enumerable.Range(0, pixels.Height)
                             from x in Enumerable.Range(0, pixels.Width)
                             let pixel = pixels.GetPixel(x, y)
                             where pixel.A >= 200 select pixel).First();
                Check(AppTheme.ContrastRatio(solid, background) >= 3, "tray icon follows independent taskbar contrast");
            }
            AppTheme.Apply(viewer);
            Check(editor.ForeColor.ToArgb() == Color.Yellow.ToArgb() &&
                AppTheme.ContrastRatio(editor.ForeColor, editor.BackColor) >= 4.5,
                "switching themes keeps the annotation color on a readable editor surface");
            Check(swatch.BackColor.ToArgb() == Color.White.ToArgb() &&
                AppTheme.ContrastRatio(swatch.BackColor, swatch.ForeColor) >= 4.5,
                "white preference swatch keeps a readable label through a theme change");
            foreach (var color in AnnotationBar.Palette.Append(p.AccentSoft).Append(p.Card))
            {
                Check(AppTheme.ContrastRatio(AppTheme.ContrastingTone(color), color) >= 4.5, "swatch text contrast");
                Check(AppTheme.ContrastRatio(AppTheme.SelectedIcon(color), p.AccentSoft) >= 3, "active icon contrast");
            }
            foreach (var scale in new[] { 1f, 1.25f, 1.5f, 2f })
            {
                var bar = new AnnotationBar { Scale = scale, Tool = ToolKind.Rectangle, Color = p.Card, Fill = true };
                using var image = new Bitmap(2000, 900);
                bar.Layout(new Rectangle(100, 80, 1300, 300), image.Size);
                using var graphics = Graphics.FromImage(image);
                bar.Render(graphics);
                foreach (var id in new[] { "width", "fill" })
                {
                    var rect = bar.ItemBounds(id);
                    var area = id == "fill" ? Rectangle.Inflate(rect, -(int)(6 * scale), -(int)(6 * scale))
                        : new Rectangle(rect.Left + (int)(8 * scale), rect.Top + (int)(6 * scale),
                            (int)(15 * scale), rect.Height - (int)(12 * scale));
                    int visible = 0;
                    for (int x = area.Left; x < area.Right; x++)
                    for (int y = area.Top; y < area.Bottom; y++)
                        if (AppTheme.ContrastRatio(image.GetPixel(x, y), id == "fill" ? p.Card : p.Field) >= 3) visible++;
                    Check(visible >= 5, $"{id} outline contrasts with its background at scale {scale} dark={dark} ({visible})");
                }
            }
        }
    }
}
