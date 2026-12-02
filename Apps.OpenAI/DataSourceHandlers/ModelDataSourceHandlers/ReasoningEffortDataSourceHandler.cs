using System.Collections.Generic;
using Blackbird.Applications.Sdk.Common.Dictionaries;
using Blackbird.Applications.Sdk.Common.Dynamic;

namespace Apps.OpenAI.DataSourceHandlers.ModelDataSourceHandlers;

public class ReasoningEffortDataSourceHandler : IStaticDataSourceItemHandler
{
    public IEnumerable<DataSourceItem> GetData()
    {
        return
        [
            new("none", "None"),
            new("minimal", "Minimal"),
            new("low", "Low"),
            new("medium", "Medium"),
            new("high", "High"),
            new("xhigh", "Extra high"),
            new("max", "Maximum")
        ];
    }
}