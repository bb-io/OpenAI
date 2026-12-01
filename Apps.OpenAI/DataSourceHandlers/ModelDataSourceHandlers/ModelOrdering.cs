#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Apps.OpenAI.Dtos;
using Apps.OpenAI.Models;

namespace Apps.OpenAI.DataSourceHandlers.ModelDataSourceHandlers;

public static class ModelOrdering
{
    // Preferred models first, aliases before snapshots, then newest first.
    public static IReadOnlyList<ModelDto> PreferredFirst(IEnumerable<ModelDto> models, Func<OpenAiModel, bool> isPreferred)
        => models
            .Select(model => new { Model = model, Info = new OpenAiModel(model.Id) })
            .OrderBy(x => isPreferred(x.Info) ? 0 : 1)
            .ThenBy(x => x.Info.IsAnySnapshot() ? 1 : 0)
            .ThenByDescending(x => x.Model.Created)
            .ThenBy(x => x.Model.Id, StringComparer.OrdinalIgnoreCase)
            .Select(x => x.Model)
            .ToList();
}
