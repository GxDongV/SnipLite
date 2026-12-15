using System.Net.Http;
using System.Text;
using System.Text.Json;
using SnipLite;

namespace SnipLiteChecks;

internal static partial class Program
{
    private sealed class TranslationEcho : HttpMessageHandler
    {
        internal int Calls;
        internal TaskCompletionSource<bool>? Hold;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Interlocked.Increment(ref Calls);
            if (Hold != null) await Hold.Task.WaitAsync(token).ConfigureAwait(false);
            string json;
            if (request.Content != null)
            {
                using var body = JsonDocument.Parse(await request.Content.ReadAsStringAsync(token));
                var text = body.RootElement[0].GetProperty("Text").GetString()!;
                Check(text.Length <= 10_000, "Microsoft splits long paragraphs");
                json = JsonSerializer.Serialize(new[] { new { translations = new[] { new { text } } } });
            }
            else
            {
                var uri = request.RequestUri!;
                var text = Uri.UnescapeDataString(uri.Query.Split("&q=")[1]);
                if (uri.Host.Contains("mymemory"))
                {
                    Check(Encoding.UTF8.GetByteCount(text) <= 500, "MyMemory chunks respect UTF-8 byte boundaries");
                    json = JsonSerializer.Serialize(new { responseStatus = 200, responseData = new { translatedText = text } });
                }
                else
                {
                    Check(text.Length <= 600, "web translation chunks are bounded");
                    json = JsonSerializer.Serialize(new[] { new[] { new[] { text } } });
                }
            }
            return new HttpResponseMessage { Content = new StringContent(json) };
        }
    }

    private sealed class BlockTranslator : ITranslationProvider
    {
        internal int Calls, Active, Peak;
        public async Task<TranslationResult> TranslateAsync(string text, string source, string target, CancellationToken token,
            Action? beforeChunk = null)
        {
            Calls++;
            Peak = Math.Max(Peak, ++Active);
            await Task.Yield();
            Active--;
            token.ThrowIfCancellationRequested();
            return new TranslationResult("译" + text, "en");
        }
    }

    private static void LargeTranslationChecks()
    {
        var text = new string('a', 599) + "😀" + new string('中', 9398) + "😀 " + new string('b', 3000);
        using var echo = new TranslationEcho();
        using var client = new HttpClient(echo);
        ITranslationProvider[] providers = [new GooglePublicTranslationProvider(client),
            new MyMemoryTranslationProvider(client), new MicrosoftTranslationProvider(client, new("test", ""))];
        foreach (var provider in providers)
        {
            echo.Calls = 0;
            var translated = provider.TranslateAsync(text, "en", "zh-CN", CancellationToken.None).GetAwaiter().GetResult();
            Check(echo.Calls > 1 && translated.Text == text, $"{provider.GetType().Name} preserves long Unicode text across requests");
        }
        Check(BingWebTranslationProvider.Shared.TranslateAsync(text, "en", "en", CancellationToken.None)
            .GetAwaiter().GetResult().Text == text, "Bing accepts input over 12000 characters before dispatch");

        using var host = new Form { StartPosition = FormStartPosition.Manual, Location = new Point(-20000, -20000) };
        var translator = new BlockTranslator();
        var session = new ImageTranslation(new AppSettings(), 1, InterfaceTypography.Default,
            () => { }, () => Task.CompletedTask, translator);
        host.Controls.Add(session.Panel);
        host.Show();
        void Run(string[] lines)
        {
            var doc = OcrDocument.FromCharacters(lines.Select((line, index) =>
                new RecognizedCharacter(line, new RectangleF(0, index * 30, 150, 12), index == 0 ? "" : Environment.NewLine)));
            var task = session.StartAsync(() => new Bitmap(160, lines.Length * 30), (_, _) => Task.FromResult(doc));
            var deadline = Environment.TickCount64 + 10000;
            while (!task.IsCompleted && Environment.TickCount64 < deadline) { Application.DoEvents(); Thread.Sleep(1); }
            Check(task.IsCompletedSuccessfully && session.Panel.ResultText == string.Join(Environment.NewLine,
                lines.Select(line => "译" + line)), "large OCR result preserves every paragraph in order");
        }
        Run(Enumerable.Range(0, 140).Select(i => $"line {i % 103}").ToArray());
        Check(translator.Calls == 103 && translator.Peak == 2, "repeated blocks reuse results and requests stay bounded");
        session.Close();
        Run(Enumerable.Range(0, 140).Select(i => $"line {i % 103}").ToArray());
        Check(translator.Calls == 103, "reopening a large page reuses it as a whole");
        Run(["line 0", "line 1", "changed"]);
        Check(translator.Calls == 106, "a changed page never borrows individual lines from an older page");
        Run([text]);
        session.Close();
    }
}
