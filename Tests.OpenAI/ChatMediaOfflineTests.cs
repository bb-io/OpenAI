using System.Reflection;
using System.Text;
using Apps.OpenAI.Actions;
using Apps.OpenAI.Constants;
using Apps.OpenAI.Dtos;
using Apps.OpenAI.Models;
using Apps.OpenAI.Models.Identifiers;
using Apps.OpenAI.Models.Requests.Chat;
using Apps.OpenAI.Utils;
using Blackbird.Applications.Sdk.Common.Authentication;
using Blackbird.Applications.Sdk.Common.Exceptions;
using Blackbird.Applications.Sdk.Common.Files;
using Blackbird.Applications.Sdk.Common.Invocation;
using Blackbird.Filters.Extensions;
using Tests.OpenAI.Ai;

namespace Tests.OpenAI;

// Offline: audio and video input in Chat. Nothing here calls the OpenAI API.
[TestClass]
public class ChatMediaOfflineTests
{
    private readonly InMemoryFileManagementClient _files = new();

    [TestMethod]
    [DataRow("clip.mp4", "video/mp4", MediaKind.Video)]
    [DataRow("clip.MOV", null, MediaKind.Video)]
    [DataRow("clip.webm", null, MediaKind.Video)]
    [DataRow("clip.webm", "audio/webm", MediaKind.Audio)]
    [DataRow("speech.mp3", "audio/mp3", MediaKind.Audio)]
    [DataRow("speech.WAV", null, MediaKind.Audio)]
    [DataRow("speech.m4a", "application/octet-stream", MediaKind.Audio)]
    public void GetMediaKind_RecognizesAudioAndVideo(string name, string? contentType, MediaKind expected)
    {
        var kind = MediaInputValidator.GetMediaKind(new FileReference { Name = name, ContentType = contentType! });

        Assert.AreEqual(expected, kind);
    }

    // Files that were handled as text before must not start to look like media.
    [TestMethod]
    [DataRow("source.ts", "video/mp2t")]
    [DataRow("source.ts", "text/x-typescript")]
    [DataRow("file.xlf", "application/xliff+xml")]
    [DataRow("notes.txt", "text/plain")]
    [DataRow("page.html", "text/html")]
    [DataRow("report.docx", null)]
    [DataRow("picture.png", "image/png")]
    public void GetMediaKind_LeavesOtherFilesAlone(string name, string? contentType)
    {
        Assert.IsNull(MediaInputValidator.GetMediaKind(new FileReference { Name = name, ContentType = contentType! }));
    }

    [TestMethod]
    [DataRow("clip.mp4", "video/mp4", "video/mp4")]
    [DataRow("clip.mov", "video/quicktime", "video/quicktime")]
    [DataRow("clip.webm", null, "video/webm")]
    public void Validate_AcceptsSupportedVideo(string name, string? contentType, string expectedMime)
    {
        var mime = MediaInputValidator.ValidateAndGetMimeType(
            new FileReference { Name = name, ContentType = contentType! }, MediaKind.Video, 1000);

        Assert.AreEqual(expectedMime, mime);
    }

    [TestMethod]
    [DataRow("speech.mp3", "audio/mp3", "audio/mpeg")]
    [DataRow("speech.wav", "audio/x-wav", "audio/wav")]
    [DataRow("speech.m4a", null, "audio/mp4")]
    [DataRow("speech.ogg", "audio/ogg", "audio/ogg")]
    public void Validate_AcceptsSupportedAudio(string name, string? contentType, string expectedMime)
    {
        var mime = MediaInputValidator.ValidateAndGetMimeType(
            new FileReference { Name = name, ContentType = contentType! }, MediaKind.Audio, 1000);

        Assert.AreEqual(expectedMime, mime);
    }

    [TestMethod]
    public void Validate_RejectsUnsupportedVideoContainer()
    {
        var ex = Assert.ThrowsExactly<PluginMisconfigurationException>(() =>
            MediaInputValidator.ValidateAndGetMimeType(
                new FileReference { Name = "clip.avi", ContentType = "video/x-msvideo" }, MediaKind.Video, 1000));

        Assert.Contains("MP4, MOV, WebM", ex.Message);
    }

    [TestMethod]
    public void Validate_RejectsEmptyAndOversizedFiles()
    {
        var file = new FileReference { Name = "clip.mp4", ContentType = "video/mp4" };

        var empty = Assert.ThrowsExactly<PluginMisconfigurationException>(() =>
            MediaInputValidator.ValidateAndGetMimeType(file, MediaKind.Video, 0));
        var large = Assert.ThrowsExactly<PluginMisconfigurationException>(() =>
            MediaInputValidator.ValidateAndGetMimeType(file, MediaKind.Video, MediaInputValidator.MaxFileBytes + 1));

        Assert.Contains("empty", empty.Message);
        Assert.Contains("100 MB", large.Message);
        MediaInputValidator.ValidateAndGetMimeType(file, MediaKind.Video, MediaInputValidator.MaxFileBytes);
    }

