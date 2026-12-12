using System.Text.Json;
using System.Text.Json.Serialization;

namespace Common;

public sealed record Message
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    public MessageType Type { get; init; }
    public string? Id { get; init; }
    public string? Sender { get; init; }
    public string? Target { get; init; }
    public string? Content { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool RequestReceipt { get; init; }

    public string? RefId { get; init; }
    public string? PublicKey { get; init; }
    public string? Nonce { get; init; }
    public string? Ciphertext { get; init; }
    public string? Tag { get; init; }
    public string? FileId { get; init; }
    public string? FileName { get; init; }
    public long? FileSize { get; init; }
    public string? Sha256 { get; init; }
    public int? ChunkIndex { get; init; }
    public int? ChunkCount { get; init; }
    public string? Data { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Ok { get; init; }

    public string[]? Items { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool History { get; init; }

    public static string NewId() => Guid.NewGuid().ToString();

    public static Message Create(MessageType type) => new() { Type = type, Id = NewId() };

    public static Message SystemText(string text) => Create(MessageType.System) with { Content = text };

    public static Message ErrorText(string text, string? refId = null) => Create(MessageType.Error) with { Content = text, RefId = refId };

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);
}