using System.Collections.Generic;
using System.Linq;
using Blackbird.Applications.Sdk.Common;
using Blackbird.Applications.Sdk.Common.Dictionaries;
using Blackbird.Applications.Sdk.Common.Dynamic;
using Blackbird.Applications.Sdk.Common.Invocation;

namespace Apps.OpenAI.DataSourceHandlers;

public class ImageSizeDataSourceHandler : IStaticDataSourceItemHandler
{
    public IEnumerable<DataSourceItem> GetData()
    {
        return new List<DataSourceItem>
        {
            new("auto", "Auto (recommended)"),
            new("1024x1024", "1024x1024 (square)"),
            new("1536x1024", "1536x1024 (landscape)"),
            new("1024x1536", "1024x1536 (portrait)"),
        };
    }
}