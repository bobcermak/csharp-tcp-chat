using Common;

namespace Server;

internal sealed record RateLimitSettings(int PerSecond, TimeSpan WarnWindow, TimeSpan Mute)
{
    public static RateLimitSettings Default { get; } = new(5, TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(10));
}

internal sealed class RateLimiter(RateLimitSettings settings, TimeProvider time)
{
    private static readonly TimeSpan Window = TimeSpan.FromSeconds(1);

    private readonly Queue<DateTimeOffset> _passed = new();
    private DateTimeOffset? _lastExceed;
    private DateTimeOffset? _mutedUntil;
    private DateTimeOffset? _lastMutedReply;

    // Lets a counted message through, or drops it and says why: a warning on the first exceed, a mute on a repeated one; the rest of a burst right after a warning is dropped silently.
    public bool TryPass(out Message? reply)
    {
        var now = time.GetUtcNow();
        reply = null;
        if (_mutedUntil is { } until)
        {
            if (now < until)
            {
                if (_lastMutedReply is not { } last || now - last >= Window)
                {
                    _lastMutedReply = now;
                    reply = Message.ErrorText($"Ztlumen/a ještě {(int)Math.Ceiling((until - now).TotalSeconds)} s.");
                }

                return false;
            }

            _mutedUntil = null;
            _passed.Clear();
        }

        while (_passed.TryPeek(out var oldest) && now - oldest >= Window)
        {
            _passed.Dequeue();
        }

        if (_passed.Count < settings.PerSecond)
        {
            _passed.Enqueue(now);
            return true;
        }

        if (_lastExceed is { } warned && now - warned < Window)
        {
            return false;
        }

        if (_lastExceed is { } previous && now - previous <= settings.WarnWindow)
        {
            _lastExceed = null;
            _mutedUntil = now + settings.Mute;
            _lastMutedReply = now;
            reply = Message.SystemText($"Ztlumen/a na {settings.Mute.TotalSeconds:0} s.");
            return false;
        }

        _lastExceed = now;
        reply = Message.SystemText(
            $"Posíláš víc než {settings.PerSecond} zpráv za sekundu, zprávy navíc se zahazují. Další překročení do {settings.WarnWindow.TotalSeconds:0} s tě ztlumí na {settings.Mute.TotalSeconds:0} s.");
        return false;
    }
}