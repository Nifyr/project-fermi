namespace Fe3hRandomizer.Models;

/// <summary>Read-only metadata for a characterized class record.</summary>
public sealed record ClassRecord(int Index, byte TierCode, bool IsMonster, bool IsSupportedForRandomization, byte PrimaryWeaponType, byte SecondaryWeaponType);
