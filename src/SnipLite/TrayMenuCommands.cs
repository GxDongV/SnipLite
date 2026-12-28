using SnipLite.Plugins;

namespace SnipLite;

internal enum TrayGroup { Main, Capture, Pins, Plugins, Recognition, System, More }

// Settings and the live menu share stable IDs. Labels and plugin icons can change at runtime.
internal sealed record TrayCommand(string Id, string Title, string Icon, TrayGroup Group,
    Keys Key = Keys.None, bool DefaultVisible = true, Image? Artwork = null)
{
    internal bool Visible(AppSettings settings) =>
        settings.TrayMenuVisibility.GetValueOrDefault(Id, DefaultVisible);

    // Left-click actions are independent of menu visibility and global shortcut bindings.
    internal static IEnumerable<TrayCommand> ClickActions(AppSettings settings, PluginManager? plugins)
    {
        foreach (var command in All(settings, plugins))
            if (command.Group is TrayGroup.Main or TrayGroup.Capture or TrayGroup.Recognition or TrayGroup.Plugins
                || command.Id is "togglePins" or "plugins")
                yield return command;
        yield return new("preferences", "首选项", "gear", TrayGroup.System);
        yield return new("none", "无", "", TrayGroup.System);
    }

    internal static IEnumerable<TrayCommand> All(AppSettings s, PluginManager? plugins)
    {
        yield return new("capture", "截屏", "capture", TrayGroup.Main, s.CaptureHotkey);
        yield return new("pin", "贴图 / 恢复贴图", "pin", TrayGroup.Main, s.PinHotkey);
        yield return new("history", "截屏历史", "history", TrayGroup.Main);
        yield return new("copy", HotkeyDefinitions.QuickCopyLabel, "copy-exit", TrayGroup.Capture, s.CopyCaptureHotkey, s.EnhancedTrayMenu);
        yield return new("custom", "自定义截屏…", "crop", TrayGroup.Capture, s.CustomCaptureHotkey, s.EnhancedTrayMenu);
        yield return new("togglePins", "隐藏 / 显示所有贴图", "eye", TrayGroup.Pins, s.TogglePinsHotkey);
        yield return new("mouse", "恢复所有贴图鼠标操作", "cursor-through", TrayGroup.Pins);
        yield return new("group", "切换到另一贴图分组", "group-switch", TrayGroup.Pins, s.SwitchGroupHotkey, s.EnhancedTrayMenu);
        yield return new("restore", "恢复历史贴图", "pin-history", TrayGroup.Pins, DefaultVisible: s.EnhancedTrayMenu);
        yield return new("closePins", "关闭全部贴图", "close-all", TrayGroup.Pins, DefaultVisible: s.EnhancedTrayMenu);
        if (plugins is not null)
        {
            static int Priority(string id) => id switch
            {
                BundledScrollPlugin.CaptureCommand => 0,
                "sniplite.screen-recorder/record" => 1,
                _ => 2
            };
            foreach (var command in plugins.Commands.OrderBy(c => Priority(c.Id)))
            {
                var standard = Priority(command.Id) < 2;
                yield return new(command.Id, command.Title.Get(Localization.LanguageService.CurrentLanguage),
                    "plugin", TrayGroup.Plugins, plugins.Hotkey(command.Id), standard, command.Icon);
            }
        }
        yield return new("ocr", "文字识别", "ocr", TrayGroup.Recognition, s.OcrHotkey);
        yield return new("qr", "二维码识别", "qr", TrayGroup.Recognition, s.QrHotkey);
        yield return new("translate", "截图翻译", "translate", TrayGroup.Recognition, s.TranslationHotkey, false);
        yield return new("quickOcr", HotkeyDefinitions.QuickOcrLabel, "ocr-copy", TrayGroup.Recognition, s.QuickOcrHotkey, false);
        yield return new("keys", "全局快捷键", "keyboard", TrayGroup.System);
        yield return new("plugins", "管理插件…", "plugin", TrayGroup.System);
        yield return new("help", "帮助", "about", TrayGroup.More);
        yield return new("restart", "重新启动", "update", TrayGroup.More);
    }
}

internal sealed partial class PreferencesForm
{
    private bool IsTrayMenuPage => _selected == InterfaceTab && _subPages[InterfaceTab] == 2;

    private void TrayMenuPage()
    {
        Section("托盘菜单", () => { });
        _sectionProperties.Add(nameof(_s.TrayMenuVisibility));
        _sectionProperties.Add(nameof(_s.EnhancedTrayMenu));
        HintText("仅控制托盘右键菜单的显示，不影响快捷键和插件。首选项和退出始终显示。");
        foreach (var group in TrayCommand.All(_s, _plugins).GroupBy(item => item.Group))
        {
            var name = group.Key switch
            {
                TrayGroup.Main => "常规",
                TrayGroup.Capture => "截屏选项",
                TrayGroup.Pins => "贴图管理",
                TrayGroup.Plugins => "插件",
                TrayGroup.Recognition => "识别与翻译",
                TrayGroup.System => "控制",
                _ => "更多操作"
            };
            Section(name, () =>
            {
                foreach (var item in group)
                    Check(item.Title, item.Visible(_s), visible =>
                        Change(() =>
                        {
                            if (visible == item.DefaultVisible) _s.TrayMenuVisibility.Remove(item.Id);
                            else _s.TrayMenuVisibility[item.Id] = visible;
                        }), item.Icon, item.Artwork);
            });
        }
    }
}
