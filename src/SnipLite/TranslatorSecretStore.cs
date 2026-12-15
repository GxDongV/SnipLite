using System.Security.Cryptography;
using System.Text.Json;

namespace SnipLite;

internal sealed class TranslatorSecretStore<T>(string fileName, string readError) where T : class
{
    private readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SnipLite", fileName);

    internal bool IsConfigured => File.Exists(FilePath);
    internal Guid ConfigurationId { get; private set; } = Guid.NewGuid();

    public bool HasKey()
    {
        try { return Load() is not null; }
        catch (InvalidOperationException) { return false; }
    }

    public T? Load()
    {
        if (!File.Exists(FilePath)) return null;
        try
        {
            var bytes = ProtectedData.Unprotect(File.ReadAllBytes(FilePath), null, DataProtectionScope.CurrentUser);
            try { return JsonSerializer.Deserialize<T>(bytes); }
            finally { CryptographicOperations.ZeroMemory(bytes); }
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException or IOException or UnauthorizedAccessException)
        {
            throw new InvalidOperationException(UiText.T(readError));
        }
    }

    public void Save(T? credentials)
    {
        if (credentials is null)
        {
            if (File.Exists(FilePath)) File.Delete(FilePath);
            ConfigurationId = Guid.NewGuid();
            return;
        }

        var bytes = JsonSerializer.SerializeToUtf8Bytes(credentials);
        try
        {
            var encrypted = ProtectedData.Protect(bytes, null, DataProtectionScope.CurrentUser);
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            var temporary = FilePath + ".tmp";
            File.WriteAllBytes(temporary, encrypted);
            File.Move(temporary, FilePath, overwrite: true);
            ConfigurationId = Guid.NewGuid();
        }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }
}
