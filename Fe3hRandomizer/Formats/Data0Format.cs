using System.Buffers.Binary;
using Fe3hRandomizer.Models;
namespace Fe3hRandomizer.Formats;
public sealed class Data0Format
{
    public const int EntryLength = 32;
    public Data0Entry ReadEntry(ReadOnlySpan<byte> entry)
    {
        if (entry.Length != EntryLength) throw new InvalidDataException("DATA0 entries must be exactly 32 bytes.");
        return new(
            Data1Offset: BinaryPrimitives.ReadUInt64LittleEndian(entry),
            StoredLength: BinaryPrimitives.ReadUInt64LittleEndian(entry[16..]),
            UncompressedLength: BinaryPrimitives.ReadUInt64LittleEndian(entry[8..]));
    }
    public ValidationResult ValidateLength(long length) => length >= 0 && length % EntryLength == 0 ? ValidationResult.Success : new([new Diagnostic(DiagnosticSeverity.Error, "DATA0001", "DATA0.bin length must be a multiple of 32 bytes.")]);
}
