using Apps.OpenAI.DataSourceHandlers.ModelDataSourceHandlers;
using Blackbird.Applications.Sdk.Common;
using Blackbird.Applications.Sdk.Common.Dynamic;

namespace Apps.OpenAI.Models.Identifiers;

public class SpeechCreationModelIdentifier
{
    [Display("Model ID", Description = "Speech model to use. Defaults to the latest recommended speech model " +
                                       "available in your account. Ignored for Azure OpenAI, which uses the connection's deployment.")]
    [DataSource(typeof(SpeechCreationModelDataSourceHandler))]
    public string? ModelId { get; set; }
}