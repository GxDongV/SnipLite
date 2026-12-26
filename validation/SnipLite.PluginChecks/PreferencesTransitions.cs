using SnipLite;

namespace SnipLiteChecks;

internal static partial class Program
{
    private static Panel CurrentPage(Form form) => form.Controls.OfType<Panel>().Single(p => p.AutoScroll);

    private static void ScrolledPageSwitch()
    {
        using var form = new PreferencesForm(new AppSettings { DisplayLanguage = "zh-CN" })
            { StartPosition = FormStartPosition.Manual, Location = new Point(-20000, -20000) };
        form.Show();
        form.Size = form.MinimumSize;
        Application.DoEvents();
        var old = CurrentPage(form);
        old.AutoScrollPosition = new Point(0, 240);
        var scroll = old.AutoScrollPosition;
        Check(scroll.Y < 0, "the old page starts scrolled");
        var first = old.Controls[0];
        var moved = false;
        first.LocationChanged += (_, _) => moved = true;
        form.SelectTab(1);
        Check(!moved && old.IsDisposed && first.IsDisposed, "old controls retire without scrolling back into view");
        Check(CurrentPage(form).AutoScrollPosition == Point.Empty, "the new page starts at the top");
        var buttons = form.Controls.OfType<FluentSettingsLayout.NavigationButton>().ToArray();
        void CheckMarker(string title)
        {
            var current = buttons.Single(b => b.Selected);
            Check(current.Text == title, "the selected tab changes immediately");
            foreach (var button in buttons)
            {
                using var image = new Bitmap(button.Width, button.Height);
                button.DrawToBitmap(image, button.ClientRectangle);
                var accent = image.GetPixel(1, image.Height / 2).ToArgb() == AppTheme.Current.Accent.ToArgb();
                Check(accent == button.Selected, "only the selected button paints the static indicator");
            }
        }
        CheckMarker("界面");
        form.SelectTab(4);
        form.SelectTab(3);
        form.SelectTab(0);
        var page = CurrentPage(form);
        Check(page.AutoScrollPosition == scroll, "rapid switches restore the saved scroll position");
        CheckMarker("常规");
        var bounds = Descendants(page).Select(c => (c, c.Bounds)).ToArray();
        Application.DoEvents();
        Check(bounds.SequenceEqual(Descendants(page).Select(c => (c, c.Bounds))),
            "switching finishes without moving or recreating content");
        using var contrast = AppTheme.Override(false, highContrast: true);
        form.SelectTab(3);
        CheckMarker("贴图");
    }

    private static void InteractiveResize()
    {
        using var form = new PreferencesForm(new AppSettings { DisplayLanguage = "zh-CN" }, PreferencesForm.ControlTab)
            { StartPosition = FormStartPosition.Manual, Location = new Point(-20000, -20000) };
        form.Show();
        Application.DoEvents();
        var page = CurrentPage(form);
        var row = page.Controls.OfType<FluentSettingRow>().First(r => r.Controls.OfType<HotkeyKeycaps>().Any());
        var label = row.Controls.OfType<Label>().First();
        var change = row.Controls.OfType<FluentButton>().First();
        var original = form.Size;
        var changes = 0;
        var collapsed = false;
        foreach (var child in Descendants(page))
        {
            child.SizeChanged += (_, _) => changes++;
            child.LocationChanged += (_, _) => changes++;
        }
        label.SizeChanged += (_, _) => collapsed |= label.Height == 0;
        SendLanguageListMessage(form.Handle, 0x0231, 0, 0);
        form.Height -= 16;
        Check(changes == 0, "a height-only drag leaves row controls untouched");
        var initial = change.Bounds;
        var width = row.Width;
        var viewport = page.Width;
        for (var i = 0; i < 8; ++i) form.Width += 2;
        Check(page.Width == viewport + 16 && row.Width == width && changes == 0,
            "the viewport tracks a resize burst without moving the row controls");
        form.Width = form.MinimumSize.Width;
        Check(row.Width == width && !page.HorizontalScroll.Visible, "no intermediate breakpoint layout or horizontal scrollbar");
        var end = Environment.TickCount64 + 1500;
        while (row.Width == width && Environment.TickCount64 < end) { Application.DoEvents(); Thread.Sleep(5); }
        Check(change.Top >= label.Bottom && !page.HorizontalScroll.Visible, "pausing while dragging stacks fields at the narrow width");
        form.Width = original.Width;
        SendLanguageListMessage(form.Handle, 0x0232, 0, 0);
        Check(change.Top < label.Bottom && !collapsed, "returning to two columns never collapses the label");
        Check(change.Bounds == initial && row.Width == width && row.Parent == page,
            "release restores exact layout without replacing the controls");
        var after = changes;
        var until = Environment.TickCount64 + 200;
        while (Environment.TickCount64 < until) { Application.DoEvents(); Thread.Sleep(5); }
        Check(after == changes, "a pending resize does not fire again after release");
        SendLanguageListMessage(form.Handle, 0x0231, 0, 0);
        form.Width = form.MinimumSize.Width;
        SendLanguageListMessage(form.Handle, 0x0232, 0, 0);
        Check(change.Top >= label.Bottom && !page.HorizontalScroll.Visible, "release without a pause immediately applies the final width");
        form.Width = original.Width;
        Check(change.Bounds == initial, "programmatic changes still reflow immediately");
        changes = 0;
        SendLanguageListMessage(form.Handle, 0x0231, 0, 0);
        form.Width = form.MinimumSize.Width;
        form.Width = original.Width;
        SendLanguageListMessage(form.Handle, 0x0232, 0, 0);
        Check(changes == 0 && !page.HorizontalScroll.Visible, "reversing a drag before release skips unnecessary row layout");
    }
}
