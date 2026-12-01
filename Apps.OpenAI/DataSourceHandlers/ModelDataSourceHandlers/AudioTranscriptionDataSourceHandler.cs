using System;
using System.Collections.Generic;
using Apps.OpenAI.DataSourceHandlers.ModelDataSourceHandlers.Base;
using Apps.OpenAI.Dtos;
using Blackbird.Applications.Sdk.Common.Invocation;

namespace Apps.OpenAI.DataSourceHandlers.ModelDataSourceHandlers;

public class AudioTranscriptionDataSourceHandler(InvocationContext invocationContext)
    : BaseModelDataSourceHandler(invocationContext)
{
    protected override Func<string, bool> ModelIdFilter => TranscriptionModelOrdering.IsTranscriptionModel;

    protected override IEnumerable<ModelDto> SortModels(IEnumerable<ModelDto> models)
        => TranscriptionModelOrdering.Sort(models);
}
