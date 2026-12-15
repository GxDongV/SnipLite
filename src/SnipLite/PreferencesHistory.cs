using SnipLite.Localization;

namespace SnipLite;

internal sealed partial class PreferencesForm
{
    private readonly CaptureHistory _history;
    internal Action<Bitmap, Rectangle?>? HistoryPin;
    internal Action<Bitmap, Rectangle?>? HistoryPreview;
    internal AutoSavedCaptures HistoryStore = AutoSavedCaptures.UserStore;
    private Action? _reloadHistory;

    internal void RefreshCaptureHistory() => _reloadHistory?.Invoke();

    private void BuildHistory() => SubPages(["最近截图", "保留设置"], HistoryPage, () =>
    {
        AutoSaveSettings();
        if (!_s.AutoSave)
        {
            HintText(HistoryHint());
            Check("记录最近截图", _s.HistoryImageLimit > 0, enabled =>
            {
                if (enabled || _history.Entries.Count == 0 || ConfirmHistoryRemoval(LanguageService.Format(
                    "移除 {0} 条最近截图记录？已保存的文件和贴图会保留。", _history.Entries.Count), 0, out _))
                    Set(nameof(_s.HistoryImageLimit), enabled ? new AppSettings().HistoryImageLimit : 0);
                ShowTab(_selected);
            });
        }
    });

    private string HistoryHint() => _s.AutoSave
        ? UiText.T("已开启自动保存，最近截图包含当前保存目录中的自动保存记录。")
        : _s.HistoryImageLimit == 0 ? UiText.T("自动保存和最近截图记录均已关闭。")
        : LanguageService.Format("未开启自动保存，仅在本机保留最近 {0} 张截图。", _s.HistoryImageLimit);

    private sealed record HistoryItem(DateTime Time, long Bytes, CaptureHistory.Entry? Recent, AutoSavedCaptures.Entry? Saved)
    {
        public Rectangle? Bounds => Recent?.Bounds ?? Saved?.Bounds;
        public Bitmap Load(string folder) => Recent?.Image() ?? AutoSavedCaptures.Load(folder, Saved!);
    }

