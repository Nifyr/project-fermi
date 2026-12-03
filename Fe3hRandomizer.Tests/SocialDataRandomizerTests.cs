using System.Buffers.Binary;
using Fe3hRandomizer.Application;
using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;
using Xunit;

namespace Fe3hRandomizer.Tests;

public sealed class SocialDataRandomizerTests
{
    [Fact]
    public void GiftPrices_AreSeededAndUseLegacyHundredGoldRange()
    {
        var bytes = new byte[PresentDataDocument.ExpectedLength];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, 2);
        WriteTable(bytes, 0, 20, 3_004, 245, 12);
        WriteTable(bytes, 1, 3_024, 829, 45, 17);
        var source = new PresentDataDocument(PresentDataDocument.ExpectedFileName, bytes);

        var first = new GiftPriceRandomizer(new PresentDataFormat()).Transform(source, 14);
        var second = new GiftPriceRandomizer(new PresentDataFormat()).Transform(source, 14);

        Assert.Equal(first.Bytes, second.Bytes);
        foreach (var index in Enumerable.Range(0, 245))
        {
            var price = BinaryPrimitives.ReadUInt16LittleEndian(first.Bytes.AsSpan(84 + (index * 12), 2));
            Assert.InRange(price, (ushort)100, (ushort)2_000);
            Assert.Equal(0, price % 100);
        }
        Assert.Equal(bytes[3_100], first.Bytes[3_100]);

        var preferences = new GiftPreferenceRandomizer(new PresentDataFormat()).Transform(source, 3);
        var prices = new GiftPriceRandomizer(new PresentDataFormat()).Transform(preferences, 3);
        var edelgardDislikes = prices.Bytes.AsSpan(3_088 + 2 * 17 + 4, 3).ToArray();
        Assert.DoesNotContain(byte.MaxValue, edelgardDislikes);
        Assert.InRange(BinaryPrimitives.ReadUInt16LittleEndian(prices.Bytes.AsSpan(84)), (ushort)100, (ushort)1_000);
    }

    [Fact]
    public void GroupWork_OnlyUsesExistingRewardItemPool()
    {
        var bytes = new byte[GroupWorkDataDocument.ExpectedLength];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, 3);
        WriteTable(bytes, 0, 28, 144, 8, 10);
        WriteTable(bytes, 2, 172, 424, 45, 8);
        var rewardEntries = 92;
        bytes[rewardEntries + 4] = 1; bytes[rewardEntries + 5] = 64; bytes[rewardEntries + 6] = 65;
        bytes[rewardEntries + 10 + 4] = 2; bytes[rewardEntries + 10 + 5] = 66; bytes[rewardEntries + 10 + 6] = 67;
        bytes[rewardEntries + 20 + 4] = byte.MaxValue;
        var output = new GroupWorkRandomizer(new GroupWorkDataFormat()).Transform(new(GroupWorkDataDocument.ExpectedFileName, bytes), 9);

        foreach (var index in new[] { 0, 1 })
        {
            var offset = rewardEntries + (index * 10);
            Assert.InRange(output.Bytes[offset + 5], (byte)64, (byte)71);
            Assert.InRange(output.Bytes[offset + 6], (byte)64, (byte)71);
        }
        Assert.Equal((byte)0, output.Bytes[rewardEntries + 20 + 5]);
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
