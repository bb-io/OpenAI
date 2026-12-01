#nullable enable

using System;
using System.Collections.Generic;
using Blackbird.Applications.Sdk.Common.Exceptions;

namespace Apps.OpenAI.Models;

public sealed record SpeechModelCapabilities(
    bool IsKnownModel,
    bool SupportsInstructions,
    IReadOnlySet<string>? BuiltInVoices)
{
    public static readonly IReadOnlySet<string> AllBuiltInVoices = Voices(
        "alloy", "ash", "ballad", "coral", "echo", "fable", "nova", "onyx", "sage", "shimmer", "verse", "marin", "cedar");

    // tts-1 and tts-1-hd reject the newer voices.
    private static readonly IReadOnlySet<string> LegacyVoices = Voices(
        "alloy", "ash", "coral", "echo", "fable", "nova", "onyx", "sage", "shimmer");

    public static SpeechModelCapabilities For(string? modelId)
    {
        var id = modelId?.Trim().ToLowerInvariant() ?? string.Empty;

        // tts-1, tts-1-hd and their -1106 snapshots. They accept instructions but silently ignore them.
        if (id.StartsWith("tts-1", StringComparison.Ordinal))
            return new(IsKnownModel: true, SupportsInstructions: false, BuiltInVoices: LegacyVoices);

        // gpt-4o-mini-tts and its dated snapshots.
        if (id.StartsWith("gpt-", StringComparison.Ordinal) && id.Contains("-tts", StringComparison.Ordinal))
            return new(IsKnownModel: true, SupportsInstructions: true, BuiltInVoices: AllBuiltInVoices);

        // An unrecognized name, such as an Azure deployment, is sent as is and the API decides.
        return new(IsKnownModel: false, SupportsInstructions: true, BuiltInVoices: null);
    }

    public void ValidateRequest(string modelId, string voice, string? instructions)
    {
        if (!SupportsInstructions && !string.IsNullOrWhiteSpace(instructions))
        {
            throw new PluginMisconfigurationException(
                $"Instructions are not supported when using the '{modelId}' model. Use 'gpt-4o-mini-tts' instead.");
        }

        // Only built-in names are checked; anything else may be a custom voice ID.
        if (BuiltInVoices is not null &&
            AllBuiltInVoices.Contains(voice) &&
            !BuiltInVoices.Contains(voice))
        {
            throw new PluginMisconfigurationException(
                $"Voice '{voice}' is not supported when using the '{modelId}' model. " +
                $"Supported voices: {string.Join(", ", BuiltInVoices)}.");
        }
    }

    private static IReadOnlySet<string> Voices(params string[] values)
        => new HashSet<string>(values, StringComparer.OrdinalIgnoreCase);
}
