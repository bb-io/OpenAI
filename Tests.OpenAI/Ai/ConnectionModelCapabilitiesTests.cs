using Apps.OpenAI.Ai;
using Apps.OpenAI.Api;
using Apps.OpenAI.Constants;
using Apps.OpenAI.DataSourceHandlers.ModelDataSourceHandlers;
using Apps.OpenAI.Dtos;
using Apps.OpenAI.Models;
using Blackbird.Ai.Llm.Models;
using Blackbird.Applications.Sdk.Common.Authentication;
using Blackbird.Applications.Sdk.Common.Exceptions;

namespace Tests.OpenAI.Ai;

[TestClass]
public class ConnectionModelCapabilitiesTests
{
    private const string AzureDeployment = "translation-prod";

    [TestMethod]
    public void AzureDeploymentWithCustomName_KeepsStructuredOutputs()
    {
        var capabilities = OpenAiModelCapabilities.For(AzureDeployment, ConnectionTypes.AzureOpenAi);

        Assert.IsTrue(capabilities.SupportsStructuredOutput);
        Assert.IsFalse(capabilities.SupportsReasoning);
    }

    [TestMethod]
    public void AzureDeploymentNamedAfterKnownModel_UsesThatModelsRules()
    {
        Assert.IsFalse(OpenAiModelCapabilities.For("gpt-5.4-pro", ConnectionTypes.AzureOpenAi).SupportsStructuredOutput);
        Assert.IsTrue(OpenAiModelCapabilities.For("gpt-6.2-sol", ConnectionTypes.AzureOpenAi).SupportsReasoning);
    }

    [TestMethod]
    public void UnknownOpenAiModel_StillDoesNotAdvertiseStructuredOutputs()
    {
        Assert.IsFalse(OpenAiModelCapabilities.For("gpt-live-1.1", ConnectionTypes.OpenAi).SupportsStructuredOutput);
        Assert.IsFalse(OpenAiModelCapabilities.For("gpt-live-1.1", ConnectionTypes.OpenAiEmbedded).SupportsStructuredOutput);
    }

    [TestMethod]
    public void UnknownModel_DoesNotEnforceGuessedOutputLimit()
    {
        var capabilities = OpenAiModelCapabilities.For(AzureDeployment, ConnectionTypes.AzureOpenAi);

        capabilities.ValidateRequestOptions(AzureDeployment, "medium", 32_768, 0.2f, null);
    }

    [TestMethod]
    public void KnownModel_StillEnforcesOutputLimit()
    {
        var capabilities = OpenAiModelCapabilities.For("gpt-4.1", ConnectionTypes.AzureOpenAi);

        Assert.ThrowsExactly<PluginMisconfigurationException>(() =>
            capabilities.ValidateRequestOptions("gpt-4.1", null, 32_769, null, null));
    }

    [TestMethod]
    public void AzureBody_SendsSchemaButNoReasoningForCustomDeployment()
    {
        var body = OpenAiLlmClient.Body(
            SchemaRequest(),
            AzureDeployment,
            new OpenAiLlmSettings(ReasoningEffort: "medium"),
            ConnectionTypes.AzureOpenAi);

        Assert.IsTrue(body.ContainsKey("text"));
        Assert.IsFalse(body.ContainsKey("reasoning"));
    }

    [TestMethod]
    public void OpenAiBody_OmitsSchemaForModelWithoutStructuredOutputs()
    {
        var body = OpenAiLlmClient.Body(
            SchemaRequest(),
            "gpt-live-1.1",
            new OpenAiLlmSettings(),
            ConnectionTypes.OpenAi);

        Assert.IsFalse(body.ContainsKey("text"));
    }

    [TestMethod]
    public void LlmClientCapabilities_UseAzureDeploymentNotInputModel()
    {
        var client = Client(ConnectionTypes.AzureOpenAi, AzureDeployment);

        // The input model is ignored on Azure, so it must not drive the capabilities either.
        var llm = new OpenAiLlmClient(client, "gpt-5.4-pro", new OpenAiLlmSettings());

        Assert.IsTrue(llm.Capabilities.SupportsStructuredOutput);
    }

    [TestMethod]
    public void LlmClientCapabilities_UseEmbeddedConnectionModelWhenInputIsEmpty()
    {
        var client = Client(ConnectionTypes.OpenAiEmbedded, "gpt-4.1-mini");

        var llm = new OpenAiLlmClient(client, null, new OpenAiLlmSettings());

        Assert.IsTrue(llm.Capabilities.SupportsStructuredOutput);
        Assert.AreEqual(32_768, llm.Capabilities.MaxOutputTokens);
    }

    [TestMethod]
    public void LlmClientCapabilities_DefaultOpenAiModelSupportsStructuredOutputs()
    {
        var llm = new OpenAiLlmClient(Client(ConnectionTypes.OpenAi), null, new OpenAiLlmSettings());

        Assert.IsTrue(llm.Capabilities.SupportsStructuredOutput);
    }

    [TestMethod]
    public void DefaultTextModel_SkipsVoiceRealtimeAndSpecializedModels()
    {
        // Model IDs from the OpenAI models page (December 2026), newest first.
        var models = new[]
        {
            Model("gpt-live-1.1", 100),
            Model("gpt-live-transcribe", 99),
            Model("gpt-realtime-2.1", 98),
            Model("gpt-realtime-2.1-mini", 97),
            Model("gpt-image-2.6-sunburst", 96),
            Model("gpt-6-cyber", 95),
            Model("gpt-transcribe", 94),
            Model("gpt-6.2-sol", 90),
            Model("gpt-6.1-terra", 80),
            Model("gpt-6-luna", 70)
        };

        Assert.AreEqual("gpt-6.2-sol", TextChatModelOrdering.SelectDefaultTextModel(models));
    }

    private static LlmRequest SchemaRequest() => new(
        "system",
        "user",
        new JsonSchemaSpec("result", """{"type":"object","properties":{},"additionalProperties":false}"""));

    private static ModelDto Model(string id, int created) => new() { Id = id, Created = created };

    private static OpenAiUniversalClient Client(string connectionType, string? model = null)
    {
        var credentials = new List<AuthenticationCredentialsProvider>
        {
            new(CredNames.ConnectionType, connectionType),
            new(CredNames.ApiKey, "unused"),
            new(CredNames.Url, "https://example.openai.azure.com")
        };

        if (model is not null)
            credentials.Add(new(CredNames.Model, model));

        return new OpenAiUniversalClient(credentials);
    }
}
