using SnipLite;

namespace SnipLiteChecks;

internal static partial class Program
{
    private static void TranslationCacheChecks(bool checkLifetime)
    {
        var chunks = 0;
        var joined = TranslationChunks.TranslateAsync([("first", "  "), ("", "\r\n"), ("second", "!")],
            text => Task.FromResult(new TranslationResult(text, text == "first" ? "en" : "fr")),
            () => chunks++, default).GetAwaiter().GetResult();
        Check(chunks == 2 && joined == new TranslationResult("first  \r\nsecond!", "en"),
            "ordinary providers preserve separators, count nonempty chunks and keep the first detected language");

        // Exercise the HTTP transport with a mock handler. No DNS, account or real credentials.
        using var stub = new DeepSeekStub { Hold = true };
        using var http = new HttpClient(stub);
        var provider = new AiTranslationProvider(AiProviders.DeepSeek, http,
            new AiConnection("dummy-secret", AiProviders.DeepSeek.Models[0], AiProviders.DeepSeek.BaseUrl!));
        using var host = new Form { StartPosition = FormStartPosition.Manual, Location = new Point(-20000, -20000) };
        ImageTranslation NewPanel()
        {
            var panel = new ImageTranslation(new AppSettings { TranslationProvider = TranslationProviderKind.DeepSeek },
                1, InterfaceTypography.Default, () => { }, () => Task.CompletedTask, provider);
            host.Controls.Add(panel.Panel);
            return panel;
        }
        var first = NewPanel();
        var second = NewPanel();
        host.Show();
        static void Until(Func<bool> done)
        {
            var deadline = Environment.TickCount64 + 8000;
            while (!done() && Environment.TickCount64 < deadline) { Application.DoEvents(); Thread.Sleep(1); }
            if (!done()) throw new TimeoutException("Offline translation did not settle.");
        }
        static void Wait(Task task)
        {
            Until(() => task.IsCompleted);
            task.GetAwaiter().GetResult();
        }
        static Task Show(ImageTranslation session, int offset = 0)
        {
            var doc = OcrDocument.FromCharacters([
                new RecognizedCharacter("你好", new RectangleF(offset, 2, 80, 14), ""),
                new RecognizedCharacter("保存文件", new RectangleF(offset, 42, 80, 14), Environment.NewLine)]);
            return session.StartAsync(() => new Bitmap(200 + offset, 80), (_, _) => Task.FromResult(doc));
        }

        var waiting = Show(first);
        Until(() => stub.Calls == 1);
        for (int i = 0; i < 50; i++)
        {
            first.Close();
            Wait(waiting);
            waiting = Show(first, i);
        }
        var other = Show(second, 60);
        first.Close();
        Wait(waiting);
        stub.Release.SetResult(true);
        Wait(other);
        Check(stub.Calls == 1 && first.Layer == null && !first.Panel.Visible &&
            second.Panel.ResultText == "Hello" + Environment.NewLine + "Save file",
            "50 cancel/reopen cycles and another panel share one POST without stale rendering");
        second.Close();
        if (checkLifetime)
        {
            var elapsed = System.Diagnostics.Stopwatch.StartNew();
            void At(int second)
            {
                while (elapsed.Elapsed.TotalSeconds < second) { Application.DoEvents(); Thread.Sleep(10); }
            }
            At(12);
            TrayContext.ReleaseIdleMemory();
            At(29);
            Wait(Show(first));
            Check(stub.Calls == 1, "the warm process retains results after early memory reclamation");
            first.Close();
            At(32);
            Console.WriteLine("Reopened at 29 s and 32 s after an early heap cleanup in the same test process.");
        }
        Wait(Show(first, 80));
        Check(stub.Calls == 1 && first.Layer?.Width == 280, "warm page rendered using the current geometry");
        Console.WriteLine("50 close/reopens + second view + warm redraw: 1 mock POST.");

        stub.Release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        stub.Answer = """{"1":"Updated","2":"Save file"}""";
        var refresh = first.Panel.Controls.OfType<FluentToolbarButton>().Single(b => b.IconId == "update");
        for (var i = 0; i < 30; i++) refresh.PerformClick();
        Until(() => stub.Calls >= 2);
        other = Show(second);
        stub.Release.SetResult(true);
        Wait(other);
        Until(() => first.Panel.ResultText.StartsWith("Updated"));
        Wait(Show(second));
        Check(stub.Calls == 2 && second.Panel.ResultText.StartsWith("Updated"), "refresh replaces the warm result once");
        first.Close();
        second.Close();
        Console.WriteLine("30 refresh clicks + concurrent reopen: 1 additional mock POST.");

        var cache = new TranslationCache();
        Task<PageTranslation> Request(string text, bool force = false, CancellationToken token = default) =>
            cache.TranslateAsync(TranslationProviderKind.DeepSeek, provider, text, ["ab","c"], "auto", "en", force, _ => { }, token);
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        Check(Request("unused", token: cancelled.Token).IsCanceled && stub.Calls == 2, "no dispatch after cancellation");
        foreach (var status in new[] { 200, 401, 429, 503, -1, -2 })
        {
            stub.Status = status;
            stub.Release = new(TaskCreationOptions.RunContinuationsAsynchronously);
            int before = stub.Calls;
            string input = $"burst-{status}";
            var batch = Enumerable.Range(0, 100).Select(i => Request(input, i % 2 == 0)).ToArray();
            Until(() => stub.Calls > before);
            stub.Release.SetResult(true);
            Until(() => batch.All(t => t.IsCompleted));
            Check(stub.Calls == before + 1 && batch.All(t => status == 200
                ? t.IsCompletedSuccessfully : t.Exception?.InnerException is InvalidOperationException),
                $"100 concurrent subscribers share exactly one success or failure ({status})");
            if (status == 200) continue;
            stub.Status = 200;
            Wait(Request(input));
            Wait(Request(input));
            Check(stub.Calls == before + 2, "only a new user request can retry a failed page");
        }
        Console.WriteLine("100 simultaneous callers per outcome: 1 mock POST each for success, 401, 429, 503, network error and timeout.");
        stub.Answer = """{"1":"partial"}""";
        int count = stub.Calls;
        Wait(Request("partial"));
        stub.Answer = """{"1":"full","2":"ok"}""";
        Wait(Request("partial"));
        Wait(Request("partial"));
        Check(stub.Calls == count + 2, "partial pages do not poison the next attempt");
        stub.Release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        count = stub.Calls;
        var parallel = new Task<PageTranslation>[100];
        Parallel.For(0, parallel.Length, i => parallel[i] = Request("parallel", force: true));
        stub.Release.SetResult(true);
        Wait(Task.WhenAll(parallel));
        Check(stub.Calls == count + 1, "thread-pool callers racing to start a page share one POST");
        Console.WriteLine("100 parallel forced requests: 1 mock POST.");
        CacheBoundaries();
        using var echo = new TranslationEcho { Hold = new(TaskCreationOptions.RunContinuationsAsynchronously) };
        using var mock = new HttpClient(echo);
        var standard = new GooglePublicTranslationProvider(mock);
        var longText = new string('A', 4000);
        using var stop = new CancellationTokenSource();
        var abandoned = cache.TranslateAsync(TranslationProviderKind.Google, standard, longText, [longText],
            "en", "fr", false, _ => { }, stop.Token);
        Until(() => echo.Calls == 1);
        stop.Cancel();
        Until(() => abandoned.IsCanceled);
        echo.Hold.SetResult(true);
        var idle = Task.Delay(250);
        Until(() => idle.IsCompleted);
        Check(echo.Calls == 1, "closing the only viewer stops unsent chunks of a long paragraph");
        Console.WriteLine("Closed an in-progress 4,000-character translation: only the first mock chunk was sent.");
        CaptureTranslationReopen();
    }

