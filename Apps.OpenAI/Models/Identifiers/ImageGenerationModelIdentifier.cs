using Apps.OpenAI.DataSourceHandlers.ModelDataSourceHandlers;
using Blackbird.Applications.Sdk.Common;
using Blackbird.Applications.Sdk.Common.Dynamic;

namespace Apps.OpenAI.Models.Identifiers;

public class ImageGenerationModelIdentifier
{
    [Display("Model", Description =
        "Optional. If empty, the app selects the newest recommended GPT Image model available to the connection.")]
    [DataSource(typeof(ImageGenerationModelDataSourceHandler))]
    public string? ModelId { get; set; }
}