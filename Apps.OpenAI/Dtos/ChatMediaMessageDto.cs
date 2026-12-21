using Apps.OpenAI.Models;

namespace Apps.OpenAI.Dtos;

// A user message that carries one audio or video file together with the prompt text.
// Audio is sent inline as a data URL, or by FileId once uploaded; video is always sent by FileId.
public record ChatMediaMessageDto(
    string Role,
    MediaKind Kind,
    string FileName,
    string MimeType,
    byte[] Data,
    string Text) : BaseChatMessageDto(Role)
{
    public string? FileId { get; set; }
}
