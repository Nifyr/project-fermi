namespace Fe3hRandomizer.Models;

/// <summary>A table declared by an expandable game-data file's directory.</summary>
public sealed record ExpandableTable(int Index, uint Offset, uint Length, uint EntryCount, uint EntryLength)
{
    public const int HeaderLength = 64;
    public long EntriesOffset => (long)Offset + HeaderLength;
    public long EntriesLength => (long)EntryCount * EntryLength;
}
