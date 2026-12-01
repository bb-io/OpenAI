#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Apps.OpenAI.Dtos;
using Apps.OpenAI.Models;

namespace Apps.OpenAI.DataSourceHandlers.ModelDataSourceHandlers;

public static class TranscriptionModelOrdering
{
    private const string RecommendedFamily = "gpt-transcribe";

    // Live and realtime models (gpt-live-transcribe, gpt-realtime-whisper) only work in streaming sessions.
    private static readonly string[] ExcludedTokens = ["live", "realtime"];

    public static bool IsTranscriptionModel(string modelId)
    {
        var model = new OpenAiModel(modelId);

        return (model.ContainsAny("transcribe") || model.NormalizedId.StartsWith("whisper", StringComparison.Ordinal)) &&
               !model.ContainsAny(ExcludedTokens);
    }

    public static IReadOnlyList<ModelDto> Sort(IEnumerable<ModelDto> models)
        => ModelOrdering.PreferredFirst(
            models,
            model => model.GetFamilyKey().StartsWith(RecommendedFamily, StringComparison.Ordinal));

    // Diarization changes the output shape and drops prompts, so it is only used when chosen explicitly.
    public static string? SelectDefaultModel(IEnumerable<ModelDto> models)
        => Sort(models.Where(model => IsTranscriptionModel(model.Id)))
            .FirstOrDefault(model => !TranscriptionModelCapabilities.For(model.Id).IsDiarization)
            ?.Id;
}
