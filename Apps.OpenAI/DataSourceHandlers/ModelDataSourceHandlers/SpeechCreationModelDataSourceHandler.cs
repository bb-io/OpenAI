using System;
using System.Collections.Generic;
using Apps.OpenAI.DataSourceHandlers.ModelDataSourceHandlers.Base;
using Apps.OpenAI.Dtos;
using Blackbird.Applications.Sdk.Common.Invocation;

namespace Apps.OpenAI.DataSourceHandlers.ModelDataSourceHandlers;

public class SpeechCreationModelDataSourceHandler(InvocationContext invocationContext)
    : BaseModelDataSourceHandler(invocationContext)
{
    protected override Func<string, bool> ModelIdFilter => SpeechModelOrdering.IsSpeechModel;

    protected override IEnumerable<ModelDto> SortModels(IEnumerable<ModelDto> models)
        => SpeechModelOrdering.Sort(models);
}