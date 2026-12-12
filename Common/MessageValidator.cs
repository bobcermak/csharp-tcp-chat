using System.Buffers;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Common;

public sealed record ParseResult(Message? Message, string? Error, string? RefId)
{
    public bool IsValid => Message is not null;
}

public static partial class MessageValidator
{
    [GeneratedRegex(@"\A[A-Za-z0-9_-]{1,32}\z")]
    private static partial Regex UserNamePattern();

    [GeneratedRegex(@"\A#[a-z0-9-]{1,32}\z")]
    private static partial Regex RoomNamePattern();

    [GeneratedRegex(@"\A[0-9a-fA-F]{64}\z")]
    private static partial Regex Sha256Pattern();

    public static bool IsValidUserName(string? name) => name is not null && UserNamePattern().IsMatch(name);

    public static bool IsValidRoomName(string? name) => name is not null && RoomNamePattern().IsMatch(name);

    // Deserializes one line and validates it; on failure returns the error and the message id when it can be read.
    public static ParseResult Parse(string line)
    {
        Message? message;
        try
        {
            message = JsonSerializer.Deserialize<Message>(line, Message.JsonOptions);
        }
        catch (JsonException)
        {
            return new ParseResult(null, "Invalid message.", TryReadId(line));
        }

        if (message is null)
        {
            return new ParseResult(null, "Invalid message.", null);
        }

        var error = Validate(message);
        return error is null
            ? new ParseResult(message, null, null)
            : new ParseResult(null, error, IsGuid(message.Id) ? message.Id : null);
    }

    // Checks the common fields and the required fields of the message type; returns null when the message is valid.
    public static string? Validate(Message message)
    {
        if (!Enum.IsDefined(message.Type))
        {
            return "Unknown message type.";
        }

        if (!IsGuid(message.Id))
        {
            return "Missing or invalid id.";
        }

        if (message.Sender is not null && !IsValidUserName(message.Sender))
        {
            return "Invalid sender.";
        }

        if (message.Content is not null && message.Content.Length > Limits.MaxContentLength)
        {
            return $"Content is longer than {Limits.MaxContentLength} characters.";
        }

        if (message.RefId is not null && !IsGuid(message.RefId))
        {
            return "Invalid refId.";
        }

        return message.Type switch
        {
            MessageType.Hello => Name(message.Content, "content") ?? Base64(message.PublicKey, "publicKey"),
            MessageType.Welcome => Name(message.Content, "content"),
            MessageType.Chat => Text(message.Content) ?? OptionalRoom(message.Target),
            MessageType.Private => Name(message.Target, "target")
                ?? Base64(message.Nonce, "nonce", Limits.NonceSize, Limits.NonceSize)
                ?? Base64(message.Ciphertext, "ciphertext")
                ?? Base64(message.Tag, "tag", Limits.TagSize, Limits.TagSize),
            MessageType.Receipt => Name(message.Target, "target") ?? Required(message.RefId, "refId"),
            MessageType.KeyRequest => Name(message.Target, "target"),
            MessageType.Key => Name(message.Content, "content") ?? Base64(message.PublicKey, "publicKey"),
            MessageType.Nick => Name(message.Content, "content"),
            MessageType.NickChanged => Name(message.Content, "content") ?? Name(message.Target, "target"),
            MessageType.Join => IsValidRoomName(message.Target) ? null : "Missing or invalid room in target.",
            MessageType.Context => OptionalRoom(message.Target),
            MessageType.FileStart => FileStart(message),
            MessageType.FileChunk => FileId(message.FileId)
                ?? (message.ChunkIndex is >= 0 ? null : "Missing or invalid chunkIndex.")
                ?? Base64(message.Data, "data", 1, Limits.ChunkSize),
            MessageType.FileEnd or MessageType.FileResult => FileId(message.FileId),
            MessageType.System or MessageType.Error => Text(message.Content),
            _ => null,
        };
    }

    private static string? FileStart(Message message)
    {
        if (Name(message.Target, "target") is { } targetError)
        {
            return targetError;
        }

        if (FileId(message.FileId) is { } idError)
        {
            return idError;
        }

        if (string.IsNullOrWhiteSpace(message.FileName) || message.FileName.Length > Limits.MaxFileNameLength)
        {
            return "Missing or invalid fileName.";
        }

        if (message.FileSize is not >= 0)
        {
            return "Missing or invalid fileSize.";
        }

        if (message.Sha256 is null || !Sha256Pattern().IsMatch(message.Sha256))
        {
            return "Missing or invalid sha256.";
        }

        var size = message.FileSize.Value;
        var expectedChunks = size / Limits.ChunkSize + (size % Limits.ChunkSize == 0 ? 0 : 1);
        return message.ChunkCount == expectedChunks ? null : "Missing chunkCount or it does not match fileSize.";
    }

    private static string? Name(string? value, string field) =>
        IsValidUserName(value) ? null : $"Missing or invalid user name in {field}.";

    private static string? Text(string? value) =>
        string.IsNullOrWhiteSpace(value) ? "Missing content." : null;

    private static string? Required(string? value, string field) =>
        value is null ? $"Missing {field}." : null;

    private static string? OptionalRoom(string? target) =>
        target is null || IsValidRoomName(target) ? null : "Invalid room in target.";

    private static string? FileId(string? value) =>
        IsGuid(value) ? null : "Missing or invalid fileId.";

    private static string? Base64(string? value, string field, int minBytes = 1, int maxBytes = int.MaxValue)
    {
        if (string.IsNullOrEmpty(value))
        {
            return $"Missing {field}.";
        }

        var buffer = ArrayPool<byte>.Shared.Rent(value.Length);
        try
        {
            if (!Convert.TryFromBase64String(value, buffer, out var length))
            {
                return $"Invalid base64 in {field}.";
            }

            return length < minBytes || length > maxBytes ? $"Invalid length of {field}." : null;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private static bool IsGuid(string? value) => Guid.TryParseExact(value, "D", out _);

    private static string? TryReadId(string line)
    {
        try
        {
            using var document = JsonDocument.Parse(line);
            if (document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("id", out var id)
                && id.ValueKind == JsonValueKind.String
                && IsGuid(id.GetString()))
            {
                return id.GetString();
            }
        }
        catch (JsonException)
        {
        }

        return null;
    }
}