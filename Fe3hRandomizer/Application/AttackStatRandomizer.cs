using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;
using static Fe3hRandomizer.Formats.ItemDataLayout;

namespace Fe3hRandomizer.Application;

internal enum AttackTable { Weapon, Spell, Turret, Gambit, Monster }

internal static class AttackStatRandomizer
{
    private const double Chance = 0.10;
    private static readonly byte[] GambitAreas = [1, 2, 3, 5, 6, 7, 8, 12, 13];

    public static ItemDataDocument Transform(ItemDataDocument source, int seed, AttackRandomization options,
        AttackTable table, int count, Func<int, int, int> position)
    {
        ArgumentNullException.ThrowIfNull(options);
        var bytes = (byte[])source.Bytes.Clone();
        var scope = table switch
        {
            AttackTable.Weapon => "weapon",
            AttackTable.Spell => "spell",
            AttackTable.Turret => "turret",
            AttackTable.Gambit => "gambit",
            AttackTable.Monster => "monster",
            _ => throw new ArgumentOutOfRangeException(nameof(table))
        };
        Random ForField(string field) => RandomStreams.Create(seed, "item.attack." + field, scope);
        var range = ForField("range");
        var status = ForField("status");
        var effectiveness = ForField("effectiveness");
        var uses = ForField("uses");
        var might = ForField("might");
        var hit = ForField("hit");
        var crit = ForField("crit");
        var weight = ForField("weight");
        var damageType = ForField("damage-type");
        var ignoreDefense = ForField("ignore-defense");
        var leaveAtOneHp = ForField("leave-at-one-hp");
        var doubleAttackRoll = ForField("double-attack");
        for (var index = 0; index < count; index++)
        {
            int At(int field) => position(index, field);
            int Extra(int field) => GambitExtraPosition(index, field);

            if (options.Range)
            {
                if (bytes[At(MaximumRangeOffset)] < 100 && range.NextDouble() < Chance)
                    CombatStatRolls.RollRange(bytes, At(MaximumRangeOffset), At(MinimumRangeOffset), range);
                if (table == AttackTable.Gambit && range.NextDouble() < Chance)
                {
                    bytes[Extra(10)] = GambitAreas[range.Next(GambitAreas.Length)];
                    if (range.NextDouble() < Chance) bytes[Extra(10)] = range.NextDouble() < Chance ? (byte)14 : (byte)0;
                }
            }

            if (options.StatusEffects)
            {
                var effect = status.NextDouble() < Chance
                    || (table is AttackTable.Spell or AttackTable.Gambit && bytes[At(MightOffset)] == 0);
                bytes[At(StatusEffectOffset)] = effect ? (byte)status.Next(94) : (byte)96;
                if (table == AttackTable.Gambit) bytes[Extra(8)] = status.NextDouble() < Chance ? (byte)status.Next(1, 5) : (byte)0;
            }

            if (options.Effectiveness)
            {
                var flags = CombatStatRolls.RollEffectiveness(Chance, effectiveness);
                if (options.PreserveBows && table != AttackTable.Spell && bytes[At(WeaponTypeOffset)] == 3)
                    flags |= 1 << 3;
                bytes[At(EffectivenessOffset)] = flags;
            }

            if (options.Uses)
            {
                if (table == AttackTable.Gambit)
                    CombatStatRolls.Change(bytes, Extra(7), 1, 1, 99, uses);
                else if (table is AttackTable.Weapon or AttackTable.Spell && bytes[At(UsesOffset)] < 100)
                    CombatStatRolls.Change(bytes, At(UsesOffset), table == AttackTable.Weapon ? 5 : 1, 1, 99, uses);
            }

            if (options.Might) CombatStatRolls.Change(bytes, At(MightOffset), 1, 0, 255, might);
            if (options.Hit) CombatStatRolls.Change(bytes, At(HitOffset), 5, 0, 255, hit);
            if (table is AttackTable.Weapon or AttackTable.Spell or AttackTable.Turret)
            {
                if (options.Crit) bytes[At(CritOffset)] = CombatStatRolls.RollCrit(50, 30, crit);
                if (options.Weight) CombatStatRolls.Change(bytes, At(WeightOffset), 1, 0, 255, weight);
            }

            var properties = bytes[At(PropertiesOffset)];
            if (options.DamageType)
            {
                var switchDamage = damageType.NextDouble() < Chance;
                properties = table switch
                {
                    AttackTable.Weapon => SetFlag(properties, 0, switchDamage),
                    AttackTable.Spell => SetFlag(properties, 0, !switchDamage),
                    _ => switchDamage ? (byte)(properties ^ 1) : properties
                };
            }
            if (options.IgnoreDefense) properties = SetFlag(properties, 1, ignoreDefense.NextDouble() < 0.005);
            if (options.LeaveAtOneHp) properties = SetFlag(properties, 2, leaveAtOneHp.NextDouble() < 0.005);
            if (options.DoubleAttack)
            {
                var doubleAttack = doubleAttackRoll.NextDouble() < 0.05
                    || (options.PreserveGauntlets && table == AttackTable.Weapon && index < 200 && bytes[At(WeaponTypeOffset)] == 4);
                properties = SetFlag(properties, 5, doubleAttack);
            }
            bytes[At(PropertiesOffset)] = properties;
        }
        return source with { Bytes = bytes };
    }

    private static byte SetFlag(byte value, int bit, bool enabled) =>
        enabled ? (byte)(value | (1 << bit)) : (byte)(value & ~(1 << bit));
}
