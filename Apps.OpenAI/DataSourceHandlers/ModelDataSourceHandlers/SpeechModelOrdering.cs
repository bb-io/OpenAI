#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Apps.OpenAI.Dtos;
using Apps.OpenAI.Models;

namespace Apps.OpenAI.DataSourceHandlers.ModelDataSourceHandlers;

public static class SpeechModelOrdering
{
    // Realtime and audio chat models also speak, but /audio/speech rejects them.
    private static readonly string[] ExcludedTokens = ["live", "realtime", "audio"];

    // Older snapshots carry a month-day suffix instead of a date, such as tts-1-hd-1106.
    private static readonly Regex LegacySnapshotRegex = new(@"-\d{4}$", RegexOptions.Compiled);

    public static bool IsSpeechModel(string modelId)
    {
        var id = modelId.ToLowerInvariant();

        return id.Contains("tts") && ExcludedTokens.All(token => !id.Contains(token));
    }

    // Models that follow instructions first, aliases before dated snapshots, then newest first.
    public static IReadOnlyList<ModelDto> Sort(IEnumerable<ModelDto> models)
        => models
            .Select(model => new { Model = model, Info = new OpenAiModel(model.Id) })
            .OrderBy(x => SpeechModelCapabilities.For(x.Model.Id).SupportsInstructions ? 0 : 1)
            .ThenBy(x => x.Info.IsSnapshot() || LegacySnapshotRegex.IsMatch(x.Model.Id) ? 1 : 0)
            .ThenByDescending(x => x.Model.Created)
            .ThenBy(x => x.Model.Id, StringComparer.OrdinalIgnoreCase)
            .Select(x => x.Model)
            .ToList();

    public static string? SelectDefaultModel(IEnumerable<ModelDto> models)
        => Sort(models.Where(model => IsSpeechModel(model.Id))).FirstOrDefault()?.Id;
}
