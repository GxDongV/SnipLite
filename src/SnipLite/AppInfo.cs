using System.Reflection;

namespace SnipLite;

internal static class AppInfo
{
    public const string RepositoryUrl = "https://github.com/GxDongV/SnipLite";
    public const string IssuesUrl = RepositoryUrl + "/issues";
    public const string ReleasesUrl = RepositoryUrl + "/releases";
    public const string QqGroupNumber = "1136072662";
    public const string QqGroupUrl = "https://qm.qq.com/q/BTsJrR0pl";

    public static string Version { get; } = typeof(AppInfo).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
        ?? typeof(AppInfo).Assembly.GetName().Version?.ToString(3) ?? "unknown";
}
