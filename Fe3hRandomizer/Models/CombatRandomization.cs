namespace Fe3hRandomizer.Models;

/// <summary>Field switches shared by the selected attack tables.</summary>
public sealed record AttackRandomization(
    bool Range = true, bool StatusEffects = true, bool Effectiveness = true,
    bool Uses = true, bool Might = true, bool Hit = true, bool Crit = true, bool Weight = true,
    bool DamageType = true, bool IgnoreDefense = true, bool LeaveAtOneHp = true, bool DoubleAttack = true,
    bool PreserveBows = false, bool PreserveGauntlets = false);

public sealed record CombatArtRandomization(
    bool Avoid = true, bool Might = true, bool Crit = true, bool Hit = true,
    bool Effects = true, bool DurabilityCost = true, bool Range = true, bool Effectiveness = true);