    private HistoryItem[] ReadHistory(string folder, CaptureHistory.Entry[] recent)
    {
        AutoSavedCaptures.Entry[] files;
        try { files = HistoryStore.ListSaved(folder); }
        catch (Exception ex)
        {
            AppLog.Write("读取自动保存记录失败", ex);
            files = [];
        }
        // Old versions wrote the same PNG twice. Pair only identical, near-simultaneous
        // outputs one-to-one, so taking the same screenshot again remains a separate action.
        var legacy = files.Where(f => f.Bounds == null).ToLookup(f => f.Length);
        var paired = new HashSet<AutoSavedCaptures.Entry>();
        var all = new List<HistoryItem>(recent.Length + files.Length);
        foreach (var entry in recent)
        {
            var time = entry.Time.ToUniversalTime();
            try
            {
                string? hash = null;
                var duplicate = legacy[entry.Length].FirstOrDefault(f => !paired.Contains(f) &&
                    f.SavedAt >= time && f.SavedAt - time <= TimeSpan.FromSeconds(5) &&
                    f.Hash == (hash ??= Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(entry.Png))));
                if (duplicate != null) paired.Add(duplicate);
                all.Add(new(entry.Time, entry.Length, entry, duplicate));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                AppLog.Write("无法读取截屏历史", ex);
            }
        }
        all.AddRange(files.Where(f => !paired.Contains(f)).Select(f => new HistoryItem(f.SavedAt.ToLocalTime(), f.Length, null, f)));
        return all.OrderByDescending(item => item.Time).ToArray();
    }

    private void HistoryPage()
    {
        HintText(HistoryHint());
        const int perPage = 8;
        var folder = _s.SaveDirectory;
        var page = 0;
        var generation = 0;
        DateTime? from = null, to = null;
        HistoryItem[] matches = [];
        var tips = new ToolTip();
        var filters = NewSettingRow(Px(ControlH + 20));
        filters.Disposed += (_, _) => { generation++; _reloadHistory = null; tips.Dispose(); };
        var dates = new FluentDateRangePicker { Name = "historyDates" };
        var choices = new[] { "全部日期", "今天", "近 7 天", "近 20 天", "自定义" };
        var period = 0;
        Action<int>? select = null;
        var ranges = MakeChooser(choices, () => period, index => select?.Invoke(index));
        ranges.Name = "historyRange";
        ranges.AccessibleName = UiText.T("截屏历史");
        var clearDates = Tool("close", "清空日期筛选", dates.ClearRange);
        clearDates.Name = "historyClearDates";
        filters.Controls.AddRange([ranges, dates, clearDates]);
        _reflow[filters] = width =>
        {
            filters.Width = width;
            var gap = Px(8);
            var h = Px(ControlH);
            var w = Math.Min(Px(165), (width - h - 4 * gap) / 3);
            ranges.Bounds = new Rectangle(gap, Px(10), w, h);
            dates.Bounds = new Rectangle(ranges.Right + gap, Px(10), width - w - h - 4 * gap, h);
            clearDates.Bounds = new Rectangle(dates.Right + gap, Px(10), h, h);
        };
        _y += filters.Height + Px(4);
        var bar = new BufferedPage { Location = new Point(_labelX, _y), Height = Px(ControlH + 10) };
        _page.Controls.Add(bar);
        var count = new Label { AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft, Name = "historyCount" };
        var remove = ButtonFor("删除筛选结果", "historyDelete");
        remove.Enabled = false;
        var previous = Tool("key-left", "上一页");
        var next = Tool("key-right", "下一页");
        previous.IconId = next.IconId = "";
        previous.Text = "‹";
        next.Text = "›";
        var pages = new Label { TextAlign = ContentAlignment.MiddleCenter };
        bar.Controls.AddRange([count, previous, pages, next, remove]);
        _reflow[bar] = width =>
        {
            bar.Width = width;
            int h = Px(ControlH), y = Px(5);
            remove.Location = new Point(width - remove.Width, y);
            next.Bounds = new Rectangle(remove.Left - Px(10) - h, y, h, h);
            pages.Bounds = new Rectangle(next.Left - Px(96), y, Px(96), h);
            previous.Bounds = new Rectangle(pages.Left - h, y, h, h);
            count.Bounds = new Rectangle(Px(6), y, Math.Max(1, previous.Left - Px(8)), h);
        };
        _y += bar.Height + Px(4);
        var list = new BufferedPage { Location = new Point(_labelX, _y), Height = 1 };
        _page.Controls.Add(list);
        var rowHeight = Math.Max(Px(88), Font.Height * 2 + Px(30));
        _reflow[list] = width =>
        {
            list.Width = width;
            foreach (Control row in list.Controls) row.Width = width;
        };
        select = Choose;
        dates.RangeChanged += () =>
        {
            from = dates.Start;
            to = dates.End;
            period = from == null ? 0 : 4;
            ranges.Text = UiText.T(choices[period]);
            page = 0;
            Reload();
        };
        remove.Click += (_, _) => Delete(matches);
        previous.Click += (_, _) => { page--; Display(); };
        next.Click += (_, _) => { page++; Display(); };
        _reloadHistory = Reload;
        Reload();

        FluentButton ButtonFor(string text, string name)
        {
            var button = new FluentButton { Name = name, AccessibleName = UiText.T(text) };
            StyleButton(button, text);
            return button;
        }

        FluentToolbarButton Tool(string id, string title, Action? click = null)
        {
            var button = new FluentToolbarButton { Name = "history-" + id, IconId = id, AccessibleName = UiText.T(title) };
            tips.SetToolTip(button, button.AccessibleName);
            if (click != null) button.Click += (_, _) => click();
            return button;
        }

        void Choose(int index)
        {
            if (index == 4)
            {
                BeginInvoke(() => { if (!dates.IsDisposed) dates.PerformClick(); });
                return;
            }
            period = index;
            to = index == 0 ? null : DateTime.Today;
            from = to?.AddDays(index switch { 2 => -6, 3 => -19, _ => 0 });
            dates.SetRange(from, to);
            page = 0;
            Reload();
        }

        async void Reload()
        {
            if (list.IsDisposed) return;
            var request = ++generation;
            remove.Enabled = previous.Enabled = next.Enabled = false;
            count.Text = "…";
            try
            {
                var recent = _history.Entries.ToArray();
                var all = await Task.Run(() => ReadHistory(folder, recent));
                if (list.IsDisposed || request != generation) return;
                matches = all.Where(e => (!from.HasValue || e.Time.Date >= from) && (!to.HasValue || e.Time.Date <= to)).ToArray();
                Display();
            }
            catch (Exception ex)
            {
                if (list.IsDisposed || request != generation) return;
                matches = [];
                Display();
                count.Text = ex.Message;
                AppLog.Write("读取截屏历史失败", ex);
            }
        }

        void Display()
        {
            var request = ++generation;
            var total = Math.Max(1, (matches.Length + perPage - 1) / perPage);
            page = Math.Clamp(page, 0, total - 1);
            count.Text = matches.Length == 0 ? UiText.T("暂无截屏历史") : LanguageService.Format("共 {0} 张", matches.Length);
            remove.Enabled = matches.Length > 0;
            pages.Text = $"{page + 1} / {total}";
            previous.Enabled = page > 0;
            next.Enabled = page + 1 < total;
            _page.AutoScrollPosition = Point.Empty;
            list.SuspendLayout();
            while (list.Controls.Count > 0) list.Controls[0].Dispose();
            var queue = new List<(HistoryItem Item, PictureBox Image, Label Meta)>();
            foreach (var item in matches.Skip(page * perPage).Take(perPage)) AddItem(item, queue);
            list.Height = Math.Max(1, list.Controls.Count * (rowHeight + Px(6)));
            list.ResumeLayout();
            ReflowPage();
            _ = ThumbnailsAsync(queue, request);
        }

        void AddItem(HistoryItem item, List<(HistoryItem Item, PictureBox Image, Label Meta)> queue)
        {
            var row = new FluentSettingRow { Height = rowHeight, Top = list.Controls.Count * (rowHeight + Px(6)) };
            var preview = new PictureBox { Cursor = Cursors.Hand, SizeMode = PictureBoxSizeMode.Zoom,
                Bounds = new Rectangle(Px(12), Px(10), Px(106), rowHeight - Px(20)) };
            preview.Disposed += (_, _) => preview.Image?.Dispose();
            var title = new Label { Text = item.Time.ToString("yyyy-MM-dd  HH:mm:ss"), Font = _sectionFont,
                AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft };
            var meta = new Label { AutoEllipsis = true, Font = _hintFont, TextAlign = ContentAlignment.MiddleLeft };
            var copy = Tool("copy", "复制");
            copy.Click += (_, _) => Run("copy");
            var pin = Tool("pin", "贴图", () => Run("pin"));
            var edit = Tool("pen", "编辑", () => Run("edit"));
            var save = Tool("save", "另存为…", () => Run("save"));
            var delete = Tool("trash", "删除", () => Delete([item]));
            preview.Click += (_, _) => Run("edit");
            tips.SetToolTip(preview, item.Saved?.Name ?? UiText.T("编辑"));
            var actions = new[] { copy, pin, edit, save, delete };
            row.Controls.AddRange([preview, title, meta, .. actions]);
            row.SizeChanged += (_, _) =>
            {
                var side = Px(34);
                var left = row.Width - Px(10) - side * actions.Length;
                for (int i = 0; i < actions.Length; i++)
                    actions[i].Bounds = new Rectangle(left + side * i, (rowHeight - side) / 2, side, side);
                var x = preview.Right + Px(12);
                var width = Math.Max(1, left - x);
                title.Bounds = new Rectangle(x, rowHeight / 2 - Font.Height - Px(4), width, Font.Height + Px(2));
                meta.Bounds = new Rectangle(x, rowHeight / 2 + Px(2), width, Font.Height + Px(2));
            };
            list.Controls.Add(row);
            AppTheme.Apply(row);
            meta.ForeColor = Muted;
            queue.Add((item, preview, meta));

            async void Run(string action)
            {
                if (!row.Enabled || row.IsDisposed) return;
                row.Enabled = false;
                Bitmap? image = null;
                try
                {
                    image = await Task.Run(() => item.Load(folder));
                    if (row.IsDisposed) return;
                    switch (action)
                    {
                        case "copy":
                            Services.CopyImage(image, _s.CaptureBitmapClipboard, _s);
                            row.Enabled = true;
                            copy.ShowFeedback(UiText.T("已复制"));
                            break;
                        case "save": Services.SaveImageAs(this, image, _s); break;
                        case "pin" when HistoryPin != null:
                            HistoryPin(image, item.Bounds);
                            image = null;
                            break;
                        case "edit" when HistoryPreview != null:
                            var owned = image;
                            image = null;
                            HistoryPreview(owned, item.Bounds);
                            break;
                    }
                }
                catch (Exception ex) { Toast.Error(ex.Message); }
                finally
                {
                    image?.Dispose();
                    if (!row.IsDisposed) row.Enabled = true;
                }
            }
        }

        async Task ThumbnailsAsync(List<(HistoryItem Item, PictureBox Image, Label Meta)> queue, int request)
        {
            // Decode one image at a time. A page change invalidates all queued work.
            foreach (var (item, box, label) in queue)
            {
                if (request != generation || box.IsDisposed) return;
                var size = box.Size;
                try
                {
                    var (thumb, original) = await Task.Run(() =>
                    {
                        using var image = item.Load(folder);
                        var scale = Math.Min(size.Width / (double)image.Width, size.Height / (double)image.Height);
                        return (new Bitmap(image, Math.Max(1, (int)Math.Round(image.Width * scale)),
                            Math.Max(1, (int)Math.Round(image.Height * scale))), image.Size);
                    });
                    if (request != generation || box.IsDisposed) { thumb.Dispose(); return; }
                    box.Image = thumb;
                    var bytes = item.Bytes < 1048576 ? $"{item.Bytes / 1024d:N1} KB" : $"{item.Bytes / 1048576d:N1} MB";
                    label.Text = $"{original.Width} × {original.Height}  ·  {bytes}";
                    if (item.Saved != null) label.Text += "  ·  " + UiText.T("自动保存");
                }
                catch (Exception ex)
                {
                    if (!label.IsDisposed) label.Text = ex.Message;
                }
            }
        }

        async void Delete(HistoryItem[] items)
        {
            if (items.Length == 0 || list.IsDisposed) return;
            var saved = items.Select(i => i.Saved).OfType<AutoSavedCaptures.Entry>().ToArray();
            var message = LanguageService.Format("移除 {0} 条最近截图记录？", items.Length);
            if (!ConfirmHistoryRemoval(message, saved.Length, out var deleteFiles) || list.IsDisposed) return;
            filters.Enabled = bar.Enabled = list.Enabled = false;
            try
            {
                var recent = items.Select(i => i.Recent).OfType<CaptureHistory.Entry>().ToArray();
                var removed = saved.Length == 0 ? 0 : await Task.Run(() => deleteFiles
                    ? HistoryStore.DeleteSaved(folder, saved) : HistoryStore.HideSaved(folder, saved));
                removed += _history.Remove(recent);
                var total = saved.Length + recent.Length;
                if (removed != total) Toast.Error(LanguageService.Format("已删除 {0} 项，跳过 {1} 项", removed, total - removed));
            }
            catch (Exception ex) { Toast.Error(ex.Message); }
            finally
            {
                if (!list.IsDisposed)
                {
                    filters.Enabled = bar.Enabled = list.Enabled = true;
                    Reload();
                }
            }
        }
    }

    private bool ConfirmHistoryRemoval(string message, int fileCount, out bool deleteFiles)
    {
        using var dialog = new FluentDialog { Text = UiText.T("截屏历史"), Font = Font };
        var content = dialog.CreateContent(Px(20));
        var title = new Label { Text = dialog.Text, Font = _sectionFont, AutoSize = true };
        var body = new Label { Text = message, MaximumSize = new Size(Px(400), 0), AutoSize = true,
            Margin = new Padding(0, Px(14), 0, Px(18)) };
        var actions = new FlowLayoutPanel { Width = Px(400), Height = Px(ControlH + 8),
            FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        var cancel = new FluentButton { DialogResult = DialogResult.Cancel };
        var confirm = new FluentButton { DialogResult = DialogResult.OK, Name = "confirmHistoryDelete" };
        StyleButton(cancel, "取消");
        StyleButton(confirm, "删除");
        actions.Controls.AddRange([cancel, confirm]);
        content.Controls.AddRange([title, body]);
        using var files = new FluentToggle { Width = Px(400), Height = Px(44), Name = "deleteSavedFiles" };
        if (fileCount > 0)
        {
            files.Text = LanguageService.Format("同时永久删除 {0} 个自动保存文件", fileCount);
            content.Controls.Add(files);
        }
        content.Controls.Add(actions);
        dialog.EnableTitleDrag(title);
        dialog.ConfigureActions(cancel, cancel);
        dialog.Shown += (_, _) => cancel.Focus();
        var accepted = dialog.ShowDialog(this) == DialogResult.OK;
        deleteFiles = accepted && files.Checked;
        return accepted;
    }
}
