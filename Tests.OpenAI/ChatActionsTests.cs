using Apps.OpenAI.Actions;
using Apps.OpenAI.Constants;
using Apps.OpenAI.Models.Identifiers;
using Apps.OpenAI.Models.Requests.Chat;
using Blackbird.Applications.Sdk.Common.Exceptions;
using Blackbird.Applications.Sdk.Common.Files;
using Blackbird.Applications.Sdk.Common.Invocation;
using System.Linq;
using Tests.OpenAI.Base;

namespace Tests.OpenAI;

[TestClass]
public class ChatActionsTests : TestBaseWithContext
{
    [TestMethod, ContextDataSource(ConnectionTypes.OpenAi)]
    public async Task ChatMessageRequest_OpenAi_ReturnsValidResponse(InvocationContext context)
    {
        // Arrange
        var actions = new ChatActions(context, FileManagementClient);
        var model = new TextChatModelIdentifier { ModelId = "gpt-5" };
        var chatRequest = new ChatRequest
        {
            Message = "Hey! Please describe this file",
            File = new[]
            {
                new FileReference { Name = "test.xlsx", ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" }
            }
        };
        
        if (chatRequest.File is not null)
            Assert.IsTrue(chatRequest.File.All(x => !string.IsNullOrWhiteSpace(x.ContentType)),
                "Please specify the content type - it's required by OpenAI");
        
        var glossary = new GlossaryRequest();

        // Act
        var result = await actions.ChatMessageRequest(model, chatRequest, glossary);

        // Assert
        PrintResult(result);
        Assert.IsNotNull(result.Message);
    }

    [TestMethod, ContextDataSource(ConnectionTypes.AzureOpenAi)]
    public async Task ChatMessageRequest_AzureOpenAi_ReturnsValidResponse(InvocationContext context)
    {
        // Arrange
        var actions = new ChatActions(context, FileManagementClient);
        var model = new TextChatModelIdentifier { ModelId = "gpt-5" };
        var chatRequest = new ChatRequest
        {
            Message = "Who are you? State your model, creator, and your main responsibilities."
        };
        var glossary = new GlossaryRequest();

        // Act
        var result = await actions.ChatMessageRequest(model, chatRequest, glossary);

        // Assert
        PrintResult(result);
        Assert.IsNotNull(result.Message);
    }
    
    [TestMethod, ContextDataSource(ConnectionTypes.OpenAi)]
    public async Task ChatMessageRequest_OpenAiWithAudioFileAndModelWithoutAudioSupport_ThrowsMisconfigException(InvocationContext context)
    {
        // Arrange
        var actions = new ChatActions(context, FileManagementClient);
        var modelIdentifier = new TextChatModelIdentifier { ModelId = "gpt-4o" };
        var chatRequest = new ChatRequest
        {
            Message = "Answer to the audio file!",
            File = new[]
            {
                new FileReference
                {
                    Name = "tts delorean.mp3",
                    ContentType = "audio/mp3"
                }
            }
        };
        var glossary = new GlossaryRequest();

        // Act
        var ex = await Assert.ThrowsExactlyAsync<PluginMisconfigurationException>(() =>
            actions.ChatMessageRequest(modelIdentifier, chatRequest, glossary));

        // Assert
        Assert.Contains("does not support audio input", ex.Message);
    }

    [TestMethod, ContextDataSource(ConnectionTypes.OpenAi)]
    public async Task ChatMessageRequest_OpenAiAstraWithAudioFile_ReturnsValidResponse(InvocationContext context)
    {
        // Arrange
        var actions = new ChatActions(context, FileManagementClient);
        var modelIdentifier = new TextChatModelIdentifier { ModelId = "gpt-6.3-astra" };
        var chatRequest = new ChatRequest
        {
            Message = "Transcribe the audio file in one sentence.",
            File = new[] { new FileReference { Name = "tts delorean.mp3", ContentType = "audio/mp3" } }
        };

        // Act
        var result = await actions.ChatMessageRequest(modelIdentifier, chatRequest, new GlossaryRequest());

        // Assert
        PrintResult(result);
        Assert.IsFalse(string.IsNullOrWhiteSpace(result.Message));
    }

    [TestMethod, ContextDataSource(ConnectionTypes.OpenAi)]
    public async Task ChatMessageRequest_OpenAiAstraWithVideoFile_ReturnsValidResponse(InvocationContext context)
    {
        // Arrange
        var actions = new ChatActions(context, FileManagementClient);
        var modelIdentifier = new TextChatModelIdentifier { ModelId = "gpt-6.3-astra" };
        var chatRequest = new ChatRequest
        {
            Message = "Please describe this video.",
            File = new[] { new FileReference { Name = "test-video.mp4", ContentType = "video/mp4" } }
        };

        // Act
        var result = await actions.ChatMessageRequest(modelIdentifier, chatRequest, new GlossaryRequest());

        // Assert
        PrintResult(result);
        Assert.IsFalse(string.IsNullOrWhiteSpace(result.Message));
    }

    [TestMethod, ContextDataSource(ConnectionTypes.OpenAi)]
    public async Task ChatWithSystemMessageRequest_OpenAiAstraWithVideoFileAndWebSearch_ReturnsValidResponse(InvocationContext context)
    {
        // Arrange
        var actions = new ChatActions(context, FileManagementClient);
        var modelIdentifier = new TextChatModelIdentifier { ModelId = "gpt-6.3-astra" };
        var chatRequest = new ChatRequestWithSystem
        {
            SystemPrompt = "You are a concise video analyst.",
            Message = "Please describe this video.",
            File = new[] { new FileReference { Name = "test-video.mp4", ContentType = "video/mp4" } },
            EnableWebSearch = true
        };

        // Act
        var result = await actions.ChatWithSystemMessageRequest(modelIdentifier, chatRequest, new GlossaryRequest());

        // Assert
        PrintResult(result);
        Assert.IsFalse(string.IsNullOrWhiteSpace(result.Message));
    }

    [TestMethod, ContextDataSource(ConnectionTypes.OpenAi)]
    public async Task ChatMessageRequest_OpenAiWithSimpleTextMessageWithoutModelIdentifier_ThrowsMisconfigException(InvocationContext context)
    {
        // Arrange
        var actions = new ChatActions(context, FileManagementClient);
        var model = new TextChatModelIdentifier { ModelId = "" };
        var chatRequest = new ChatRequest
        {
            Message = "Who are you? State your model, creator, and your main responsibilities."
        };
        var glossary = new GlossaryRequest();

        // Act
        var ex = await Assert.ThrowsExactlyAsync<PluginMisconfigurationException>(async () =>
            await actions.ChatMessageRequest(model, chatRequest, glossary)
        );

        // Assert
        Assert.Contains("Please select a model to execute this action using the OpenAI connection", ex.Message);
    }
    
    [TestMethod, ContextDataSource(ConnectionTypes.OpenAiEmbedded)]
    public async Task ChatMessageRequest_OpenAiEmbeddedWithSimpleTextMessageWithoutModelIdentifier_ReturnsValidResponse(InvocationContext context)
    {
        // Arrange
        var actions = new ChatActions(context, FileManagementClient);
        var model = new TextChatModelIdentifier { ModelId = null };
        var chatRequest = new ChatRequest
        {
            Message = "Who are you? State your model, creator, and your main responsibilities."
        };
        var glossary = new GlossaryRequest();

        // Act
        var result = await actions.ChatMessageRequest(model, chatRequest, glossary);

        // Assert
        PrintResult(result);
        Assert.IsNotNull(result.Message);
    }

    [TestMethod, ContextDataSource(ConnectionTypes.OpenAiEmbedded)]
    public async Task ChatMessageRequest_OpenAiEmbeddedWithSimpleTextMessageWithModelIdentifier_ReturnsValidResponse(InvocationContext context)
    {
        // Arrange
        var actions = new ChatActions(context, FileManagementClient);
        var modelId = new TextChatModelIdentifier { ModelId = "gpt-5" };
        var chatRequest = new ChatRequest
        {
            Message = "Who are you? State your model, creator, and your main responsibilities."
        };
        var glossary = new GlossaryRequest();

        // Act
        var result = await actions.ChatMessageRequest(modelId, chatRequest, glossary);

        // Assert
        PrintResult(result);
        Assert.IsNotNull(result.Message);
    }

    [TestMethod, ContextDataSource(ConnectionTypes.AzureOpenAi)]
    public async Task ChatMessageRequest_AzureOpenAiWithAudioFile_ThrowsMisconfigException(InvocationContext context)
    {
        // Arrange
        var actions = new ChatActions(context, FileManagementClient);
        var modelIdentifier = new TextChatModelIdentifier { ModelId = "gpt-4o" };
        var chatRequest = new ChatRequest
        {
            Message = "Answer to the audio file!",
            File = new[]
            {
                new FileReference
                {
                    Name = "tts delorean.mp3",
                    ContentType = "audio/mp3"
                }
            }
        };
        var glossary = new GlossaryRequest();

        // Act
        var ex = await Assert.ThrowsExactlyAsync<PluginMisconfigurationException>(async () => 
            await actions.ChatMessageRequest(modelIdentifier, chatRequest, glossary)
        );

        // Assert
        Assert.Contains("not supported for Azure OpenAI connections", ex.Message);
    }

    [TestMethod, ContextDataSource(ConnectionTypes.AzureOpenAi)]
    public async Task ChatMessageRequest_AzureOpenAiWithWebSearch_ThrowsMisconfigException(InvocationContext context)
    {
        // Arrange
        var actions = new ChatActions(context, FileManagementClient);
        var model = new TextChatModelIdentifier { ModelId = "gpt-5" };
        var chatRequest = new ChatRequest
        {
            Message = "Find the latest updates about terminology management.",
            EnableWebSearch = true
        };

        // Act
        var ex = await Assert.ThrowsExactlyAsync<PluginMisconfigurationException>(async () =>
            await actions.ChatMessageRequest(model, chatRequest, new GlossaryRequest())
        );

        // Assert
        Assert.Contains("Web search is not supported for Azure OpenAI connections", ex.Message);
    }

    [TestMethod, ContextDataSource(ConnectionTypes.OpenAi)]
    public async Task ChatMessageRequest_Gpt5WithMinimalReasoningAndWebSearch_ThrowsMisconfigException(InvocationContext context)
    {
        // Arrange
        var actions = new ChatActions(context, FileManagementClient);
        var model = new TextChatModelIdentifier { ModelId = "gpt-5" };
        var chatRequest = new ChatRequest
        {
            Message = "Find the latest updates about translation quality standards.",
            EnableWebSearch = true,
            ReasoningEffort = "minimal"
        };

        // Act
        var ex = await Assert.ThrowsExactlyAsync<PluginMisconfigurationException>(async () =>
            await actions.ChatMessageRequest(model, chatRequest, new GlossaryRequest())
        );

        // Assert
        Assert.Contains("Web search is not supported for GPT-5 with minimal reasoning effort", ex.Message);
    }

    [TestMethod, ContextDataSource(ConnectionTypes.OpenAi)]
    public async Task ChatMessageRequest_Gpt5WithHighReasoningAndWebSearch_ReturnsValidResponse(InvocationContext context)
    {
        // Arrange
        var actions = new ChatActions(context, FileManagementClient);
        var model = new TextChatModelIdentifier { ModelId = "gpt-5" };
        var chatRequest = new ChatRequest
        {
            Message = "Find the latest updates about translation quality standards.",
            EnableWebSearch = true
        };

        // Act
        var result = await actions.ChatMessageRequest(model, chatRequest, new GlossaryRequest());

        // Assert
        PrintResult(result);
        Assert.IsNotNull(result.Message);
    }

    [TestMethod, ContextDataSource(ConnectionTypes.OpenAi)]
    public async Task ChatWithSystemMessageRequest_OpenAiWithImage_ReturnsValidResponse(InvocationContext context)
    {
        // Arrange
        var action = new ChatActions(context, FileManagementClient);
        var modelIdentifier = new TextChatModelIdentifier
        {
            ModelId = "gpt-5"
        };
        var input = new ChatRequestWithSystem
        {
            SystemPrompt = "You are very funny assistant",
            Message = "Please describe this image",
            File = new[]
            {
                new FileReference
                {
                    Name = "tyrol-italy.jpg",
                    ContentType = "image/jpeg"
                }
            }
        };
        var glossary = new GlossaryRequest();

        // Act
        var result = await action.ChatWithSystemMessageRequest(modelIdentifier, input, glossary);

        // Assert
        PrintResult(result);
        Assert.IsNotNull(result.Message);
    }

    [TestMethod, ContextDataSource(ConnectionTypes.OpenAi)]
    public async Task ChatMessageRequest_OpenAiWithMultipleImages_ReturnsValidResponse(InvocationContext context)
    {
        var actions = new ChatActions(context, FileManagementClient);
        var model = new TextChatModelIdentifier { ModelId = "gpt-5" };
        var chatRequest = new ChatRequest
        {
            Message = "Compare these two images and describe the common visual elements.",
            File = new[]
            {
                new FileReference { Name = "tyrol-italy.jpg", ContentType = "image/jpeg" },
                new FileReference { Name = "tyrol-italy.jpg", ContentType = "image/jpeg" }
            }
        };

        var result = await actions.ChatMessageRequest(model, chatRequest, new GlossaryRequest());

        PrintResult(result);
        Assert.IsNotNull(result.Message);
    }

    [TestMethod, ContextDataSource(ConnectionTypes.OpenAi)]
    public async Task ChatMessageRequest_OpenAiWithMultipleSupportedFiles_ReturnsValidResponse(InvocationContext context)
    {
        var actions = new ChatActions(context, FileManagementClient);
        var model = new TextChatModelIdentifier { ModelId = "gpt-5" };
        var chatRequest = new ChatRequest
        {
            Message = "Summarize the key takeaways from these files together.",
            File = new[]
            {
                new FileReference { Name = "test.xlsx", ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" },
                new FileReference { Name = "test.pdf", ContentType = "application/pdf" }
            }
        };

        var result = await actions.ChatMessageRequest(model, chatRequest, new GlossaryRequest());

        PrintResult(result);
        Assert.IsNotNull(result.Message);
    }
}
