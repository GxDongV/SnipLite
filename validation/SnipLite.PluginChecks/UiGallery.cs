using SnipLite;

namespace SnipLiteChecks;

/// <summary>Interactive examples using production controls. No settings or clipboard writes.</summary>
internal sealed class UiGallery : FluentWindow
{
    internal readonly FluentToggle Allow = new() { Checked = true };
    internal readonly FluentButton Apply = new() { Text = "应用" };
    internal readonly FluentToolbarButton Feedback = new() { Text = "操作反馈" };
    internal readonly Label Status = new() { AutoSize = true, UseMnemonic = false };
    private readonly Font _font = InterfaceTypography.Default.CreateSettingsFont();

    internal UiGallery()
    {
        Text = "SnipLite  ·  UI 组件示例";
        Font = _font;
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.CenterScreen;
        var page = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        var rows = new TableLayoutPanel { ColumnCount = 1, Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        page.Controls.Add(rows);
        rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        void Row(string caption, Control field)
        {
            rows.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            rows.Controls.Add(FluentSettingsLayout.Row(caption, field), 0, rows.RowCount);
            rows.RowCount++;
        }
        var input = new TextBox { Text = "SnipLite", AccessibleName = "示例文字" };
        var choices = new[] { "实心圆", "空心圆", "圆角方形" };
        var choice = FluentChooser.Create(choices, 0, i => Status.Text = $"已选择{choices[i]}");
        Row("示例文字", new FluentInputFrame(input));
        Row("图形选择", choice);
        Row("启用操作", Allow);
        Row("普通按钮", Apply);
        Row("操作结果", Status);

        var tools = new FluentToolbar { Dock = DockStyle.Top };
        var pin = new FluentToolbarButton { IconId = "pin", AccessibleName = "置顶示例" };
        var divider = new FluentToolbarDivider();
        var fail = new FluentToolbarButton { Text = "失败反馈" };
        tools.Controls.AddRange([pin, divider, Feedback, fail]);
        Controls.AddRange([page, tools]);

        Allow.CheckedChanged += (_, _) => Apply.Enabled = Feedback.Enabled = fail.Enabled = Allow.Checked;
        Apply.Click += (_, _) => Status.Text = $"{input.Text}  ·  {choice.Text}";
        pin.Click += (_, _) => TopMost = pin.Selected = !pin.Selected;
        Feedback.Click += (_, _) => Feedback.ShowFeedback("已完成");
        fail.Click += (_, _) => fail.ShowFeedback("操作失败", failed: true);
        void SizeControls(bool initial)
        {
            FluentSettingsLayout.SizeWindow(this, new Size(650, 424), new Size(410, 340), initial);
            rows.Padding = new Padding(LogicalToDeviceUnits(16), 0, LogicalToDeviceUnits(16), 0);
            tools.Padding = new Padding(LogicalToDeviceUnits(14), LogicalToDeviceUnits(6), 0, LogicalToDeviceUnits(6));
            var side = LogicalToDeviceUnits(34);
            pin.Size = new Size(side, side);
            divider.Size = new Size(LogicalToDeviceUnits(8), side);
            fail.Size = Feedback.Size = new Size(LogicalToDeviceUnits(100), side);
        }
        Load += (_, _) => SizeControls(true);
        DpiChanged += (_, _) => SizeControls(false);
        AppTheme.Apply(this);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) _font.Dispose();
    }
}
