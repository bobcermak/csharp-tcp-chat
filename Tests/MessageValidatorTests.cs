using Common;

namespace Tests;

public class MessageValidatorTests
{
    private static readonly string Key = Convert.ToBase64String(new byte[91]);
    private static readonly string Nonce = Convert.ToBase64String(new byte[Limits.NonceSize]);
    private static readonly string Tag = Convert.ToBase64String(new byte[Limits.TagSize]);
    private static readonly string Cipher = Convert.ToBase64String(new byte[5]);
    private static readonly string FileId = Guid.NewGuid().ToString();
    private static readonly string Hash = new('a', 64);

    public static TheoryData<Message> ValidMessages() => new()
    {
        Msg(MessageType.Hello) with { Content = "alice", PublicKey = Key },
        Msg(MessageType.Welcome) with { Content = "Alice" },
        Msg(MessageType.Chat) with { Content = "ahoj všichni" },
        Msg(MessageType.Chat) with { Content = "ahoj", Target = "#room-1", Sender = "bob" },
        Msg(MessageType.Private) with { Target = "bob", Nonce = Nonce, Ciphertext = Cipher, Tag = Tag, RequestReceipt = true },
        Msg(MessageType.Receipt) with { Target = "bob", RefId = Guid.NewGuid().ToString() },
        Msg(MessageType.KeyRequest) with { Target = "bob" },
        Msg(MessageType.Key) with { Content = "bob", PublicKey = Key },
        Msg(MessageType.List),
        Msg(MessageType.List) with { Items = ["alice", "bob"] },
        Msg(MessageType.Nick) with { Content = "new_name" },
        Msg(MessageType.NickChanged) with { Content = "old", Target = "new" },
        Msg(MessageType.Join) with { Target = "#general" },
        Msg(MessageType.Leave),
        Msg(MessageType.Rooms),
        Msg(MessageType.Rooms) with { Items = ["#x (3)"] },
        Msg(MessageType.Context),
        Msg(MessageType.Context) with { Target = "#x" },
        Msg(MessageType.FileStart) with { Target = "bob", FileId = FileId, FileName = "a.txt", FileSize = Limits.ChunkSize + 1, Sha256 = Hash, ChunkCount = 2 },
        Msg(MessageType.FileStart) with { Target = "bob", FileId = FileId, FileName = "empty.txt", FileSize = 0, Sha256 = Hash, ChunkCount = 0 },
        Msg(MessageType.FileChunk) with { FileId = FileId, ChunkIndex = 0, Data = Convert.ToBase64String(new byte[Limits.ChunkSize]) },
        Msg(MessageType.FileEnd) with { FileId = FileId },
        Msg(MessageType.FileResult) with { FileId = FileId, Ok = true },
        Msg(MessageType.FileResult) with { FileId = FileId, Ok = false, Content = "hash mismatch" },
        Msg(MessageType.System) with { Content = "alice joined" },
        Msg(MessageType.Error) with { Content = "bad", RefId = Guid.NewGuid().ToString() },
    };

