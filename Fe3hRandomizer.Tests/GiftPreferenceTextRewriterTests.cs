using System.Buffers.Binary;
using Fe3hRandomizer.Application;
using Fe3hRandomizer.Models;
using Xunit;

namespace Fe3hRandomizer.Tests;

public sealed class GiftPreferenceTextRewriterTests
{
    [Fact]
    public void GeneratesCharacterAndGiftDescriptionsFromFinalPreferenceRows()
    {
        var bytes = new byte[PresentDataDocument.ExpectedLength];
        Array.Fill(bytes, byte.MaxValue);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, 2);
        WriteDirectory(0, 20, 64); WriteDirectory(1, 84, 64 + 45 * 17);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(84 + 4), 45);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(84 + 8), 17);
        var row = 84 + 64 + 2 * 17;
        bytes[row + 4] = 1; // Fishing Float is disliked.
        bytes[row + 7] = 0; // Floral Adornment and Pitcher Plant are liked.
        bytes[row + 8] = 197;
        bytes[84 + 64 + 38 * 17 + 7] = 0;
        bytes[84 + 64 + 44 * 17 + 4] = 1;
        bytes[84 + 64 + 42 * 17 + 7] = 197;

        var text = new GiftPreferenceTextRewriter().Create(new(PresentDataDocument.ExpectedFileName, bytes),
            new Dictionary<int, string> { [2] = "Edelgard", [1040] = "Renamed Yuri", [1044] = "Aelfric" });

        Assert.Equal("Floral Adornment, Pitcher Plant", text[20475]);
        Assert.Equal("Fishing Float", text[20521]);
        Assert.Contains("Edelgard", text[17303]);
        Assert.Contains("Edelgard", text[17304]);
        Assert.Equal("Floral Adornment", text[20473 + 40]);
        Assert.Equal("Fishing Float", text[20519 + 45]);
        Assert.Contains("Renamed Yuri", text[17303]);
        Assert.Contains("Anna", text[17304]);
        Assert.DoesNotContain("Aelfric", text[17303 + 197]);
        Assert.False(text.ContainsKey(20473 + 38));
        Assert.False(text.ContainsKey(20519));
        Assert.False(text.ContainsKey(17303 + 20));

        void WriteDirectory(int index, int offset, int length)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4 + index * 8), (uint)offset);
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(8 + index * 8), (uint)length);
        }
    }
}
