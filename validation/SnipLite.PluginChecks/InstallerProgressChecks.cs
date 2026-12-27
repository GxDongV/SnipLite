using System.Net.Http;
using System.Security.Cryptography;
using SnipLite;

namespace SnipLiteChecks;

internal static partial class Program
{
    private sealed class PausedInstaller(byte[] data, bool knownLength) : MemoryStream(data)
    {
        internal readonly TaskCompletionSource Resume = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public override bool CanSeek => knownLength;
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken token = default)
        {
            if (Position >= Length / 2) await Resume.Task.WaitAsync(token);
            return await base.ReadAsync(buffer, token);
        }
    }

    private sealed class InstallerHandler(bool knownLength = true, bool corrupt = false) : HttpMessageHandler
    {
        private static readonly byte[] Package = new byte[163840];
        internal readonly PausedInstaller Body = new(Package, knownLength);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            var sum = corrupt ? new string('0', 64) : Convert.ToHexString(SHA256.HashData(Package));
            HttpContent content = request.RequestUri!.AbsolutePath.EndsWith("SHA256SUMS.txt")
                ? new StringContent($"{sum}  SnipLite-99.0.0-win-x64-setup.exe")
                : new StreamContent(Body);
            return Task.FromResult(new HttpResponseMessage { Content = content });
        }
    }

    private static void CheckInstallerProgress(PreferencesForm prefs, Action capture)
    {
        static void Pump(Func<bool> ready)
        {
            var limit = Environment.TickCount64 + 5000;
            while (!ready() && Environment.TickCount64 < limit) { Application.DoEvents(); Thread.Sleep(10); }
            Application.DoEvents();
            Check(ready(), "installer progress reached expected state");
        }

        Control Bar() => prefs.Controls.Find("updateProgress", true).Single();
        Control Status() => prefs.Controls.Find("updateStatus", true).Single();
        FluentButton Button(string title) => Descendants(prefs).OfType<FluentButton>().Single(b => b.Text == title);
        var path = Path.Combine(AppContext.BaseDirectory, $"download-{Guid.NewGuid():N}.test");
        File.WriteAllText(path, "original");
        try
        {
            var failed = new InstallerHandler(corrupt: true);
            using var badClient = new HttpClient(failed);
            failed.Body.Resume.SetResult();
            var task = prefs.DownloadUpdateAsync(path, badClient);
            Pump(() => task.IsCompleted);
            Check(Status().Text.Contains("下载失败") && Bar().Text == "0%" && Button("下载安装包").Enabled
                && File.ReadAllText(path) == "original", "failed checksum keeps original and enables retry");

            using var unknownClient = new HttpClient(new InstallerHandler(knownLength: false));
            task = prefs.DownloadUpdateAsync(path, unknownClient);
            Pump(() => Bar().Text == "80 KB");
            Check(!Bar().Text.Contains('%'), "unknown length shows downloaded bytes only");
            Button("取消").PerformClick();
            Pump(() => task.IsCompleted);
            Check(Bar().Text == "0%" && Button("下载安装包").Enabled && File.ReadAllText(path) == "original",
                "cancelled download leaves destination intact");

            var valid = new InstallerHandler();
            using var client = new HttpClient(valid);
            task = prefs.DownloadUpdateAsync(path, client);
            Pump(() => Bar().Text.Contains("50%"));
            var old = Bar();
            prefs.SelectTab(7);
            prefs.SelectTab(6);
            Application.DoEvents();
            Check(old.IsDisposed && Bar().Text == "80 KB / 160 KB 50%" && !Button("检查更新").Enabled && Button("取消").Enabled,
                "in-flight download survives rebuilding the update tab");
            capture();
            valid.Body.Resume.SetResult();
            Pump(() => task.IsCompleted);
            Check(Bar().Text.Contains("100%") && Status().Text.Contains("已保存安装包")
                && new FileInfo(path).Length == 163840 && Button("检查更新").Enabled, "verified installer saved");
            Check(!Directory.EnumerateFiles(AppContext.BaseDirectory, Path.GetFileName(path) + ".*.part").Any(),
                "no temporary download left behind");
        }
        finally { File.Delete(path); }
    }
}
