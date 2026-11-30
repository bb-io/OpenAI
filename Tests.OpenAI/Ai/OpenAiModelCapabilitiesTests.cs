using Apps.OpenAI.Models;
using Blackbird.Applications.Sdk.Common.Exceptions;

namespace Tests.OpenAI.Ai;

[TestClass]
public class OpenAiModelCapabilitiesTests
{
    [TestMethod]
    public void Gpt62Sol_UsesCurrentLimitsAndRejectsNoneEffort()
    {
        var capabilities = OpenAiModelCapabilities.For("gpt-6.2-sol");

        Assert.AreEqual(1_050_000, capabilities.ContextTokens);
        Assert.AreEqual(128_000, capabilities.MaxOutputTokens);
        Assert.Contains("max", capabilities.SupportedReasoningEfforts);
        Assert.DoesNotContain("none", capabilities.SupportedReasoningEfforts);

        var exception = Assert.ThrowsExactly<PluginMisconfigurationException>(() =>
            capabilities.ValidateRequestOptions("gpt-6.2-sol", "none", null, null, null));

        StringAssert.Contains(exception.Message, "does not support reasoning effort 'none'");
    }

    [TestMethod]
    public void Gpt61Terra_AllowsNoneEffortAndSamplingParameters()
    {
        var capabilities = OpenAiModelCapabilities.For("gpt-6.1-terra");

        capabilities.ValidateRequestOptions("gpt-6.1-terra", "none", null, 0.2f, 0.9f);

        Assert.Contains("none", capabilities.SupportedReasoningEfforts);
        Assert.Contains("max", capabilities.SupportedReasoningEfforts);
    }

    [TestMethod]
    public void Gpt54_AllowsSamplingOnlyWithNoneEffort()
    {
        var capabilities = OpenAiModelCapabilities.For("gpt-5.4-2026-03-05");

        capabilities.ValidateRequestOptions("gpt-5.4-2026-03-05", "none", null, 0.2f, 0.9f);

        var exception = Assert.ThrowsExactly<PluginMisconfigurationException>(() =>
            capabilities.ValidateRequestOptions("gpt-5.4-2026-03-05", "high", null, 0.2f, null));

        StringAssert.Contains(exception.Message, "does not support temperature with reasoning effort 'high'");
    }

    [TestMethod]
    public void OriginalGpt5_SupportsMinimalButRejectsSampling()
    {
        var capabilities = OpenAiModelCapabilities.For("gpt-5");

        capabilities.ValidateRequestOptions("gpt-5", "minimal", null, null, null);

        var exception = Assert.ThrowsExactly<PluginMisconfigurationException>(() =>
            capabilities.ValidateRequestOptions("gpt-5", "minimal", null, null, 0.9f));

        StringAssert.Contains(exception.Message, "does not support top_p");
    }

    [TestMethod]
    public void NonReasoningModel_IgnoresGlobalEffortDefaultAndAllowsSampling()
    {
        var capabilities = OpenAiModelCapabilities.For("gpt-4.1");

        capabilities.ValidateRequestOptions("gpt-4.1", "medium", 32_768, 0.2f, 0.9f);

        Assert.IsFalse(capabilities.SupportsReasoning);
    }

    [TestMethod]
    public void MaximumTokensAboveModelLimit_FailsFast()
    {
        var capabilities = OpenAiModelCapabilities.For("gpt-4.1");

        var exception = Assert.ThrowsExactly<PluginMisconfigurationException>(() =>
            capabilities.ValidateRequestOptions("gpt-4.1", null, 32_769, null, null));

        StringAssert.Contains(exception.Message, "cannot exceed 32768");
    }

    [TestMethod]
    public void SamplingParametersOutsideApiRange_FailFast()
    {
        var capabilities = OpenAiModelCapabilities.For("gpt-4.1");

        var temperatureException = Assert.ThrowsExactly<PluginMisconfigurationException>(() =>
            capabilities.ValidateRequestOptions("gpt-4.1", null, null, 2.1f, null));
        var topPException = Assert.ThrowsExactly<PluginMisconfigurationException>(() =>
            capabilities.ValidateRequestOptions("gpt-4.1", null, null, null, 1.1f));

        StringAssert.Contains(temperatureException.Message, "between 0 and 2");
        StringAssert.Contains(topPException.Message, "between 0 and 1");
    }

    [TestMethod]
    public void OriginalGpt5Pro_UsesItsFixedEffortAndHigherOutputLimit()
    {
        var capabilities = OpenAiModelCapabilities.For("gpt-5-pro-2025-10-06");

        Assert.AreEqual(272_000, capabilities.MaxOutputTokens);
        Assert.HasCount(1, capabilities.SupportedReasoningEfforts);
        Assert.Contains("high", capabilities.SupportedReasoningEfforts);

        var exception = Assert.ThrowsExactly<PluginMisconfigurationException>(() =>
            capabilities.ValidateRequestOptions("gpt-5-pro-2025-10-06", "medium", null, null, null));

        StringAssert.Contains(exception.Message, "does not support reasoning effort 'medium'");
    }

    [TestMethod]
    public void Gpt52And54Pro_DoNotAdvertiseStructuredOutputs()
    {
        Assert.IsFalse(OpenAiModelCapabilities.For("gpt-5.2-pro").SupportsStructuredOutput);
        Assert.IsFalse(OpenAiModelCapabilities.For("gpt-5.4-pro").SupportsStructuredOutput);
        Assert.IsTrue(OpenAiModelCapabilities.For("gpt-5.5-pro").SupportsStructuredOutput);
    }
}
