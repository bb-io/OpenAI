using Apps.OpenAI.DataSourceHandlers;
using Blackbird.Applications.Sdk.Common;
using Blackbird.Applications.Sdk.Common.Dictionaries;
using Blackbird.Applications.Sdk.Common.Files;
using System.Collections.Generic;

namespace Apps.OpenAI.Models.Requests.Audio;

public class TranscriptionRequest
{
    public FileReference File { get; set; }

    [Display("Audio language", Description = "Language spoken in the audio. Setting it improves accuracy and speed.")]
    [StaticDataSource(typeof(IsoLanguageDataSourceHandler))]
    public string? Language { get; set; }

    [Display("Temperature")]
    [StaticDataSource(typeof(TemperatureDataSourceHandler))]
    public float? Temperature { get; set; }

    [Display("Timestamp granularities", Description = "Return word and/or segment timestamps. " +
                                                      "Only supported by models that return timestamps, such as 'whisper-1'.")]
    [StaticDataSource(typeof(TimestampGranularitiesSourceHandler))]
    public IEnumerable<string>? TimestampGranularities { get; set; }

    [Display("Prompt", Description = "Text to guide the model's style or continue a previous audio segment, should match the audio language. " +
                                     "Not supported when using 'gpt-4o-transcribe-diarize'.")]
    public string? Prompt { get; set; }

    [Display("Keywords", Description = "Words or phrases that appear in the audio, such as names, brands or domain terms, " +
                                       "to improve how they are transcribed. Only supported when using 'gpt-transcribe'.")]
    public IEnumerable<string>? Keywords { get; set; }
}