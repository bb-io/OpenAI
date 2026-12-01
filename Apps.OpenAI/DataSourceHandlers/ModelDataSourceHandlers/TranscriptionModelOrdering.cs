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
        var id = modelId.ToLowerInvariant();

        return (id.Contains("transcribe") || id.StartsWith("whisper")) &&
               ExcludedTokens.All(token => !id.Contains(token));
    }

    // Recommended family first, aliases before dated snapshots, then newest first.
    public static IReadOnlyList<ModelDto> Sort(IEnumerable<ModelDto> models)
        => models
            .Select(model => new { Model = model, Info = new OpenAiModel(model.Id) })
            .OrderBy(x => x.Info.GetFamilyKey().StartsWith(RecommendedFamily, StringComparison.Ordinal) ? 0 : 1)
            .ThenBy(x => x.Info.IsSnapshot() ? 1 : 0)
            .ThenByDescending(x => x.Model.Created)
            .ThenBy(x => x.Model.Id, StringComparer.OrdinalIgnoreCase)
            .Select(x => x.Model)
            .ToList();

    // Diarization changes the output shape and drops prompts, so it is only used when chosen explicitly.
    public static string? SelectDefaultModel(IEnumerable<ModelDto> models)
        => Sort(models.Where(model => IsTranscriptionModel(model.Id)))
            .FirstOrDefault(model => !TranscriptionModelCapabilities.For(model.Id).IsDiarization)
            ?.Id;
}
