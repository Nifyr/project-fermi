using System.Buffers.Binary;
using System.Text;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Formats;

internal sealed class ArchiveTextFile
{
    private sealed record Line(int TextStart, int TextLength, int PointerField, int? SizeField, TextSlot Slot);

    private readonly byte[] bytes;
    private readonly Line[] lines;
    private readonly int? endPointerField;
    public bool IsConversation { get; }
    public TextSlot[] Slots { get; }

    private ArchiveTextFile(byte[] bytes, Line[] lines, int? endPointerField, bool conversation)
    {
        this.bytes = bytes;
        this.lines = lines;
        this.endPointerField = endPointerField;
        IsConversation = conversation;
        Slots = lines.Select(line => line.Slot).ToArray();
    }

    public static ArchiveTextFile Read(byte[] bytes)
    {
        if (bytes.Length < 4) throw new InvalidDataException("Archive text header is truncated.");
        var conversation = bytes.Length < 8 || ReadInt(bytes, 4) != 1;
        var lineCount = ReadInt(bytes, conversation ? 0 : 16);
        var directoryStart = conversation ? 4 : ReadInt(bytes, 8);
        var stride = conversation ? 8 : 4;
        var directoryEnd = (long)directoryStart + (long)lineCount * stride;
        var stringBase = conversation ? 0 : (long)directoryStart + ReadInt(bytes, 12);
        if (lineCount < 0 || directoryStart < (conversation ? 4 : 20) || directoryEnd > bytes.Length
            || (!conversation && (stringBase < directoryEnd + 4 || stringBase > bytes.Length)))
            throw new InvalidDataException("Archive text has an invalid line directory.");

        var endPointerField = conversation ? (int?)null : (int)directoryEnd;
        var payloadEnd = endPointerField is int endField ? stringBase + ReadInt(bytes, endField) : bytes.Length;
        if (payloadEnd < Math.Max(directoryEnd, stringBase) || payloadEnd > bytes.Length)
            throw new InvalidDataException("Archive text has an invalid payload length.");

        var lines = new Line[lineCount];
        var minimumStart = (int)Math.Max(directoryEnd, stringBase);
        for (var index = 0; index < lines.Length; index++)
        {
            var pointerField = directoryStart + index * stride;
            var lineStart = stringBase + ReadInt(bytes, pointerField);
            var textStart = lineStart + (conversation ? 6 : 0);
            var textLimit = index + 1 < lines.Length ? stringBase + ReadInt(bytes, pointerField + stride) : payloadEnd;
            if (lineStart < minimumStart || textStart >= textLimit || textLimit > payloadEnd)
                throw new InvalidDataException("An archive text line points outside its payload.");

            var terminator = conversation ? (byte)0xef : (byte)0;
            var textEnd = Array.IndexOf(bytes, terminator, (int)textStart, (int)(textLimit - textStart));
            if (textEnd < 0) throw new InvalidDataException("An archive text line is missing its terminator.");
            var textLength = textEnd - (int)textStart;
            var text = Encoding.UTF8.GetString(bytes, (int)textStart, textLength);
            lines[index] = new((int)textStart, textLength, pointerField, conversation ? pointerField + 4 : null, new(text));
            minimumStart = textEnd + 1;
        }
        return new(bytes, lines, endPointerField, conversation);
    }

    public byte[]? WriteChanged()
    {
        if (!Slots.Any(slot => slot.IsChanged)) return null;

        using var result = new MemoryStream(bytes.Length);
        var sourcePosition = 0;
        foreach (var line in lines)
        {
            result.Write(bytes.AsSpan(sourcePosition, line.TextStart - sourcePosition));
            if (line.Slot.IsChanged) result.Write(Encoding.UTF8.GetBytes(line.Slot.Text));
            else result.Write(bytes.AsSpan(line.TextStart, line.TextLength));
            sourcePosition = line.TextStart + line.TextLength;
        }
        result.Write(bytes.AsSpan(sourcePosition));

        var rebuilt = result.ToArray();
        var delta = 0;
        foreach (var line in lines)
        {
            WriteRelocatedValue(rebuilt, line.PointerField, delta);
            if (!line.Slot.IsChanged) continue;
            var lengthChange = Encoding.UTF8.GetByteCount(line.Slot.Text) - line.TextLength;
            if (line.SizeField is int sizeField) WriteRelocatedValue(rebuilt, sizeField, lengthChange);
            delta += lengthChange;
        }
        if (endPointerField is int endField) WriteRelocatedValue(rebuilt, endField, delta);
        return rebuilt;
    }

    private static int ReadInt(byte[] bytes, int position)
    {
        if (position < 0 || position > bytes.Length - sizeof(int))
            throw new InvalidDataException("Archive text has a truncated header field.");
        return BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(position));
    }

    private void WriteRelocatedValue(byte[] rebuilt, int field, int change) =>
        BinaryPrimitives.WriteInt32LittleEndian(rebuilt.AsSpan(field), checked(ReadInt(bytes, field) + change));
}
