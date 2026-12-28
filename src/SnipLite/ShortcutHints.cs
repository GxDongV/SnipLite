namespace SnipLite;

// Only controls presentation. Leave bindings, accessibility names and user text intact.
internal readonly struct ShortcutHints(AppSettings settings)
{
    internal bool Capture => settings.ShowShortcutHints && settings.CaptureShortcutHints;
    internal bool Magnifier => settings.ShowShortcutHints && settings.MagnifierHints;
    internal bool Toolbar => settings.ShowShortcutHints && settings.ToolbarShortcutHints;
    internal bool Pin => settings.ShowShortcutHints && settings.PinMenuShortcuts;
    internal bool Tray => settings.ShowShortcutHints && settings.TrayShortcutHints;
    internal bool Recognition => settings.ShowShortcutHints && settings.RecognitionShortcutHints;
    internal bool Plugin => settings.ShowShortcutHints && settings.PluginShortcutHints;

    internal string Recognizing(bool ocr) => ocr
        ? UiText.T(Recognition ? "正在识别文字…  Esc 返回标注" : "正在识别文字…")
        : UiText.T(Recognition ? "正在识别二维码 / 条码…  Esc 取消" : "正在识别二维码 / 条码…");

    internal string TextSelection(bool hasText) => hasText
        ? UiText.T(Recognition ? "拖动选字 · Ctrl+A 全选 · Ctrl+C 复制 · Esc 返回编辑" : "拖动选字")
        : UiText.T(Recognition ? "未识别到文字，按 Esc 返回后调整选区" : "未识别到文字，请调整选区。");

    internal string TextCopied(bool all) => all
        ? UiText.T(Recognition ? "已复制全部文字 · Esc 返回标注" : "已复制全部文字")
        : UiText.T(Recognition ? "已复制选中文字，可继续划词 · Esc 返回标注" : "已复制选中文字，可继续划词");
}
