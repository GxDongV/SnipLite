using SnipLite;
using SnipLite.Plugin.Abstractions;
using SnipLite.Plugins;

namespace SnipLiteChecks;

internal static partial class Program
{
    private static void ImagePluginToolbars(string plugins, string preferences, string temporary)
    {
        const string process = "checks.fixture/process", export = "checks.fixture/export";
        const string scroll = BundledScrollPlugin.CaptureCommand;
        var settings = new AppSettings { PinAutoOcr = false, FlashNewPin = false,
            ToolbarButtonOrder = [scroll, process, export], HiddenToolbarButtons = [process] };
        var host = new PluginHostServices(settings, (_, _) => throw new InvalidOperationException("Unexpected publish"));
        using var manager = new PluginManager(host, () => true, preferences, plugins);
        manager.DiscoverBundled(Path.Combine(temporary, "bundled"));
        manager.Discover(plugins);
        manager.Changed += () => host.RefreshImageButtons(manager);
        host.RefreshImageButtons(manager);
        Check(manager.Commands.Any(c => c.Id == scroll) && host.ImageButtons.Count == 0,
            "F1 retains scrolling capture and image commands are opt-in");
        using (var prefs = new PreferencesForm(settings, plugins: manager))
        {
            prefs.Show();
            prefs.SelectSubPage(0, 1);
            Application.DoEvents();
            var controls = Descendants(prefs).ToArray();
            var heading = controls.OfType<Label>().Single(c => c.Text == UiText.T("在其他功能中使用"));
            var toggles = controls.OfType<FluentToggle>().Where(c => c.Parent!.Top > heading.Top).ToArray();
            Check(toggles.Length == 2 && toggles.All(t => !t.Checked),
                "only the processor and exporter offer additional toolbar switches, both off by default");
            prefs.Close();
        }
        using var image = new PluginImage(new Bitmap(321, 141));
        using var viewer = host.CreatePreview(image);
        viewer.Show();
        var tools = viewer.Controls.OfType<ToolStrip>().Single();
        using var pin = new PinForm(new Bitmap(303, 157), settings: settings, previewHost: host);
        pin.Show();
        typeof(PinForm).GetMethod("EditPin", CaptureMembers)!.Invoke(pin, null);
        Application.DoEvents();
        var editor = Application.OpenForms.OfType<CaptureForm>().Single();
        var bar = (AnnotationBar)typeof(CaptureForm).GetField("_bar", CaptureMembers)!.GetValue(editor)!;
        Check(tools.Items[process] == null && bar.ItemBounds(process).IsEmpty, "defaults exclude image plugins");
        settings.ImageToolbarPlugins = [process, export, scroll, "checks.fixture/ping", "checks.fixture/capture"];
        var path = Path.Combine(temporary, "toolbar.json");
        settings.SaveTo(path);
        Check(AppSettings.LoadFrom(path).ImageToolbarPlugins.SetEquals(settings.ImageToolbarPlugins), "scope persists");
        host.RefreshImageButtons(manager);
        Application.DoEvents();
        Check(host.ImageButtons.Select(b => b.Id).SequenceEqual([process, export]) &&
            tools.Items[scroll] == null && bar.ItemBounds(scroll).IsEmpty && !manager.Records.Single(r => r.Bundled).Loaded,
            "stale saved command IDs cannot expose or activate capture plugins");
        Check(tools.Items[process] != null && tools.Items[export] != null &&
            !bar.ItemBounds(process).IsEmpty && !bar.ItemBounds(export).IsEmpty, "both open toolbars update independently of F1");
        void VerifyOutput(Size expected)
        {
            Application.DoEvents();
            var result = Application.OpenForms.OfType<PluginImagePreview>().Single(v => v != viewer);
            var output = (PluginImage)typeof(PluginImagePreview).GetField("_input", CaptureMembers)!.GetValue(result)!;
            Check(output.Image.Size == expected && output.Image.GetPixel(15, 15).ToArgb() == Color.Orange.ToArgb(),
                "processor receives current annotated pixels at source resolution");
            result.Close();
        }
        static void Mark(Form form, Point origin)
        {
            var shapes = (List<Shape>)form.GetType().GetField("_shapes", CaptureMembers)!.GetValue(form)!;
            shapes.Add(new RectShape { Fill = true, Color = Color.Orange, Rect = new Rectangle(origin, new Size(30, 30)) });
        }
        Mark(viewer, Point.Empty);
        tools.Items[process]!.PerformClick();
        VerifyOutput(image.Image.Size);
        var frame = (Rectangle)typeof(CaptureForm).GetField("_selection", CaptureMembers)!.GetValue(editor)!;
        Mark(editor, frame.Location);
        typeof(CaptureForm).GetMethod("InvokeToolbarItem", CaptureMembers)!.Invoke(editor, [process]);
        VerifyOutput(pin.Image.Size);
        Check(viewer.Visible && editor.Visible && pin.Image.GetPixel(15, 15).A == 0, "plugin leaves originals and edits intact");
        settings.ImageToolbarPlugins.Remove(process);
        host.RefreshImageButtons(manager);
        Application.DoEvents();
        Check(tools.Items[process] == null && bar.ItemBounds(process).IsEmpty && tools.Items[export] != null,
            "turning off one command leaves other commands available");
        manager.SetEnabled(manager.Records.Single(r => !r.Bundled), false);
        Application.DoEvents();
        Check(tools.Items[export] == null && bar.ItemBounds(export).IsEmpty, "disable removes both entries");
        viewer.Close();
        pin.Close();
        manager.SetEnabled(manager.Records.Single(r => !r.Bundled), true);
        Check(host.ImageButtons.Single().Id == export, "reactivation respects saved scope after closing editors");
    }
}
