using System.Text.Json;

namespace SnipLite;

internal sealed partial class PreferencesForm
{
    private async Task TransferConfigurationAsync(FluentButton button, bool importing)
    {
        using FileDialog dialog = importing
            ? new OpenFileDialog { CheckFileExists = true }
            : new SaveFileDialog { FileName = "SnipLite-settings.json", OverwritePrompt = true };
        dialog.Title = button.Text;
        dialog.Filter = UiText.T("JSON 配置|*.json");
        dialog.DefaultExt = "json";
        dialog.RestoreDirectory = true;
        if (dialog.ShowDialog(this) != DialogResult.OK || button.IsDisposed) return;

        using var lifetime = new CancellationTokenSource();
        void Cancel(object? sender, EventArgs e) => lifetime.Cancel();
        var page = _page;
        page.Disposed += Cancel;
        page.Enabled = false;
        try
        {
            if (!importing)
            {
                await _s.ExportConfigurationAsync(dialog.FileName, AppSettings.FilePath, lifetime.Token);
                if (!lifetime.IsCancellationRequested) Toast.Show(ToastKind.Configuration, UiText.T("已导出"));
                return;
            }

            var incoming = await _s.ReadImportAsync(dialog.FileName, lifetime.Token);
            if (lifetime.IsCancellationRequested) return;
            if (MessageBox.Show(this, UiText.T("导入后将替换当前设置并立即生效。保留本机开机启动设置，历史记录将按新上限调整。继续吗？"),
                dialog.Title, MessageBoxButtons.OKCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2)
                != DialogResult.OK || lifetime.IsCancellationRequested) return;
            ApplyImportedSettings(incoming, AppSettings.FilePath);
            Toast.Show(ToastKind.Configuration, UiText.T("配置已导入"));
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
        catch (Exception ex)
        {
            if (lifetime.IsCancellationRequested || IsDisposed || Disposing) return;
            var message = ex is JsonException ? UiText.T("请选择有效的 SnipLite JSON 配置文件。") : ex.Message;
            MessageBox.Show(this, message, dialog.Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            page.Disposed -= Cancel;
            if (!page.IsDisposed && !IsDisposed && !Disposing) page.Enabled = true;
        }
    }

    internal void ApplyImportedSettings(AppSettings incoming, string currentPath)
    {
        _s.ImportConfiguration(incoming, currentPath);
        ApplyInterfaceFont();
        Localization.LanguageService.Configure(_s.DisplayLanguage);
        Applied?.Invoke();
        // A language change already queues a rebuild of the current page.
        if (!_languageRefreshPending) ShowTab(_selected);
    }
}
