using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

public sealed class GambitRandomizer(ItemDataFormat format)
{
    public ItemDataDocument Transform(ItemDataDocument source, int seed, AttackRandomization? options = null)
    {
        if (!format.ValidateGambitTables(source).IsValid) throw new InvalidOperationException("Valid paired gambit tables are required.");
        return AttackStatRandomizer.Transform(source, seed, options ?? new(), AttackTable.Gambit,
            ItemDataLayout.GambitRecordCount, ItemDataLayout.GambitPosition);
    }
}
