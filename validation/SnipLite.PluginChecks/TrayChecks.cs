using SnipLite;
using SnipLite.Localization;
using SnipLite.Plugins;

namespace SnipLiteChecks;

internal static partial class Program
{
    private static void CheckLiveTrayIcon()
    {
        using var tray = new ResidentTrayIcon();
        var type = typeof(ResidentTrayIcon);
        var timer = (System.Windows.Forms.Timer)type.GetField("_retry", CaptureMembers)!.GetValue(tray)!;
        bool Notify(ResidentTrayIcon.Operation op) =>
            (bool)type.GetMethod("NotifyShell", CaptureMembers)!.Invoke(tray, [op])!;
        tray.Update(TrayIcons.Create(new AppSettings()), "SnipLite tray test");
        Check(Notify(ResidentTrayIcon.Operation.Modify), "Explorer accepted the test icon");
        Check(Notify(ResidentTrayIcon.Operation.Delete), "only the temporary icon was removed");
        Check(!Notify(ResidentTrayIcon.Operation.Modify), "Explorer reports the icon missing");
        var end = Environment.TickCount64 + 13000;
        while (timer.Enabled && Environment.TickCount64 < end)
        {
            Application.DoEvents();
            Thread.Sleep(20);
        }
        Check(!timer.Enabled && Notify(ResidentTrayIcon.Operation.Modify), "real retry recovered the icon and stopped");
    }

    private static void CheckTrayRegistration()
    {
        bool ready = false, present = false;
        int additions = 0, deletions = 0, menus = 0, captures = 0;
        using var tray = new ResidentTrayIcon(op =>
        {
            if (!ready) return false;
            if (op == ResidentTrayIcon.Operation.Modify) return present;
            if (op == ResidentTrayIcon.Operation.Delete) { deletions++; present = false; return true; }
            additions++;
            return present = true;
        });
        var type = typeof(ResidentTrayIcon);
        var timer = (System.Windows.Forms.Timer)type.GetField("_retry", CaptureMembers)!.GetValue(tray)!;
        void Tick() => timer.GetType().GetMethod("OnTick", CaptureMembers)!.Invoke(timer, [EventArgs.Empty]);
        tray.Update(TrayIcons.Create(new AppSettings()), "SnipLite");
        Check(!present && timer.Enabled, "missing taskbar schedules registration retry");
        int first = timer.Interval;
        Tick();
        Check(timer.Interval > first && !present, "unavailable shell backs off");
        ready = true;
        Tick();
        Check(present && additions == 1 && timer.Enabled, "icon added after logon");
        Tick();
        Check(!timer.Enabled && additions == 1, "settled registration stops polling");
        tray.Update(TrayIcons.Create(new AppSettings()), "SnipLite updated");
        Check(additions == 1 && !timer.Enabled, "theme change updates the existing icon");
        present = false;
        var message = (int)type.GetField("TaskbarCreated", System.Reflection.BindingFlags.NonPublic |
            System.Reflection.BindingFlags.Static)!.GetValue(null)!;
        SendLanguageListMessage(tray.Handle, (uint)message, 0, 0);
        Check(timer.Enabled, "taskbar recreation schedules a refresh");
        Tick();
        Check(present && additions == 2, "taskbar recreation recovers the missing icon");
        tray.MenuRequested += _ => menus++;
        int doubles = 0;
        tray.LeftClicked += twice => { if (twice) doubles++; else captures++; };
        var clickTimer = (System.Windows.Forms.Timer)type.GetField("_singleClick", CaptureMembers)!.GetValue(tray)!;
        void CompleteClick() => clickTimer.GetType().GetMethod("OnTick", CaptureMembers)!.Invoke(clickTimer, [EventArgs.Empty]);
        SendLanguageListMessage(tray.Handle, 0x8001, 1, 0x0205);
        Check(menus == 1 && captures == 0, "right click only shows the menu");
        SendLanguageListMessage(tray.Handle, 0x8001, 1, 0x0201);
        SendLanguageListMessage(tray.Handle, 0x8001, 1, 0x0202);
        Check(captures == 0 && clickTimer.Enabled && clickTimer.Interval == SystemInformation.DoubleClickTime,
            "wait for the configured Windows double-click interval");
        SendLanguageListMessage(tray.Handle, 0x8001, 1, 0x0203);
        SendLanguageListMessage(tray.Handle, 0x8001, 1, 0x0202);
        CompleteClick();
        Check(menus == 1 && captures == 0 && doubles == 1 && !clickTimer.Enabled, "double click cancels the pending single click");
        SendLanguageListMessage(tray.Handle, 0x8001, 1, 0x0201);
        SendLanguageListMessage(tray.Handle, 0x8001, 1, 0x0202);
        CompleteClick();
        Check(captures == 1 && doubles == 1 && !clickTimer.Enabled, "next single click works");
        tray.Dispose();
        Check(!timer.Enabled && !present && deletions == 1, "shutdown stops pending registration and removes the icon");
    }

