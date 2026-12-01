using Apps.OpenAI.Actions.Base;
using Apps.OpenAI.Constants;
using Apps.OpenAI.Dtos;
using Apps.OpenAI.Models;
using Apps.OpenAI.Models.Identifiers;
using Apps.OpenAI.Models.Requests.Background;
using Apps.OpenAI.Models.Requests.Chat;
using Apps.OpenAI.Models.Requests.Reporting;
using Apps.OpenAI.Models.Responses.Background;
using Apps.OpenAI.Models.Responses.Chat;
using Apps.OpenAI.Utils;
using Blackbird.Applications.Sdk.Common;
using Blackbird.Applications.Sdk.Common.Actions;
using Blackbird.Applications.Sdk.Common.Exceptions;
using Blackbird.Applications.Sdk.Common.Invocation;
using Blackbird.Applications.SDK.Extensions.FileManagement.Interfaces;
using Blackbird.Filters.Constants;
using Blackbird.Filters.Enums;
using Blackbird.Filters.Extensions;
using Blackbird.Filters.Transformations;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace Apps.OpenAI.Actions;

[ActionList("Reporting")]
public class ReportingActions(InvocationContext invocationContext, IFileManagementClient fileManagementClient)
    : BaseActions(invocationContext, fileManagementClient)
{

    [Action("Create MQM report from file",
        Description = "Perform an LQA analysis on a translated XLIFF file. The result will be in the MQM framework form.")]
    public async Task<ChatResponse> CreateMqmReportFromXliff([ActionParameter] CreateMqmReportFromFileRequest request)
    {
        var effectiveModel = await ResolveTextChatModelAsync(request.ModelId);
        var stream = await FileManagementClient.DownloadAsync(request.File);
        var loadResult = Transformation.Load(stream, request.File.Name, request.File.ContentType);
        if (!loadResult.Success)
            throw new PluginMisconfigurationException(loadResult.Error);

        var content = loadResult.Value;

        content.SourceLanguage ??= request.SourceLanguage;
        content.TargetLanguage ??= request.TargetLanguage;

        if (content.TargetLanguage == null)
            throw new PluginMisconfigurationException("The target language is not defined yet. Please assign the target language in this action.");

        if (content.SourceLanguage == null)
        {
            var sourceContentResult = content.Source();
            if (!sourceContentResult.Success)
                throw new PluginMisconfigurationException(sourceContentResult.Error);
            var sourceContent = sourceContentResult.Value;
            var plaintext = sourceContent.GetPlaintext();
            content.SourceLanguage = await IdentifySourceLanguage(effectiveModel, plaintext);
        }

        var segments = content.GetUnits()
            .SelectMany(u => u.Segments)
            .Where(s => !s.IsIgnorbale)
            .Where(s => s.State == SegmentState.Translated || (request.IncludeFinalizedSegments == true && s.State == SegmentState.Final))
            .ToList();

        if (!segments.Any())
            throw new PluginApplicationException("The file does not contain any segments to process. Segments must be translated and have a non-ignorable state.");

        var (systemPrompt, userPrompt) = await BuildMqmPromptsFromXliff(request, content, segments);

        var messages = new List<ChatMessageDto>
        {
            new(MessageRoles.System, systemPrompt),
            new(MessageRoles.User, userPrompt)
        };

        var chatRequest = new BaseChatRequest
        {
            MaximumTokens = request.MaximumTokens
        };

        var response = await ExecuteApiRequestAsync(messages, effectiveModel, chatRequest);

        return new ChatResponse
        {
            SystemPrompt = systemPrompt,
            UserPrompt = userPrompt,
            Message = response.Choices.First().Message.Content,
            Usage = response.Usage,
        };
    }

    [Action("Create MQM report",
        Description = "Performs MQM analysis for translated text and outputs a report.")]
    public async Task<ChatResponse> GetLqaAnalysis([ActionParameter] TextChatModelIdentifier modelIdentifier,
        [ActionParameter] GetTranslationIssuesRequest input, [ActionParameter] GlossaryRequest glossary)
    {
        var systemPrompt = "Perform an LQA analysis and use the MQM error typology format using all 7 dimensions. " +
                           "Here is a brief description of the seven high-level error type dimensions: " +
                           "1. Terminology – errors arising when a term does not conform to normative domain or organizational terminology standards or when a term in the target text is not the correct, normative equivalent of the corresponding term in the source text. " +
                           "2. Accuracy – errors occurring when the target text does not accurately correspond to the propositional content of the source text, introduced by distorting, omitting, or adding to the message. " +
                           "3. Linguistic conventions  – errors related to the linguistic well-formedness of the text, including problems with grammaticality, spelling, punctuation, and mechanical correctness. " +
                           "4. Style – errors occurring in a text that are grammatically acceptable but are inappropriate because they deviate from organizational style guides or exhibit inappropriate language style. " +
                           "5. Locale conventions – errors occurring when the translation product violates locale-specific content or formatting requirements for data elements. " +
                           "6. Audience appropriateness – errors arising from the use of content in the translation product that is invalid or inappropriate for the target locale or target audience. " +
                           "7. Design and markup – errors related to the physical design or presentation of a translation product, including character, paragraph, and UI element formatting and markup, integration of text with graphical elements, and overall page or window layout. " +
                           "Provide a quality rating for each dimension from 0 (completely bad) to 10 (perfect). You are an expert linguist and your task is to perform a Language Quality Assessment on input sentences. " +
                           "Try to propose a fixed translation that would have no LQA errors. " +
                           "Formatting: use line spacing between each category. The category name should be bold.";

        if (glossary.Glossary != null)
            systemPrompt +=
                " Use the provided glossary entries for the respective languages. If there are discrepancies " +
                "between the translation and glossary, note them in the 'Terminology' part of the report, " +
                "along with terminology problems not related to the glossary.";

        if (input.AdditionalPrompt != null)
            systemPrompt = $"{systemPrompt} {input.AdditionalPrompt}";

        var userPrompt =
            $"{(input.SourceLanguage != null ? $"The {input.SourceLanguage} " : "")}\"{input.SourceText}\" was translated as \"{input.TargetText}\"{(input.TargetLanguage != null ? $" into {input.TargetLanguage}" : "")}.{(input.TargetAudience != null ? $" The target audience is {input.TargetAudience}" : "")}";

        if (glossary.Glossary != null)
        {
            var glossaryPromptPart = await GetGlossaryPromptPart(glossary.Glossary, input.SourceText, true);
            if (glossaryPromptPart != null) userPrompt += glossaryPromptPart;
        }

        var messages = new List<ChatMessageDto> { new(MessageRoles.System, systemPrompt), new(MessageRoles.User, userPrompt) };
        var response = await ExecuteApiRequestAsync(messages, modelIdentifier.ModelId);

        return new()
        {
            SystemPrompt = systemPrompt,
            UserPrompt = userPrompt,
            Message = response.Choices.First().Message.Content,
            Usage = response.Usage,
        };
    }

    [Action("Create MQM report in background",
        Description = "Starts background MQM analysis for translated file content and outputs a batch ID to download results later.")]
    public async Task<BackgroundProcessingResponse> CreateMqmReportInBackground([ActionParameter] CreateMqmReportInBackgroundRequest request)
    {
        var effectiveModel = await ResolveTextChatModelAsync(request.ModelId);
        if (!UniversalClient.GetModelCapabilities(effectiveModel).SupportsStructuredOutput)
        {
            throw new PluginMisconfigurationException(
                $"Model '{effectiveModel}' does not support Structured Outputs. Please select a compatible text model.");
        }

        var stream = await FileManagementClient.DownloadAsync(request.File);
        var loadResult = Transformation.Load(stream, request.File.Name, request.File.ContentType);
        if (!loadResult.Success)
            throw new PluginMisconfigurationException(loadResult.Error);

        var content = loadResult.Value;

        content.SourceLanguage ??= request.SourceLanguage;
        content.TargetLanguage ??= request.TargetLanguage;

        if (content.TargetLanguage == null)
            throw new PluginMisconfigurationException("The target language is not defined yet. Please assign the target language in this action.");

        if (content.SourceLanguage == null)
        {
            var sourceContentResult = content.Source();
            if (!sourceContentResult.Success)
                throw new PluginMisconfigurationException(sourceContentResult.Error);
            var sourceContent = sourceContentResult.Value;
            content.SourceLanguage = await IdentifySourceLanguage(effectiveModel, sourceContent.GetPlaintext());
        }

        var units = content.GetUnits();
        var segments = units.SelectMany(x => x.Segments);
        segments = segments.Where(x => !x.IsIgnorbale && x.State == SegmentState.Translated).ToList();

        var batchRequests = new List<object>();
        var bucketSize = request.GetBucketingSize();
        var segmentList = segments.ToList();

        var segmentBuckets = new List<List<Segment>>();
        for (int i = 0; i < segmentList.Count; i += bucketSize)
        {
            var bucket = segmentList.Skip(i).Take(bucketSize).ToList();
            segmentBuckets.Add(bucket);
        }

        foreach (var (bucket, bucketIndex) in segmentBuckets.Select((bucket, index) => (bucket, index)))
        {
            var systemPrompt = "Perform an LQA analysis and use the MQM error typology format using all 7 dimensions for each provided segment: " +
                           "1. Terminology – errors arising when a term does not conform to normative domain or organizational terminology standards or when a term in the target text is not the correct, normative equivalent of the corresponding term in the source text. " +
                           "2. Accuracy – errors occurring when the target text does not accurately correspond to the propositional content of the source text, introduced by distorting, omitting, or adding to the message. " +
                           "3. Linguistic conventions  – errors related to the linguistic well-formedness of the text, including problems with grammaticality, spelling, punctuation, and mechanical correctness. " +
                           "4. Style – errors occurring in a text that are grammatically acceptable but are inappropriate because they deviate from organizational style guides or exhibit inappropriate language style. " +
                           "5. Locale conventions – errors occurring when the translation product violates locale-specific content or formatting requirements for data elements. " +
                           "6. Audience appropriateness – errors arising from the use of content in the translation product that is invalid or inappropriate for the target locale or target audience. " +
                           "7. Design and markup – errors related to the physical design or presentation of a translation product, including character, paragraph, and UI element formatting and markup, integration of text with graphical elements, and overall page or window layout. " +
                           "Provide a quality rating for each dimension from 0 (completely bad) to 10 (perfect). You are an expert linguist and your task is to perform a Language Quality Assessment on input segments. " +
                           "Try to propose a fixed translation that would have no LQA errors. " +
                           "Formatting: use line spacing between each category. The category name should be bold. Return the MQM reports in the specified JSON format.";

            if (request.AdditionalInstructions != null)
                systemPrompt = $"{systemPrompt} {request.AdditionalInstructions}";

            var userPrompt = "Analyze the following segments:\n\n";

            foreach (var (segment, segmentIndex) in bucket.Select((seg, idx) => (seg, idx)))
            {
                var globalIndex = bucketIndex * bucketSize + segmentIndex;
                var sourceText = segment.GetSource();
                var targetText = segment.GetTarget();

                userPrompt += $"ID: {globalIndex}\n" +
                             $"Source ({content.SourceLanguage}): {sourceText}\n" +
                             $"Translation ({content.TargetLanguage}): {targetText}\n" +
                             $"{(request.TargetAudience != null ? $"Target audience: {request.TargetAudience}\n" : "")}\n";
            }

            if (request.Glossary != null)
            {
                var combinedText = string.Join(" ", bucket.Select(s => s.GetSource()));
                var glossaryPromptPart = await GetGlossaryPromptPart(request.Glossary, combinedText, true);
                if (!string.IsNullOrEmpty(glossaryPromptPart))
                {
                    userPrompt += $"\nGlossary terms:\n{glossaryPromptPart}";
                }
            }

            var batchRequest = new
            {
                custom_id = bucketIndex.ToString(),
                method = "POST",
                url = "/v1/responses",
                body = new
                {
                    model = effectiveModel,
                    store = false,
                    input = new object[]
                    {
                        new
                        {
                            role = "system",
                            content = systemPrompt
                        },
                        new
                        {
                            role = "user",
                            content = userPrompt
                        }
                    },
                    text = new
                    {
                        format = ResponseFormats.GetMqmReportResponseFormat()
                    }
                }
            };

            batchRequests.Add(batchRequest);
        }

        if (!batchRequests.Any())
        {
            throw new PluginApplicationException("The file does not contain any segments to process. Segments must be translated and have a non-ignorable state.");
        }

        var batchResponse = await CreateBatchAsync(batchRequests);
        content.MetaData.Add(new Metadata("background-type", "mqm-report") { Category = [Meta.Categories.Blackbird] });

        return new BackgroundProcessingResponse
        {
            BatchId = batchResponse.Id,
            Status = batchResponse.Status,
            CreatedAt = batchResponse.CreatedAt,
            ExpectedCompletionTime = batchResponse.ExpectedCompletionTime,
            TransformationFile = await FileManagementClient.UploadAsync(content.ToStream(), MediaTypes.Xliff2, content.BilingualFileName)
        };
    }

    private async Task<(string systemPrompt, string userPrompt)> BuildMqmPromptsFromXliff(
        CreateMqmReportFromFileRequest request,
        Transformation content,
        List<Segment> segments)
    {
        var sourceLanguage = content.SourceLanguage!;
        var targetLanguage = content.TargetLanguage!;

        var defaultSystemPrompt =
            "Perform an LQA analysis and use the MQM error typology format using all 7 dimensions. " +
            "Here is a brief description of the seven high-level error type dimensions: " +
            "1. Terminology – errors arising when a term does not conform to normative domain or organizational terminology standards or when a term in the target text is not the correct, normative equivalent of the corresponding term in the source text. " +
            "2. Accuracy – errors occurring when the target text does not accurately correspond to the propositional content of the source text, introduced by distorting, omitting, or adding to the message. " +
            "3. Linguistic conventions – errors related to the linguistic well-formedness of the text, including problems with grammaticality, spelling, punctuation, and mechanical correctness. " +
            "4. Style – errors occurring in a text that are grammatically acceptable but are inappropriate because they deviate from organizational style guides or exhibit inappropriate language style. " +
            "5. Locale conventions – errors occurring when the translation product violates locale-specific content or formatting requirements for data elements. " +
            "6. Audience appropriateness – errors arising from the use of content in the translation product that is invalid or inappropriate for the target locale or target audience. " +
            "7. Design and markup – errors related to the physical design or presentation of a translation product, including character, paragraph, and UI element formatting and markup, integration of text with graphical elements, and overall page or window layout. " +
            "Provide a quality rating for each dimension from 0 (completely bad) to 10 (perfect). " +
            "You are an expert linguist and your task is to perform a Language Quality Assessment on input segments. " +
            "Do not propose a fixed translation, only report on the errors. " +
            "Formatting: use line spacing between each category. The category name should be bold.";

        var systemPrompt = string.IsNullOrWhiteSpace(request.CustomSystemPrompt)
            ? defaultSystemPrompt
            : request.CustomSystemPrompt;

        if (!string.IsNullOrWhiteSpace(request.AdditionalPrompt))
            systemPrompt = $"{systemPrompt} {request.AdditionalPrompt}";

        var items = segments.Select(s => new
        {
            Id = s.Id,
            Source = s.GetSource(),
            Target = s.GetTarget()
        });

        var tuJson = JsonSerializer.Serialize(items, new JsonSerializerOptions { WriteIndented = true });

        var userPrompt =
            $"Here are the translation units from {sourceLanguage} into {targetLanguage}:\n" +
            tuJson +
            $"{(request.TargetAudience != null ? $"\nTarget audience: {request.TargetAudience}" : "")}";

        if (request.Glossary != null)
        {
            var combinedSource = string.Join(" ", segments.Select(s => s.GetSource()));
            var glossaryPromptPart = await GetGlossaryPromptPart(request.Glossary, combinedSource, filter: true);
            if (!string.IsNullOrWhiteSpace(glossaryPromptPart))
                userPrompt += glossaryPromptPart;
        }

        return (systemPrompt, userPrompt);
    }
}
