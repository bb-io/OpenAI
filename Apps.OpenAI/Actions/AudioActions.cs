using Apps.OpenAI.Actions.Base;
using Apps.OpenAI.Api.Requests;
using Apps.OpenAI.Dtos;
using Apps.OpenAI.Extensions;
using Apps.OpenAI.Models;
using Apps.OpenAI.Models.Identifiers;
using Apps.OpenAI.Models.Requests;
using Apps.OpenAI.Models.Requests.Audio;
using Apps.OpenAI.Models.Responses.Audio;
using Blackbird.Applications.Sdk.Common;
using Blackbird.Applications.Sdk.Common.Actions;
using Blackbird.Applications.Sdk.Common.Exceptions;
using Blackbird.Applications.Sdk.Common.Invocation;
using Blackbird.Applications.Sdk.Utils.Extensions.Files;
using Blackbird.Applications.SDK.Extensions.FileManagement.Interfaces;
using RestSharp;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Apps.OpenAI.Actions;

[ActionList("Audio")]
public class AudioActions(InvocationContext invocationContext, IFileManagementClient fileManagementClient)
    : BaseActions(invocationContext, fileManagementClient)
{
    [Action("Create English translation (deprecated)", Description = "Translates speech from an audio or video file into English text. " +
        "OpenAI shuts down this endpoint on February 26, 2027. Use 'Create transcription' and then 'Translate text' instead, which also supports languages other than English.")]
    public async Task<TranslationResponse> CreateTranslation([ActionParameter] TranslationRequest input)
    {
        var request = new OpenAIRequest("/audio/translations", Method.Post);
        var fileStream = await FileManagementClient.DownloadAsync(input.File);
        var fileBytes = await fileStream.GetByteData();
        request.AddFile("file", fileBytes, input.File.Name);
        request.AddParameter("model", UniversalClient.GetModel("whisper-1"));
        request.AddParameter("response_format", "verbose_json");
        request.AddParameter("temperature", input.Temperature ?? 0);

        var response = await UniversalClient.ExecuteWithErrorHandling<TextDto>(request);
        return new() { TranslatedText = response.Text };
    }

    [Action("Create transcription", Description = "Transcribes speech from an audio or video file and outputs text.")]
    public async Task<TranscriptionResponse> CreateTranscription(
        [ActionParameter] AudioModelIdentifier audioModelIdentifier,
        [ActionParameter] TranscriptionRequest input)
    {
        var model = await UniversalClient.ResolveTranscriptionModelAsync(audioModelIdentifier.ModelId);
        var capabilities = TranscriptionModelCapabilities.For(model);
        var timestampGranularities = NonEmpty(input.TimestampGranularities);
        var keywords = NonEmpty(input.Keywords);
        capabilities.ValidateRequest(model, input.Prompt, timestampGranularities, keywords);

        var request = GenerateBaseAudioRequest(model, "/audio/transcriptions", Method.Post);

        var fileStream = await FileManagementClient.DownloadAsync(input.File);
        var fileBytes = await fileStream.GetByteData();
        request.AddFile("file", fileBytes, input.File.Name);

        request.AddParameter("response_format", capabilities.ResponseFormatFor(timestampGranularities.Count > 0));
        request.AddParameter("temperature", input.Temperature ?? 0);
        request.AddParameterIfNotNull("language", input.Language);
        request.AddParameterIfNotNull("prompt", input.Prompt);

        if (capabilities.IsDiarization)
        {
            request.AddParameter("chunking_strategy", "auto");
        }

        foreach (var granularity in timestampGranularities)
        {
            request.AddParameter("timestamp_granularities[]", granularity);
        }

        foreach (var keyword in keywords)
        {
            request.AddParameter("keywords[]", keyword);
        }

        var response = await UniversalClient.ExecuteWithErrorHandling<TranscriptionDto>(request);
        var words = response.Words?.Select(x => new WordResponse(x)).ToList() ?? [];
        var segments = response.Segments?.Select(x => new SegmentResponse(x)).ToList() ?? [];

        return new()
        {
            Transcription = BuildTranscription(response, capabilities.IsDiarization),
            Words = words,
            Segments = segments,
            DetectedLanguages = response.Languages?
                .Select(x => x.Code)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .ToList() ?? []
        };

        static List<string> NonEmpty(IEnumerable<string>? values)
            => values?.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()).ToList() ?? [];

        static string BuildTranscription(TranscriptionDto response, bool isDiarizationModel)
        {
            if (response.Segments is null || response.Segments.Length == 0)
            {
                return response.Text;
            }

            if (isDiarizationModel)
            {
                var speakerTurns = new List<string>();
                string? currentSpeaker = null;
                var currentText = new List<string>();
                
                foreach (var segment in response.Segments.Where(x => x is not null && !string.IsNullOrWhiteSpace(x.Text)))
                {
                    var speaker = string.IsNullOrWhiteSpace(segment.Speaker) ? "Unknown" : segment.Speaker.Trim();
                    var text = segment.Text.Trim();

                    if (!string.Equals(currentSpeaker, speaker, StringComparison.Ordinal))
                    {
                        AddSpeakerTurn(speakerTurns, currentSpeaker, currentText);
                        currentSpeaker = speaker;
                        currentText = [text];
                        continue;
                    }

                    currentText.Add(text);
                }

                AddSpeakerTurn(speakerTurns, currentSpeaker, currentText);
                return speakerTurns.Count > 0 ? string.Join(Environment.NewLine, speakerTurns) : response.Text;
            }

            var segmentTexts = response.Segments
                .Where(x => x is not null && !string.IsNullOrWhiteSpace(x.Text))
                .Select(x => x.Text.Trim());

            var joinedSegments = string.Join(Environment.NewLine, segmentTexts);

            return !string.IsNullOrWhiteSpace(joinedSegments) ? joinedSegments : response.Text;
        }

        static void AddSpeakerTurn(List<string> speakerTurns, string? speaker, List<string> currentText)
        {
            if (string.IsNullOrWhiteSpace(speaker) || currentText.Count == 0)
            {
                return;
            }

            speakerTurns.Add($"{speaker}: {string.Join(Environment.NewLine, currentText)}");
        }
    }

    [Action("Create speech", Description = "Generates speech audio from input text.")]
    public async Task<CreateSpeechResponse> CreateSpeech(
        [ActionParameter] SpeechCreationModelIdentifier modelIdentifier,
        [ActionParameter] CreateSpeechRequest input)
    {
        var model = await UniversalClient.ResolveSpeechModelAsync(modelIdentifier.ModelId);
        var voice = string.IsNullOrWhiteSpace(input.Voice) ? "alloy" : input.Voice.Trim();
        var responseFormat = input.ResponseFormat ?? "mp3";
        SpeechModelCapabilities.For(model).ValidateRequest(model, voice, input.Instructions);

        var body = new Dictionary<string, object>
        {
            ["model"] = model,
            ["input"] = input.InputText,
            ["voice"] = voice,
            ["response_format"] = responseFormat,
            ["speed"] = input.Speed ?? 1.0f
        };

        if (!string.IsNullOrWhiteSpace(input.Instructions))
        {
            body["instructions"] = input.Instructions;
        }

        var request = new OpenAIRequest("/audio/speech", Method.Post);
        request.AddJsonBody(body);

        var response = await UniversalClient.ExecuteWithErrorHandling(request);

        using var stream = new MemoryStream(response.RawBytes);
        var fileName = string.IsNullOrWhiteSpace(input.OutputAudioName) ? voice : input.OutputAudioName;
        var file = await FileManagementClient.UploadAsync(stream, response.ContentType, $"{fileName}.{responseFormat}");

        return new(file);
    }
}
