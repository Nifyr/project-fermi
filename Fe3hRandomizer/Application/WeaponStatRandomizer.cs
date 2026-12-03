using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

public sealed class WeaponStatRandomizer(ItemDataFormat format)
{
    public ItemDataDocument Transform(ItemDataDocument source, int seed, AttackRandomization? options = null)
    {
        if (!format.ValidateWeaponTable(source).IsValid) throw new InvalidOperationException("A valid weapon table is required.");
        return AttackStatRandomizer.Transform(source, seed, options ?? new(), AttackTable.Weapon,
            ItemDataLayout.WeaponRecordCount, ItemDataLayout.WeaponPosition);
    }

    public ItemDataDocument TransformSpells(ItemDataDocument source, int seed, AttackRandomization? options = null)
    {
        if (!format.ValidateSpellTable(source).IsValid) throw new InvalidOperationException("A valid spell table is required.");
        return AttackStatRandomizer.Transform(source, seed, options ?? new(), AttackTable.Spell,
            ItemDataLayout.SpellRecordCount, ItemDataLayout.SpellPosition);
    }

    public ItemDataDocument TransformTurrets(ItemDataDocument source, int seed, AttackRandomization? options = null)
    {
        if (!format.ValidateTurretTable(source).IsValid) throw new InvalidOperationException("A valid turret table is required.");
        return AttackStatRandomizer.Transform(source, seed, options ?? new(), AttackTable.Turret,
            ItemDataLayout.TurretRecordCount, ItemDataLayout.TurretPosition);
    }
}
