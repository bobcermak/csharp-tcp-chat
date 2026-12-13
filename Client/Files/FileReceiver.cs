using System.Security.Cryptography;
using Common;

namespace Client.Files;

internal sealed class FileReceiver(Func<Message, Task> send, ConsoleView view, string directory, long maxFileBytes, TimeProvider? time = null)
{
    public const int MaxFiles = 20;
    public const long MaxTotalBytes = 20 * 1024 * 1024;
    public static readonly TimeSpan IdleTimeout = TimeSpan.FromSeconds(30);
    private const int MaxNameAttempts = 1000;

    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private readonly Lock _lock = new();
    private readonly Dictionary<string, Incoming> _incoming = [];
    private int _usedFiles;
    private long _usedBytes;

    public async Task HandleAsync(Message message)
    {
        switch (message.Type)
        {
            case MessageType.FileStart:
                await StartAsync(message);
                break;
            case MessageType.FileChunk:
                await ChunkAsync(message);
                break;
            case MessageType.FileEnd:
                await EndAsync(message);
                break;
        }
    }

    // Handles a fileResult from the server that cancels an incoming transfer; returns false when the transfer is not ours.
    public Task<bool> HandleResultAsync(Message result)
    {
        Incoming? incoming;
        lock (_lock)
        {
            _incoming.TryGetValue(result.FileId!, out incoming);
        }

        if (incoming is null || !Claim(incoming))
        {
            return Task.FromResult(false);
        }

        ReleaseQuota(incoming);
        view.Error($"Přenos souboru {incoming.Name} od {incoming.Sender} zrušen: {result.Content ?? "bez důvodu"}");
        return Task.FromResult(true);
    }

    public async Task SweepAsync()
    {
        Incoming[] expired;
        lock (_lock)
        {
            var now = _time.GetUtcNow();
            expired = [.. _incoming.Values.Where(i => now - i.LastActivity >= IdleTimeout)];
        }

        foreach (var incoming in expired)
        {
            await FailAsync(incoming, claimed: false, $"Přenos vypršel ({IdleTimeout.TotalSeconds:0} s bez dat).");
        }
    }

    // Accepts an announced file when it fits our size limit and the per-run quota; the quota is reserved until the transfer fails.
    private async Task StartAsync(Message start)
    {
        if (start.Sender is not { } sender)
        {
            return;
        }

        var name = SafeFileName.Clean(start.FileName);
        var size = start.FileSize!.Value;
        string? refusal = null;
        lock (_lock)
        {
            if (_incoming.ContainsKey(start.FileId!))
            {
                return;
            }

            if (size > maxFileBytes)
            {
                refusal = $"Soubor má {size} B, příjemce povoluje nejvýš {maxFileBytes} B.";
            }
            else if (_usedFiles >= MaxFiles || _usedBytes + size > MaxTotalBytes)
            {
                refusal = $"Příjemce už v tomto běhu přijal {MaxFiles} souborů nebo {MaxTotalBytes / 1024 / 1024} MB.";
            }
            else
            {
                _usedFiles++;
                _usedBytes += size;
                _incoming[start.FileId!] = new Incoming(start.FileId!, sender, name, size, start.Sha256!, new byte[start.ChunkCount!.Value][])
                {
                    LastActivity = _time.GetUtcNow(),
                };
            }
        }

        if (refusal is not null)
        {
            view.Error($"Soubor {name} od {sender} odmítnut: {refusal}");
            await send(Result(start.FileId!, refusal));
            return;
        }

        view.Info($"{sender} posílá soubor {name} ({Kilobytes(size)} kB).");
    }

    private async Task ChunkAsync(Message chunk)
    {
        Incoming failed;
        string reason;
        lock (_lock)
        {
            if (!_incoming.TryGetValue(chunk.FileId!, out var incoming))
            {
                return;
            }

            var index = chunk.ChunkIndex!.Value;
            var data = Convert.FromBase64String(chunk.Data!);
            if (index >= incoming.Chunks.Length || incoming.Chunks[index] is not null)
            {
                reason = $"Chunk {index} je duplicitní nebo mimo rozsah.";
            }
            else if (data.Length != ExpectedChunkLength(incoming, index))
            {
                reason = $"Chunk {index} má špatnou velikost.";
            }
            else
            {
                incoming.Chunks[index] = data;
                incoming.LastActivity = _time.GetUtcNow();
                return;
            }

            failed = incoming;
        }

        await FailAsync(failed, claimed: false, reason);
    }

