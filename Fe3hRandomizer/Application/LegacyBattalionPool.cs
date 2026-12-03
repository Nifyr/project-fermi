namespace Fe3hRandomizer.Application;

internal static class LegacyBattalionPool
{
    private static readonly byte[] NamedIds = Enumerable.Range(0, 200)
        .Where(index => index is not 99 and not 104 && index is not (>= 121 and <= 129))
        .Select(index => (byte)index).ToArray();

    public static byte Pick(Random random) => NamedIds[random.Next(NamedIds.Length)];

    public static bool IsNamed(int index) => (uint)index < 200 && NamedIds.Contains((byte)index);
}
