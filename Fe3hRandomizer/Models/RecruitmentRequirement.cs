namespace Fe3hRandomizer.Models;

public sealed record RecruitmentRequirement(int EntryIndex, ushort CharacterIndex, byte StatType, byte SkillType, byte SkillRank, byte StatAmount);
