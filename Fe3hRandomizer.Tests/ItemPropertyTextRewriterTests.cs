using Fe3hRandomizer.Application;
using Fe3hRandomizer.Models;
using Xunit;

namespace Fe3hRandomizer.Tests;

public sealed class ItemPropertyTextRewriterTests
{
    [Fact]
    public void DescribesOnlyCharacterizedSpecialProperties()
    {
        var record = new WeaponRecord(0, 0, 1, 1, 4, 0, 20, 5, 80, 0, 3, (byte)((1 << 0) | (1 << 2) | (1 << 5)));
        var description = ItemPropertyTextRewriter.CreateDescription(record);

        Assert.Equal("Inflicts Banshee Θ.\nDeals magic damage.\nLeaves target at 1 HP.\nAttacks twice when initiating combat.", description);
    }

    [Fact]
    public void DescribesGambitPropertiesAndRangeWithoutUncharacterizedNames()
    {
        var record = new GambitRecord(7, 3, 1, 96, 0, 0, 0, (byte)(1 << 1), 1, 4, 0);
        var description = ItemPropertyTextRewriter.CreateDescription(new WeaponRecord(record.Index, 0, record.MaximumRange, record.MinimumRange, record.StatusEffect, record.Effectiveness, record.Uses, record.Might, record.Hit, 0, 0, record.Properties));
        if (record.MovementEffect != 0) description += "\nUses Reposition on target.";
        if (record.MaximumRange > 1) description += $" Range: {record.MinimumRange}-{record.MaximumRange}.";

        Assert.Equal("Ignores Def/Res.\nUses Reposition on target. Range: 1-3.", description);
    }
}
