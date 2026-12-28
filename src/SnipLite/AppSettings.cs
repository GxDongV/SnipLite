using System.Text.Json;

namespace SnipLite;

internal sealed partial class AppSettings
{
    public string SaveDirectory { get; set; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "SnipLite");

    // Legacy OCR settings stay so older config files round-trip; nothing reads them now.
    public string OcrLanguage { get; set; } = "zh-Hans";
    public OcrEngineKind OcrEngine { get; set; } = OcrEngineKind.SimdPaddle;
    public OcrModelKind OcrModel { get; set; } = EnhancedOcrModel.DefaultModel;
    public string TranslationSourceLanguage { get; set; } = "en";
    public string TranslationTargetLanguage { get; set; } = "zh-CN";
    public TranslationProviderKind TranslationProvider { get; set; } = TranslationProviderKind.Bing;

    /// <summary>Alpha of the dimming mask over the frozen desktop (0-200).</summary>
    public int MaskOpacity { get; set; } = 110;

    /// <summary>Magnifier scale in physical pixels (2-16).</summary>
    public int MagnifierZoom { get; set; } = 10;

    /// <summary>Full-screen guides for picking, resizing and inspecting a region.</summary>
    public bool ShowCrosshair { get; set; } = true;

    /// <summary>Pinned images keep their own zoom; this is the opacity they open with.</summary>
    public int PinOpacityPercent { get; set; } = 100;

    /// <summary>Every capture is written to <see cref="SaveDirectory"/> automatically.</summary>
    public bool AutoSave { get; set; }

    public bool HotkeysEnabled { get; set; } = true;

    /// <summary>Snipaste's file name pattern: $yyyy$, $MM$ … or a plain timestamp.</summary>
    public string FileNamePattern { get; set; } = "SnipLite_$yyyy-MM-dd_HH-mm-ss$";

    public int JpegQuality { get; set; } = 92;

    /// <summary>Theme colour for the annotation bar: active band, border, selection ring.</summary>
    public int AccentArgb { get; set; } = AnnotationBar.DefaultAccent.ToArgb();

    /// <summary>Master switch for transient notifications, independent of key hints.</summary>
    public bool ShowToast { get; set; } = true;
    public bool CopyToast { get; set; } = true;
    public bool ColorToast { get; set; } = true;
    public bool SaveAsToast { get; set; } = true;
    public bool QuickSaveToast { get; set; } = true;
    public bool PinToast { get; set; } = true;
    public bool RecognitionToast { get; set; } = true;
    public bool ConfigurationToast { get; set; } = true;
    public bool ErrorToast { get; set; } = true;
    public bool HotkeyConflictToast { get; set; } = true;

