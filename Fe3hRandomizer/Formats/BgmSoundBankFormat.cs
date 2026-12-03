using System.Buffers.Binary;
using System.IO.Compression;

namespace Fe3hRandomizer.Formats;

internal static class BgmSoundBankFormat
{
    private const uint SoundBankType = 0x1A487B77;
    private const uint StreamReferenceType = 0x70CBCCC5;
    private const int BankHeaderSize = 0x40;
    private const int StreamReferenceSize = 0x60;
    private const int ChannelCountOffset = 0x2C;
    private const int SampleRateOffset = 0x38;
    private const int SampleCountOffset = 0x3C;
    private const int LoopStartOffset = 0x44;
    private const int StreamOffsetOffset = 0x54;
    private const int StreamSizeOffset = 0x58;
    private const int ChunkSize = 0x10000;
    private const int ChunkOffset = 0x80;
    private const int ZlibOffset = ChunkOffset + sizeof(uint);

    internal readonly record struct Track(int RecordOffset, uint LinkId, bool Loops);

    internal static byte[] Decode(byte[] source)
    {
        if (!IsCompressed(source)) return source;
        // The BGM bank in DATA1 uses one aligned chunk in the game's zlib wrapper.
        if (source.Length < ZlibOffset || ReadUInt32(source, 0) != ChunkSize || ReadUInt32(source, 4) != 1)
            throw new InvalidDataException("The BGM sound bank has an unsupported compression wrapper.");
        var decodedSize = ReadUInt32(source, 8);
        var blockSize = ReadUInt32(source, 12);
        var zlibSize = ReadUInt32(source, ChunkOffset);
        if (decodedSize is < BankHeaderSize or > ChunkSize || blockSize < sizeof(uint) ||
            blockSize > source.Length - ChunkOffset || zlibSize != blockSize - sizeof(uint))
            throw new InvalidDataException("The BGM sound bank has an invalid compressed chunk size.");

        using var chunk = new MemoryStream(source, ZlibOffset, (int)zlibSize);
        using var zlib = new ZLibStream(chunk, CompressionMode.Decompress);
        var bank = new byte[(int)decodedSize];
        try { zlib.ReadExactly(bank); }
        catch (EndOfStreamException exception)
        {
            throw new InvalidDataException("The decompressed BGM sound bank is shorter than its declared size.", exception);
        }
        if (zlib.ReadByte() != -1) throw new InvalidDataException("The decompressed BGM sound bank exceeds its declared size.");
        return bank;
    }

    internal static bool IsCompressed(ReadOnlySpan<byte> source) => !source.StartsWith("KTSR"u8);

    internal static byte[] EncodeCompressed(byte[] bank)
    {
        using var chunk = new MemoryStream();
        using (var zlib = new ZLibStream(chunk, CompressionLevel.Optimal, leaveOpen: true))
            zlib.Write(bank);

        var zlibSize = (int)chunk.Length;
        var storedSize = AlignToChunkBoundary(ZlibOffset + zlibSize);
        var output = new byte[storedSize];
        BinaryPrimitives.WriteUInt32LittleEndian(output, ChunkSize);
        BinaryPrimitives.WriteUInt32LittleEndian(output.AsSpan(4), 1);
        BinaryPrimitives.WriteUInt32LittleEndian(output.AsSpan(8), (uint)bank.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(output.AsSpan(12), (uint)(zlibSize + sizeof(uint)));
        BinaryPrimitives.WriteUInt32LittleEndian(output.AsSpan(ChunkOffset), (uint)zlibSize);
        chunk.GetBuffer().AsSpan(0, zlibSize).CopyTo(output.AsSpan(ZlibOffset));
        return output;
    }

    private static int AlignToChunkBoundary(int size) => (size + ChunkOffset - 1) & ~(ChunkOffset - 1);

    internal static IReadOnlyList<Track> ReadTracks(ReadOnlySpan<byte> bank)
    {
        if (bank.Length < BankHeaderSize || !bank.StartsWith("KTSR"u8) || ReadUInt32(bank, 4) != SoundBankType ||
            ReadUInt32(bank, 0x18) != bank.Length || ReadUInt32(bank, 0x1C) != bank.Length)
            throw new InvalidDataException("The BGM sound bank has an invalid KTSR header.");

        var tracks = new List<Track>();
        var linkIds = new HashSet<uint>();
        for (var offset = BankHeaderSize; offset < bank.Length;)
        {
            var section = bank[offset..];
            if (section.Length < 8) throw new InvalidDataException("The BGM sound bank has a truncated section.");
            var size = ReadUInt32(section, 4);
            if (size < 8 || size > section.Length) throw new InvalidDataException("The BGM sound bank has an invalid section size.");
            if (ReadUInt32(section, 0) == StreamReferenceType)
            {
                if (size != StreamReferenceSize)
                    throw new InvalidDataException("The BGM sound bank has an invalid or duplicate track record.");
                var linkId = ReadUInt32(section, 8);
                if (!linkIds.Add(linkId)) throw new InvalidDataException("The BGM sound bank has a duplicate track link ID.");
                var loopStart = ReadUInt32(section, LoopStartOffset);
                var sampleCount = ReadUInt32(section, SampleCountOffset);
                var loops = loopStart != uint.MaxValue;
                if (sampleCount == 0 || (loops && loopStart >= sampleCount) || ReadUInt32(section, SampleRateOffset) == 0 ||
                    ReadUInt32(section, ChannelCountOffset) == 0 || ReadUInt32(section, StreamOffsetOffset) == 0 ||
                    ReadUInt32(section, StreamSizeOffset) == 0)
                    throw new InvalidDataException("The BGM sound bank has invalid track playback data.");
                tracks.Add(new(offset, linkId, loops));
            }
            offset += (int)size;
        }
        if (tracks.Count == 0) throw new InvalidDataException("The BGM sound bank contains no stream references.");
        return tracks;
    }

    internal static void CopyPlaybackFields(ReadOnlySpan<byte> source, Track donor, Span<byte> output, Track destination)
    {
        var from = source[donor.RecordOffset..];
        var to = output[destination.RecordOffset..];
        from.Slice(ChannelCountOffset, 4).CopyTo(to[ChannelCountOffset..]);
        from.Slice(SampleRateOffset, 8).CopyTo(to[SampleRateOffset..]);
        from.Slice(LoopStartOffset, 4).CopyTo(to[LoopStartOffset..]);
        from.Slice(StreamOffsetOffset, 8).CopyTo(to[StreamOffsetOffset..]);
    }

    private static uint ReadUInt32(ReadOnlySpan<byte> bytes, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(bytes[offset..]);
}