    private async Task EndAsync(Message end)
    {
        Incoming? incoming;
        lock (_lock)
        {
            _incoming.TryGetValue(end.FileId!, out incoming);
        }

        if (incoming is null || !Claim(incoming))
        {
            return;
        }

        if (incoming.Chunks.Any(c => c is null))
        {
            await FailAsync(incoming, claimed: true, $"Chybí chunky ({incoming.Chunks.Count(c => c is null)} z {incoming.Chunks.Length}).");
            return;
        }

        var content = incoming.Chunks.SelectMany(c => c!).ToArray();
        if (!string.Equals(Convert.ToHexStringLower(SHA256.HashData(content)), incoming.Sha256, StringComparison.OrdinalIgnoreCase))
        {
            await FailAsync(incoming, claimed: true, "Nesouhlasí SHA-256, soubor je poškozený.");
            return;
        }

        string path;
        try
        {
            path = await SaveAsync(incoming.Name, content);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            await FailAsync(incoming, claimed: true, $"Soubor nejde uložit: {e.Message}");
            return;
        }

        view.Info($"Soubor {incoming.Name} od {incoming.Sender} uložen do {path}.");
        await send(Message.Create(MessageType.FileResult) with { FileId = incoming.FileId, Ok = true });
    }

    // Writes the verified file into the downloads folder under a free name; never overwrites and never leaves the folder.
    private async Task<string> SaveAsync(string name, byte[] content)
    {
        var folder = Path.GetFullPath(directory);
        Directory.CreateDirectory(folder);
        var stem = Path.GetFileNameWithoutExtension(name);
        var extension = Path.GetExtension(name);
        for (var attempt = 0; attempt < MaxNameAttempts; attempt++)
        {
            var candidate = attempt == 0 ? name : $"{stem} ({attempt}){extension}";
            var path = Path.GetFullPath(Path.Combine(folder, candidate));
            if (!string.Equals(Path.GetDirectoryName(path), Path.TrimEndingDirectorySeparator(folder), StringComparison.Ordinal))
            {
                throw new IOException("cesta vede mimo složku downloads.");
            }

            FileStream stream;
            try
            {
                stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
            }
            catch (IOException) when (File.Exists(path) || Directory.Exists(path))
            {
                continue;
            }

            try
            {
                await using (stream)
                {
                    await stream.WriteAsync(content);
                }
            }
            catch
            {
                File.Delete(path);
                throw;
            }

            return path;
        }

        throw new IOException("není volný název souboru.");
    }

    private async Task FailAsync(Incoming incoming, bool claimed, string reason)
    {
        if (!claimed && !Claim(incoming))
        {
            return;
        }

        ReleaseQuota(incoming);
        view.Error($"Soubor {incoming.Name} od {incoming.Sender} se nepodařilo přijmout: {reason}");
        await send(Result(incoming.FileId, reason));
    }

    // Takes the transfer out of the table exactly once, so the end, a failure, a timeout and a server cancellation never both act on it.
    private bool Claim(Incoming incoming)
    {
        lock (_lock)
        {
            if (incoming.Claimed)
            {
                return false;
            }

            incoming.Claimed = true;
            _incoming.Remove(incoming.FileId);
            return true;
        }
    }

    private void ReleaseQuota(Incoming incoming)
    {
        lock (_lock)
        {
            _usedFiles--;
            _usedBytes -= incoming.Size;
        }
    }

    private static Message Result(string fileId, string reason) =>
        Message.Create(MessageType.FileResult) with { FileId = fileId, Ok = false, Content = reason };

    private static int ExpectedChunkLength(Incoming incoming, int index) =>
        index < incoming.Chunks.Length - 1 ? Limits.ChunkSize : (int)(incoming.Size - (long)index * Limits.ChunkSize);

    private static long Kilobytes(long bytes) => (bytes + 1023) / 1024;

    private sealed class Incoming(string fileId, string sender, string name, long size, string sha256, byte[]?[] chunks)
    {
        public string FileId { get; } = fileId;
        public string Sender { get; } = sender;
        public string Name { get; } = name;
        public long Size { get; } = size;
        public string Sha256 { get; } = sha256;
        public byte[]?[] Chunks { get; } = chunks;
        public DateTimeOffset LastActivity { get; set; }
        public bool Claimed { get; set; }
    }
}