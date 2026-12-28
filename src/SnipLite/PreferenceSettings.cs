using System.Text.Json.Serialization;

namespace SnipLite;

internal enum CaptureAction { Copy, Pin, QuickSave, None }
internal enum AutoSaveRetentionMode { KeepAll, Count, Days }
internal enum SnipCompletion { Edit, CopyAndEdit, CopyAndExit }
internal enum OcrCompletion { Show, Copy, CopyAndExit }
internal enum PointerGesture { None, LeftDoubleClick, MiddleClick, RightClick, LeftClick }
internal sealed record MouseBinding(Keys Modifiers, PointerGesture Gesture);

internal sealed partial class AppSettings
{
    internal const int MaxAutoSaveCount = 100000;
    internal const int MaxAutoSaveDays = 3650;
    public AutoSaveRetentionMode AutoSaveRetention { get; set; }
    public int AutoSaveKeepCount { get; set; } = 20;
    public int AutoSaveKeepDays { get; set; } = 30;

    public string DisplayLanguage { get; set; } = Localization.LanguageService.SystemDefault;
    public bool StartAsAdministrator { get; set; }
    public bool AutoBackup { get; set; } = true;
    public bool KeepResponsive { get; set; } = true;
    // Retained for older profiles that opted out of the extended commands.
    public bool EnhancedTrayMenu { get; set; } = true;
    public string TrayClickAction { get; set; } = "capture";
    public string TrayDoubleClickAction { get; set; } = "none";
    public Dictionary<string, bool> TrayMenuVisibility { get; set; } = new(StringComparer.Ordinal);
    public HashSet<string> HiddenToolbarButtons { get; set; } = new(StringComparer.Ordinal);
    public HashSet<string> ImageToolbarPlugins { get; set; } = new(StringComparer.Ordinal);
    public string[] ToolbarButtonOrder { get; set; } = [];
    public string LogLevel { get; set; } = "Normal";
    internal const string DefaultInterfaceFont = "Microsoft YaHei UI";
    internal const float DefaultInterfaceFontSize = 10;
    public string InterfaceFont { get; set; } = DefaultInterfaceFont;
    public float InterfaceFontSize { get; set; } = DefaultInterfaceFontSize;
    public string TrayIconStyle { get; set; } = "Auto";
    public string CustomTrayIcon { get; set; } = "";
    public bool ColorHex { get; set; }
    public bool ColorHideHash { get; set; }
    public bool ColorUppercase { get; set; } = true;
    // Keep the original per-surface keys so older profiles retain their choices.
    public bool ShowShortcutHints { get; set; } = true;
    public bool CaptureShortcutHints { get; set; } = true;
    public bool MagnifierHints { get; set; } = true;
    public bool ToolbarShortcutHints { get; set; } = true;
    public bool PinMenuShortcuts { get; set; } = true;
    public bool TrayShortcutHints { get; set; } = true;
    public bool RecognitionShortcutHints { get; set; } = true;
    public bool PluginShortcutHints { get; set; } = true;
    internal ShortcutHints Hints => new(this);
    public bool AutoMagnifier { get; set; } = true;
    public int CaptureBorderWidth { get; set; } = 1;
    public int CaptureMaskColor { get; set; } = Color.Black.ToArgb();
    public bool CaptureAnchors { get; set; } = true;
    public int CaptureAnchorColor { get; set; } = Color.White.ToArgb();
    public bool ShowMagnifierReticle { get; set; } = true;
    public bool MagnifierMask { get; set; } = true;
    public bool MagnifierBorder { get; set; } = true;
    public bool MagnifierAnchors { get; set; }
    public bool KeepSelectionAspectRatio { get; set; }
    public bool DetectWindows { get; set; } = true;
    public bool DetectElements { get; set; } = true;
    public bool HideOnePixelHint { get; set; } = true;
    public bool CaptureCursor { get; set; }
    public bool DisableCursorCapture { get; set; }
    public bool ExitCaptureOnDeactivate { get; set; }
    public bool CloseCaptureAfterSave { get; set; } = true;
    public int HistoryImageLimit { get; set; } = 20;
    private int? _pinHistoryLimit;
    public int PinHistoryLimit
    {
        get => _pinHistoryLimit ?? HistoryImageLimit;
        set => _pinHistoryLimit = value;
    }
    public string CaptureSound { get; set; } = "";
    public bool SoundOnCopy { get; set; } = false;
    public bool SoundOnSave { get; set; } = false;
    public bool DisableCaptureWheel { get; set; }
    public bool ConfirmEscape { get; set; }
    public bool IgnoreInjectedCopy { get; set; } = true;
    public bool BlockLeftWindows { get; set; }
    public bool BlockRightWindows { get; set; }
    public CaptureAction DoubleClickAction { get; set; } = CaptureAction.Copy;
    public bool DoubleClickExit { get; set; } = true;
    public CaptureAction MiddleClickAction { get; set; } = CaptureAction.Pin;
    public bool MiddleClickExit { get; set; } = true;
    public CaptureAction EnterAction { get; set; } = CaptureAction.Copy;
    public bool EnterExit { get; set; } = true;
    internal CaptureAction ToolbarEnterAction =>
        !EnterExit && EnterAction is CaptureAction.Copy or CaptureAction.Pin ? CaptureAction.None : EnterAction;
    public bool PreferTranslationComparison { get; set; }
    public OcrCompletion CaptureOcrCompletion { get; set; }
    public bool PinAutoOcr { get; set; } = true;
    public bool PinDirectTextSelection { get; set; } = true;
    public Keys PinTextModifier { get; set; } = Keys.Control;
    internal bool CanSelectPinText(Keys modifiers) =>
        modifiers == (PinDirectTextSelection ? Keys.None : PinTextModifier);

