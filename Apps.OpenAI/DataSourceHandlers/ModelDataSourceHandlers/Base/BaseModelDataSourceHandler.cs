using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Apps.OpenAI.Api;
using Apps.OpenAI.Dtos;
using Blackbird.Applications.Sdk.Common;
using Blackbird.Applications.Sdk.Common.Dynamic;
using Blackbird.Applications.Sdk.Common.Invocation;

namespace Apps.OpenAI.DataSourceHandlers.ModelDataSourceHandlers.Base;

public abstract class BaseModelDataSourceHandler(InvocationContext invocationContext)
    : BaseInvocable(invocationContext), IAsyncDataSourceItemHandler
{
    protected abstract Func<string, bool> ModelIdFilter { get; }
    
    protected virtual IEnumerable<string> PriorityModels => Enumerable.Empty<string>();

    protected virtual IEnumerable<ModelDto> SortModels(IEnumerable<ModelDto> models) => models;

    public async Task<IEnumerable<DataSourceItem>> GetDataAsync(DataSourceContext context, CancellationToken cancellationToken)
    {
        var client = new OpenAiUniversalClient(InvocationContext.AuthenticationCredentialsProviders);
        var models = await client.GetModelsAsync();

        var filteredModels = models
            .Where(model => ModelIdFilter(model.Id))
            .Where(model => context.SearchString == null || model.Id.Contains(context.SearchString, StringComparison.OrdinalIgnoreCase))
            .ToList();

        var orderedModels = SortModels(filteredModels)
            .Select(model => new DataSourceItem(model.Id, model.Id))
            .ToList();

        var priorityModels = PriorityModels.ToList();
        var priorityItems = priorityModels
            .Where(id => orderedModels.Any(m => m.Value == id))
            .Select(id => new DataSourceItem(id, id));
        
        var otherItems = orderedModels
            .Where(item => !priorityModels.Contains(item.Value));

        return priorityItems.Concat(otherItems).Distinct();
    }
}
