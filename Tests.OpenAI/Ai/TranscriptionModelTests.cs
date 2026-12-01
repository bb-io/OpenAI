using Apps.OpenAI.DataSourceHandlers.ModelDataSourceHandlers;
using Apps.OpenAI.Dtos;
using Apps.OpenAI.Models;
using Blackbird.Applications.Sdk.Common.Exceptions;

namespace Tests.OpenAI.Ai;

[TestClass]
public class TranscriptionModelTests
{
    // Audio models returned by /v1/models in December 2026, with their creation dates.
    private static readonly ModelDto[] AccountModels =
    [
        Model("gpt-live-transcribe", "2026-07-27"),
        Model("gpt-transcribe", "2026-07-27"),
        Model("gpt-realtime-whisper", "2026-05-05"),
        Model("gpt-realtime-translate", "2026-05-05"),
        Model("gpt-4o-mini-tts-2025-12-15", "2025-12-13"),
        Model("gpt-4o-mini-transcribe-2025-03-20", "2025-12-13"),
        Model("gpt-4o-mini-transcribe-2025-12-15", "2025-12-13"),
        Model("gpt-4o-transcribe-diarize", "2025-06-24"),
        Model("gpt-4o-mini-transcribe", "2025-03-15"),
        Model("gpt-4o-transcribe", "2025-03-15"),
        Model("tts-1", "2023-04-19"),
        Model("whisper-1", "2023-02-27")
    ];

    [TestMethod]
    public void DefaultModel_IsGptTranscribe()
    {
        Assert.AreEqual("gpt-transcribe", TranscriptionModelOrdering.SelectDefaultModel(AccountModels));
    }

    [TestMethod]
    public void DefaultModel_FallsBackToNewestNonDiarizationModel()
    {
        var models = AccountModels.Where(x => x.Id != "gpt-transcribe");

        Assert.AreEqual("gpt-4o-mini-transcribe", TranscriptionModelOrdering.SelectDefaultModel(models));
    }

    [TestMethod]
    public void DefaultModel_IsNullWhenNoTranscriptionModelIsAvailable()
    {
        Assert.IsNull(TranscriptionModelOrdering.SelectDefaultModel([Model("gpt-live-transcribe", "2026-07-27")]));
    }

    [TestMethod]
    public void ModelList_ExcludesLiveRealtimeAndSpeechModels()
    {
        var ids = TranscriptionModelOrdering
            .Sort(AccountModels.Where(x => TranscriptionModelOrdering.IsTranscriptionModel(x.Id)))
            .Select(x => x.Id)
            .ToList();

        CollectionAssert.AreEqual(
            new[]
            {
                "gpt-transcribe",
                "gpt-4o-transcribe-diarize",
                "gpt-4o-mini-transcribe",
                "gpt-4o-transcribe",
                "whisper-1",
                "gpt-4o-mini-transcribe-2025-03-20",
                "gpt-4o-mini-transcribe-2025-12-15"
            },
            ids);
    }

    [TestMethod]
    [DataRow("whisper-1", "verbose_json")]
    [DataRow("gpt-transcribe", "json")]
    [DataRow("gpt-4o-transcribe", "json")]
    [DataRow("gpt-4o-mini-transcribe-2025-12-15", "json")]
    [DataRow("gpt-4o-transcribe-diarize", "diarized_json")]
    [DataRow("GPT-4o-Transcribe-Diarize-2026-01-01", "diarized_json")]
    public void ResponseFormat_DependsOnModelFamily(string model, string expected)
    {
        Assert.AreEqual(expected, TranscriptionModelCapabilities.For(model).ResponseFormatFor(timestampsRequested: false));
    }

    [TestMethod]
    public void UnknownDeployment_UsesVerboseJsonOnlyWhenTimestampsAreRequested()
    {
        var capabilities = TranscriptionModelCapabilities.For("my-whisper-deployment");

        Assert.AreEqual("json", capabilities.ResponseFormatFor(timestampsRequested: false));
        Assert.AreEqual("verbose_json", capabilities.ResponseFormatFor(timestampsRequested: true));
        capabilities.ValidateRequest("my-whisper-deployment", "prompt", ["word"], ["term"]);
    }

    [TestMethod]
    public void GptTranscribe_AcceptsKeywordsButRejectsTimestamps()
    {
        var capabilities = TranscriptionModelCapabilities.For("gpt-transcribe");

        capabilities.ValidateRequest("gpt-transcribe", "prompt", null, ["DeLorean"]);

        var exception = Assert.ThrowsExactly<PluginMisconfigurationException>(() =>
            capabilities.ValidateRequest("gpt-transcribe", null, ["word"], null));

        StringAssert.Contains(exception.Message, "Timestamp granularities are not supported");
    }

    [TestMethod]
    public void Diarization_RejectsPrompt()
    {
        var exception = Assert.ThrowsExactly<PluginMisconfigurationException>(() =>
            TranscriptionModelCapabilities.For("gpt-4o-transcribe-diarize")
                .ValidateRequest("gpt-4o-transcribe-diarize", "prompt", null, null));

        StringAssert.Contains(exception.Message, "Prompt parameter is not supported");
    }

    [TestMethod]
    public void Whisper_RejectsKeywords()
    {
        Assert.ThrowsExactly<PluginMisconfigurationException>(() =>
            TranscriptionModelCapabilities.For("whisper-1").ValidateRequest("whisper-1", null, null, ["term"]));
    }

    private static ModelDto Model(string id, string created) => new()
    {
        Id = id,
        Created = (int)DateTimeOffset.Parse(created).ToUnixTimeSeconds()
    };
}
