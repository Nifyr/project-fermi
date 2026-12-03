namespace Fe3hRandomizer.Application;

internal static class CombatStatRolls
{
    public static void Change(byte[] bytes, int position, int increment, int minimum, int maximum, Random random)
    {
        if (random.NextDouble() < 0.10)
            bytes[position] = (byte)Math.Clamp(RoundTo(Binomial(bytes[position], random), increment), minimum, maximum);
    }

    public static void RollRange(byte[] bytes, int maximumPosition, int minimumPosition, Random random)
    {
        var maximum = Math.Clamp(Binomial(bytes[maximumPosition], random), 1, 99);
        var minimum = Math.Clamp(Binomial(bytes[minimumPosition], random), 1, 99);
        bytes[maximumPosition] = (byte)Math.Max(minimum, maximum);
        bytes[minimumPosition] = (byte)Math.Min(minimum, maximum);
    }

    public static byte RollEffectiveness(double chance, Random random)
    {
        byte flags = 0;
        for (var bit = 0; bit < 6; bit++)
            if (random.NextDouble() < chance / 6) flags |= (byte)(1 << bit);
        return flags;
    }

    public static int RoundTo(int value, int increment) => (int)Math.Round(value / (double)increment) * increment;

    public static byte RollCrit(int maximum, int chance, Random random)
    {
        // Match the legacy pool's cumulative counts without storing a copy of every entry.
        Span<int> cumulative = stackalloc int[maximum / 5 + 1];
        cumulative[0] = 1;
        for (var index = 1; index < cumulative.Length; index++)
            cumulative[index] = (int)Math.Round(100d * cumulative[index - 1] / chance);

        var roll = random.Next(cumulative[^1]);
        var bucket = 0;
        while (roll >= cumulative[bucket]) bucket++;
        return (byte)(maximum - 5 * bucket);
    }

    public static int Binomial(int target, Random random)
    {
        var result = target / 100 * 100;
        var remainder = target % 100;
        for (var i = 0; i < 100; i++)
            if (random.Next(100) < remainder) result++;
        return result;
    }
}
