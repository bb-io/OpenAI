#nullable enable

using System.Collections.Generic;
using System.Linq;
using Apps.OpenAI.Dtos;
using Apps.OpenAI.Models;

namespace Apps.OpenAI.DataSourceHandlers.ModelDataSourceHandlers;

public static class SpeechModelOrdering
{
    // Realtime and audio chat models also speak, but /audio/speech rejects them.
    private static readonly string[] ExcludedTokens = ["live", "realtime", "audio"];

    public static bool IsSpeechModel(string modelId)
    {
        var model = new OpenAiModel(modelId);

        return model.ContainsAny("tts") && !model.ContainsAny(ExcludedTokens);
    }

    // Models that follow instructions come first.
    public static IReadOnlyList<ModelDto> Sort(IEnumerable<ModelDto> models)
        => ModelOrdering.PreferredFirst(
            models,
            model => SpeechModelCapabilities.For(model.Id).SupportsInstructions);

    public static string? SelectDefaultModel(IEnumerable<ModelDto> models)
        => Sort(models.Where(model => IsSpeechModel(model.Id))).FirstOrDefault()?.Id;
}
