using SnipLite;
using System.Net;
using System.Net.Http;
using System.Text.Json;

namespace SnipLiteChecks;

internal static partial class Program
{
    private sealed class ProviderStub : HttpMessageHandler
    {
        internal int Calls;
        internal string? Url, Authorization, Body;
        internal bool Incomplete;
        internal string? Override;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Calls++;
            Url = request.RequestUri!.AbsoluteUri;
            Authorization = request.Headers.Authorization?.ToString();
            string result;
            if (request.Method == HttpMethod.Get)
                result = """{"object":"list","data":[{"id":"model-a","object":"model","created":12345678,"owned_by":"local"}]}""";
            else
            {
                Body = await request.Content!.ReadAsStringAsync(token);
                const string answer = """{"2":"Save file","1":"Hello"}""";
                result = Url.EndsWith("/responses") ? JsonSerializer.Serialize(new
                {
                    id = "resp_1", @object = "response", created_at = 12345678, model = "model-a",
                    status = Incomplete ? "incomplete" : "completed",
                    incomplete_details = Incomplete ? new { reason = "max_output_tokens" } : null,
                    output = new[] { new { type = "message", role = "assistant", status = "completed", id = "msg_1",
                        content = new[] { new { type = "output_text", text = answer, annotations = Array.Empty<string>() } } } }
                }) : JsonSerializer.Serialize(new
                {
                    id = "chat", @object = "chat.completion", created = 12345678, model = "model-a",
                    choices = new[] { new { index = 0, finish_reason = "stop", message = new { role = "assistant", content = answer } } }
                });
            }
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Override ?? result, System.Text.Encoding.UTF8, "application/json") };
        }
    }

    private static void AiProviderChecks()
    {
        Check(AiProviders.All.Select(p => p.Kind).Distinct().Count() == 11 && (int)TranslationProviderKind.OpenAICompatible == 5, "stable preset IDs");
        var qwen = AiProviders.Find(TranslationProviderKind.Qwen)!;
        var azure = AiProviders.Find(TranslationProviderKind.AzureOpenAI)!;
        Check(qwen.ResolveAddress("ws-test", "ap-southeast-1") == "https://ws-test.ap-southeast-1.maas.aliyuncs.com/compatible-mode/v1"
            && azure.ResolveAddress("demo") == "https://demo.openai.azure.com/openai/v1", "tenant-specific endpoints");
        var legacy = JsonSerializer.Deserialize<AiConnection>("""{"Key":"test","Model":"model-a","BaseUrl":"https://test.invalid/v1"}""");
        Check(legacy is { Responses: false } && AiProviders.Compatible.Valid(legacy), "legacy profiles keep their original protocol");
        foreach (var (ai, customResponses) in AiProviders.All.Select(a => (a, false)).Append((AiProviders.Compatible, true)))
        {
            bool responses = ai.Kind is TranslationProviderKind.OpenAI or TranslationProviderKind.AzureOpenAI
                || customResponses;
            var address = ai.BaseUrl ?? ai.LocalAddress ?? (ai.Kind switch
            {
                TranslationProviderKind.AzureOpenAI => "https://example.openai.azure.com/openai/v1",
                TranslationProviderKind.Qwen => "https://workspace.cn-beijing.maas.aliyuncs.com/compatible-mode/v1",
                _ => "https://test.invalid/api/v1"
            });
            var config = new AiConnection(ai.LocalAddress == null ? "test-key" : "", ai.Models.FirstOrDefault() ?? "model-a", address, responses);
            Check(ai.Valid(config) && !ai.Valid(new("", "x", "https://test.invalid/v1")), "credentials for " + ai.Kind);
            using var stub = new ProviderStub();
            using var client = new HttpClient(stub);
            var service = new AiTranslationProvider(ai, client, config);
            PageTranslation Translate() => service.TranslatePageAsync("你好\n保存文件", ["你好", "保存文件"], "auto", "en", default).GetAwaiter().GetResult();
            Console.WriteLine($"Validating {ai.Kind} responses={responses}");
            var result = Translate();
            Check(result.Missing == 0 && result.Results[0].Text == "Hello" && result.Results[1].Text == "Save file", "ordered results");
            Check(stub.Calls == 1 && stub.Url == address + (responses ? "/responses" : "/chat/completions")
                && stub.Authorization == "Bearer " + (ai.LocalAddress == null ? "test-key" : "local"), "endpoint, authentication, one request");
            using var document = JsonDocument.Parse(stub.Body!);
            var json = document.RootElement;
            Check(json.GetProperty("model").GetString() == config.Model && !stub.Body!.Contains("test-key"), "selected model only");
            if (ai.Kind == TranslationProviderKind.Ollama)
                Check(json.GetProperty("reasoning_effort").GetString() == "none", "Ollama avoids extra reasoning");
            var messages = json.GetProperty(responses ? "input" : "messages");
            Check(messages.GetArrayLength() == 2 && messages[0].GetProperty("role").GetString() == "system"
                && messages[1].GetProperty("role").GetString() == "user"
                && messages[1].GetProperty("content").GetString()!.Contains("你好"), "plain text prompt and user data");
            if (responses) Check(!json.GetProperty("store").GetBoolean(), "disable response storage");
            var format = responses ? json.GetProperty("text").GetProperty("format") : json.GetProperty("response_format");
            if (responses || ai.Kind is TranslationProviderKind.Claude or TranslationProviderKind.LMStudio or TranslationProviderKind.Ollama)
            {
                Check(format.GetProperty("type").GetString() == "json_schema", "schema mode");
                var spec = responses ? format : format.GetProperty("json_schema");
                var schema = spec.GetProperty("schema");
                Check(spec.GetProperty("strict").GetBoolean() && !schema.GetProperty("additionalProperties").GetBoolean()
                    && schema.GetProperty("required").GetArrayLength() == 2, "strict numbered schema");
            }
            else Check(format.GetProperty("type").GetString() == "json_object", "object mode");
            if (responses)
            {
                stub.Incomplete = true;
                try { Translate(); Check(false, "reject incomplete output"); }
                catch (InvalidOperationException) { Check(stub.Calls == 2, "no retry on incomplete response"); }
            }
            stub.Override = responses ? """{"status":"completed","output":[]}""" : """{"choices":[{}]}""";
            int before = stub.Calls;
            try { Translate(); Check(false, "reject missing message"); }
            catch (InvalidOperationException) { Check(stub.Calls == before + 1, "malformed envelope fails once"); }
            stub.Override = null;
            if (ai.LocalAddress != null)
            {
                Check(!ai.Valid(new("key", "x", "https://remote.invalid/v1")), "loopback-only preset");
                var ids = AiProviders.ListModelsAsync(ai, config, client, default).GetAwaiter().GetResult();
                Check(stub.Calls == before + 2 && stub.Url == address + "/models" && ids.SequenceEqual(["model-a"]), "explicit model discovery");
            }
        }
    }
}
