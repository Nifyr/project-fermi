namespace Fe3hRandomizer.Models;
public sealed record PatchReplacementEntry(ulong Data0EntryIndex, long UncompressedSize, long StoredSize, string RomPath)
{
    public ulong CompressionFlag { get; init; }
}

public sealed record PatchAdditionEntry(string RomPath)
{
    public ulong HeaderValue0 { get; init; }
    public ulong HeaderValue8 { get; init; }
    public ulong HeaderValue16 { get; init; }
    public bool HasEmptyHeader => (HeaderValue0 | HeaderValue8 | HeaderValue16) == 0;
}
