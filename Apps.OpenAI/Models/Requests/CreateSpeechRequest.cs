using Apps.OpenAI.DataSourceHandlers;
using Blackbird.Applications.Sdk.Common;
using Blackbird.Applications.Sdk.Common.Dictionaries;

namespace Apps.OpenAI.Models.Requests;

public class CreateSpeechRequest
{
    [Display("Input text")]
    public string InputText { get; set; }

    [Display("Voice", Description = "Voice to use. 'tts-1' and 'tts-1-hd' don't support Ballad, Verse, Marin and Cedar.")]
    [StaticDataSource(typeof(VoiceDataSourceHandler))]
    public string Voice { get; set; }

    [Display("Instructions", Description = "Controls how the text is spoken, such as accent, tone, emotion or pace. " +
                                           "Not supported when using 'tts-1' or 'tts-1-hd'.")]
    public string? Instructions { get; set; }

    [Display("Output audio name")]
    public string? OutputAudioName { get; set; }

    [Display("Response format")]
    [StaticDataSource(typeof(AudioResponseFormatDataSourceHandler))]
    public string? ResponseFormat { get; set; }

    [StaticDataSource(typeof(SpeedDataSourceHandler))]
    public float? Speed { get; set; }
}