    // Keep both on-disk keys compatible with previous releases. The UI and capture code use one choice.
    public bool CopyAfterCapture { get; set; } = true;
    public bool CopyAndExitAfterCapture { get; set; }

    [JsonIgnore]
    public SnipCompletion AfterSelection
    {
        get => CopyAndExitAfterCapture ? SnipCompletion.CopyAndExit
            : CopyAfterCapture ? SnipCompletion.CopyAndEdit : SnipCompletion.Edit;
        set
        {
            CopyAfterCapture = value == SnipCompletion.CopyAndEdit;
            CopyAndExitAfterCapture = value == SnipCompletion.CopyAndExit;
        }
    }

    public bool PinShadow { get; set; } = true;
    public int PinShadowColor { get; set; } = Color.Black.ToArgb();
    public int PinMaxSize { get; set; } = 12000;
    public int ThumbnailWidth { get; set; } = 75;
    public int ThumbnailHeight { get; set; } = 75;
    public bool PinAtCapturePosition { get; set; } = true;
    public bool PinWheelZoom { get; set; } = true;
    public bool PinZoomAtCursor { get; set; } = true;
    public bool PinSmoothScaling { get; set; } = true;
    public bool ThumbnailAcceptReset { get; set; } = true;
    public bool PinTranslucentFlash { get; set; } = true;
    public bool FlashOnGroupSwitch { get; set; } = true;
    public bool KeepOriginalOnDrag { get; set; } = true;
    public bool FlashNewPin { get; set; } = true;
    public bool ActivateNewPin { get; set; } = true;
    public bool TextToImage { get; set; } = true;
    public bool IgnoreHtml { get; set; }
    public int TextImageMargin { get; set; } = 15;
    public int TextImageMaxWidth { get; set; } = 900;
    public string TextImageFont { get; set; } = "Microsoft YaHei UI";
    public float TextImageFontSize { get; set; } = 11;
    public int TextImageBackground { get; set; } = Color.White.ToArgb();
    public int TextImageForeground { get; set; } = Color.Black.ToArgb();
    public bool RememberImageExtension { get; set; } = true;
    public string LastImageExtension { get; set; } = ".png";
    public string QuickSaveDirectory { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "SnipLite");
    public bool CaptureBitmapClipboard { get; set; } = true;
    public bool PinBitmapClipboard { get; set; }
    public bool CopyImageAsFile { get; set; }
    public Keys CaptureHotkey { get; set; } = Keys.F1;
    public Keys CopyCaptureHotkey { get; set; } = Keys.None;
    public Keys CustomCaptureHotkey { get; set; } = Keys.None;
    public Keys PinHotkey { get; set; } = Keys.F3;
    public Keys TogglePinsHotkey { get; set; } = Keys.None;
    public Keys SwitchGroupHotkey { get; set; } = Keys.None;
    public Keys MouseThroughHotkey { get; set; } = Keys.None;
    [JsonIgnore] internal Keys RegisteredMouseThroughHotkey { get; set; }
    public Keys CopyCoordinatesHotkey { get; set; } = Keys.Control | Keys.Shift | Keys.C;
    public Keys TranslationHotkey { get; set; } = Keys.Control | Keys.Alt | Keys.T;
    public Keys QuickOcrHotkey { get; set; } = Keys.None;
    public Keys OcrHotkey { get; set; } = Keys.Control | Keys.Alt | Keys.O;
    public Keys QrHotkey { get; set; } = Keys.Control | Keys.Alt | Keys.Q;
    public Keys PinZoomModifiers { get; set; } = Keys.None;
    public Keys PinOpacityModifiers { get; set; } = Keys.Control;
    public MouseBinding PinCloseMouse { get; set; } = new(Keys.None, PointerGesture.LeftDoubleClick);
    public MouseBinding PinResetMouse { get; set; } = new(Keys.None, PointerGesture.MiddleClick);
    public MouseBinding PinThumbnailMouse { get; set; } = new(Keys.Shift, PointerGesture.LeftDoubleClick);
    public MouseBinding PinCopyTextMouse { get; set; } = new(Keys.Shift, PointerGesture.RightClick);
    [JsonIgnore] public Dictionary<string, string> HotkeyErrors { get; } = new();
    [JsonIgnore] internal int? RegisteredHotkeyCount { get; set; }

