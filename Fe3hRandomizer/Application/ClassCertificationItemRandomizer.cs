using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Rolls legacy seal alternatives or draws certification costs from obtainable items.</summary>
public sealed class ClassCertificationItemRandomizer(ClassDataFormat classDataFormat)
{
    public ClassDataDocument Transform(ClassDataDocument source, RandomizerProfile profile)
    {
        if (!profile.Settings.RandomizeClassCertificationItems) return source;
        if (profile.Seed is null) throw new InvalidOperationException("A seed is required when class certification items are randomized.");

        var bytes = (byte[])source.Bytes.Clone();
        var random = RandomStreams.Create(profile.Seed.Value, "class.certification-items");
        foreach (var record in classDataFormat.Describe(source))
        {
            int item;
            if (profile.Settings.AllowNonSealCertificationItems)
            {
                // Certification stores the item index directly, without the inventory category offset.
                var pool = MapChestRewardRandomizer.Pools[2];
                item = pool[random.Next(pool.Length)];
            }
            else
            {
                var tier = record.TierCode == 5 ? 3 : record.TierCode;
                if (!record.IsSupportedForRandomization || record.IsMonster || tier is not (2 or 3)) continue;
                item = random.Next(15) == 0 ? 157 : tier == 2 ? 3 : random.Next(4) == 0 ? 159 : 4;
            }
            bytes[ClassDataLayout.CertificationPosition(record.Index, ClassDataLayout.CertificationItemOffset)] = (byte)item;
        }

        return source with { Bytes = bytes };
    }

}
