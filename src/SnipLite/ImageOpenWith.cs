using Microsoft.Win32;
using System.Runtime.InteropServices;

namespace SnipLite;

/// <summary>The current user's registration is the source of truth, including for portable copies.</summary>
internal sealed class ImageOpenWith(RegistryKey user, string executable)
{
    internal static ImageOpenWith Current { get; } = new(Registry.CurrentUser, Application.ExecutablePath);
    private const string Classes = @"Software\Classes\";
    private const string ProgId = "SnipLite.Image";
    private const string Handler = Classes + ProgId;
    private const string CommandKey = Handler + @"\shell\open\command";
    private string Command => $"\"{executable}\" --open \"%1\"";
    private static string Options(string extension) => Classes + extension + @"\OpenWithProgids";

    private string? Read(string key, string name = "")
    {
        using var item = user.OpenSubKey(key);
        return item?.GetValue(name) as string;
    }

    private bool OwnsHandler => string.Equals(Read(CommandKey), Command, StringComparison.OrdinalIgnoreCase);

    internal bool Enabled
    {
        get
        {
            try { return OwnsHandler && ImageOpen.Extensions.All(ext => Read(Options(ext), ProgId) != null); }
            catch (Exception ex) when (RegistryError(ex))
            {
                AppLog.Write("Cannot read image associations.", ex);
                return false;
            }
        }
    }

    private static bool RegistryError(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or System.Security.SecurityException;

    internal bool TrySet(bool enabled)
    {
        var rollback = new Stack<Action>();
        void Write(string path, string name, string? value)
        {
            var previous = Read(path, name);
            if (previous == value) return;
            void Apply(string? data)
            {
                using var key = data is null ? user.OpenSubKey(path, writable: true) : user.CreateSubKey(path);
                if (data is null) key?.DeleteValue(name, throwOnMissingValue: false);
                else key!.SetValue(name, data, RegistryValueKind.String);
            }
            Apply(value);
            rollback.Push(() => Apply(previous));
        }

        try
        {
            if (enabled)
            {
                Write(Handler, "", "SnipLite");
                Write(Handler + @"\DefaultIcon", "", $"\"{executable}\",0");
                Write(CommandKey, "", Command);
                foreach (var extension in ImageOpen.Extensions) Write(Options(extension), ProgId, "");
            }
            else if (OwnsHandler)
            {
                foreach (var extension in ImageOpen.Extensions) Write(Options(extension), ProgId, null);
                // A user may have separately made SnipLite the default. Keep that command usable.
                if (!ImageOpen.Extensions.Any(IsDefault)) user.DeleteSubKeyTree(Handler, throwOnMissingSubKey: false);
            }
            if (ReferenceEquals(user, Registry.CurrentUser)) SHChangeNotify(0x08000000, 0, 0, 0);
            return Enabled == enabled;
        }
        catch (Exception ex) when (RegistryError(ex))
        {
            AppLog.Write("Cannot update image associations.", ex);
            foreach (var restore in rollback)
            {
                try { restore(); }
                catch (Exception error) when (RegistryError(error)) { AppLog.Write("Cannot restore image association.", error); }
            }
            return false;
        }
    }

    private bool IsDefault(string ext) =>
        string.Equals(Read($@"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\{ext}\UserChoice", "ProgId"),
            ProgId, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(Read(Classes + ext), ProgId, StringComparison.OrdinalIgnoreCase);

    [DllImport("shell32.dll")]
    private static extern void SHChangeNotify(uint eventId, uint flags, nint item1, nint item2);
}