    private static void CaptureTranslationReopen()
    {
        var fake = new PreviewTranslator();
        var bounds = new Rectangle(-20000, -20000, 800, 480);
        for (var pass = 0; pass < 2; pass++)
        {
            var settings = new AppSettings { DetectWindows = false, DetectElements = false, ShowCrosshair = false,
                BlockLeftWindows = false, BlockRightWindows = false, IgnoreInjectedCopy = false };
            using var form = new CaptureForm(bounds, CaptureMode.Snip, settings, bounds);
            var type = typeof(CaptureForm);
            var bitmap = (Bitmap)type.GetField("_screenshot", CaptureMembers)!.GetValue(form)!;
            using (var g = Graphics.FromImage(bitmap))
            using (var font = new Font("Arial", 42, GraphicsUnit.Pixel))
            {
                g.Clear(Color.White);
                g.DrawString("Warm capture 321", font, Brushes.Black, 50, 120);
            }
            form.Show();
            Application.DoEvents(); // OnShown sets up the preset crop.
            type.GetMethod("EnsureTranslationPanel", CaptureMembers)!.Invoke(form, null);
            var session = (ImageTranslation)type.GetField("_translation", CaptureMembers)!.GetValue(form)!;
            typeof(ImageTranslation).GetField("_translationProvider", CaptureMembers)!.SetValue(session, fake);
            var translate = type.GetMethod("TranslateSelectionAsync", CaptureMembers, Type.EmptyTypes)!;
            for (int i = 0; i < 2; i++)
            {
                var task = (Task)translate.Invoke(form, null)!;
                var deadline = Environment.TickCount64 + 30000;
                while (!task.IsCompleted && Environment.TickCount64 < deadline) { Application.DoEvents(); Thread.Sleep(5); }
                Check(task.IsCompletedSuccessfully && session.Panel.ResultText == "示例译文" && fake.Calls == 1,
                    $"F1 synthetic OCR page, window {pass}, reopen {i}, provider calls {fake.Calls}");
                type.GetMethod("CloseTranslation", CaptureMembers)!.Invoke(form, null);
            }
            form.Close();
        }
        Console.WriteLine("Two F1 windows, two translations per window: 1 mock provider call.");
    }

