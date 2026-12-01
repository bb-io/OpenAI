using System.Collections.Generic;
using Blackbird.Applications.Sdk.Common.Dictionaries;
using Blackbird.Applications.Sdk.Common.Dynamic;

namespace Apps.OpenAI.DataSourceHandlers;

public class VoiceDataSourceHandler : IStaticDataSourceItemHandler
{
    public IEnumerable<DataSourceItem> GetData()
    {
        return new List<DataSourceItem>
        {
            new("alloy", "Alloy"),
            new("ash", "Ash"),
            new("ballad", "Ballad"),
            new("cedar", "Cedar"),
            new("coral", "Coral"),
            new("echo", "Echo"),
            new("fable", "Fable"),
            new("marin", "Marin"),
            new("nova", "Nova"),
            new("onyx", "Onyx"),
            new("sage", "Sage"),
            new("shimmer", "Shimmer"),
            new("verse", "Verse"),
        };
    }
}