using SnipLite;
using SnipLite.Localization;

namespace SnipLiteChecks;

internal static partial class Program
{
    [System.Runtime.InteropServices.DllImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")]
    private static extern int ReadMenuWindowAttribute(nint window, int attribute, out int value, int size);

    private static void MenuCorners()
    {
        LanguageService.Configure("zh-CN");
        foreach (var dark in new[] { false, true })
        foreach (var left in new[] { true, false })
        {
            using var theme = AppTheme.Override(dark);
            using var backdrop = new Form { BackColor = Color.FromArgb(116, 145, 181),
                FormBorderStyle = FormBorderStyle.None, TopMost = true, StartPosition = FormStartPosition.Manual,
                Bounds = new Rectangle(new Point(Screen.PrimaryScreen!.WorkingArea.Right - 1100, Screen.PrimaryScreen!.WorkingArea.Top + 60), new Size(1050, 940)) };
            backdrop.Show();
            using var pin = new PinForm(new Bitmap(100, 100), settings: new AppSettings
                { PinAutoOcr = false, HistoryImageLimit = 0, FlashNewPin = false, DisplayLanguage = "zh-CN" });
            var root = pin.ContextMenuStrip!;
            root.AutoClose = false;
            var branch = root.Items.OfType<ToolStripMenuItem>().Single(item => item.HasDropDownItems);
            branch.DropDownDirection = left ? ToolStripDropDownDirection.Left : ToolStripDropDownDirection.Right;
            Application.DoEvents();
            backdrop.Refresh();
            Thread.Sleep(180);
            root.Show(backdrop, new Point(425, 42));
            Application.DoEvents();
            branch.Select();
            branch.ShowDropDown();
            var child = (ToolStripDropDownMenu)branch.DropDown;
            child.Items[0].Select();
            Application.DoEvents();
            Thread.Sleep(240);
            Application.DoEvents();
            Check(child.Visible && child.Items.Count == 3 && (child.Left < root.Left) == left, $"pin groups open on requested side: {left}, root={root.Bounds}, child={child.Bounds}, visible={child.Visible}, items={child.Items.Count}");
            var bounds = Rectangle.Inflate(Rectangle.Union(root.Bounds, child.Bounds), 10, 10);
            Check(backdrop.Bounds.Contains(bounds), "menu test stays on the solid backdrop");
            using var snapshot = new Bitmap(bounds.Width, bounds.Height);
            using (var g = Graphics.FromImage(snapshot)) g.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size);
            var childBounds = new Rectangle(child.Left - bounds.Left, child.Top - bounds.Top, child.Width, child.Height);
            foreach (var x in new[] { childBounds.Left, childBounds.Right - 1 })
            foreach (var y in new[] { childBounds.Top, childBounds.Bottom - 1 })
            {
                var pixel = snapshot.GetPixel(x, y);
                Check(pixel.B > pixel.R + 15, $"submenu exterior clipped at {x},{y}: {pixel}");
            }
            snapshot.Save(Path.Combine(AppContext.BaseDirectory, $"menu-{(dark ? "dark" : "light")}-{(left ? "left" : "right")}.png"));
            Check(!child.DropShadowEnabled && child.Padding.Vertical == root.Padding.Vertical && child.ShowImageMargin == root.ShowImageMargin && child.ShowCheckMargin == root.ShowCheckMargin && child.Renderer is SnipMenuRenderer,
                $"popup shadow={child.DropShadowEnabled}, child={child.Padding}, root={root.Padding}, renderer={child.Renderer}");
            var rounded = child.Region is { } region
                ? !region.IsVisible(0, 0) && !region.IsVisible(child.Width - 1, child.Height - 1)
                : OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000)
                    && ReadMenuWindowAttribute(child.Handle, 33, out var corner, sizeof(int)) == 0 && corner == 2;
            Check(rounded, "submenu has native rounded corners or a clipped window region");
            Check(child.Font.Equals(root.Font) && child.BackColor == root.BackColor, "submenu inherits typography and color");
            branch.HideDropDown();
            branch.ShowDropDown();
            Check(branch.DropDown.Visible && !branch.DropDown.DropShadowEnabled && branch.DropDown.Padding.Vertical == root.Padding.Vertical,
                "static group submenu uses the same window style");
            root.Close();
            pin.Dispose();
            Check(child.IsDisposed && branch.IsDisposed, "popup hierarchy released with owner");
        }
    }
}
