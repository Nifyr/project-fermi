namespace Fe3hRandomizer.Models;
/// <summary>Characterized class-ability record: mastery ability, mastery combat art, then three class abilities.</summary>
public sealed record ClassAbilitySet(int ClassIndex, byte MasteryAbilityId, byte MasteryCombatArtId, IReadOnlyList<byte> AbilityIds);