    private sealed class CacheProbe : IPageTranslationProvider
    {
        public Guid ConfigurationId { get; set; } = Guid.NewGuid();
        internal int Calls;
        public Task<PageTranslation> TranslatePageAsync(string context, IReadOnlyList<string> texts,
            string source, string target, CancellationToken token)
        {
            Interlocked.Increment(ref Calls);
            return Task.FromResult(new PageTranslation(texts.Select(t => new TranslationResult(t, null)).ToArray(), 0));
        }
    }

    private static void CacheBoundaries()
    {
        var probe = new CacheProbe();
        var cache = new TranslationCache();
        void Run(string context, string[]? parts = null, string source = "auto", string target = "en",
            TranslationProviderKind kind = TranslationProviderKind.DeepSeek) =>
            cache.TranslateAsync(kind, probe, context, parts ?? [context], source, target, false,
                _ => { }, default).GetAwaiter().GetResult();
        Run("abc", ["ab","c"]);
        Run("abc", ["a","bc"]);
        Run("abc", ["c","ab"]);
        Run("other", ["ab","c"]);
        Run("abc", ["ab","c"], source: "fr");
        Run("abc", ["ab","c"], target: "fr");
        Run("abc", ["ab","c"], kind: TranslationProviderKind.OpenAI);
        Run("abc", ["ab","c"]);
        Check(probe.Calls == 7, "context, ordered boundaries, languages and provider isolate warm results");
        probe.ConfigurationId = Guid.NewGuid();
        Run("abc", ["ab","c"]);
        Check(probe.Calls == 8, "configuration change bypasses old entries");
        cache = new TranslationCache(1600);
        Run("a"); Run("b"); Run("a"); Run("c"); Run("a"); Run("b");
        Check(probe.Calls == 12, "least recently used page evicted first");
        Run(new string('x', 2000)); Run(new string('x', 2000)); Run("b");
        Check(probe.Calls == 14, "oversized page skipped without evicting unrelated entries");
        cache = new TranslationCache();
        Run("b");
        Check(probe.Calls == 15, "cold cache starts empty");
    }
}
