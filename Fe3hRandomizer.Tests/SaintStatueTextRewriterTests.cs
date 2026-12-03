using Fe3hRandomizer.Application;
using Fe3hRandomizer.Models;
using Xunit;

namespace Fe3hRandomizer.Tests;

public sealed class SaintStatueTextRewriterTests
{
    [Fact]
    public void DescribesOnlyPerksThatChangedFromThePreviousTier()
    {
        var bytes = new byte[ShopDataDocument.ExpectedLength];
        var firstTier = 13_944 + 32;
        bytes[firstTier + 2] = 1;
        bytes[firstTier + 12 + 1] = 5;
        bytes[firstTier + 21] = 1;

        var text = new SaintStatueTextRewriter().Create(new(ShopDataDocument.ExpectedFileName, bytes));

        Assert.Equal("+1 Divine Pulse Charge, +5 Str Cap, +1 Sword Gain", text[16679]);
        Assert.Contains("Divine Pulse", text[16719]);
        Assert.Contains("maximum Str", text[16719]);
        Assert.Contains("Sword skill", text[16719]);
    }
}
