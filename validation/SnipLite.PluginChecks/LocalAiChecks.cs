using SnipLite;

namespace SnipLiteChecks;

internal static partial class Program
{
    // Opt-in only. No saved settings or API keys are read. Pass a known local model.
    private static async Task LocalAiChecks(string address, string model)
    {
        var config = new AiConnection("", model, address);
        var models = await AiProviders.ListModelsAsync(AiProviders.Compatible, config, null, default).ConfigureAwait(false);
        Check(models.Contains(model, StringComparer.OrdinalIgnoreCase), "model is available locally");
        foreach (var ai in new[] { AiProviders.Compatible, AiProviders.Find(TranslationProviderKind.Ollama)! })
        {
            var page = ai != AiProviders.Compatible;
            string[] lines = page ? ["Save file", "Cancel", "Retry in {0} seconds"] : ["你好", "保存文件"];
            var service = new AiTranslationProvider(ai, null, config, Console.WriteLine);
            var translated = await service.TranslatePageAsync(string.Join("\n", lines), lines, "auto",
                page ? "zh-CN" : "en", default).ConfigureAwait(false);
            Console.WriteLine(string.Join(" | ", translated.Results.Select(item => item.Text)));
            Check(translated.Missing == 0 && translated.Results.Length == lines.Length, "all numbered segments translated");
            Check(page ? translated.Results[0].Text.Contains("保存") && translated.Results[1].Text.Contains("取消")
                    && translated.Results[2].Text.Contains("{0}")
                : translated.Results[0].Text.Contains("hello", StringComparison.OrdinalIgnoreCase)
                    && translated.Results[1].Text.Contains("save", StringComparison.OrdinalIgnoreCase),
                "sample translations match their source positions");
        }
        Console.WriteLine($"PASS: {_checks} local AI checks.");
    }
}
