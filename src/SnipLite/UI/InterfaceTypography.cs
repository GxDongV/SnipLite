using Microsoft.Win32;

namespace SnipLite;

internal readonly record struct InterfaceTypography(string Family, float Points, float TextScale = 1f)
{
    internal static InterfaceTypography Default => new(AppSettings.DefaultInterfaceFont, AppSettings.DefaultInterfaceFontSize);

    internal static InterfaceTypography FromSettings(AppSettings? settings)
    {
        var scale = 1f;
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Accessibility");
            if (key?.GetValue("TextScaleFactor") is int percent)
                scale = Math.Clamp(percent, 100, 225) / 100f;
        }
        catch (Exception error) when (error is UnauthorizedAccessException or System.Security.SecurityException or IOException) { }

        return new(settings?.InterfaceFont ?? AppSettings.DefaultInterfaceFont,
            settings?.InterfaceFontSize ?? AppSettings.DefaultInterfaceFontSize, scale);
    }

    internal Font CreateSettingsFont() => new(Family, Math.Max(10.5f, Points) * TextScale);

    internal Font CreateFont() => new(Family, Points * TextScale);
    internal Font CreatePixelFont(float dpiScale) => new(Family, Points * TextScale * dpiScale * (96f / 72f), GraphicsUnit.Pixel);
}
