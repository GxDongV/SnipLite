using SnipLite;

namespace SnipLiteChecks;

internal static partial class Program
{
    private static void HistoryChecks()
    {
        // A real WinForms message loop keeps the UI synchronization context installed
        // when a nested calendar dropdown closes and background decoding resumes.
        Exception? failure = null;
        void Run(object? sender, EventArgs e)
        {
            Application.Idle -= Run;
            try { CheckHistoryPage(); }
            catch (Exception error) { failure = error; }
            finally { Application.ExitThread(); }
        }
        Application.Idle += Run;
        Application.Run();
        if (failure != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(failure);
    }

    private static void CheckHistoryPage()
    {
        var directory = Directory.CreateTempSubdirectory("SnipLite-HistoryTest-");
        try
        {
            var folder = directory.FullName;
            var legacyPath = Path.Combine(folder, "settings.json");
            var fresh = AppSettings.LoadFrom(legacyPath);
            fresh.HistoryImageLimit = 0;
            Check(fresh.PinHistoryLimit == 20, "turning off recent capture cache preserves default pin recovery");
            File.WriteAllText(legacyPath, "{\"HistoryImageLimit\":7}");
            var legacy = AppSettings.LoadFrom(legacyPath);
            legacy.HistoryImageLimit = 0;
            Check(legacy.PinHistoryLimit == 7, "legacy pin limit migrates independently");
            var files = new AutoSavedCaptures(Path.Combine(folder, "index"));
            var history = new CaptureHistory();
            using var source = new Bitmap(640, 360);
            using (var g = Graphics.FromImage(source))
            {
                g.Clear(Color.SteelBlue);
                g.FillEllipse(Brushes.WhiteSmoke, 120, 35, 310, 310);
                g.FillEllipse(Brushes.LightSkyBlue, 240, 110, 320, 320);
            }
            var png = CaptureHistory.Encode(source);
            var recent = Enumerable.Range(0, 27).Select(day => new CaptureHistory.Entry(png,
                new Rectangle(-60, 40, 640, 360), DateTime.Today.AddDays(-day).AddHours(12).AddSeconds(53))).ToArray();
            history.Restore(recent, 100);
            var archivePath = Path.Combine(folder, "CaptureHistory");
            var disk = new CaptureHistory(archivePath);
            for (int i = 0; i < 4; i++) disk.Add(source, new Rectangle(-60, i, 640, 360), 3, png);
            Check(Directory.GetFiles(archivePath, "*.png").Length == 3, "enforce history limit on disk");
            var other = Path.Combine(archivePath, "other.png");
            File.WriteAllBytes(other, png);
            var reopened = new CaptureHistory(archivePath);
            Check(reopened.Entries.Count == 3 && reopened.Entries[0].Bounds.Y == 3 && reopened.Entries[2].Bounds.Y == 1,
                "new process restores only its archived captures in time order");
            Check(reopened.Entries[0].Time == disk.Entries[0].Time, "timestamp restored exactly");
            using (var decoded = reopened.Entries[0].Image()) AssertPixels(decoded, source, source.Height);
            Check(PinForm.Snapshot(reopened, null).Captures.Length == 0, "worker snapshot skips permanent images");
            reopened.Restore([], 3);
            Check(reopened.Remove(reopened.Entries.Take(1)) == 1 && new CaptureHistory(archivePath).Entries.Count == 2,
                "removal persists across process changes");
            reopened.Trim(0);
            Check(File.Exists(other) && new CaptureHistory(archivePath).Entries.Count == 0, "clear affects only owned files");
            var bounds = new Rectangle(-60, 40, source.Width, source.Height);
            disk.Add(source, bounds, 1);
            using (var saved = disk.Entries.Single().Image()) AssertPixels(saved, source, source.Height);
            var thumbnail = Services.DecodePng(disk.Entries.Single().OpenRead(), new Size(160, 120));
            using (thumbnail.Image)
            using (var expected = new Bitmap(source, 160, 90))
            {
                Check(thumbnail.Original == source.Size && thumbnail.Image.Size == expected.Size, "decoded thumbnail preserves aspect ratio");
                AssertPixels(thumbnail.Image, expected, expected.Height);
            }
            var padded = new byte[png.Length + 128];
            png.CopyTo(padded, 5);
            var segment = new ArraySegment<byte>(padded, 5, png.Length);
            disk.Add(source, bounds, 1, segment);
            Check(disk.Entries.Single().Png.SequenceEqual(png), "write only the supplied PNG range");
            var unavailable = new CaptureHistory(other); // Existing file blocks directory creation.
            unavailable.Add(source, bounds, 1, segment);
            padded[5] = 0;
            Check(unavailable.Entries.Single().Png.SequenceEqual(png), "fallback keeps only the encoded bytes");
            unavailable.Add(source, bounds, 1);
            using (var saved = unavailable.Entries.Single().Image()) AssertPixels(saved, source, source.Height);
            var tracked = Path.Combine(folder, "test.png");
            var untouched = Path.Combine(folder, "other.png");
            var changed = Path.Combine(folder, "changed.png");
            foreach (var path in new[] { tracked, untouched, changed }) File.WriteAllBytes(path, png);
            var settings = new AppSettings { DisplayLanguage = "zh-CN", SaveDirectory = folder };
            using var form = new PreferencesForm(settings,
                PreferencesForm.HistoryTab, history: history) { HistoryStore = files };
            int pins = 0, edits = 0;
            form.HistoryPin = (image, bounds) => { image.Dispose(); pins++; };
            form.HistoryPreview = (image, bounds) => { image.Dispose(); edits++; };
            form.Show();
            Application.DoEvents();
            Control Find(string name) => Descendants(form).First(c => c.Name == name);
            void Until(Func<bool> condition)
            {
                var timeout = Environment.TickCount64 + 6000;
                while (!condition() && Environment.TickCount64 < timeout) { Application.DoEvents(); Thread.Sleep(5); }
                Check(condition(), "history update " + Find("historyCount").Text + " " + string.Join(", ", Descendants(form).OfType<Label>().Select(l => l.Text)) + " images=" + Descendants(form).OfType<PictureBox>().Count(c => c.Image != null));
            }
            Until(() => Descendants(form).OfType<PictureBox>().Count(c => c.Image != null) == 8);
            Check(Descendants(form).Any(c => c.Text.Contains("仅在本机保留最近 20 张")) &&
                !Descendants(form).OfType<Button>().Any(b => b.Text == "自动保存"), "one list with default cache hint");
            using (var shot = new Bitmap(form.ClientSize.Width, form.ClientSize.Height))
            {
                RenderDialog(form, shot);
                shot.Save(Path.Combine(AppContext.BaseDirectory, "history.png"));
            }
            ((Button)Find("history-pin")).PerformClick();
            Until(() => pins == 1);
            ((Button)Find("history-pen")).PerformClick();
            Until(() => edits == 1);
            var dates = (FluentDateRangePicker)Find("historyDates");
            dates.SetRange(DateTime.Today.AddDays(-10), DateTime.Today);
            dates.PerformClick();
            Application.DoEvents();
            var calendar = (RangeCalendar)Control.FromHandle(GetFocus())!;
            void PointAt(DateTime date, string method)
            {
                var cell = calendar.DayBounds(date);
                Check(!cell.IsEmpty, "date is in view " + date);
                typeof(RangeCalendar).GetMethod(method, CaptureMembers)!.Invoke(calendar,
                    [new MouseEventArgs(MouseButtons.Left, 1, cell.X + cell.Width / 2, cell.Y + cell.Height / 2, 0)]);
                Application.DoEvents();
            }
            PointAt(DateTime.Today.AddDays(-5), "OnMouseDown");
            PointAt(DateTime.Today.AddDays(-10), "OnMouseMove");
            Check(Find("historyCount").Text == "共 27 张", "hover does not commit");
            using (var shot = new Bitmap(calendar.Width, calendar.Height))
            {
                calendar.DrawToBitmap(shot, calendar.ClientRectangle);
                shot.Save(Path.Combine(AppContext.BaseDirectory, "date-range.png"));
            }
            PointAt(DateTime.Today.AddDays(-10), "OnMouseDown");
            Until(() => Find("historyCount").Text == "共 6 张");
            var first = new DateTime(2026, 12, 29);
            var last = new DateTime(2027, 1, 6);
            dates.SetRange(first, last);
            dates.PerformClick();
            Application.DoEvents();
            calendar = (RangeCalendar)Control.FromHandle(GetFocus())!;
            PointAt(first, "OnMouseDown");
            PointAt(last, "OnMouseMove");
            using (var shot = new Bitmap(calendar.Width, calendar.Height))
            {
                calendar.DrawToBitmap(shot, calendar.ClientRectangle);
                shot.Save(Path.Combine(AppContext.BaseDirectory, "date-cross-year.png"));
            }
            PointAt(last, "OnMouseDown");
            Check(dates.Start == first && dates.End == last, "cross-year interval committed");
            dates.PerformClick();
            Application.DoEvents();
            calendar = (RangeCalendar)Control.FromHandle(GetFocus())!;
            PointAt(first.AddDays(2), "OnMouseDown");
            typeof(RangeCalendar).GetMethod("ProcessCmdKey", CaptureMembers)!.Invoke(calendar, [new Message(), Keys.Escape]);
            Application.DoEvents();
            Check(dates.Start == first && dates.End == last, "Escape keeps the last committed range");
            void SelectLastTwentyDays()
            {
                ((Button)Find("historyRange")).PerformClick();
                Until(() => Control.FromHandle(GetFocus()) is ListBox);
                var picker = (ListBox)Control.FromHandle(GetFocus())!;
                SendLanguageListMessage(picker.Handle, 0x0100, (IntPtr)Keys.Home, IntPtr.Zero);
                for (var i = 0; i < 3; i++)
                    SendLanguageListMessage(picker.Handle, 0x0100, (IntPtr)Keys.Down, IntPtr.Zero);
                Check(picker.SelectedIndex == 3, "keyboard selects last 20 days");
                CloseChooser(picker, Keys.Enter);
                Until(() => Find("historyCount").Text.Contains("20"));
                Check(dates.Start == DateTime.Today.AddDays(-19) && dates.End == DateTime.Today, "inclusive range");
            }
            void ClearDates(int expectedCount)
            {
                ((Button)Find("historyClearDates")).PerformClick();
                Until(() => Find("historyCount").Text == $"共 {expectedCount} 张");
                var field = (FluentDateRangePicker)Find("historyDates");
                Check(field.Start == null && field.End == null && Find("historyRange").Text == "全部日期"
                    && !Find("history-key-left").Enabled, "clear resets both dates, the preset and the current page");
            }
            ClearDates(27);
            SelectLastTwentyDays();
            ((Button)Find("history-key-right")).PerformClick();
            Check(Descendants(form).Any(c => c.Text == "2 / 3"), "next page of filtered history");
            form.RefreshCaptureHistory();
            Until(() => Find("historyCount").Text == "共 20 张");
            Check(Descendants(form).Any(c => c.Text == "2 / 3"), "automatic refresh preserves filters and page");
            ClearDates(27);
            SelectLastTwentyDays();
            ((Button)Find("history-key-right")).PerformClick();
            void RemoveRange(bool confirm)
            {
                using var timer = new System.Windows.Forms.Timer { Interval = 100 };
                timer.Tick += (_, _) =>
                {
                    timer.Stop();
                    var dialog = Application.OpenForms.OfType<FluentDialog>().Single();
                    if (confirm) Descendants(dialog).OfType<Button>().Single(x => x.Name == "confirmHistoryDelete").PerformClick();
                    else dialog.CancelButton!.PerformClick();
                };
                timer.Start();
                ((Button)Find("historyDelete")).PerformClick();
            }
            RemoveRange(false);
            Check(history.Entries.Count == 27, "cancel protects history");
            RemoveRange(true);
            Check(history.Entries.SequenceEqual(recent.Skip(20)), "range deletion covers all filtered pages only");
            history.Clear();
            history.Add(source, new Rectangle(0, 0, 640, 360), 20, png);
            files.Add(tracked);
            files.Add(changed, new Rectangle(-42, 0, 640, 360));
            var records = files.ListSaved(folder);
            Check(records.Length == 2 && records.Any(e => e.Bounds?.X == -42), "only indexed screenshots, preserving capture coordinates");
            settings.AutoSave = true;
            form.SelectSubPage(PreferencesForm.HistoryTab, 0);
            Until(() => Descendants(form).OfType<PictureBox>().Count(c => c.Image != null) == 2);
            Check(Find("historyCount").Text == "共 2 张" && Descendants(form).Any(c => c.Text.StartsWith("已开启自动保存")),
                "same legacy PNG paired once, separate saved capture retained");
            var savedDates = (FluentDateRangePicker)Find("historyDates");
            savedDates.SetRange(DateTime.Today.AddDays(-4), DateTime.Today.AddDays(-2));
            savedDates.PerformClick();
            Application.DoEvents();
            calendar = (RangeCalendar)Control.FromHandle(GetFocus())!;
            PointAt(DateTime.Today.AddDays(-4), "OnMouseDown");
            PointAt(DateTime.Today.AddDays(-2), "OnMouseDown");
            Until(() => Find("historyCount").Text == "暂无截屏历史");
            ClearDates(2);
            Until(() => Descendants(form).OfType<PictureBox>().Count(c => c.Image != null) == 2);
            RemoveRange(true);
            Until(() => Find("historyCount").Text == "暂无截屏历史");
            Check(files.ListSaved(folder).Length == 0 && File.Exists(tracked) && File.Exists(changed) &&
                history.Entries.Count == 0, "removing merged history preserves saved files by default");
            var deletePath = Path.Combine(folder, "delete-this-test.png");
            File.WriteAllBytes(deletePath, png);
            files.Add(deletePath);
            form.RefreshCaptureHistory();
            Until(() => Find("historyCount").Text == "共 1 张");
            using (var chooseFiles = new System.Windows.Forms.Timer { Interval = 40 })
            {
                chooseFiles.Tick += (_, _) =>
                {
                    if (Application.OpenForms.OfType<FluentDialog>().FirstOrDefault() is not { } dialog) return;
                    Descendants(dialog).OfType<FluentToggle>().Single(c => c.Name == "deleteSavedFiles").Checked = true;
                    chooseFiles.Stop();
                };
                chooseFiles.Start();
                RemoveRange(true);
                Until(() => Find("historyCount").Text == "暂无截屏历史");
                Check(!File.Exists(deletePath) && File.Exists(tracked) && File.Exists(changed), "explicit opt-in deletes selected file only");
            }
            form.SelectSubPage(PreferencesForm.HistoryTab, 1);
            Check(Descendants(form).OfType<NumericUpDown>().Count() == 2, "only day and count retention controls when enabled");
            settings.AutoSave = false;
            form.SelectSubPage(PreferencesForm.HistoryTab, 1);
            Check(!Descendants(form).OfType<NumericUpDown>().Any(), "no retention count controls when disabled");
            files.Add(tracked);
            files.Add(changed);
            records = files.ListSaved(folder);
            var stamp = File.GetLastWriteTimeUtc(changed);
            var altered = png.ToArray();
            altered[^1] ^= 1;
            File.WriteAllBytes(changed, altered);
            File.SetLastWriteTimeUtc(changed, stamp);
            Check(files.DeleteSaved(folder, records) == 1 && !File.Exists(tracked)
                && File.Exists(untouched) && File.Exists(changed), "range delete preserves unrelated and changed files");
            Check(history.Entries.Count == 0, "saved files do not affect the local cache");
            form.Close();
        }
        finally { directory.Delete(true); }
    }
}
