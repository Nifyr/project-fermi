using Fe3hRandomizer.Models;
namespace Fe3hRandomizer.Application;

/// <summary>Composes the characterized battalion transforms in a stable seeded order.</summary>
public sealed class BattalionRandomizer(BattalionEnduranceRandomizer endurance, BattalionBaseBoostRandomizer bases, BattalionGrowthBoostRandomizer growths, BattalionStatBudgetRandomizer budget)
{
    public ItemDataDocument Transform(ItemDataDocument source, int seed)
    {
        var output = Transform(source, seed, BattalionRandomization.All);
        return new BattalionGambitRandomizer(new Fe3hRandomizer.Formats.ItemDataFormat()).Transform(output, seed);
    }

    public ItemDataDocument Transform(ItemDataDocument source, int seed, BattalionRandomization options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!options.AnyEnabled) return source;
        var output = source;
        if (options.Endurance) output = endurance.Transform(output, seed);
        if (options.BaseBoosts) output = bases.Transform(output, seed);
        if (options.GrowthBoosts) output = growths.Transform(output, seed);
        return options.StatBoosts ? budget.Transform(output, seed, options.IncludeAllStatBoosts) : output;
    }

}

public sealed record BattalionRandomization(bool Endurance, bool BaseBoosts, bool GrowthBoosts, bool StatBoosts, bool IncludeAllStatBoosts = false)
{
    public bool AnyEnabled => Endurance || BaseBoosts || GrowthBoosts || StatBoosts;
    public static BattalionRandomization All { get; } = new(true, true, true, true);
}