    public static TheoryData<string, Message> InvalidMessages() => new()
    {
        { "missing id", new Message { Type = MessageType.Leave } },
        { "id not guid", new Message { Type = MessageType.Leave, Id = "abc" } },
        { "unknown type value", new Message { Type = 0, Id = Message.NewId() } },
        { "hello no content", Msg(MessageType.Hello) with { PublicKey = Key } },
        { "hello no key", Msg(MessageType.Hello) with { Content = "alice" } },
        { "hello bad name", Msg(MessageType.Hello) with { Content = "al ice", PublicKey = Key } },
        { "hello long name", Msg(MessageType.Hello) with { Content = new string('a', 33), PublicKey = Key } },
        { "hello key not base64", Msg(MessageType.Hello) with { Content = "alice", PublicKey = "***" } },
        { "welcome no content", Msg(MessageType.Welcome) },
        { "chat no content", Msg(MessageType.Chat) },
        { "chat empty content", Msg(MessageType.Chat) with { Content = "" } },
        { "chat too long", Msg(MessageType.Chat) with { Content = new string('a', Limits.MaxContentLength + 1) } },
        { "chat target not room", Msg(MessageType.Chat) with { Content = "x", Target = "bob" } },
        { "chat bad sender", Msg(MessageType.Chat) with { Content = "x", Sender = "a b" } },
        { "private no target", Msg(MessageType.Private) with { Nonce = Nonce, Ciphertext = Cipher, Tag = Tag } },
        { "private no nonce", Msg(MessageType.Private) with { Target = "bob", Ciphertext = Cipher, Tag = Tag } },
        { "private no ciphertext", Msg(MessageType.Private) with { Target = "bob", Nonce = Nonce, Tag = Tag } },
        { "private no tag", Msg(MessageType.Private) with { Target = "bob", Nonce = Nonce, Ciphertext = Cipher } },
        { "private short nonce", Msg(MessageType.Private) with { Target = "bob", Nonce = Cipher, Ciphertext = Cipher, Tag = Tag } },
        { "private short tag", Msg(MessageType.Private) with { Target = "bob", Nonce = Nonce, Ciphertext = Cipher, Tag = Cipher } },
        { "private target room", Msg(MessageType.Private) with { Target = "#x", Nonce = Nonce, Ciphertext = Cipher, Tag = Tag } },
        { "receipt no target", Msg(MessageType.Receipt) with { RefId = Guid.NewGuid().ToString() } },
        { "receipt no refId", Msg(MessageType.Receipt) with { Target = "bob" } },
        { "receipt refId not guid", Msg(MessageType.Receipt) with { Target = "bob", RefId = "x" } },
        { "keyRequest no target", Msg(MessageType.KeyRequest) },
        { "key no content", Msg(MessageType.Key) with { PublicKey = Key } },
        { "key no key", Msg(MessageType.Key) with { Content = "bob" } },
        { "nick no content", Msg(MessageType.Nick) },
        { "nick bad name", Msg(MessageType.Nick) with { Content = "" } },
        { "nickChanged no target", Msg(MessageType.NickChanged) with { Content = "old" } },
        { "nickChanged no content", Msg(MessageType.NickChanged) with { Target = "new" } },
        { "join no target", Msg(MessageType.Join) },
        { "join no hash", Msg(MessageType.Join) with { Target = "room" } },
        { "join uppercase", Msg(MessageType.Join) with { Target = "#Room" } },
        { "context target not room", Msg(MessageType.Context) with { Target = "bob" } },
        { "fileStart no target", Msg(MessageType.FileStart) with { FileId = FileId, FileName = "a", FileSize = 1, Sha256 = Hash, ChunkCount = 1 } },
        { "fileStart no fileId", Msg(MessageType.FileStart) with { Target = "bob", FileName = "a", FileSize = 1, Sha256 = Hash, ChunkCount = 1 } },
        { "fileStart no fileName", Msg(MessageType.FileStart) with { Target = "bob", FileId = FileId, FileSize = 1, Sha256 = Hash, ChunkCount = 1 } },
        { "fileStart no fileSize", Msg(MessageType.FileStart) with { Target = "bob", FileId = FileId, FileName = "a", Sha256 = Hash, ChunkCount = 1 } },
        { "fileStart no sha256", Msg(MessageType.FileStart) with { Target = "bob", FileId = FileId, FileName = "a", FileSize = 1, ChunkCount = 1 } },
        { "fileStart no chunkCount", Msg(MessageType.FileStart) with { Target = "bob", FileId = FileId, FileName = "a", FileSize = 1, Sha256 = Hash } },
        { "fileStart bad sha256", Msg(MessageType.FileStart) with { Target = "bob", FileId = FileId, FileName = "a", FileSize = 1, Sha256 = "zz", ChunkCount = 1 } },
        { "fileStart negative size", Msg(MessageType.FileStart) with { Target = "bob", FileId = FileId, FileName = "a", FileSize = -1, Sha256 = Hash, ChunkCount = 0 } },
        { "fileStart chunkCount mismatch", Msg(MessageType.FileStart) with { Target = "bob", FileId = FileId, FileName = "a", FileSize = Limits.ChunkSize + 1, Sha256 = Hash, ChunkCount = 1 } },
        { "fileStart fileId not guid", Msg(MessageType.FileStart) with { Target = "bob", FileId = "x", FileName = "a", FileSize = 1, Sha256 = Hash, ChunkCount = 1 } },
        { "fileChunk no fileId", Msg(MessageType.FileChunk) with { ChunkIndex = 0, Data = Cipher } },
        { "fileChunk no index", Msg(MessageType.FileChunk) with { FileId = FileId, Data = Cipher } },
        { "fileChunk no data", Msg(MessageType.FileChunk) with { FileId = FileId, ChunkIndex = 0 } },
        { "fileChunk negative index", Msg(MessageType.FileChunk) with { FileId = FileId, ChunkIndex = -1, Data = Cipher } },
        { "fileChunk data too big", Msg(MessageType.FileChunk) with { FileId = FileId, ChunkIndex = 0, Data = Convert.ToBase64String(new byte[Limits.ChunkSize + 1]) } },
        { "fileChunk data not base64", Msg(MessageType.FileChunk) with { FileId = FileId, ChunkIndex = 0, Data = "%%%" } },
        { "fileEnd no fileId", Msg(MessageType.FileEnd) },
        { "fileResult no fileId", Msg(MessageType.FileResult) with { Ok = true } },
        { "system no content", Msg(MessageType.System) },
        { "error no content", Msg(MessageType.Error) },
        { "error refId not guid", Msg(MessageType.Error) with { Content = "x", RefId = "1" } },
    };