    public Font CreateInterfaceFont() => new(InterfaceFont, InterfaceFontSize);
    public string FormatColor(Color color, bool? hex = null)
    {
        if (!(hex ?? ColorHex)) return $"RGB({color.R}, {color.G}, {color.B})";
        var format = ColorUppercase ? "X2" : "x2";
        return (ColorHideHash ? "" : "#") + color.R.ToString(format) + color.G.ToString(format) + color.B.ToString(format);
    }
    private void NormalizePreferences()
    {
        if (string.IsNullOrWhiteSpace(TrayClickAction)) TrayClickAction = "capture";
        if (string.IsNullOrWhiteSpace(TrayDoubleClickAction)) TrayDoubleClickAction = "none";
        TrayMenuVisibility = new(TrayMenuVisibility ?? [], StringComparer.Ordinal);
        HiddenToolbarButtons = new(HiddenToolbarButtons ?? [], StringComparer.Ordinal);
        ImageToolbarPlugins = new(ImageToolbarPlugins ?? [], StringComparer.Ordinal);
        ToolbarButtonOrder = (ToolbarButtonOrder ?? []).Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal).ToArray();
        DisplayLanguage = Localization.LanguageService.NormalizePreference(DisplayLanguage);
        if (!Enum.IsDefined(OcrEngine)) OcrEngine = OcrEngineKind.SimdPaddle;
        if (!Enum.IsDefined(OcrModel)) OcrModel = OcrModelKind.Tiny;
        TranslationSourceLanguage = TranslationLanguages.Normalize(TranslationSourceLanguage, allowAuto: true, "en");
        TranslationTargetLanguage = TranslationLanguages.Normalize(TranslationTargetLanguage, allowAuto: false, "zh-CN");
        // Older versions allowed both boxes to be checked. Exit had priority.
        if (CopyAndExitAfterCapture) CopyAfterCapture = false;
        if (!Enum.IsDefined(CaptureOcrCompletion)) CaptureOcrCompletion = OcrCompletion.Show;
        if (PinTextModifier is not (Keys.Control or Keys.Alt or Keys.Shift)) PinTextModifier = Keys.Control;
        if (!Enum.IsDefined(TranslationProvider)) TranslationProvider = TranslationProviderKind.Bing;
        InterfaceFontSize = Math.Clamp(InterfaceFontSize, 7, 24);
        TextImageFontSize = Math.Clamp(TextImageFontSize, 6, 100);
        TextImageMargin = Math.Clamp(TextImageMargin, 0, 200);
        TextImageMaxWidth = Math.Clamp(TextImageMaxWidth, 100, 12000);
        CaptureBorderWidth = Math.Clamp(CaptureBorderWidth, 1, 10);
        PinMaxSize = Math.Clamp(PinMaxSize, 100, 20000);
        ThumbnailWidth = Math.Clamp(ThumbnailWidth, 20, 1000);
        ThumbnailHeight = Math.Clamp(ThumbnailHeight, 20, 1000);
        HistoryImageLimit = Math.Clamp(HistoryImageLimit, 0, 100);
        PinHistoryLimit = Math.Clamp(PinHistoryLimit, 0, 100);
        if (!Enum.IsDefined(AutoSaveRetention)) AutoSaveRetention = AutoSaveRetentionMode.KeepAll;
        AutoSaveKeepCount = Math.Clamp(AutoSaveKeepCount, 1, MaxAutoSaveCount);
        AutoSaveKeepDays = Math.Clamp(AutoSaveKeepDays, 1, MaxAutoSaveDays);
        if (string.IsNullOrWhiteSpace(QuickSaveDirectory)) QuickSaveDirectory = new AppSettings().QuickSaveDirectory;
        if (string.IsNullOrWhiteSpace(InterfaceFont)) InterfaceFont = "Microsoft YaHei UI";
        if (string.IsNullOrWhiteSpace(TextImageFont)) TextImageFont = "Microsoft YaHei UI";
    }
}
