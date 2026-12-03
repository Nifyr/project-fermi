namespace Fe3hRandomizer.Models;
/// <summary>Characterized fields of a fixed_data.bin weapon-table entry.</summary>
public sealed record WeaponRecord(int Index, byte WeaponType, byte MaximumRange, byte MinimumRange, byte StatusEffect, byte Effectiveness, byte Uses, byte Might, byte Hit, byte Crit, byte Weight, byte Properties)
{
    /// <summary>Legacy weapon logic treats range values of 100+ as special sentinels rather than normal ranges.</summary>
    public bool HasOrdinaryRange => MaximumRange > 0 && MaximumRange < 100 && MinimumRange > 0 && MinimumRange <= MaximumRange;
}
