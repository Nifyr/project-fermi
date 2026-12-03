using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

public sealed class BlowRandomizer(ItemDataFormat format)
{
    public ItemDataDocument Transform(ItemDataDocument source, int seed, AttackRandomization? options = null)
    {
        if (!format.ValidateBlowTable(source).IsValid) throw new InvalidOperationException("A valid blow table is required.");
        return AttackStatRandomizer.Transform(source, seed, options ?? new(), AttackTable.Monster,
            ItemDataLayout.BlowRecordCount, ItemDataLayout.BlowPosition);
    }
}
