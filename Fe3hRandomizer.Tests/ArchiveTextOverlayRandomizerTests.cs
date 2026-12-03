using System.Buffers.Binary;
using System.Text;
using Fe3hRandomizer.Application;
using Fe3hRandomizer.Models;
using Xunit;

namespace Fe3hRandomizer.Tests;

public sealed class ArchiveTextOverlayRandomizerTests
{
    [Fact]
    public async Task Data1ArchiveReader_RejectsEntriesBeyondEndWithoutAllocating()
    {
        using var stream = new MemoryStream(new byte[8]);
        var cancellationToken = CancellationToken.None;

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            Data1ArchiveReader.ReadAsync(stream, new(ulong.MaxValue, 1, 1), 42, cancellationToken));
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            Data1ArchiveReader.ReadAsync(stream, new(7, 2, 2), 42, cancellationToken));
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            Data1ArchiveReader.ReadAsync(stream, new(0, (ulong)int.MaxValue + 1, 0), 42, cancellationToken));
        Assert.Empty(await Data1ArchiveReader.ReadAsync(stream, new(8, 0, 0), 42, cancellationToken));
    }

    [Fact]
    public async Task ShufflesAcrossStructuredFilesAndMirrorsAmericanStringsIntoEurope()
    {
        await InArchiveAsync(async (root, data0Path, data1Path) =>
        {
            var output = await new ArchiveTextOverlayRandomizer().TransformAsync(data0Path, data1Path, 42, CancellationToken.None);

            Assert.Equal(new ulong[] { 9467, 9468, 11270, 11271 }, output.Select(entry => entry.Data0EntryIndex));
            Assert.All(output, entry => Assert.Equal($".fe3h-randomizer/archive-text/{entry.Data0EntryIndex}.bin", entry.GeneratedPatchRelativePath));
            Assert.Equal(new[] { "A longer answer", "alpha", "A longer answer", "alpha" }, output.Select(ReadLine));
            Assert.Equal(CreateRawText("A longer answer"), output[0].Bytes);
            Assert.Equal(CreateConversation("alpha"), output[1].Bytes);
            Assert.Equal(CreateRawText("A longer answer"), output[2].Bytes);
            Assert.Equal(CreateConversation("alpha"), output[3].Bytes);
        });
    }

    [Fact]
    public async Task UsesTheExistingPatchPayloadBeforeReadingTheBaseArchive()
    {
        await InArchiveAsync(async (root, data0Path, data1Path) =>
        {
            var romfs = Path.Combine(root, "romfs");
            Directory.CreateDirectory(Path.Combine(romfs, "patch4", "nx", "data"));
            var patchedBytes = CreateRawText("patched value");
            await File.WriteAllBytesAsync(Path.Combine(romfs, "patch4", "nx", "data", "text.bin"), patchedBytes);
            var metadata = new PatchMetadataStatus([new(9467, CreateRawText("alpha").Length, patchedBytes.Length, "rom:/patch4/nx/data/text.bin")], [], ValidationResult.Success);

            var output = await new ArchiveTextOverlayRandomizer().TransformAsync(data0Path, data1Path, 42, CancellationToken.None, metadata, romfs);

            Assert.Equal(new[] { "A longer answer", "patched value", "A longer answer", "patched value" }, output.Select(ReadLine));
        });
    }

    private static async Task InArchiveAsync(Func<string, string, string, Task> check)
    {
        var root = Path.Combine(Path.GetTempPath(), $"fe3h-archive-text-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
        {
            var data0 = new byte[(11270 + 1803) * 32];
            var data1 = new List<byte>();
            foreach (var (index, bytes) in new[]
            {
                (9467, CreateRawText("alpha")), (9468, CreateConversation("A longer answer")),
                (11270, CreateRawText("European raw text")), (11271, CreateConversation("European dialogue"))
            })
            {
                BinaryPrimitives.WriteUInt64LittleEndian(data0.AsSpan(index * 32), (ulong)data1.Count);
                BinaryPrimitives.WriteUInt64LittleEndian(data0.AsSpan(index * 32 + 8), (ulong)bytes.Length);
                BinaryPrimitives.WriteUInt64LittleEndian(data0.AsSpan(index * 32 + 16), (ulong)bytes.Length);
                data1.AddRange(bytes);
            }

            var data0Path = Path.Combine(root, "DATA0.bin");
            var data1Path = Path.Combine(root, "DATA1.bin");
            await File.WriteAllBytesAsync(data0Path, data0);
            await File.WriteAllBytesAsync(data1Path, data1.ToArray());
            await check(root, data0Path, data1Path);
        }
        finally { Directory.Delete(root, true); }
    }

    internal static byte[] CreateRawText(string text)
    {
        var value = Encoding.UTF8.GetBytes(text);
        var bytes = new byte[40 + value.Length + 1];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, 1);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4), 1);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8), 32);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(12), 8);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(16), 1);
        bytes.AsSpan(20, 12).Fill(0xee);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(36), value.Length + 1);
        value.CopyTo(bytes, 40);
        return bytes;
    }

    private static byte[] CreateConversation(string text)
    {
        var value = Encoding.UTF8.GetBytes(text);
        var bytes = new byte[12 + 6 + value.Length + 5];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, 1);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4), 12);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8), 6 + value.Length + 2);
        bytes.AsSpan(12, 6).Fill(0xab);
        value.CopyTo(bytes, 18);
        new byte[] { 0xef, 0x81, 0x82, 0, 0xee }.CopyTo(bytes, 18 + value.Length);
        return bytes;
    }

    private static string ReadLine(PatchFileReplacement replacement)
    {
        var bytes = replacement.Bytes;
        var raw = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(4)) == 1;
        var start = raw ? 40 : 18;
        return Encoding.UTF8.GetString(bytes, start, Array.IndexOf(bytes, raw ? (byte)0 : (byte)0xef, start) - start);
    }
}
