using System.Net.Http;

namespace SnipLite;

internal sealed partial class PreferencesForm
{
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal Func<Task<(string Tag, Version Version)>> CheckRelease { get; init; } = ReleaseUpdates.CheckAsync;

    // The page is rebuilt on navigation or language changes. Only the form owns the operation.
    private string? _updateTag;
    private string _updateMessage = "";
    private bool _checkingRelease;
    private CancellationTokenSource? _download;
    private InstallerProgress _installerProgress;
    private event Action? UpdateChanged;
    private event Action<InstallerProgress>? ProgressChanged;

    private void BuildUpdate()
    {
        Row("当前版本", MakeStatic(AppInfo.Version));
        Row("发布版本", MakeWebLink(AppInfo.ReleasesUrl));
        var status = MakeStatic("");
        status.Name = "updateStatus";
        var check = new FluentButton();
        var download = new FluentButton();
        StyleButton(check, "检查更新");
        StyleButton(download, "下载安装包");
        Row("检查更新", check, download);
        Row("更新状态", status);
        var progress = new InstallerProgressBar { Name = "updateProgress", Height = Font.Height + Px(12) };
        var row = AddSettingRow("下载进度", "save", null, true, [progress]);

        void RefreshUpdate()
        {
            check.Enabled = !_checkingRelease && _download is null;
            download.Enabled = _updateTag is not null && _download?.IsCancellationRequested != true;
            download.Text = download.AccessibleName = UiText.T(_download is null ? "下载安装包" : "取消", _s.DisplayLanguage);
            var message = UiText.T(_updateMessage, _s.DisplayLanguage);
            status.Text = _updateMessage == "发现新版本" ? $"{message} {_updateTag}" : message;
            row.Visible = _updateTag is not null;
            progress.ShowProgress(_installerProgress);
        }
        UpdateChanged += RefreshUpdate;
        ProgressChanged += progress.ShowProgress;
        row.Disposed += (_, _) =>
        {
            UpdateChanged -= RefreshUpdate;
            ProgressChanged -= progress.ShowProgress;
        };
        RefreshUpdate();

        check.Click += async (_, _) => await CheckUpdateAsync();
        download.Click += async (_, _) =>
        {
            if (_download is not null)
            {
                _download.Cancel();
                UpdateChanged?.Invoke();
                return;
            }
            if (_updateTag is null) return;
            using var dialog = new SaveFileDialog
            {
                FileName = ReleaseUpdates.InstallerName(_updateTag), Filter = "Windows installer|*.exe", AddExtension = true
            };
            if (dialog.ShowDialog(this) == DialogResult.OK) await DownloadUpdateAsync(dialog.FileName);
        };
    }

    private async Task CheckUpdateAsync()
    {
        _checkingRelease = true;
        _updateTag = null;
        _installerProgress = default;
        _updateMessage = "正在检查更新…";
        UpdateChanged?.Invoke();
        try
        {
            var latest = await CheckRelease();
            var current = Version.Parse(AppInfo.Version.Split('-')[0]);
            if (latest.Version > current || latest.Version == current && AppInfo.Version.Contains('-'))
                _updateTag = latest.Tag;
            _updateMessage = _updateTag is null ? "已是最新版本" : "发现新版本";
        }
        catch (Exception ex)
        {
            AppLog.Write("检查更新失败", ex);
            _updateMessage = "检查更新失败，请重试";
        }
        finally
        {
            _checkingRelease = false;
            UpdateChanged?.Invoke();
        }
    }

    internal async Task DownloadUpdateAsync(string destination, HttpClient? client = null)
    {
        if (_updateTag is null || _download is not null) return;
        using var cancellation = new CancellationTokenSource();
        _download = cancellation;
        _installerProgress = default;
        _updateMessage = "正在下载安装包…";
        UpdateChanged?.Invoke();
        var progress = new Progress<InstallerProgress>(value =>
        {
            if (_download != cancellation || cancellation.IsCancellationRequested || IsDisposed) return;
            _installerProgress = value;
            if (!value.Verifying)
            {
                ProgressChanged?.Invoke(value);
                return;
            }
            _updateMessage = "正在校验安装包…";
            UpdateChanged?.Invoke();
        });
        try
        {
            var bytes = await ReleaseUpdates.DownloadAsync(_updateTag, destination, progress, cancellation.Token, client);
            _installerProgress = new(bytes, bytes);
            _updateMessage = "已保存安装包，请退出 SnipLite 后运行安装程序";
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            _installerProgress = default;
            _updateMessage = "发现新版本";
        }
        catch (Exception ex)
        {
            AppLog.Write("下载更新失败", ex);
            _installerProgress = default;
            _updateMessage = "下载失败，请重试";
        }
        finally
        {
            _download = null;
            UpdateChanged?.Invoke();
        }
    }

    private sealed class InstallerProgressBar : Control
    {
        private double _fraction;
        private string _amount = "";
        private string _percent = "";

        internal InstallerProgressBar()
        {
            AccessibleRole = AccessibleRole.ProgressBar;
            TabStop = false;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        internal void ShowProgress(InstallerProgress value)
        {
            static string SizeText(long bytes) => bytes < 1048576 ? $"{bytes / 1024d:0.#} KB" : $"{bytes / 1048576d:0.0} MB";
            _fraction = value.Total is > 0 ? Math.Min(1, (double)value.Bytes / value.Total.Value) : 0;
            _percent = value.Total is > 0 ? $"{(int)Math.Min(100, value.Bytes * 100d / value.Total.Value)}%"
                : value.Bytes == 0 ? "0%" : "";
            _amount = value.Total is > 0 ? $"{SizeText(value.Bytes)} / {SizeText(value.Total.Value)}"
                : value.Bytes > 0 ? SizeText(value.Bytes) : "";
            Text = $"{_amount} {_percent}".Trim();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var palette = AppTheme.Current;
            var scale = DeviceDpi / 96f;
            var bar = new RectangleF(0, Height - 5 * scale, Width, 4 * scale);
            FluentDrawing.Surface(e.Graphics, bar, 2 * scale, palette.Border);
            bar.Width *= (float)_fraction;
            FluentDrawing.Surface(e.Graphics, bar, 2 * scale, palette.Accent);

            var text = new Rectangle(0, 0, Width, Font.Height);
            const TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;
            TextRenderer.DrawText(e.Graphics, _percent, Font, text, palette.Text, flags | TextFormatFlags.Right);
            text.Width -= TextRenderer.MeasureText(e.Graphics, _percent, Font).Width;
            if (text.Width > 0)
                TextRenderer.DrawText(e.Graphics, _amount, Font, text, palette.Muted, flags | TextFormatFlags.EndEllipsis);
        }
    }
}