    [Theory]
    [MemberData(nameof(ValidMessages))]
    public void AcceptsValidMessage(Message message)
    {
        Assert.Null(MessageValidator.Validate(message));
    }

    [Theory]
    [MemberData(nameof(InvalidMessages))]
    public void RejectsInvalidMessage(string _, Message message)
    {
        Assert.NotNull(MessageValidator.Validate(message));
    }

    [Fact]
    public void EveryTypeHasAValidSample()
    {
        var covered = ValidMessages().Cast<object[]>().Select(row => ((Message)row[0]).Type).ToHashSet();

        Assert.Equal(Enum.GetValues<MessageType>().ToHashSet(), covered);
    }

    [Theory]
    [InlineData("alice", true)]
    [InlineData("A_b-9", true)]
    [InlineData("", false)]
    [InlineData(null, false)]
    [InlineData("a b", false)]
    [InlineData("#room", false)]
    [InlineData("žluťák", false)]
    public void ValidatesUserNames(string? name, bool expected)
    {
        Assert.Equal(expected, MessageValidator.IsValidUserName(name));
    }

    [Fact]
    public void UserNameLengthLimit()
    {
        Assert.True(MessageValidator.IsValidUserName(new string('a', Limits.MaxNameLength)));
        Assert.False(MessageValidator.IsValidUserName(new string('a', Limits.MaxNameLength + 1)));
    }

    [Theory]
    [InlineData("#general", true)]
    [InlineData("#a-1", true)]
    [InlineData("general", false)]
    [InlineData("#", false)]
    [InlineData("#Big", false)]
    [InlineData("#a_b", false)]
    [InlineData(null, false)]
    public void ValidatesRoomNames(string? name, bool expected)
    {
        Assert.Equal(expected, MessageValidator.IsValidRoomName(name));
    }

    [Fact]
    public void ParseRoundTripsSerializedMessage()
    {
        var original = Msg(MessageType.Private) with { Target = "bob", Nonce = Nonce, Ciphertext = Cipher, Tag = Tag, RequestReceipt = true };

        var result = MessageValidator.Parse(original.ToJson());

        Assert.True(result.IsValid);
        Assert.Equal(original.Id, result.Message!.Id);
        Assert.Equal(MessageType.Private, result.Message.Type);
        Assert.True(result.Message.RequestReceipt);
    }

    [Fact]
    public void SerializesCamelCaseAndOmitsUnusedFields()
    {
        var json = (Msg(MessageType.NickChanged) with { Content = "old", Target = "new" }).ToJson();

        Assert.Contains("\"type\":\"nickChanged\"", json);
        Assert.DoesNotContain("publicKey", json);
        Assert.DoesNotContain("requestReceipt", json);
        Assert.DoesNotContain("history", json);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[1,2]")]
    [InlineData("{\"type\":\"leave\"}")]
    [InlineData("{\"type\":3,\"id\":\"8d3b4a3c-7c19-4f7e-9d5a-0d6b0e0f1a2b\"}")]
    public void ParseRejectsGarbage(string line)
    {
        var result = MessageValidator.Parse(line);

        Assert.False(result.IsValid);
        Assert.NotNull(result.Error);
    }

    [Fact]
    public void ParseReportsRefIdForUnknownType()
    {
        var id = Guid.NewGuid().ToString();

        var result = MessageValidator.Parse($"{{\"type\":\"teleport\",\"id\":\"{id}\"}}");

        Assert.False(result.IsValid);
        Assert.Equal(id, result.RefId);
    }

    [Fact]
    public void ParseReportsRefIdForFailedValidation()
    {
        var id = Guid.NewGuid().ToString();

        var result = MessageValidator.Parse($"{{\"type\":\"chat\",\"id\":\"{id}\"}}");

        Assert.False(result.IsValid);
        Assert.Equal(id, result.RefId);
    }

    [Fact]
    public void ParseDoesNotReportInvalidIdAsRefId()
    {
        var result = MessageValidator.Parse("{\"type\":\"teleport\",\"id\":\"<script>\"}");

        Assert.Null(result.RefId);
    }

    private static Message Msg(MessageType type) => Message.Create(type);
}