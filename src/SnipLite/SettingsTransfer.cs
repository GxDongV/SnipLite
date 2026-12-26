using System.Text.Json;

namespace SnipLite;

internal sealed partial class AppSettings
{
    // Import a standalone settings.json. Startup recovery (backup/defaults) must never
    // turn a failed import into a successful reset.
    internal async Task<AppSettings> ReadImportAsync(string source, CancellationToken cancellation)
    {
        var json = await File.ReadAllTextAsync(source, cancellation).ConfigureAwait(false);
        using var document = JsonDocument.Parse(json, new JsonDocumentOptions { AllowDuplicateProperties = false });
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty(nameof(CaptureHotkey), out _) || !root.TryGetProperty(nameof(PinHotkey), out _))
            throw new JsonException();

        var options = new JsonSerializerOptions(JsonOptions) { RespectNullableAnnotations = true };
        var settings = root.Deserialize<AppSettings>(options) ?? throw new JsonException();
        cancellation.ThrowIfCancellationRequested();
        settings.Normalized();
        // A different Windows account may not have the source computer's folders.
        if (!Directory.Exists(settings.SaveDirectory)) settings.SaveDirectory = SaveDirectory;
        if (!Directory.Exists(settings.QuickSaveDirectory)) settings.QuickSaveDirectory = QuickSaveDirectory;
        if (settings.CaptureSound.Length > 0 && !File.Exists(settings.CaptureSound)) settings.CaptureSound = CaptureSound;
        if (settings.TrayIconStyle == "Custom" && !File.Exists(settings.CustomTrayIcon))
        {
            settings.TrayIconStyle = TrayIconStyle;
            settings.CustomTrayIcon = CustomTrayIcon;
        }
        return settings;
    }

    internal void ImportConfiguration(AppSettings incoming, string currentPath)
    {
        // These switches mirror OS registration on this computer.
        incoming.StartWithWindows = StartWithWindows;
        incoming.StartAsAdministrator = StartAsAdministrator;

        // Commit once, before updating the object shared by the existing windows.
        incoming.SaveTo(currentPath, importing: true);
        CopyFrom(incoming);
        RecoveryNotice = null;
    }

    internal async Task ExportConfigurationAsync(string destination, string currentPath, CancellationToken cancellation)
    {
        var path = Path.GetFullPath(destination);
        var active = Path.GetFullPath(currentPath);
        if (path.Equals(active, StringComparison.OrdinalIgnoreCase) ||
            path.Equals(active + ".bak", StringComparison.OrdinalIgnoreCase) ||
            path.Equals(active + ".before-import.bak", StringComparison.OrdinalIgnoreCase) ||
            path.Equals(LocationFile, StringComparison.OrdinalIgnoreCase))
            throw new IOException(UiText.T("请选择其他文件，避免覆盖当前配置或备份。"));

        // Capture the live settings on the UI thread. A failed export must not
        // truncate the destination or move the application's configuration.
        var json = JsonSerializer.Serialize(this, JsonOptions);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await File.WriteAllTextAsync(temporary, json, cancellation).ConfigureAwait(false);
            cancellation.ThrowIfCancellationRequested();
            File.Move(temporary, path, overwrite: true);
        }
        finally { File.Delete(temporary); }
    }
}
