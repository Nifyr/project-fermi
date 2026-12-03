using System.Buffers.Binary;
using Fe3hRandomizer.Application;
using Fe3hRandomizer.Models;
using Xunit;

namespace Fe3hRandomizer.Tests;

public sealed class MealRandomizerTests
{
    [Fact]
    public void Transform_IsSeededAndPreservesDisabledMeals()
    {
        var bytes = new byte[LobbyActivityDocument.ExpectedLength];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, 3);
        WriteTable(bytes, 1, 28, 1_864, 100, 18);
        WriteTable(bytes, 2, 1_892, 4_564, 100, 45);
        var entries = 92;
        bytes[entries + 8] = byte.MaxValue;
        bytes[entries + 18 + 8] = 0;
        var source = new LobbyActivityDocument(LobbyActivityDocument.ExpectedFileName, bytes);

        var first = new MealRandomizer().Transform(source, 41);
        var second = new MealRandomizer().Transform(source, 41);

        Assert.Equal(first.Bytes, second.Bytes);
        Assert.Equal(bytes.AsSpan(entries, 18).ToArray(), first.Bytes.AsSpan(entries, 18).ToArray());
        Assert.InRange(first.Bytes[entries + 18 + 10], (byte)0, (byte)5);
        Assert.Equal(45, first.Bytes.AsSpan(1_956, 45).ToArray().Count(value => value is 0 or 1 or byte.MaxValue));
    }

    private static void WriteTable(byte[] bytes, int index, int offset, int length, int count, int entryLength)
    {
        var directory = 4 + (index * 8);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(directory), (uint)offset);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(directory + 4), (uint)length);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(offset + 4), (uint)count);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(offset + 8), (uint)entryLength);
    }
}
