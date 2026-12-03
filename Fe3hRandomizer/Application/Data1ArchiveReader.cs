using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

internal static class Data1ArchiveReader
{
    public static async Task<byte[]> ReadAsync(Stream stream, Data0Entry entry, ulong index, CancellationToken cancellationToken)
    {
        if (entry.StoredLength > int.MaxValue)
            throw new InvalidDataException($"DATA0 index {index} is too large to load safely.");

        var archiveLength = (ulong)stream.Length;
        if (entry.Data1Offset > archiveLength || entry.StoredLength > archiveLength - entry.Data1Offset)
            throw new InvalidDataException($"DATA0 index {index} points outside DATA1.bin.");

        stream.Position = (long)entry.Data1Offset;
        var bytes = new byte[(int)entry.StoredLength];
        await stream.ReadExactlyAsync(bytes, cancellationToken);
        return bytes;
    }
}
