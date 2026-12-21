using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Apps.OpenAI.Models;
using Blackbird.Applications.Sdk.Common.Exceptions;
using Blackbird.Applications.Sdk.Common.Files;

namespace Apps.OpenAI.Utils;

public static class MediaInputValidator
{
    // Blackbird accepts files up to 100 MB, which is also below the OpenAI limits for audio (100 MiB uploaded).
    public const long MaxFileBytes = 100L * 1024 * 1024;

    // Inline audio is capped at 50 MiB including the base64 encoding, so larger clips are uploaded instead.
    public const int MaxInlineAudioBytes = 30 * 1024 * 1024;

    private static readonly Dictionary<string, string> AudioMimeByExtension = new(StringComparer.OrdinalIgnoreCase)
    {
        [".wav"] = "audio/wav",
        [".mp3"] = "audio/mpeg",
        [".m4a"] = "audio/mp4",
        [".webm"] = "audio/webm",
        [".ogg"] = "audio/ogg"
    };

    private static readonly Dictionary<string, string> AudioMimeAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["audio/wav"] = "audio/wav",
        ["audio/x-wav"] = "audio/wav",
        ["audio/wave"] = "audio/wav",
        ["audio/mpeg"] = "audio/mpeg",
        ["audio/mp3"] = "audio/mpeg",
        ["audio/mp4"] = "audio/mp4",
        ["audio/m4a"] = "audio/mp4",
        ["audio/x-m4a"] = "audio/mp4",
        ["audio/webm"] = "audio/webm",
        ["audio/ogg"] = "audio/ogg"
    };

    // Other containers (such as AVI) are not rejected by the API: the model just answers that it cannot open them.
    private static readonly Dictionary<string, string> VideoMimeByExtension = new(StringComparer.OrdinalIgnoreCase)
    {
        [".mp4"] = "video/mp4",
        [".mov"] = "video/quicktime",
        [".webm"] = "video/webm"
    };

    private static readonly HashSet<string> VideoMimeTypes = new(VideoMimeByExtension.Values, StringComparer.OrdinalIgnoreCase);

    private static readonly string[] AudioExtensions = [".wav", ".mp3", ".m4a", ".ogg", ".oga", ".pcm"];

    private static readonly string[] VideoExtensions =
        [".mp4", ".m4v", ".mov", ".webm", ".avi", ".mkv", ".mpeg", ".mpg", ".wmv", ".flv", ".3gp"];

    public static string AudioFormatsText => "WAV, MP3, M4A, WebM, Ogg";

    public static string VideoFormatsText => "MP4, MOV, WebM";

    // The content type decides first, so that a .webm file labelled audio/webm is audio. Without a content
    // type, .webm is treated as video.
    public static MediaKind? GetMediaKind(FileReference file)
    {
        var extension = Path.GetExtension(file.Name ?? string.Empty);

        // Some systems label TypeScript sources as video/mp2t, so a .ts file keeps being handled as text.
        if (extension.Equals(".ts", StringComparison.OrdinalIgnoreCase))
            return null;

        var contentType = NormalizeContentType(file.ContentType);
        if (contentType.StartsWith("audio/", StringComparison.Ordinal))
            return MediaKind.Audio;
        if (contentType.StartsWith("video/", StringComparison.Ordinal))
            return MediaKind.Video;

        if (AudioExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
            return MediaKind.Audio;
        if (VideoExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
            return MediaKind.Video;

        return null;
    }

    // Checks the file against the documented formats and the size limit, and returns the MIME type to send.
    public static string ValidateAndGetMimeType(FileReference file, MediaKind kind, long sizeInBytes)
    {
        if (sizeInBytes <= 0)
            throw new PluginMisconfigurationException($"The file '{file.Name}' is empty.");

        if (sizeInBytes > MaxFileBytes)
        {
            throw new PluginMisconfigurationException(
                $"The file '{file.Name}' is too large ({sizeInBytes / 1024 / 1024} MB). " +
                $"The maximum size for audio and video files is {MaxFileBytes / 1024 / 1024} MB.");
        }

        var mimeType = kind == MediaKind.Audio ? ResolveAudioMimeType(file) : ResolveVideoMimeType(file);
        if (mimeType != null)
            return mimeType;

        var formats = kind == MediaKind.Audio ? AudioFormatsText : VideoFormatsText;
        var label = kind == MediaKind.Audio ? "audio" : "video";
        throw new PluginMisconfigurationException(
            $"The {label} file '{file.Name}' (content type '{file.ContentType}') is not in a supported format. " +
            $"Supported {label} formats: {formats}.");
    }

    // Content that contains NUL bytes is not text. UTF-16 and UTF-32 text legitimately contains them, so a BOM is
    // taken as a sign of text.
    public static bool LooksBinary(byte[] bytes)
    {
        if (bytes.Length >= 2 && ((bytes[0] == 0xFF && bytes[1] == 0xFE) || (bytes[0] == 0xFE && bytes[1] == 0xFF)))
            return false;

        var length = Math.Min(bytes.Length, 8192);
        for (var i = 0; i < length; i++)
        {
            if (bytes[i] == 0)
                return true;
        }

        return false;
    }

    private static string? ResolveAudioMimeType(FileReference file)
    {
        var extension = Path.GetExtension(file.Name ?? string.Empty);
        if (AudioMimeByExtension.TryGetValue(extension, out var byExtension))
        {
            // A .webm file labelled video/webm is still sent to the audio input as audio/webm.
            return byExtension;
        }

        return AudioMimeAliases.TryGetValue(NormalizeContentType(file.ContentType), out var byContentType)
            ? byContentType
            : null;
    }

    private static string? ResolveVideoMimeType(FileReference file)
    {
        var extension = Path.GetExtension(file.Name ?? string.Empty);
        if (VideoMimeByExtension.TryGetValue(extension, out var byExtension))
            return byExtension;

        var contentType = NormalizeContentType(file.ContentType);
        return VideoMimeTypes.Contains(contentType) ? contentType : null;
    }

    private static string NormalizeContentType(string? contentType)
    {
        if (string.IsNullOrWhiteSpace(contentType))
            return string.Empty;

        var separator = contentType.IndexOf(';');
        return (separator >= 0 ? contentType[..separator] : contentType).Trim().ToLowerInvariant();
    }
}
