namespace Fe3hRandomizer.Models;

/// <summary>One of the twelve typed generic rank learnsets in fixed_persondata.bin.</summary>
public sealed record GenericLearnset(int RankIndex, IReadOnlyList<byte> CombatArtIds, IReadOnlyList<byte> AbilityIds);
