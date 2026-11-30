namespace Apps.OpenAI.Models;

public sealed record OpenAiModelCapabilities(
    bool SupportsStructuredOutput,
    int ContextTokens,
    int MaxOutputTokens)
{
    private const int ConservativeContextTokens = 128_000;
    private const int ConservativeMaxOutputTokens = 16_384;

    public static OpenAiModelCapabilities For(string? modelId)
    {
        var model = new OpenAiModel(modelId);
        var (contextTokens, maxOutputTokens) = LimitsFor(model);

        return new(
            SupportsStructuredOutput: model.SupportsStructuredOutput(),
            ContextTokens: contextTokens,
            MaxOutputTokens: maxOutputTokens);
    }

    private static (int ContextTokens, int MaxOutputTokens) LimitsFor(OpenAiModel model)
    {
        var id = model.NormalizedId;

        if (id.StartsWith("gpt-5") || id.StartsWith("gpt-6"))
        {
            return (400_000, 128_000);
        }

        if (id.StartsWith("gpt-4.1"))
        {
            return (1_047_576, 32_768);
        }

        if (model.IsOModel())
        {
            return (200_000, 100_000);
        }

        return (ConservativeContextTokens, ConservativeMaxOutputTokens);
    }
}
