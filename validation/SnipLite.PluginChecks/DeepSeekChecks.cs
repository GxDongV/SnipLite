using System.Net;
using System.Net.Http;
using System.Text.Json;
using SnipLite;
using SnipLite.Localization;

namespace SnipLiteChecks;

internal static partial class Program
{
    private sealed class DeepSeekStub : HttpMessageHandler
    {
        internal int Calls;
        internal string Answer = """{"2":"Save file","1":"Hello"}""";
        internal string Reason = "stop";
        internal int Status = 200;
        internal string Input = "";
        internal bool Hold, Custom;
        internal TaskCompletionSource<bool> Release = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Interlocked.Increment(ref Calls);
            var endpoint = Custom ? "https://test.invalid/api/v1/chat/completions" : "https://api.deepseek.com/chat/completions";
            Check(request.RequestUri?.AbsoluteUri == endpoint
                && request.Method == HttpMethod.Post && request.Headers.Authorization?.ToString() == (Custom ? "Bearer alternate" : "Bearer dummy-secret"),
                "fixed endpoint and authorization");
            var body = await request.Content!.ReadAsStringAsync(token);
            using var json = JsonDocument.Parse(body);
            var root = json.RootElement;
            var messages = root.GetProperty("messages");
            Check(!body.Contains("dummy-secret") && root.GetProperty("model").GetString() == (Custom ? "example/model" : "deepseek-flash")
                && root.GetProperty("response_format").GetProperty("type").GetString() == "json_object"
                && (Custom ? !root.TryGetProperty("thinking", out _) : root.GetProperty("thinking").GetProperty("type").GetString() == "disabled")
                && (!root.TryGetProperty("stream", out var stream) || !stream.GetBoolean())
                && (Custom || root.GetProperty("max_tokens").GetInt32() > 0) && messages.GetArrayLength() == 2
                && messages[0].GetProperty("content").GetString()!.Contains("""{"1":"hello"}"""), "JSON mode and approved prompt");
            Input = messages[1].GetProperty("content").GetString()!;
            if (Hold) await Release.Task.ConfigureAwait(false);
            if (Status == -1) throw new HttpRequestException("dummy-secret");
            if (Status == -2) throw new TaskCanceledException();
            var data = Status == 200 ? JsonSerializer.Serialize(new
            {
                id = "test", created = 12345678, model = "deepseek-flash", @object = "chat.completion",
                choices = new[] { new { index = 0, finish_reason = Reason, message = new { role = "assistant", content = Answer } } }
            }) : "dummy-secret";
            return new HttpResponseMessage((HttpStatusCode)Status) { Content = new StringContent(data) };
        }
    }

    private static void DeepSeekChecks()
    {
        using var stub = new DeepSeekStub();
        using var client = new HttpClient(stub);
        var credentials = new AiConnection("dummy-secret", AiProviders.DeepSeek.Models[0], AiProviders.DeepSeek.BaseUrl!);
        var diagnostics = new List<string>();
        var provider = new AiTranslationProvider(AiProviders.DeepSeek, client, credentials, diagnostics.Add);
        PageTranslation Translate() => provider.TranslatePageAsync("你好\n保存文件", ["你好", "保存文件"], "auto", "en", default)
            .GetAwaiter().GetResult();
        var valid = stub.Answer;
        var result = Translate();
        Check(stub.Calls == 1 && result.Missing == 0 && result.Results.Select(x => x.Text).SequenceEqual(["Hello", "Save file"]),
            "one POST and reversed keys map to their source positions");
        Check(diagnostics.Single().Contains("status=complete segments=2 valid=2 elapsedMs="), "safe per-request summary");
        using (var data = JsonDocument.Parse(stub.Input))
        {
            var page = data.RootElement;
            Check(page.EnumerateObject().Count() == 4 && page.GetProperty("context").GetString() == "你好\n保存文件"
                && page.GetProperty("segments").GetProperty("2").GetString() == "保存文件"
                && page.GetProperty("source").GetString() == "auto" && page.GetProperty("target").GetString() == "en",
                "only text, IDs and languages in data");
        }
        var partial = AiPageTranslation.Parse("""{"1":"X","1":"Y","2":"OK","3":"  ","4":"lost","5":true,"99":"?"}""",
            ["A", "B", "C", "{0}", "E", "F"]);
        Check(partial.Missing == 5 && partial.Results.Select(x => x.Text).SequenceEqual(["A","OK","C","{0}","E","F"]),
            "duplicates, invalid types, blank values, lost placeholders and missing IDs preserve source");
        foreach (var (status, reason, answer) in new[] {
            (401, "stop", valid), (402, "stop", valid), (429, "stop", valid), (503, "stop", valid),
            (-1, "stop", valid), (-2, "stop", valid), (200, "length", valid), (200, "content_filter", valid),
            (200, "stop", " "), (200, "stop", "{") })
        {
            stub.Status = status;
            stub.Answer = answer;
            stub.Reason = reason;
            int before = stub.Calls;
            try { Translate(); Check(false, "expected rejection"); }
            catch (InvalidOperationException ex)
            {
                Check(stub.Calls == before + 1 && !ex.Message.Contains("dummy-secret")
                    && (status <= 0 || status == 200 || ex.Message.Contains(status.ToString())), "one failed request with safe error");
            }
        }

        Check(diagnostics.Count == stub.Calls && diagnostics.Any(x => x.Contains("status=http-429"))
            && diagnostics.Any(x => x.Contains("status=truncated")) && diagnostics.All(x =>
                !x.Contains("dummy-secret") && !x.Contains("你好") && !x.Contains("Hello")), "failure metadata excludes payload and secrets");
        stub.Answer = valid;
        foreach (var invalid in new[] { "http://test.invalid", "https://test.invalid?key=123",
            "https://user@test.invalid", "https://test.invalid/chat/completions", "file:///C:/test" })
            Check(!AiProvider.TryEndpoint(invalid, out _), "invalid base URL");
        var custom = new AiConnection("alternate", "example/model", "https://test.invalid/api/v1");
        Check(!AiProviders.DeepSeek.Valid(custom) && AiProviders.Compatible.Valid(custom), "fixed preset cannot be redirected");
        stub.Custom = true;
        var compatible = new AiTranslationProvider(AiProviders.Compatible, client, custom);
        Check(compatible.TranslatePageAsync("你好\n保存文件", ["你好", "保存文件"], "auto", "en", default)
            .GetAwaiter().GetResult().Missing == 0, "compatible model uses the same translation contract");
        stub.Custom = false;
        int previous = stub.Calls;
        using var host = new Form { StartPosition = FormStartPosition.Manual, Location = new Point(-20000, -20000), Size = new Size(850, 550) };
        var session = new ImageTranslation(new AppSettings { TranslationProvider = TranslationProviderKind.DeepSeek },
            1, InterfaceTypography.Default, () => { }, () => Task.CompletedTask, provider);
        host.Controls.Add(session.Panel);
        host.Show();
        Task Run(params string[] lines) => session.StartAsync(() => new Bitmap(200, 90), (_, _) =>
            Task.FromResult(OcrDocument.FromCharacters(lines.Select((line, index) =>
                new RecognizedCharacter(line, new RectangleF(0, index * 30, 160, 14), index == 0 ? "" : Environment.NewLine)))));
        void Wait(Task task)
        {
            var deadline = Environment.TickCount64 + 4000;
            while (!task.IsCompleted && Environment.TickCount64 < deadline) { Application.DoEvents(); Thread.Sleep(2); }
            Check(task.IsCompletedSuccessfully, "page request settled");
        }
        Wait(Run());
        Check(stub.Calls == previous, "no OCR text produces no request");
        stub.Hold = true;
        var stale = Run("old");
        stub.Hold = false;
        Wait(Run("Open", "Open"));
        stub.Release.SetResult(true);
        Wait(stale);
        var mode = typeof(TranslationPanel).GetMethod("SelectMode", CaptureMembers)!;
        mode.Invoke(session.Panel, [true]);
        mode.Invoke(session.Panel, [false]);
        Check(session.Panel.ResultText == "Hello" + Environment.NewLine + "Save file"
            && session.Layer != null && stub.Calls == previous + 2, "distinct IDs for duplicate text, ignored stale result and no view-switch requests");
        session.Close();

        var language = LanguageService.CurrentLanguage;
        LanguageService.Configure("zh-CN");
        string path = Path.Combine(AppContext.BaseDirectory, $"test-{Guid.NewGuid():N}.dat");
        var store = new TranslatorSecretStore<AiConnection>(path, "test");
        try
        {
            using var preferences = new PreferencesForm(new AppSettings { DisplayLanguage = "zh-CN" });
            preferences.Show();
            foreach (bool saved in new[] { false, true })
            {
                using var timer = new System.Windows.Forms.Timer { Interval = 200 };
                var before = stub.Calls;
                timer.Tick += (_, _) =>
                {
                    timer.Stop();
                    var dialog = Application.OpenForms.OfType<FluentDialog>().Single();
                    try
                    {
                        var fields = Descendants(dialog).ToArray();
                        var key = fields.OfType<TextBox>().Single();
                        var test = fields.OfType<FluentButton>().Single(x => x.Text == "测试翻译");
                        Check(key.UseSystemPasswordChar, "API key field uses password masking");
                        Check(key.Text.Length == 0, "saved API key is not inserted into the input");
                        Check(test.Enabled == saved, $"test enabled only for the saved configuration (saved={saved})");
                        Check(key.PlaceholderText == (saved ? "••••••••••••" : ""), "only saved keys have a fixed mask");
                        using var image = new Bitmap(dialog.ClientSize.Width, dialog.ClientSize.Height);
                        RenderDialog(dialog, image);
                        if (saved)
                        {
                            var area = dialog.RectangleToClient(key.RectangleToScreen(key.ClientRectangle));
                            var background = image.GetPixel(area.Right - 2, area.Top + area.Height / 2);
                            var ink = Enumerable.Range(0, area.Width).Count(x => Enumerable.Range(0, area.Height)
                                .Any(y => image.GetPixel(area.Left + x, area.Top + y) != background));
                            Check(ink > 12 && ink < area.Width / 2, "saved key mask visible on reopen");
                        }
                        else key.Text = credentials.Key;
                        test.PerformClick();
                        Check(stub.Calls == before + 1 && fields.OfType<Label>().Any(x => x.Text.Contains("你好  →  Hello")),
                            "manual translation test uses one request");
                        image.Save(Path.Combine(AppContext.BaseDirectory, "deepseek-" + saved + ".png"));
                        if (saved) dialog.DialogResult = DialogResult.Cancel;
                        else ((Button)dialog.AcceptButton!).PerformClick();
                    }
                    finally { if (dialog.DialogResult == DialogResult.None) dialog.DialogResult = DialogResult.Cancel; }
                };
                timer.Start();
                var confirmed = typeof(PreferencesForm).GetMethod("ShowAiDialog", CaptureMembers)!
                    .Invoke(preferences, [AiProviders.DeepSeek, store.Load(), store, client]);
                Check((saved ? confirmed == null : confirmed is true) && stub.Calls == before + 1, "no network on save or cancel");
                Check(store.Load()?.Key == credentials.Key && !System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(path)).Contains(credentials.Key),
                    "encrypted round trip");
            }
            using var local = new System.Windows.Forms.Timer { Interval = 240 };
            local.Tick += (_, _) =>
            {
                local.Stop();
                var dialog = Application.OpenForms.OfType<FluentDialog>().Single();
                try
                {
                    var fields = Descendants(dialog).ToArray();
                    var address = fields.OfType<TextBox>().Single(t => t.AccessibleName == "Base URL");
                    var model = fields.OfType<TextBox>().Single(t => t.AccessibleName == "Model ID");
                    var fetch = fields.OfType<FluentButton>().Single(t => t.Text == "获取模型");
                    var save = (Button)dialog.AcceptButton!;
                    Check(address.Text == "http://127.0.0.1:11434/v1" && fetch.Enabled && !save.Enabled, "Ollama starts with loopback and no key");
                    model.Text = "qwen";
                    Check(save.Enabled, "local models can be saved without a key");
                    using var shot = new Bitmap(dialog.ClientSize.Width, dialog.ClientSize.Height);
                    RenderDialog(dialog, shot);
                    shot.Save(Path.Combine(AppContext.BaseDirectory, "ollama.png"));
                    address.Text = "https://example.invalid/v1";
                    Check(!save.Enabled && !fetch.Enabled, "local preset refuses remote address");
                }
                finally { dialog.DialogResult = DialogResult.Cancel; }
            };
            local.Start();
            typeof(PreferencesForm).GetMethod("ShowAiDialog", CaptureMembers)!
                .Invoke(preferences, [AiProviders.Find(TranslationProviderKind.Ollama), null, store, client]);
            using var edit = new System.Windows.Forms.Timer { Interval = 200 };
            edit.Tick += (_, _) =>
            {
                edit.Stop();
                var dialog = Application.OpenForms.OfType<FluentDialog>().Single();
                try
                {
                    var fields = Descendants(dialog).OfType<TextBox>().ToArray();
                    var key = fields.Single(x => x.UseSystemPasswordChar);
                    var endpoint = fields.Single(x => x.AccessibleName == "Base URL");
                    var save = (Button)dialog.AcceptButton!;
                    Check(save.Enabled && key.Text == "", "existing API key can be reused at its saved endpoint");
                    endpoint.Text = "https://second.invalid/v1";
                    Check(!save.Enabled && key.Text == "" && key.PlaceholderText == "", "changing endpoint unbinds previous credential and mask");
                    key.Text = "new";
                    Check(save.Enabled, "new credential enables save");
                    using var image = new Bitmap(dialog.Width, dialog.Height);
                    dialog.DrawToBitmap(image, dialog.ClientRectangle);
                    image.Save(Path.Combine(AppContext.BaseDirectory, "compatible.png"));
                }
                finally { dialog.DialogResult = DialogResult.Cancel; }
            };
            edit.Start();
            typeof(PreferencesForm).GetMethod("ShowAiDialog", CaptureMembers)!
                .Invoke(preferences, [AiProviders.Compatible, custom, store, client]);
        }
        finally { store.Save(null); LanguageService.Configure(language); }
        Check(!File.Exists(path), "forget saved secrets");
    }
}
