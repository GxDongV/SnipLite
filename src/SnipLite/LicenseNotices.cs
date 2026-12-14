namespace SnipLite;

internal static class LicenseNotices
{
    public static void Show(IWin32Window owner)
    {
        const string prefix = "SnipLite.Notices.";
        var assembly = typeof(LicenseNotices).Assembly;
        var names = assembly.GetManifestResourceNames().Where(name => name.StartsWith(prefix))
            .OrderBy(name => name == prefix + "NOTICE" ? "" : name, StringComparer.Ordinal).ToArray();
        using var window = new Form
        {
            Text = "SnipLite · MPL 2.0 / Notices", StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(820, 560), MinimumSize = new Size(600, 400), ShowInTaskbar = false
        };
        using var font = new Font("Consolas", 10);
        var text = new TextBox { Multiline = true, ReadOnly = true, WordWrap = false, ScrollBars = ScrollBars.Both,
            Dock = DockStyle.Fill, Font = font, BackColor = Color.White };
        void LoadNotice(int index)
        {
            using var stream = assembly.GetManifestResourceStream(names[index])!;
            using var reader = new StreamReader(stream);
            text.Text = reader.ReadToEnd(); text.Select(0, 0);
        }
        var labels = names.Select(name => name[prefix.Length..].Replace('\\', '/')).ToArray();
        var picker = FluentChooser.Create(labels, 0, LoadNotice, nativeLanguages: true);
        picker.Dock = DockStyle.Top;
        picker.Height = window.LogicalToDeviceUnits(34);
        window.Controls.Add(text); window.Controls.Add(picker);
        if (names.Length > 0) LoadNotice(0);
        void ApplyTheme() { AppTheme.Apply(window); AppTheme.ApplyWindow(window); }
        ApplyTheme();
        window.HandleCreated += (_, _) => AppTheme.ApplyWindow(window);
        AppTheme.Changed += ApplyTheme;
        try { window.ShowDialog(owner); }
        finally { AppTheme.Changed -= ApplyTheme; }
    }
}
