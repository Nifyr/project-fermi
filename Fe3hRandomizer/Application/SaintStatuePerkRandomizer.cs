using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Seeded saint-statue perk progressions using the legacy fixed probabilities.</summary>
public sealed class SaintStatuePerkRandomizer(ShopDataFormat format)
{
    public ShopDataDocument Transform(ShopDataDocument source, int seed)
    {
        if (!format.Validate(source).IsValid) throw new InvalidOperationException("A valid shop-data document is required.");
        var bytes = (byte[])source.Bytes.Clone();
        var random = RandomStreams.Create(seed, "monastery.statue-perks");
        foreach (var statue in Enumerable.Range(0, 4))
        {
            var divinePulses = Progression(10, 1);
            var mastery = Progression(3, 1);
            var experience = Progression(20, 5);
            var caps = Enumerable.Range(0, 9).Select(_ => Progression(3, 5)).ToArray();
            var skills = Enumerable.Range(0, 11).Select(_ => Progression(5, 1)).ToArray();
            foreach (var level in Enumerable.Range(1, 9))
            {
                var position = 13944 + (10 * statue + level) * 32;
                bytes[position + 2] = divinePulses[level];
                bytes[position + 5] = mastery[level]; bytes[position + 7] = experience[level];
                bytes[position + 8] = mastery[level]; bytes[position + 10] = mastery[level]; bytes[position + 11] = mastery[level];
                for (var index = 0; index < caps.Length; index++) bytes[position + 12 + index] = caps[index][level];
                for (var index = 0; index < skills.Length; index++) bytes[position + 21 + index] = skills[index][level];
            }
        }
        return source with { Bytes = bytes };

        byte[] Progression(int chancePercent, int increment)
        {
            var result = new byte[10];
            for (var level = 1; level < result.Length; level++)
                result[level] = (byte)(result[level - 1] + (random.Next(100) < chancePercent ? increment : 0));
            return result;
        }
    }
}
