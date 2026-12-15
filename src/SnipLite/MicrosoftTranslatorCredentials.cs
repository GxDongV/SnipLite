namespace SnipLite;

internal sealed class MicrosoftTranslatorCredentials(string key, string region)
{
    public string Key { get; } = key;
    public string Region { get; } = region;

    private static readonly TranslatorSecretStore<MicrosoftTranslatorCredentials> Store =
        new("microsoft-translator.dat", "无法读取微软翻译密钥，请在首选项中重新配置。");

    public static bool HasKey() => Store.HasKey();
    internal static Guid ConfigurationId => Store.ConfigurationId;
    public static MicrosoftTranslatorCredentials? Load() => Store.Load();
    public static void Save(string key, string region) =>
        Store.Save(key.Length == 0 ? null : new MicrosoftTranslatorCredentials(key, region));
}
