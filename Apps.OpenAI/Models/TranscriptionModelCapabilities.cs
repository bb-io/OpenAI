#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Blackbird.Applications.Sdk.Common.Exceptions;

namespace Apps.OpenAI.Models;

public sealed record TranscriptionModelCapabilities(
    bool IsKnownModel,
    bool SupportsTimestamps,
    bool SupportsPrompt,
    bool SupportsKeywords,
    bool IsDiarization)
{
    private const string WhisperFamily = "whisper-1";
    private const string DiarizationFamily = "gpt-4o-transcribe-diarize";
    private const string GptTranscribeFamily = "gpt-transcribe";

    private static readonly string[] OtherKnownFamilies = ["gpt-4o-transcribe", "gpt-4o-mini-transcribe"];

    public static TranscriptionModelCapabilities For(string? modelId)
    {
        var family = new OpenAiModel(modelId).GetFamilyKey();

        if (family == WhisperFamily)
            return new(IsKnownModel: true, SupportsTimestamps: true, SupportsPrompt: true, SupportsKeywords: false, IsDiarization: false);

        if (family.StartsWith(DiarizationFamily, StringComparison.Ordinal))
            return new(IsKnownModel: true, SupportsTimestamps: false, SupportsPrompt: false, SupportsKeywords: false, IsDiarization: true);

        // Also covers later versions such as gpt-transcribe-2, which keep the same request shape.
        if (family.StartsWith(GptTranscribeFamily, StringComparison.Ordinal))
            return new(IsKnownModel: true, SupportsTimestamps: false, SupportsPrompt: true, SupportsKeywords: true, IsDiarization: false);

        if (OtherKnownFamilies.Contains(family))
            return new(IsKnownModel: true, SupportsTimestamps: false, SupportsPrompt: true, SupportsKeywords: false, IsDiarization: false);

        // An unrecognized name, such as an Azure deployment, gets whatever the user asked for and the API decides.
        return new(IsKnownModel: false, SupportsTimestamps: true, SupportsPrompt: true, SupportsKeywords: true, IsDiarization: false);
    }

    public string ResponseFormatFor(bool timestampsRequested)
    {
        if (IsDiarization)
            return "diarized_json";

        // verbose_json is what carries word and segment timestamps.
        return SupportsTimestamps && (IsKnownModel || timestampsRequested) ? "verbose_json" : "json";
    }

    public void ValidateRequest(string modelId, string? prompt, IEnumerable<string>? timestampGranularities, IEnumerable<string>? keywords)
    {
        if (!SupportsPrompt && !string.IsNullOrWhiteSpace(prompt))
        {
            throw new PluginMisconfigurationException(
                $"Prompt parameter is not supported when using the '{modelId}' model.");
        }

        if (!SupportsTimestamps && HasValues(timestampGranularities))
        {
            throw new PluginMisconfigurationException(
                $"Timestamp granularities are not supported when using the '{modelId}' model. " +
                $"Only '{WhisperFamily}' returns word and segment timestamps.");
        }

        if (!SupportsKeywords && HasValues(keywords))
        {
            throw new PluginMisconfigurationException(
                $"Keywords are not supported when using the '{modelId}' model. Use '{GptTranscribeFamily}' instead.");
        }
    }

    private static bool HasValues(IEnumerable<string>? values)
        => values?.Any(value => !string.IsNullOrWhiteSpace(value)) == true;
}
