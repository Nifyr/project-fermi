namespace Fe3hRandomizer.Models;

/// <summary>Stable identity for a characterized file in the supported dump version.</summary>
public enum GameFileId { PersonData, ClassData, ActData, GrowthData, ScenarioData, ItemData, ShopData, LobbyCommon, LobbyQuest, LobbyActivity, CalendarData, GroupWorkData, PresentData, BattleMap, BgmSoundBank, StageData, BattleTerrain, SkillData }

public sealed record GameFileDescriptor(GameFileId Id, ulong Data0Index, string ExpectedPatchPath);

public enum GameFileSource { PatchReplacement, BaseArchive }

public sealed record ResolvedGameFile(GameFileDescriptor Descriptor, GameFileSource Source, byte[] Bytes, string SourceDescription);
