#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Apps.OpenAI.Constants;
using Blackbird.Applications.Sdk.Common.Exceptions;

namespace Apps.OpenAI.Models;

public sealed record OpenAiModelCapabilities(
    bool SupportsStructuredOutput,
    int ContextTokens,
    int MaxOutputTokens,
    IReadOnlySet<string> SupportedReasoningEfforts,
    string? DefaultReasoningEffort,
    bool IsKnownModel,
    bool SupportsAudioInput = false,
    bool SupportsVideoInput = false)
{
    private const int ConservativeContextTokens = 128_000;
    private const int ConservativeMaxOutputTokens = 16_384;

    private static readonly IReadOnlySet<string> NoReasoningEfforts = new HashSet<string>();
    private static readonly IReadOnlySet<string> OModelReasoningEfforts = Efforts("low", "medium", "high");
    private static readonly IReadOnlySet<string> Gpt5ReasoningEfforts = Efforts("minimal", "low", "medium", "high");
    private static readonly IReadOnlySet<string> Gpt51ReasoningEfforts = Efforts("none", "low", "medium", "high");
    private static readonly IReadOnlySet<string> Gpt52To55ReasoningEfforts = Efforts("none", "low", "medium", "high", "xhigh");
    private static readonly IReadOnlySet<string> Gpt56ReasoningEfforts = Efforts("none", "low", "medium", "high", "xhigh", "max");
    private static readonly IReadOnlySet<string> Gpt6ReasoningEfforts = Efforts("low", "medium", "high", "xhigh", "max");
    private static readonly IReadOnlySet<string> Gpt6WithNoneReasoningEfforts = Efforts("none", "low", "medium", "high", "xhigh", "max");
    private static readonly IReadOnlySet<string> ProReasoningEfforts = Efforts("medium", "high", "xhigh");
    private static readonly IReadOnlySet<string> OriginalGpt5ProReasoningEfforts = Efforts("high");

    public bool SupportsReasoning => SupportedReasoningEfforts.Count > 0;

    public static OpenAiModelCapabilities For(string? modelId)
    {
        var model = new OpenAiModel(modelId);
        var (contextTokens, maxOutputTokens) = LimitsFor(model);
        var (reasoningEfforts, defaultReasoningEffort) = ReasoningFor(model);

        return new(
            SupportsStructuredOutput: StructuredOutputSupportFor(model),
            ContextTokens: contextTokens,
            MaxOutputTokens: maxOutputTokens,
            SupportedReasoningEfforts: reasoningEfforts,
            DefaultReasoningEffort: defaultReasoningEffort,
            IsKnownModel: model.IsDefaultTextModelCandidate(),
            SupportsAudioInput: SupportsNativeMedia(model),
            SupportsVideoInput: SupportsNativeMedia(model));
    }

    // Native audio understanding and the server-side video_read tool are documented for GPT-6.3 Astra only.
    private static bool SupportsNativeMedia(OpenAiModel model)
        => model.GetFamilyKey().StartsWith("gpt-6.3-astra", StringComparison.Ordinal);

    // Rejects audio or video input that the model or the connection cannot handle, before anything is uploaded.
    public void ValidateMediaInput(string modelId, MediaKind kind, string? connectionType)
    {
        var label = kind == MediaKind.Audio ? "audio" : "video";

        if (connectionType == ConnectionTypes.AzureOpenAi)
        {
            throw new PluginMisconfigurationException(
                $"Native {label} understanding in chat is not supported for Azure OpenAI connections. " +
                "Please use an OpenAI connection.");
        }

        var supported = kind == MediaKind.Audio ? SupportsAudioInput : SupportsVideoInput;
        if (!supported)
        {
            throw new PluginMisconfigurationException(
                $"Model '{modelId}' does not support {label} input in chat. Please select a model with native " +
                $"{label} understanding, such as gpt-6.3-astra.");
        }

        // The hosted video_read tool is rejected by the US regional endpoint ("requires unrestricted processing").
        if (kind == MediaKind.Video && connectionType == ConnectionTypes.OpenAiUs)
        {
            throw new PluginMisconfigurationException(
                "Video understanding is not available for the OpenAI US regional connection, because the hosted " +
                "video_read tool requires unrestricted processing. Please use a standard OpenAI connection.");
        }
    }

    // On Azure the model ID is a deployment name chosen by the customer, so an unrecognized name
    // says nothing about the model behind it. Structured Outputs are then left to the API to accept
    // or reject, as before capabilities were introduced. Reasoning is still inferred from the name,
    // because the reasoning effort input defaults to "medium" and would break non-reasoning deployments.
    public static OpenAiModelCapabilities For(string? modelId, string? connectionType)
    {
        var capabilities = For(modelId);

        return connectionType == ConnectionTypes.AzureOpenAi && !capabilities.IsKnownModel
            ? capabilities with { SupportsStructuredOutput = true }
            : capabilities;
    }

    public void ValidateRequestOptions(
        string modelId,
        string? reasoningEffort,
        int? maxOutputTokens,
        float? temperature,
        float? topP)
    {
        var normalizedEffort = NormalizeEffort(reasoningEffort);

        if (SupportsReasoning && normalizedEffort is not null && !SupportedReasoningEfforts.Contains(normalizedEffort))
        {
            throw new PluginMisconfigurationException(
                $"Model '{modelId}' does not support reasoning effort '{reasoningEffort}'. " +
                $"Supported values: {string.Join(", ", SupportedReasoningEfforts)}.");
        }

        var effectiveEffort = normalizedEffort ?? DefaultReasoningEffort;
        if (SupportsReasoning && effectiveEffort != "none" && (temperature is not null || topP is not null))
        {
            var parameters = string.Join(" and ", new[]
            {
                temperature is not null ? "temperature" : null,
                topP is not null ? "top_p" : null
            }.Where(x => x is not null));

            throw new PluginMisconfigurationException(
                $"Model '{modelId}' does not support {parameters} with reasoning effort '{effectiveEffort}'. " +
                "Use reasoning effort 'none' when the model supports it, or remove the sampling parameter.");
        }

        if (temperature is < 0 or > 2)
            throw new PluginMisconfigurationException("Temperature must be between 0 and 2.");

        if (topP is < 0 or > 1)
            throw new PluginMisconfigurationException("top_p must be between 0 and 1.");

        if (maxOutputTokens is <= 0)
            throw new PluginMisconfigurationException("Maximum tokens must be greater than zero.");

        // The limit of an unrecognized model is only a conservative guess, so it is not enforced.
        if (IsKnownModel && maxOutputTokens > MaxOutputTokens)
        {
            throw new PluginMisconfigurationException(
                $"Maximum tokens for model '{modelId}' cannot exceed {MaxOutputTokens}.");
        }
    }

    private static (IReadOnlySet<string> Efforts, string? Default) ReasoningFor(OpenAiModel model)
    {
        var family = model.GetFamilyKey();

        if (model.IsOModel())
            return (OModelReasoningEfforts, "medium");

        if (family.StartsWith("gpt-6", StringComparison.Ordinal))
        {
            var supportsNone = family.StartsWith("gpt-6.1-terra", StringComparison.Ordinal) ||
                               family.StartsWith("gpt-6-luna", StringComparison.Ordinal);
            return (supportsNone ? Gpt6WithNoneReasoningEfforts : Gpt6ReasoningEfforts, "medium");
        }

        if (!family.StartsWith("gpt-5", StringComparison.Ordinal))
            return (NoReasoningEfforts, null);

        if (family == "gpt-5-pro")
            return (OriginalGpt5ProReasoningEfforts, "high");

        if (family.Contains("-pro", StringComparison.Ordinal))
            return (ProReasoningEfforts, "high");

        if (family.StartsWith("gpt-5.6", StringComparison.Ordinal))
            return (Gpt56ReasoningEfforts, "medium");

        if (family.StartsWith("gpt-5.5", StringComparison.Ordinal))
            return (Gpt52To55ReasoningEfforts, "medium");

        if (family.StartsWith("gpt-5.4", StringComparison.Ordinal) ||
            family.StartsWith("gpt-5.2", StringComparison.Ordinal))
            return (Gpt52To55ReasoningEfforts, "none");

        if (family.StartsWith("gpt-5.1", StringComparison.Ordinal))
            return (Gpt51ReasoningEfforts, "none");

        return (Gpt5ReasoningEfforts, "medium");
    }

    private static (int ContextTokens, int MaxOutputTokens) LimitsFor(OpenAiModel model)
    {
        var family = model.GetFamilyKey();

        if (family == "gpt-5-pro")
            return (400_000, 272_000);

        if (family.StartsWith("gpt-6", StringComparison.Ordinal) ||
            family.StartsWith("gpt-5.5", StringComparison.Ordinal) ||
            family.StartsWith("gpt-5.6", StringComparison.Ordinal))
            return (1_050_000, 128_000);

        if (family.StartsWith("gpt-5.4", StringComparison.Ordinal))
        {
            var isSmallModel = family.Contains("-mini", StringComparison.Ordinal) ||
                               family.Contains("-nano", StringComparison.Ordinal);
            return (isSmallModel ? 400_000 : 1_050_000, 128_000);
        }

        if (family.StartsWith("gpt-5", StringComparison.Ordinal))
            return (400_000, 128_000);

        if (family.StartsWith("gpt-4.1", StringComparison.Ordinal))
            return (1_047_576, 32_768);

        if (model.IsOModel())
            return (200_000, 100_000);

        return (ConservativeContextTokens, ConservativeMaxOutputTokens);
    }

    private static bool StructuredOutputSupportFor(OpenAiModel model)
    {
        var family = model.GetFamilyKey();
        if (family is "gpt-5.2-pro" or "gpt-5.4-pro")
            return false;

        return model.SupportsStructuredOutput();
    }

    private static IReadOnlySet<string> Efforts(params string[] values) =>
        new HashSet<string>(values, StringComparer.OrdinalIgnoreCase);

    private static string? NormalizeEffort(string? reasoningEffort) =>
        string.IsNullOrWhiteSpace(reasoningEffort) ? null : reasoningEffort.Trim().ToLowerInvariant();
}
