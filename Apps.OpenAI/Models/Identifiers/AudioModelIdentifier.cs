using Blackbird.Applications.Sdk.Common;
using Blackbird.Applications.Sdk.Common.Dynamic;
using Apps.OpenAI.DataSourceHandlers.ModelDataSourceHandlers;

namespace Apps.OpenAI.Models.Identifiers;

public class AudioModelIdentifier
{
    [Display("Model", Description = "Transcription model to use. Defaults to the latest recommended transcription model " +
                                    "available in your account. Ignored for Azure OpenAI, which uses the connection's deployment.")]
    [DataSource(typeof(AudioTranscriptionDataSourceHandler))]
    public string? ModelId { get; set; }
}
