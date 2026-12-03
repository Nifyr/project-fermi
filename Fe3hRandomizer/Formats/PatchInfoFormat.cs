using System.Buffers.Binary;
using System.Text;
using Fe3hRandomizer.Models;
namespace Fe3hRandomizer.Formats;
public sealed class PatchInfoFormat
{
    public const int Info2Length = 16, Info0EntryLength = 288, Info1EntryLength = 280;
    public PatchInfoHeader ReadHeader(ReadOnlySpan<byte> info2)
    {
        if (info2.Length != Info2Length) throw new InvalidDataException($"INFO2.bin must be exactly {Info2Length} bytes.");
        return new(BinaryPrimitives.ReadInt64LittleEndian(info2), BinaryPrimitives.ReadInt64LittleEndian(info2[8..]));
    }
    public byte[] CreateHeader(PatchInfoHeader header)
    {
        if (header.ReplacementEntryCount < 0 || header.AdditionEntryCount < 0) throw new ArgumentOutOfRangeException(nameof(header));
        var bytes = new byte[Info2Length]; BinaryPrimitives.WriteInt64LittleEndian(bytes, header.ReplacementEntryCount); BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(8), header.AdditionEntryCount); return bytes;
    }
    public ValidationResult Validate(PatchInfoHeader header, long info0Length, long info1Length)
    {
        var valid = header.ReplacementEntryCount >= 0 && header.AdditionEntryCount >= 0 && info0Length == header.ReplacementEntryCount * Info0EntryLength && info1Length == header.AdditionEntryCount * Info1EntryLength;
        return valid ? ValidationResult.Success : new([new Diagnostic(DiagnosticSeverity.Error, "PATCHINFO001", "INFO0/INFO1 lengths do not match INFO2 entry counts.")]);
    }
    public PatchReplacementEntry ReadReplacementEntry(ReadOnlySpan<byte> entry)
    {
        if (entry.Length != Info0EntryLength) throw new InvalidDataException("Invalid INFO0 entry length.");
        return new(BinaryPrimitives.ReadUInt64LittleEndian(entry), BinaryPrimitives.ReadInt64LittleEndian(entry[8..]), BinaryPrimitives.ReadInt64LittleEndian(entry[16..]), ReadPath(entry[32..]))
        {
            CompressionFlag = BinaryPrimitives.ReadUInt64LittleEndian(entry[24..])
        };
    }
    public PatchAdditionEntry ReadAdditionEntry(ReadOnlySpan<byte> entry)
    {
        if (entry.Length != Info1EntryLength) throw new InvalidDataException("Invalid INFO1 entry length.");
        return new(ReadPath(entry[24..]))
        {
            HeaderValue0 = BinaryPrimitives.ReadUInt64LittleEndian(entry),
            HeaderValue8 = BinaryPrimitives.ReadUInt64LittleEndian(entry[8..]),
            HeaderValue16 = BinaryPrimitives.ReadUInt64LittleEndian(entry[16..])
        };
    }
    public byte[] CreateReplacementEntry(PatchReplacementEntry replacement)
    {
        if (replacement.UncompressedSize < 0 || replacement.StoredSize < 0) throw new ArgumentOutOfRangeException(nameof(replacement));
        var pathBytes = Encoding.UTF8.GetBytes(replacement.RomPath);
        if (pathBytes.Length >= Info0EntryLength - 32) throw new InvalidDataException("INFO0 replacement path is too long.");
        var bytes = new byte[Info0EntryLength];
        BinaryPrimitives.WriteUInt64LittleEndian(bytes, replacement.Data0EntryIndex);
        BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(8), replacement.UncompressedSize);
        BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(16), replacement.StoredSize);
        BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(24), replacement.CompressionFlag);
        pathBytes.CopyTo(bytes, 32);
        return bytes;
    }
    public byte[] CreateAdditionEntry(PatchAdditionEntry addition)
    {
        var pathBytes = Encoding.UTF8.GetBytes(addition.RomPath);
        if (pathBytes.Length >= Info1EntryLength - 24) throw new InvalidDataException("INFO1 addition path is too long.");
        var bytes = new byte[Info1EntryLength];
        BinaryPrimitives.WriteUInt64LittleEndian(bytes, addition.HeaderValue0);
        BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(8), addition.HeaderValue8);
        BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(16), addition.HeaderValue16);
        pathBytes.CopyTo(bytes, 24);
        return bytes;
    }
    public IReadOnlyList<PatchReplacementEntry> ReadReplacementEntries(ReadOnlySpan<byte> info0)
    {
        if (info0.Length % Info0EntryLength != 0) throw new InvalidDataException("INFO0.bin length is not aligned to replacement entries.");
        var entries = new PatchReplacementEntry[info0.Length / Info0EntryLength];
        for (var index = 0; index < entries.Length; index++)
            entries[index] = ReadReplacementEntry(info0.Slice(index * Info0EntryLength, Info0EntryLength));
        return entries;
    }
    public IReadOnlyList<PatchAdditionEntry> ReadAdditionEntries(ReadOnlySpan<byte> info1)
    {
        if (info1.Length % Info1EntryLength != 0) throw new InvalidDataException("INFO1.bin length is not aligned to addition entries.");
        var entries = new PatchAdditionEntry[info1.Length / Info1EntryLength];
        for (var index = 0; index < entries.Length; index++) entries[index] = ReadAdditionEntry(info1.Slice(index * Info1EntryLength, Info1EntryLength));
        return entries;
    }
    private static string ReadPath(ReadOnlySpan<byte> bytes) => Encoding.UTF8.GetString(bytes[..(bytes.IndexOf((byte)0) is var index && index >= 0 ? index : bytes.Length)]);
}
