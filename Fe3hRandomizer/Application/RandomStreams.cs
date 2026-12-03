using System.Buffers.Binary;
using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Creates reproducible random streams from stable feature names and optional scopes.</summary>
internal static class RandomStreams
{
    public const int Version = 1;

    public static Random Create(int seed, string feature, string scope = "")
    {
        // Feature names are part of the seed format. Keep them stable when renaming code.
        var key = FormattableString.Invariant($"fe3h-rng-v{Version}\0{seed}\0{feature}\0{scope}");
        return new XoshiroRandom(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
    }

    public static Random ForMap(int seed, string feature, MapBattleDocument map) =>
        Create(seed, feature, map.Data0Index is ulong index
            ? "index:" + index.ToString(CultureInfo.InvariantCulture)
            : "path:" + map.SourcePath.Replace('\\', '/').ToUpperInvariant());

    internal static SideStreams ForCharacters(int seed, string feature) =>
        new(Create(seed, "character." + feature), Create(seed, "character.enemy-" + feature));

    // Indexed by the legacy tier group. Advanced and Special share a group.
    internal static Random[] ForClassTiers(int seed, string feature) =>
    [
        Create(seed, feature, "monster"),
        Create(seed, feature, "starter"),
        Create(seed, feature, "beginner"),
        Create(seed, feature, "intermediate"),
        Create(seed, feature, "advanced"),
        Create(seed, feature, "master"),
        Create(seed, feature, "unique")
    ];

    internal readonly record struct SideStreams(Random Allies, Random Enemies)
    {
        public Random ForSide(bool allied) => allied ? Allies : Enemies;
    }

    public static void Shuffle<T>(Random random, Span<T> values)
    {
        for (var index = 0; index < values.Length - 1; index++)
        {
            var other = random.Next(index, values.Length);
            (values[index], values[other]) = (values[other], values[index]);
        }
    }

    // xoshiro256** uses a 256-bit state and a fixed algorithm across runtime versions.
    private sealed class XoshiroRandom : Random
    {
        private ulong state0;
        private ulong state1;
        private ulong state2;
        private ulong state3;

        public XoshiroRandom(ReadOnlySpan<byte> state)
        {
            state0 = BinaryPrimitives.ReadUInt64LittleEndian(state);
            state1 = BinaryPrimitives.ReadUInt64LittleEndian(state[8..]);
            state2 = BinaryPrimitives.ReadUInt64LittleEndian(state[16..]);
            state3 = BinaryPrimitives.ReadUInt64LittleEndian(state[24..]);
            if ((state0 | state1 | state2 | state3) == 0) state0 = 1;
        }

        private ulong NextUInt64()
        {
            var result = unchecked(BitOperations.RotateLeft(state1 * 5, 7) * 9);
            var shift = state1 << 17;
            state2 ^= state0;
            state3 ^= state1;
            state1 ^= state2;
            state0 ^= state3;
            state2 ^= shift;
            state3 = BitOperations.RotateLeft(state3, 45);
            return result;
        }

        private ulong NextBelow(ulong bound)
        {
            if (bound == 0) return 0;
            // Reject the short interval so every possible remainder occurs equally often.
            var threshold = unchecked(0UL - bound) % bound;
            ulong value;
            do { value = NextUInt64(); } while (value < threshold);
            return value % bound;
        }

        public override int Next() => (int)NextBelow(int.MaxValue);

        public override int Next(int maxValue)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(maxValue);
            return (int)NextBelow((ulong)maxValue);
        }

        public override int Next(int minValue, int maxValue)
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThan(minValue, maxValue);
            return (int)(minValue + (long)NextBelow((ulong)((long)maxValue - minValue)));
        }

        public override long NextInt64() => (long)NextBelow(long.MaxValue);

        public override long NextInt64(long maxValue)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(maxValue);
            return (long)NextBelow((ulong)maxValue);
        }

        public override long NextInt64(long minValue, long maxValue)
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThan(minValue, maxValue);
            return unchecked((long)((ulong)minValue + NextBelow((ulong)maxValue - (ulong)minValue)));
        }

        protected override double Sample() => NextDouble();
        public override double NextDouble() => (NextUInt64() >> 11) * (1.0 / (1UL << 53));
        public override float NextSingle() => (NextUInt64() >> 40) * (1.0f / (1U << 24));

        public override void NextBytes(byte[] buffer)
        {
            ArgumentNullException.ThrowIfNull(buffer);
            NextBytes(buffer.AsSpan());
        }

        public override void NextBytes(Span<byte> buffer)
        {
            while (buffer.Length >= sizeof(ulong))
            {
                BinaryPrimitives.WriteUInt64LittleEndian(buffer, NextUInt64());
                buffer = buffer[sizeof(ulong)..];
            }
            if (buffer.IsEmpty) return;
            var remainder = NextUInt64();
            for (var index = 0; index < buffer.Length; index++)
                buffer[index] = (byte)(remainder >> (8 * index));
        }
    }
}