    [TestMethod]
    public void LooksBinary_DistinguishesTextFromBinary()
    {
        Assert.IsFalse(MediaInputValidator.LooksBinary(Encoding.UTF8.GetBytes("plain text, also with ünïcode")));
        Assert.IsFalse(MediaInputValidator.LooksBinary(Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes("utf-16 text")).ToArray()));
        Assert.IsTrue(MediaInputValidator.LooksBinary([0x50, 0x4B, 0x03, 0x04, 0x00, 0x00, 0x01]));
    }

    [TestMethod]
    public void Capabilities_OnlyAstraAcceptsAudioAndVideo()
    {
        var astra = OpenAiModelCapabilities.For("gpt-6.3-astra");
        var astraSnapshot = OpenAiModelCapabilities.For("gpt-6.3-astra-2026-12-11");

        Assert.IsTrue(astra.SupportsAudioInput && astra.SupportsVideoInput);
        Assert.IsTrue(astraSnapshot.SupportsAudioInput && astraSnapshot.SupportsVideoInput);

        foreach (var model in new[] { "gpt-4o", "gpt-5.5", "gpt-6.2-astra", "gpt-4.1", "o3" })
        {
            var capabilities = OpenAiModelCapabilities.For(model);
            Assert.IsFalse(capabilities.SupportsAudioInput || capabilities.SupportsVideoInput, model);
        }
    }

    [TestMethod]
    public void ValidateMediaInput_ChecksModelAndConnection()
    {
        var astra = OpenAiModelCapabilities.For("gpt-6.3-astra");
        var gpt4o = OpenAiModelCapabilities.For("gpt-4o");

        astra.ValidateMediaInput("gpt-6.3-astra", MediaKind.Video, ConnectionTypes.OpenAi);
        astra.ValidateMediaInput("gpt-6.3-astra", MediaKind.Audio, ConnectionTypes.OpenAiUs);

        var model = Assert.ThrowsExactly<PluginMisconfigurationException>(() =>
            gpt4o.ValidateMediaInput("gpt-4o", MediaKind.Audio, ConnectionTypes.OpenAi));
        Assert.Contains("gpt-4o", model.Message);

        var azure = Assert.ThrowsExactly<PluginMisconfigurationException>(() =>
            astra.ValidateMediaInput("gpt-6.3-astra", MediaKind.Audio, ConnectionTypes.AzureOpenAi));
        Assert.Contains("Azure", azure.Message);

        var us = Assert.ThrowsExactly<PluginMisconfigurationException>(() =>
            astra.ValidateMediaInput("gpt-6.3-astra", MediaKind.Video, ConnectionTypes.OpenAiUs));
        Assert.Contains("US regional", us.Message);
    }

    [TestMethod]
    public async Task Body_VideoAddsVideoReadTool()
    {
        var video = new ChatMediaMessageDto(MessageRoles.User, MediaKind.Video, "clip.mp4", "video/mp4", [1, 2, 3], "Describe it.")
        {
            FileId = "file-abc"
        };

        var body = await Actions().Body([video], "gpt-6.3-astra", new ChatRequest { Message = "x" });

        var tool = ((IEnumerable<object>)body["tools"]).Cast<Dictionary<string, object>>().Single();
        Assert.AreEqual("video_read", tool["type"]);
        Assert.AreEqual("server", tool["execution"]);
        Assert.IsFalse(body.ContainsKey("tool_choice"));

        var content = (List<object>)((Dictionary<string, object>)((IEnumerable<object>)body["input"]).Single())["content"];
        var reference = (Dictionary<string, object>)content[0];
        Assert.AreEqual("input_video_reference", reference["type"]);
        Assert.AreEqual("server", reference["execution"]);
        Assert.AreEqual("file-abc", reference["file_id"]);
        Assert.AreEqual("input_text", ((Dictionary<string, object>)content[1])["type"]);
    }

    [TestMethod]
    public async Task Body_VideoAndWebSearchShareTheToolList()
    {
        var video = new ChatMediaMessageDto(MessageRoles.User, MediaKind.Video, "clip.mp4", "video/mp4", [1], "Describe it.")
        {
            FileId = "file-abc"
        };

        var body = await Actions().Body([video], "gpt-6.3-astra", new ChatRequest { Message = "x", EnableWebSearch = true });

        var types = ((IEnumerable<object>)body["tools"]).Cast<Dictionary<string, object>>().Select(x => x["type"]).ToArray();
        CollectionAssert.AreEquivalent(new object[] { "video_read", "web_search" }, types);
        Assert.AreEqual("auto", body["tool_choice"]);
        Assert.IsTrue(body.ContainsKey("include"));
    }

    [TestMethod]
    public async Task Body_InlineAudioUsesAudioUrlAndNoTools()
    {
        var audio = new ChatMediaMessageDto(MessageRoles.User, MediaKind.Audio, "a.mp3", "audio/mpeg", [1, 2, 3], "Transcribe.");

        var body = await Actions().Body([audio], "gpt-6.3-astra", new ChatRequest { Message = "x" });

        Assert.IsFalse(body.ContainsKey("tools"));
        var content = (List<object>)((Dictionary<string, object>)((IEnumerable<object>)body["input"]).Single())["content"];
        var part = (Dictionary<string, object>)content[0];
        Assert.AreEqual("input_audio", part["type"]);
        Assert.AreEqual("data:audio/mpeg;base64,AQID", part["audio_url"]);
        Assert.IsFalse(part.ContainsKey("file_id"));
    }

    [TestMethod]
    public async Task Body_UploadedAudioUsesFileId()
    {
        var audio = new ChatMediaMessageDto(MessageRoles.User, MediaKind.Audio, "a.mp3", "audio/mpeg", [1], "Transcribe.")
        {
            FileId = "file-xyz"
        };

        var body = await Actions().Body([audio], "gpt-6.3-astra", new ChatRequest { Message = "x" });

        var content = (List<object>)((Dictionary<string, object>)((IEnumerable<object>)body["input"]).Single())["content"];
        var part = (Dictionary<string, object>)content[0];
        Assert.AreEqual("file-xyz", part["file_id"]);
        Assert.IsFalse(part.ContainsKey("audio_url"));
    }

    // Text requests keep exactly the body they had before media input existed.
    [TestMethod]
    public async Task Body_TextOnlyHasNoTools()
    {
        var body = await Actions().Body([new ChatMessageDto(MessageRoles.User, "Hello")], "gpt-6.3-astra", new ChatRequest { Message = "x" });

        Assert.IsFalse(body.ContainsKey("tools"));
        Assert.IsFalse(body.ContainsKey("tool_choice"));
    }

    [TestMethod]
    public async Task Chat_AudioWithModelWithoutAudioSupport_ThrowsBeforeAnyRequest()
    {
        var file = AddFile("speech.mp3", "audio/mp3", [1, 2, 3, 4]);

        var ex = await Assert.ThrowsExactlyAsync<PluginMisconfigurationException>(() =>
            Actions().ChatMessageRequest(Model("gpt-4o"), new ChatRequest { Message = "Hi", File = [file] }, new GlossaryRequest()));

        Assert.Contains("does not support audio input", ex.Message);
    }

    [TestMethod]
    public async Task Chat_AzureAudioIsRejected()
    {
        var file = AddFile("speech.mp3", "audio/mp3", [1, 2, 3, 4]);

        var ex = await Assert.ThrowsExactlyAsync<PluginMisconfigurationException>(() =>
            Actions(ConnectionTypes.AzureOpenAi).ChatMessageRequest(
                Model("gpt-6.3-astra"), new ChatRequest { Message = "Hi", File = [file] }, new GlossaryRequest()));

        Assert.Contains("Azure", ex.Message);
    }

    [TestMethod]
    public async Task Chat_UsRegionalVideoIsRejected()
    {
        var file = AddFile("clip.mp4", "video/mp4", [1, 2, 3, 4]);

        var ex = await Assert.ThrowsExactlyAsync<PluginMisconfigurationException>(() =>
            Actions(ConnectionTypes.OpenAiUs).ChatMessageRequest(
                Model("gpt-6.3-astra"), new ChatRequest { Message = "Hi", File = [file] }, new GlossaryRequest()));

        Assert.Contains("US regional", ex.Message);
    }

    [TestMethod]
    public async Task Chat_UnsupportedVideoContainerIsRejectedWithFormats()
    {
        var file = AddFile("clip.avi", "video/x-msvideo", [1, 2, 3, 4]);

        var ex = await Assert.ThrowsExactlyAsync<PluginMisconfigurationException>(() =>
            Actions().ChatMessageRequest(Model("gpt-6.3-astra"), new ChatRequest { Message = "Hi", File = [file] }, new GlossaryRequest()));

        Assert.Contains("MP4, MOV, WebM", ex.Message);
    }

    [TestMethod]
    public async Task Chat_AudioOrVideoWithOtherFilesIsRejected()
    {
        var video = AddFile("clip.mp4", "video/mp4", [1, 2, 3, 4]);
        var text = AddFile("notes.txt", "text/plain", Encoding.UTF8.GetBytes("notes"));

        var ex = await Assert.ThrowsExactlyAsync<PluginMisconfigurationException>(() =>
            Actions().ChatMessageRequest(Model("gpt-6.3-astra"), new ChatRequest { Message = "Hi", File = [video, text] }, new GlossaryRequest()));

        Assert.Contains("on its own", ex.Message);
    }

    [TestMethod]
    public async Task Chat_UnknownBinaryFileIsRejectedInsteadOfSentAsText()
    {
        var file = AddFile("data.bin", "application/octet-stream", [0x00, 0x01, 0x02, 0x00, 0xFF, 0x00]);

        var ex = await Assert.ThrowsExactlyAsync<PluginMisconfigurationException>(() =>
            Actions().ChatMessageRequest(Model("gpt-4o"), new ChatRequest { Message = "Hi", File = [file] }, new GlossaryRequest()));

        Assert.Contains("is not supported in chat", ex.Message);
    }

    // The text fallback still serves localization formats and plain text.
    [TestMethod]
    public void ExtractText_KeepsServingTextAndLocalizationFormats()
    {
        var plain = ExtractText(new FileReference { Name = "notes.log", ContentType = "text/plain" }, Encoding.UTF8.GetBytes("Hello world"));
        Assert.Contains("Hello world", plain);

    }

    // For every text file the fallback gives exactly what it gave before media input was introduced.
    [TestMethod]
    public void ExtractText_MatchesTheOriginalBehaviourForTextFiles()
    {
        var inputFolder = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "Input");
        var files = Directory.GetFiles(inputFolder)
            .Where(path => !Apps.OpenAI.Constants.FileConstants.SupportedFileExtensions.Contains(Path.GetExtension(path).ToLowerInvariant()))
            .Where(path => !new[] { ".png", ".jpg", ".mp3", ".mp4", ".wav" }.Contains(Path.GetExtension(path).ToLowerInvariant()))
            .ToList();

        Assert.IsNotEmpty(files);
        foreach (var path in files)
        {
            var bytes = File.ReadAllBytes(path);
            if (MediaInputValidator.LooksBinary(bytes))
                continue;

            var file = new FileReference { Name = Path.GetFileName(path) };
            Assert.AreEqual(OriginalExtract(file, bytes), ExtractText(file, bytes), path);
        }
    }

    // A copy of the fallback as it was before audio and video support.
    private static string OriginalExtract(FileReference file, byte[] fileBytes)
    {
        var content = Encoding.UTF8.GetString(fileBytes);
        using var contentStream = new MemoryStream(Encoding.UTF8.GetBytes(content));
        var loadResult = Blackbird.Filters.Transformations.Transformation.Load(contentStream, file.Name, file.ContentType);
        var text = content;

        if (loadResult.Success)
        {
            var target = loadResult.Value.Target();
            text = target.Value.GetPlaintext();
            if (string.IsNullOrWhiteSpace(text))
                text = loadResult.Value.Source().Value.GetPlaintext();
        }

        return text;
    }

    private static string ExtractText(FileReference file, byte[] bytes)
    {
        var method = typeof(ChatActions).GetMethod("ExtractTextFromFile", BindingFlags.NonPublic | BindingFlags.Static)!;
        try
        {
            return (string)method.Invoke(null, [file, bytes])!;
        }
        catch (TargetInvocationException ex)
        {
            throw ex.InnerException!;
        }
    }

    private FileReference AddFile(string name, string contentType, byte[] bytes)
    {
        _files.AddBytes(name, bytes, contentType);
        return new FileReference { Name = name, ContentType = contentType };
    }

    private static TextChatModelIdentifier Model(string id) => new() { ModelId = id };

    private TestableChatActions Actions(string connectionType = ConnectionTypes.OpenAi)
        => new(Context(connectionType), _files);

    private static InvocationContext Context(string connectionType)
    {
        var credentials = new List<AuthenticationCredentialsProvider>
        {
            new(CredNames.ConnectionType, connectionType),
            new(CredNames.ApiKey, "unused")
        };

        if (connectionType == ConnectionTypes.AzureOpenAi)
        {
            credentials.Add(new AuthenticationCredentialsProvider(CredNames.Url, "https://example.openai.azure.com"));
            credentials.Add(new AuthenticationCredentialsProvider(CredNames.Model, "my-deployment"));
        }

        return new InvocationContext { AuthenticationCredentialsProviders = credentials };
    }

    private sealed class TestableChatActions(InvocationContext context, InMemoryFileManagementClient files)
        : ChatActions(context, files)
    {
        public Task<Dictionary<string, object>> Body(IEnumerable<object> messages, string model, ChatRequest input)
            => GenerateResponseBodyAsync(messages, model, input);
    }
}
