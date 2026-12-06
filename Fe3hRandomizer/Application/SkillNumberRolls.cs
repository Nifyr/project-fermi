namespace Fe3hRandomizer.Application;

internal static class SkillNumberRolls
{
    public static double Factor(Random random, int radius)
    {
        double uniform;
        do uniform = random.NextDouble(); while (uniform == 0);
        return Math.Pow(2, radius * (2 * uniform - 1));
    }

    public static double ScaleOdds(double probability, double factor)
    {
        if (probability is 0 or 1) return probability;
        var odds = probability / (1 - probability) * factor;
        return odds / (1 + odds);
    }

    public static double ScaleMultiplier(double multiplier, double factor)
    {
        if (multiplier < 1) return 1 / ScaleMultiplier(1 / multiplier, factor);
        return 1 + (multiplier - 1) * factor;
    }

    public static int Round(double value, int step) =>
        (int)Math.Round(value / step, MidpointRounding.AwayFromZero) * step;

    public static int RollPercentInOddsSpace(int original, Random random) =>
        Round(100 * ScaleOdds(original / 100d, Factor(random, 3)), 5);
}
