namespace Fe3hRandomizer.Models;
/// <summary>Characterized core fields of a fixed_data.bin battalion entry.</summary>
public sealed record BattalionRecord(int Index, byte Endurance, sbyte BaseMagic, sbyte BasePhysical, sbyte BaseHit,
    sbyte BaseCrit, sbyte BaseAvoid, sbyte BaseProtection, sbyte BaseResilience, byte StatBoostAmount)
{
    public BattalionBonusGrowths BonusGrowths { get; init; } = new(0, 0, 0, 0, 0, 0, 0);
    public BattalionStatBoosts StatBoosts { get; init; } = new(0, 0, 0, 0, 0, 0, 0, 0, 0);
    public byte GambitId { get; init; }
}

public sealed record BattalionBonusGrowths(byte Magic, byte Physical, byte Hit, byte Crit, sbyte Avoid, byte Protection, byte Resilience);

public sealed record BattalionStatBoosts(byte Strength, byte Magic, byte Dexterity, byte Speed, byte Luck,
    byte Defense, byte Resistance, byte Movement, byte Charm);
