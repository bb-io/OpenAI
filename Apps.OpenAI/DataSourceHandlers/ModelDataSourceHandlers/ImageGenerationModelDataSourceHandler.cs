using System;
using System.Collections.Generic;
using System.Linq;
using Apps.OpenAI.DataSourceHandlers.ModelDataSourceHandlers.Base;
using Apps.OpenAI.Dtos;
using Blackbird.Applications.Sdk.Common.Invocation;

namespace Apps.OpenAI.DataSourceHandlers.ModelDataSourceHandlers;

public class ImageGenerationModelDataSourceHandler(InvocationContext invocationContext)
    : BaseModelDataSourceHandler(invocationContext)
{
    protected override Func<string, bool> ModelIdFilter => IsImageGenerationModel;

    protected override IEnumerable<ModelDto> SortModels(IEnumerable<ModelDto> models) => models
        .OrderByDescending(model => model.Created)
        .ThenBy(model => model.Id, StringComparer.OrdinalIgnoreCase);

    public static bool IsImageGenerationModel(string modelId) =>
        modelId.StartsWith("gpt-image-", StringComparison.OrdinalIgnoreCase);
}