using System.Buffers.Binary;
using System.Text;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Formats;

internal sealed class TextBinDocument
{
    private readonly List<Language> languages;

    private TextBinDocument(List<Language> languages) => this.languages = languages;

    public TextSlot[] GetSlots(int languageIndex) => languages[languageIndex].Tables.SelectMany(table => table.Lines).ToArray();

    public static TextBinDocument Read(byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        if (bytes.Length < 28) throw new InvalidDataException("TextBin is missing its language directory.");
        var count = ReadUInt32(bytes, 0);
        if (count < 3 || count > 64 || 4L + count * 8L > bytes.Length) throw new InvalidDataException("TextBin has an invalid language directory.");
        var languages = new List<Language>();
        for (var languageIndex = 0; languageIndex < count; languageIndex++)
        {
            var directory = checked(4 + languageIndex * 8);
            var start = checked((int)ReadUInt32(bytes, directory)); var length = checked((int)ReadUInt32(bytes, directory + 4));
            if (start < 0 || length < 4 || start > bytes.Length || length > bytes.Length - start) throw new InvalidDataException("TextBin language section is outside the file.");
            languages.Add(Language.Read(bytes.AsSpan(start, length).ToArray()));
        }
        return new(languages);
    }

    public byte[] Write()
    {
        var parts = languages.Select(language => language.Write()).ToArray();
        var result = new byte[checked(4 + parts.Length * 8 + parts.Sum(part => part.Length))];
        BinaryPrimitives.WriteUInt32LittleEndian(result, checked((uint)parts.Length));
        var offset = 4 + parts.Length * 8;
        for (var index = 0; index < parts.Length; index++)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(4 + index * 8), checked((uint)offset));
            BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(8 + index * 8), checked((uint)parts[index].Length));
            parts[index].CopyTo(result, offset); offset += parts[index].Length;
        }
        return result;
    }

    private sealed class Language(List<Table> tables, byte[] originalBytes)
    {
        public List<Table> Tables { get; } = tables;
        public static Language Read(byte[] bytes)
        {
            var count = ReadUInt32(bytes, 0);
            if (count > 20_000 || 4L + count * 8L > bytes.Length) throw new InvalidDataException("TextBin has an invalid table directory.");
            var tables = new List<Table>();
            for (var index = 0; index < count; index++)
            {
                var directory = checked(4 + index * 8); var start = checked((int)ReadUInt32(bytes, directory)); var length = checked((int)ReadUInt32(bytes, directory + 4));
                if (length < 16 || start < 0 || start > bytes.Length || length > bytes.Length - start) throw new InvalidDataException("TextBin table is outside its language section.");
                tables.Add(Table.Read(bytes.AsSpan(start, length).ToArray()));
            }
            return new(tables, bytes);
        }
        public byte[] Write()
        {
            if (!Tables.Any(table => table.Lines.Any(line => line.IsChanged))) return originalBytes;
            var parts = Tables.Select(table => table.Write()).ToArray(); var result = new byte[checked(4 + parts.Length * 8 + parts.Sum(part => part.Length))];
            BinaryPrimitives.WriteUInt32LittleEndian(result, checked((uint)parts.Length)); var offset = 4 + parts.Length * 8;
            for (var index = 0; index < parts.Length; index++) { BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(4 + index * 8), checked((uint)offset)); BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(8 + index * 8), checked((uint)parts[index].Length)); parts[index].CopyTo(result, offset); offset += parts[index].Length; }
            return result;
        }
    }

    private sealed class Table(byte[] originalBytes, int headerSize, ushort messages, ushort pointerSize, List<Line> lines)
    {
        public List<Line> Lines { get; } = lines;
        public static Table Read(byte[] bytes)
        {
            var flags = ReadUInt16(bytes, 6); var messages = ReadUInt16(bytes, 8); var pointerSize = ReadUInt16(bytes, 10); var headerSize = checked((int)ReadUInt32(bytes, 12));
            if (headerSize < 16 + flags || headerSize > bytes.Length || flags > 256 || flags > pointerSize / 4 || (long)headerSize + (long)messages * pointerSize > bytes.Length) throw new InvalidDataException("TextBin table header is invalid.");
            var tableFlags = bytes.AsSpan(16, flags); var dataStart = headerSize; var lines = new List<Line>();
            for (var message = 0; message < messages; message++)
                for (var flag = 0; flag < flags; flag++)
                {
                    if (tableFlags[flag] != 0) continue;
                    var pointer = ReadUInt32(bytes, dataStart + message * pointerSize + flag * 4);
                    if (pointer >= bytes.Length - dataStart) throw new InvalidDataException("TextBin line pointer is outside its table.");
                    var textStart = checked(dataStart + (int)pointer); var end = Array.IndexOf(bytes, (byte)0, textStart);
                    if (end < 0 || end >= bytes.Length) throw new InvalidDataException("TextBin string is not null-terminated inside its table.");
                    lines.Add(new(message, flag, ReadUtf8(bytes, textStart, end - textStart)));
                }
            return new(bytes, headerSize, messages, pointerSize, lines);
        }
        public byte[] Write()
        {
            if (!Lines.Any(line => line.IsChanged)) return originalBytes;
            var pointerBytes = checked(messages * pointerSize); var strings = new List<byte>();
            var pointers = originalBytes.AsSpan(headerSize, pointerBytes).ToArray(); var cursor = 0;
            foreach (var line in Lines)
            {
                var position = checked(line.Message * pointerSize + line.Flag * 4);
                BinaryPrimitives.WriteUInt32LittleEndian(pointers.AsSpan(position), checked((uint)(pointerBytes + cursor)));
                var encoded = Encoding.UTF8.GetBytes(line.Text); strings.AddRange(encoded); strings.Add(0); cursor += encoded.Length + 1;
            }
            var result = new byte[checked(headerSize + pointerBytes + strings.Count)];
            originalBytes.AsSpan(0, headerSize).CopyTo(result);
            // The header stores the low 16 bits. The language directory stores the full table length.
            BinaryPrimitives.WriteUInt16LittleEndian(result.AsSpan(4), unchecked((ushort)result.Length));
            pointers.CopyTo(result, headerSize); strings.CopyTo(result, headerSize + pointerBytes); return result;
        }
    }

    private sealed class Line(int message, int flag, string text) : TextSlot(text)
    {
        public int Message { get; } = message;
        public int Flag { get; } = flag;
    }
    private static ushort ReadUInt16(byte[] bytes, int offset) => BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(offset, 2));
    private static uint ReadUInt32(byte[] bytes, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset, 4));
    private static string ReadUtf8(byte[] bytes, int offset, int length) { try { return new UTF8Encoding(false, true).GetString(bytes, offset, length); } catch (DecoderFallbackException exception) { throw new InvalidDataException("TextBin contains invalid UTF-8.", exception); } }
}