    /// <summary>Mirror of the HKCU Run entry; applied by <see cref="Startup"/>.</summary>
    public bool StartWithWindows { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public Color Accent
    {
        get => Color.FromArgb(AccentArgb | unchecked((int)0xFF000000));
        set => AccentArgb = value.ToArgb();
    }

    private static string Dir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SnipLite");

    private static string LocationFile => Path.Combine(Dir, "settings-location.txt");
    public static string FilePath
    {
        get
        {
            try { if (File.Exists(LocationFile)) return Path.GetFullPath(File.ReadAllText(LocationFile).Trim()); }
            catch { }
            return Path.Combine(Dir, "settings.json");
        }
    }

    public void MoveConfiguration(string path)
    {
        path = Path.GetFullPath(path);
        SaveTo(path);
        Directory.CreateDirectory(Dir);
        File.WriteAllText(LocationFile, path);
    }
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private static readonly object SaveLock = new();
    internal string? RecoveryNotice { get; private set; }

    public static AppSettings Load() => LoadFrom(FilePath);

    internal static AppSettings LoadFrom(string path)
    {
        var primary = TryLoad(path);
        if (primary is not null) return primary;
        var backup = TryLoad(path + ".bak");
        if (backup is not null)
        {
            backup.RecoveryNotice = "无法读取主配置，已从备份恢复设置。";
            return backup;
        }
        var defaults = new AppSettings().Normalized();
        if (File.Exists(path) || File.Exists(path + ".bak"))
            defaults.RecoveryNotice = "无法读取配置和备份，正在使用默认设置。";
        return defaults;
    }

    private static AppSettings? TryLoad(string path)
    {
        if (!File.Exists(path)) return null;
        try { return ReadSettings(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Write("无法读取配置文件", ex);
            return null;
        }
    }

    private static AppSettings? ReadSettings(string path)
    {
        var json = File.ReadAllText(path);
        try
        {
            return JsonSerializer.Deserialize<AppSettings>(json)?.Normalized();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Keep values the UI can produce but the engine cannot survive.</summary>
    private AppSettings Normalized()
    {
        MaskOpacity = Math.Clamp(MaskOpacity, 0, 200);
        MagnifierZoom = Math.Clamp(MagnifierZoom, 2, 16);
        PinOpacityPercent = Math.Clamp(PinOpacityPercent, 10, 100);
        JpegQuality = Math.Clamp(JpegQuality, 30, 100);
        NormalizePreferences();

        if (string.IsNullOrWhiteSpace(SaveDirectory)) SaveDirectory = new AppSettings().SaveDirectory;
        if (string.IsNullOrWhiteSpace(FileNamePattern)) FileNamePattern = new AppSettings().FileNamePattern;
        if ((AccentArgb & 0x00FFFFFF) == 0) AccentArgb = AnnotationBar.DefaultAccent.ToArgb();

        return this;
    }

    public static AppSettings Reset() => new();

    /// <summary>Overwrite this instance in place so every holder sees the reset values.</summary>
    public void CopyFrom(AppSettings other)
    {
        foreach (var property in typeof(AppSettings).GetProperties().Where(p => p.CanWrite &&
                     p.GetCustomAttributes(typeof(System.Text.Json.Serialization.JsonIgnoreAttribute), true).Length == 0))
            property.SetValue(this, property.GetValue(other));
    }

    /// <summary>File name for a capture, expanded from <see cref="FileNamePattern"/>.</summary>
    public string ExpandFileName(DateTime now)
    {
        var name = FileNamePattern.Replace("$yyyy-MM-dd_HH-mm-ss$", now.ToString("yyyy-MM-dd_HH-mm-ss"));
        name = name.Replace("$yyyy$", now.ToString("yyyy"))
                   .Replace("$MM$", now.ToString("MM"))
                   .Replace("$dd$", now.ToString("dd"))
                   .Replace("$HH$", now.ToString("HH"))
                   .Replace("$mm$", now.ToString("mm"))
                   .Replace("$ss$", now.ToString("ss"));

        foreach (var bad in Path.GetInvalidFileNameChars())
            name = name.Replace(bad, '_');

        return string.IsNullOrWhiteSpace(name) ? "SnipLite" : name.Trim();
    }

    public void Save()
    {
        try { SaveTo(FilePath); }
        catch (Exception ex)
        {
            AppLog.Write("无法保存设置", ex);
            Toast.Error(UiText.T("设置保存失败：") + ex.Message);
        }
    }

    internal void SaveTo(string path) => SaveTo(path, importing: false);

    private void SaveTo(string path, bool importing)
    {
        lock (SaveLock)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, JsonSerializer.Serialize(this, JsonOptions));
                if (!File.Exists(path))
                {
                    File.Move(temporary, path);
                    return;
                }
                // An unreadable file must abort the write. Only malformed JSON is quarantined.
                var previous = ReadSettings(path) is null
                    ? path + ".corrupt." + Guid.NewGuid().ToString("N")
                    : importing ? path + ".before-import.bak"
                    : AutoBackup ? path + ".bak" : null;
                File.Replace(temporary, path, previous);
            }
            finally { File.Delete(temporary); }
        }
    }
}