    private static void CheckTrayMenu()
    {
        LanguageService.Configure("zh-CN");
        using var plugins = new PluginManager(new FakeHost(), () => true,
            Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".json"));
        var commands = (List<RegisteredPluginCommand>)typeof(PluginManager)
            .GetField("_commands", CaptureMembers)!.GetValue(plugins)!;
        void Plugin(string id, string title, Image? icon = null)
        {
            plugins.Records.Add(new PluginRecord(id)
            {
                Manifest = new PluginManifest { Id = id.Split('/')[0] }, Enabled = true, Loaded = true
            });
            commands.Add(new(id, new(title, title), _ => Task.CompletedTask, icon));
        }
        using var scrollStream = typeof(TrayContext).Assembly.GetManifestResourceStream("SnipLite.Bundled.ScrollCapture.icon.png");
        using var scroll = scrollStream is null ? null : new Bitmap(scrollStream);
        Plugin(BundledScrollPlugin.CaptureCommand, "长截图…", scroll);
        Plugin("sniplite.screen-recorder/record", "录制…");
        Plugin("example/test", "测试插件");
        var s = new AppSettings { DisplayLanguage = "zh-CN" };
        var actions = TrayCommand.ClickActions(s, plugins).Select(c => c.Id).ToArray();
        Check(s.TrayClickAction == "capture" && s.TrayDoubleClickAction == "none" && actions.Contains("capture") && actions.Contains("none") &&
            actions.Contains(BundledScrollPlugin.CaptureCommand) && actions.Contains("example/test") &&
            !actions.Contains("exit") && !actions.Contains("closePins"), "single click supports enabled plugins and safe choices");
        var work = Screen.FromPoint(Cursor.Position).WorkingArea;
        var secondary = new Rectangle(-1920, -100, 1920, 1040);
        var size = new Size(450, 480);
        Check(TrayMenu.PopupLocation(new(-900, 800), size, secondary, 144) == new Point(-1125, 311),
            "Hidden tray: center above click on a scaled secondary monitor");
        Check(TrayMenu.PopupLocation(new(-5, 970), size, secondary, 144) == new Point(-450, 460),
            "Bottom taskbar: keep the menu inside the work area");
        Check(TrayMenu.PopupLocation(new(-1920, -110), size, secondary, 144) == secondary.Location,
            "Top taskbar: open below and clamp to the left edge");
        string? last = null;
        TrayMenu Show(string name)
        {
            var menu = TrayMenu.Create(s, plugins, id => last = id);
            menu.ShowAt(new Point(work.Left + 100, work.Top + 30));
            var until = Environment.TickCount64 + 180;
            do { Application.DoEvents(); Thread.Sleep(5); } while (Environment.TickCount64 < until);
            using var image = new Bitmap(menu.Width, menu.Height);
            menu.DrawToBitmap(image, menu.ClientRectangle);
            image.Save(Path.Combine(AppContext.BaseDirectory, "tray-" + name + ".png"));
            Check(menu.Visible && work.Contains(menu.Bounds), $"menu fits {menu.Bounds}");
            foreach (ToolStripItem item in menu.Items)
                Check(item.Visible && menu.ClientRectangle.Contains(item.Bounds), $"visible {item.Name} {item.Bounds} in {menu.Size}");
            var exit = (ToolStripMenuItem)menu.Items["exit"]!;
            Check(!exit.HasDropDownItems && exit.Bounds.Top == menu.Items["preferences"]!.Bounds.Top
                && exit == menu.Items[menu.Items.Count - 1] && exit.Bounds.Width > 0, "Exit is a direct bottom-right command");
            Check(FluentIcons.HasIcon("power") && exit.Width == (int)Math.Round(38 * menu.DeviceDpi / 96f),
                "Power uses the shared compact button width");
            Check(menu.ShowItemToolTips && exit.ToolTipText == UiText.T("退出") && exit.AccessibleName == exit.ToolTipText,
                "Icon-only Exit retains its localized tooltip and accessible name");
            Check(menu.Items["more"] is not ToolStripMenuItem more || !more.DropDownItems.ContainsKey("exit"),
                "Exit is never duplicated under More");
            return menu;
        }
        using (var menu = Show("default"))
        {
            Check(menu.Items.ContainsKey("sniplite.scroll-capture/capture") && menu.Items.ContainsKey("sniplite.screen-recorder/record")
                && !menu.Items.ContainsKey("example/test") && !menu.Items.ContainsKey("translate"), "default commands");
            Check(menu.Items["preferences"]!.Bounds.Top == menu.Items["more"]!.Bounds.Top
                && menu.Items["crop"]!.Bounds.Top == menu.Items["capture"]!.Bounds.Top, "footer and split buttons share rows");
            Check(menu.Top > work.Top + 30, $"Open below a click near the top: {menu.Bounds}");
            menu.Close();
            var anchor = new Point(work.Left + work.Width / 2, work.Bottom - 48);
            menu.ShowAt(anchor);
            Application.DoEvents();
            Check(menu.Visible && menu.Left + menu.Width / 2 == anchor.X && menu.Bottom < anchor.Y
                && work.Contains(menu.Bounds), $"Reopen above {anchor}: {menu.Bounds}");
            var split = (ToolStripMenuItem)menu.Items["crop"]!;
            split.ShowDropDown();
            Application.DoEvents();
            Check(split.DropDown.Visible && split.DropDownItems.Count == 2, "secondary actions open");
            split.DropDownItems["custom"]!.PerformClick();
            Check(last == "custom", "secondary command dispatch");
        }
        s.TrayShortcutHints = false;
        using (var menu = Show("no-hints"))
        {
            var rows = menu.Items.OfType<ToolStripMenuItem>();
            Check(rows.Concat(rows.SelectMany(r => r.DropDownItems.OfType<ToolStripMenuItem>()))
                .All(i => string.IsNullOrEmpty(i.ShortcutKeyDisplayString)), "no key labels on tray commands or submenus");
            Check(TrayContext.TrayTip(s) == $"SnipLite {AppInfo.Version}" && s.Hints.Pin && s.CaptureHotkey == Keys.F1,
                "tray hover keeps name and version without changing bindings or pin preferences");
        }
        s.TrayShortcutHints = true;
        s.TrayMenuVisibility = new() { ["example/test"] = true, ["capture"] = false, ["translate"] = true,
            ["help"] = false, ["exit"] = false, ["restart"] = false, ["plugins"] = false };
        using (AppTheme.Override(true))
        using (var menu = Show("custom"))
        {
            Check(!menu.Items.ContainsKey("capture") && menu.Items.ContainsKey("crop") && menu.Items.ContainsKey("example/test")
                && menu.Items.ContainsKey("translate") && !menu.Items.ContainsKey("more"), "independent overrides");
            menu.Items["example/test"]!.PerformClick();
            Check(last == "example/test", "plugin command dispatch");
        }
        var path = Path.Combine(Path.GetTempPath(), $"tray-{Guid.NewGuid():N}.json");
        try
        {
            s.TrayClickAction = BundledScrollPlugin.CaptureCommand;
            s.TrayDoubleClickAction = "history";
            s.SaveTo(path);
            var saved = AppSettings.LoadFrom(path);
            Check(saved.TrayDoubleClickAction == "history" && saved.TrayClickAction == s.TrayClickAction && !TrayCommand.ClickActions(saved, null)
                .Any(c => c.Id == saved.TrayClickAction), "missing plugin does not redirect a saved click to another command");
            Check(saved.TrayMenuVisibility.OrderBy(k => k.Key).SequenceEqual(s.TrayMenuVisibility.OrderBy(k => k.Key))
                && HotkeyDefinitions.GlobalBindings(saved)[nameof(s.CaptureHotkey)] == Keys.F1,
                "visibility survives restart without changing global bindings");
        }
        finally { File.Delete(path); }
        s.TrayMenuVisibility = TrayCommand.All(s, plugins).ToDictionary(c => c.Id, _ => false);
        using (var menu = Show("minimal"))
        {
            Check(menu.Items.Count == 2 && menu.Items.ContainsKey("preferences"), "fixed commands always reachable");
            menu.Items["exit"]!.PerformClick();
            Check(last == "exit", "one click dispatches Exit");
        }
        s.TrayMenuVisibility.Clear();
        s.EnhancedTrayMenu = false;
        using (var menu = Show("legacy"))
            Check(!menu.Items.ContainsKey("crop") && menu.Items.ContainsKey("capture"), "old compact preference preserved");
        s.EnhancedTrayMenu = true;
        s.InterfaceFontSize = 14;
        foreach (var language in LanguageService.Languages)
        {
            LanguageService.Configure(language.Code);
            using var menu = Show(language.Code);
            Check(menu.Items["more"]!.Bounds.Top == menu.Items["preferences"]!.Bounds.Top, "localized footer fits");
        }
        s.InterfaceFontSize = AppSettings.DefaultInterfaceFontSize;
        using var form = new PreferencesForm(s, 0, plugins);
        form.Show();
        form.SelectSubPage(1, 2);
        Application.DoEvents();
        var switches = Descendants(form).OfType<FluentToggle>().ToArray();
        Check(!switches.Any(t => t.Text == UiText.T("退出")), "Exit cannot be hidden in preferences");
        Check(switches.Length == TrayCommand.All(s, plugins).Count() && !switches.Single(t => t.Text == "测试插件").Checked,
            "preferences mirror available commands");
        using var screenshot = new Bitmap(form.Width, form.Height);
        form.DrawToBitmap(screenshot, new Rectangle(Point.Empty, screenshot.Size));
        screenshot.Save(Path.Combine(AppContext.BaseDirectory, "tray-settings.png"));
    }
}
