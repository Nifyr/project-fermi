using Fe3hRandomizer.Formats;

namespace Fe3hRandomizer.Application;

internal sealed class TerrainStatRandomizer
{
    public byte[] Transform(byte[] source, int seed, bool includeNeutral)
    {
        var groups = BattleTerrainFormat.ReadInfantryPassableStatGroups(source, includeNeutral);
        var output = (byte[])source.Clone();
        var random = RandomStreams.Create(seed, "map.terrain-stats");

        foreach (var group in groups)
        {
            for (var column = 0; column < BattleTerrainFormat.StatCount; column++)
            {
                var original = unchecked((sbyte)source[group[0] + column]);
                var chanceInTenths = original == 0 ? 1 : 5;
                if (random.Next(10) >= chanceInTenths) continue;
                var adjustment = column < 2 ? random.Next(-5, 6) : random.Next(-10, 11) * 5;
                var adjusted = checked((sbyte)(original + adjustment));
                foreach (var position in group)
                    output[position + column] = unchecked((byte)adjusted);
            }
        }

        return output;
    }
}
