using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace Apps.OpenAI.Models;

public sealed class OpenAiModel(string? modelId)
{
    private static readonly Regex SnapshotSuffixRegex = new(@"-\d{4}-\d{2}-\d{2}$", RegexOptions.Compiled);
    private static readonly Regex OModelRegex = new(@"^o\d", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex GeneralOModelRegex = new(
        @"^o\d+(?:-(?:mini|pro))?$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex GeneralGptModelRegex = new(
        @"^gpt-\d+(?:\.\d+)?o?(?:-(?:astra|sol|terra|luna|mini|nano|pro))?$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly string[] ExcludedTextModelTokens =
    [
        "audio",
        "codex",
        "dall",
        "embedding",
        "image",
        "instruct",
        "live",
        "moderation",
        "realtime",
        "search",
        "sora",
        "text-similarity",
        "transcribe",
        "tts",
        "vision",
        "whisper"
    ];

    public string Id { get; } = modelId ?? string.Empty;

    public string NormalizedId { get; } = modelId?.Trim().ToLowerInvariant() ?? string.Empty;

    public bool IsSpecified => !string.IsNullOrWhiteSpace(NormalizedId);

    public bool IsSnapshot() => SnapshotSuffixRegex.IsMatch(NormalizedId);

    public string GetFamilyKey()
    {
        var match = SnapshotSuffixRegex.Match(NormalizedId);
        return match.Success
            ? NormalizedId[..match.Index]
            : NormalizedId;
    }

    public bool IsRelevantTextModel()
    {
        if (!IsSpecified)
            return false;

        if (NormalizedId == "chat-latest" || NormalizedId.Contains("chat-latest"))
            return false;

        return ExcludedTextModelTokens.All(token => !NormalizedId.Contains(token));
    }

    public bool IsGenericGptAlias()
        => IsGeneralGptModel() &&
           !IsSnapshot() &&
           !NormalizedId.Contains("-mini") &&
           !NormalizedId.Contains("-nano") &&
           !NormalizedId.Contains("-pro");

    public bool IsGenericGptSnapshot()
    {
        if (!IsSnapshot())
            return false;

        var familyKey = GetFamilyKey();
        return GeneralGptModelRegex.IsMatch(familyKey) &&
               !familyKey.Contains("-mini") &&
               !familyKey.Contains("-nano") &&
               !familyKey.Contains("-pro");
    }

    public bool IsGptProModel()
        => IsGeneralGptModel() && NormalizedId.Contains("-pro");

    public bool IsGptMiniOrNanoModel()
        => IsGeneralGptModel() &&
           (NormalizedId.Contains("-mini") || NormalizedId.Contains("-nano"));

    public bool IsOModel() => OModelRegex.IsMatch(NormalizedId);

    public bool IsDefaultTextModelCandidate()
        => IsGeneralGptModel() || GeneralOModelRegex.IsMatch(GetFamilyKey());

    public bool SupportsStructuredOutput()
    {
        if (!IsSpecified)
        {
            return false;
        }

        var family = GetFamilyKey();

        if (GeneralOModelRegex.IsMatch(family))
        {
            return true;
        }

        if (!IsGeneralGptModel())
        {
            return false;
        }

        var majorVersionMatch = Regex.Match(family, @"^gpt-(\d+)", RegexOptions.IgnoreCase);
        if (majorVersionMatch.Success &&
            int.TryParse(majorVersionMatch.Groups[1].Value, out var majorVersion) &&
            majorVersion >= 5)
        {
            return true;
        }

        if (family.StartsWith("gpt-4.1", StringComparison.Ordinal))
        {
            return true;
        }

        if (family == "gpt-4o-mini")
        {
            return true;
        }

        if (family != "gpt-4o")
        {
            return false;
        }

        if (!IsSnapshot())
        {
            return true;
        }

        var snapshot = NormalizedId[^10..];
        return string.CompareOrdinal(snapshot, "2024-08-06") >= 0;
    }

    public bool SupportsReasoningEffort()
        => NormalizedId.StartsWith("gpt-5") || IsOModel();

    public bool SupportsTopP(string? reasoningEffort)
    {
        if (!IsSpecified)
            return true;

        var normalizedReasoningEffort = reasoningEffort?.Trim().ToLowerInvariant();

        if (NormalizedId.StartsWith("gpt-5"))
        {
            if (NormalizedId.StartsWith("gpt-5.1") || NormalizedId.StartsWith("gpt-5.2"))
                return normalizedReasoningEffort == "none";

            return false;
        }

        return true;
    }

    private bool IsGeneralGptModel() => GeneralGptModelRegex.IsMatch(GetFamilyKey());
}
