namespace Common;

public static class Limits
{
    public const int ChunkSize = 64 * 1024;
    public const int DefaultMaxLineBytes = 256 * 1024;
    public const int MinMaxLineBytes = 128 * 1024;
    public const int MaxMaxLineBytes = 16 * 1024 * 1024;
    public const long DefaultMaxFileBytes = 1024 * 1024;
    public const long MaxMaxFileBytes = 2 * 1024 * 1024;
    public const int MaxContentLength = 2000;
    public const int MaxNameLength = 32;
    public const int MaxFileNameLength = 255;
    public const int NonceSize = 12;
    public const int TagSize = 16;
}