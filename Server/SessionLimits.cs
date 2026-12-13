namespace Server;

internal sealed record SessionLimits(
    int QueueCapacity,
    long QueueMaxBytes,
    int FloodLimit,
    TimeSpan FloodWindow,
    TimeSpan HelloTimeout,
    TimeSpan WriterDrainTimeout,
    TimeSpan LingerTimeout,
    int? SendBufferSize)
{
    public TimeSpan FileIdleTimeout { get; init; } = TimeSpan.FromSeconds(30);

    public static SessionLimits Default { get; } = new(
        QueueCapacity: 1000,
        QueueMaxBytes: 4 * 1024 * 1024,
        FloodLimit: 50,
        FloodWindow: TimeSpan.FromSeconds(1),
        HelloTimeout: TimeSpan.FromSeconds(10),
        WriterDrainTimeout: TimeSpan.FromSeconds(2),
        LingerTimeout: TimeSpan.FromSeconds(1),
        SendBufferSize: null);
}