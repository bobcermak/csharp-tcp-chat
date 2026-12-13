using System.Security.Cryptography;
using Common;

namespace Client.Files;

internal sealed class FileSender(Func<Message, Task> send, ConsoleView view, long maxFileBytes, TimeProvider? time = null)
{
    public static readonly TimeSpan ResultTimeout = TimeSpan.FromSeconds(30);

    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private readonly Lock _lock = new();
    private readonly Dictionary<string, Outgoing> _outgoing = [];

    // Checks the file, then sends fileStart, the chunks and fileEnd; stops early when the transfer fails meanwhile.
    public async Task SendAsync(string target, string path)
    {
        path = path.Trim().Trim('"');
        byte[] content;
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists)
            {
                view.Error($"Soubor {path} neexistuje.");
                return;
            }

            if (info.Length > maxFileBytes)
            {
                view.Error(TooBig(info.Length));
                return;
            }

            content = await File.ReadAllBytesAsync(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            view.Error($"Soubor {path} nejde přečíst: {e.Message}");
            return;
        }

        if (content.Length > maxFileBytes)
        {
            view.Error(TooBig(content.Length));
            return;
        }

        var name = Path.GetFileName(path);
        if (name.Length > Limits.MaxFileNameLength)
        {
            name = name[^Limits.MaxFileNameLength..];
            if (char.IsLowSurrogate(name[0]))
            {
                name = name[1..];
            }
        }

        var chunkCount = (content.Length + Limits.ChunkSize - 1) / Limits.ChunkSize;
        var start = Message.Create(MessageType.FileStart) with
        {
            Target = target,
            FileId = Message.NewId(),
            FileName = name,
            FileSize = content.Length,
            Sha256 = Convert.ToHexStringLower(SHA256.HashData(content)),
            ChunkCount = chunkCount,
        };
        var outgoing = new Outgoing(start.FileId!, start.Id!, target, name);
        lock (_lock)
        {
            _outgoing[outgoing.FileId] = outgoing;
        }

        view.Info($"Posílám soubor {name} ({(content.Length + 1023) / 1024} kB) uživateli {target}.");
        await send(start);
        for (var index = 0; index < chunkCount; index++)
        {
            if (!IsActive(outgoing))
            {
                return;
            }

            var offset = index * Limits.ChunkSize;
            await send(Message.Create(MessageType.FileChunk) with
            {
                FileId = outgoing.FileId,
                ChunkIndex = index,
                Data = Convert.ToBase64String(content, offset, Math.Min(Limits.ChunkSize, content.Length - offset)),
            });
        }

        if (!IsActive(outgoing))
        {
            return;
        }

        await send(Message.Create(MessageType.FileEnd) with { FileId = outgoing.FileId });
        lock (_lock)
        {
            outgoing.Deadline = _time.GetUtcNow() + ResultTimeout;
        }
    }

    // Shows the result of our transfer; returns false when the fileId does not belong to a transfer we are sending.
    public bool HandleResult(Message result)
    {
        Outgoing? outgoing;
        lock (_lock)
        {
            _outgoing.Remove(result.FileId!, out outgoing);
        }

        if (outgoing is null)
        {
            return false;
        }

        if (result.Ok)
        {
            view.Info($"Soubor {outgoing.Name} doručen uživateli {result.Sender ?? outgoing.Target}.");
        }
        else
        {
            view.Error($"Soubor {outgoing.Name} se nepodařilo poslat: {result.Content ?? "bez důvodu"}");
        }

        return true;
    }

    // An error or system reply to our fileStart (rate limit warning, mute, invalid message) means the server dropped the transfer.
    public void HandleReply(Message reply)
    {
        if (reply.RefId is null || reply.Type is not (MessageType.Error or MessageType.System))
        {
            return;
        }

        Outgoing? outgoing;
        lock (_lock)
        {
            outgoing = _outgoing.Values.FirstOrDefault(o => o.StartId == reply.RefId);
            if (outgoing is not null)
            {
                _outgoing.Remove(outgoing.FileId);
            }
        }

        if (outgoing is not null)
        {
            view.Error($"Soubor {outgoing.Name} se neposlal, server přenos nepřijal.");
        }
    }

    public void Sweep()
    {
        Outgoing[] expired;
        lock (_lock)
        {
            var now = _time.GetUtcNow();
            expired = [.. _outgoing.Values.Where(o => o.Deadline <= now)];
            foreach (var outgoing in expired)
            {
                _outgoing.Remove(outgoing.FileId);
            }
        }

        foreach (var outgoing in expired)
        {
            view.Error($"Uživatel {outgoing.Target} nepotvrdil soubor {outgoing.Name} do {ResultTimeout.TotalSeconds:0} s.");
        }
    }

    private bool IsActive(Outgoing outgoing)
    {
        lock (_lock)
        {
            return _outgoing.ContainsKey(outgoing.FileId);
        }
    }

    private string TooBig(long size) => $"Soubor má {size} B, limit je {maxFileBytes} B (--max-file).";

    private sealed class Outgoing(string fileId, string startId, string target, string name)
    {
        public string FileId { get; } = fileId;
        public string StartId { get; } = startId;
        public string Target { get; } = target;
        public string Name { get; } = name;
        public DateTimeOffset? Deadline { get; set; }
    }
}