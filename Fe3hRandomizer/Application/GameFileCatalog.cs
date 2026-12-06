using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>DATA0 identities observed in the supported FE3H patch4 dump version.</summary>
public sealed class GameFileCatalog
{
    private static readonly IReadOnlyDictionary<GameFileId, GameFileDescriptor> Files = new Dictionary<GameFileId, GameFileDescriptor>
    {
        [GameFileId.GrowthData] = new(GameFileId.GrowthData, 9, "nx/data/fixed_growthdata.bin"),
        [GameFileId.StageData] = new(GameFileId.StageData, 10, "nx/data/fixed_stagedata.bin"),
        [GameFileId.ClassData] = new(GameFileId.ClassData, 11, "nx/data/fixed_classdata.bin"),
        [GameFileId.ActData] = new(GameFileId.ActData, 13, "nx/data/fixed_act_data.bin"),
        [GameFileId.SkillData] = new(GameFileId.SkillData, 15, "nx/data/fixed_skill.bin"),
        [GameFileId.PersonData] = new(GameFileId.PersonData, 12, "nx/data/fixed_persondata.bin"),
        [GameFileId.ScenarioData] = new(GameFileId.ScenarioData, 22, "nx/data/fixed_scenario.bin")
        , [GameFileId.ItemData] = new(GameFileId.ItemData, 6, "nx/data/fixed_data.bin"),
        [GameFileId.ShopData] = new(GameFileId.ShopData, 30, "nx/data/fixed_shopdata.bin")
        , [GameFileId.LobbyCommon] = new(GameFileId.LobbyCommon, 24, "nx/data/fixed_lobby_common.bin")
        , [GameFileId.LobbyQuest] = new(GameFileId.LobbyQuest, 25, "nx/data/fixed_lobby_quest.bin")
        , [GameFileId.LobbyActivity] = new(GameFileId.LobbyActivity, 26, "nx/data/fixed_lobby_activity.bin")
        , [GameFileId.CalendarData] = new(GameFileId.CalendarData, 35, "nx/data/fixed_calendardata.bin")
        , [GameFileId.GroupWorkData] = new(GameFileId.GroupWorkData, 27, "nx/data/fixed_groupworkdata.bin")
        , [GameFileId.PresentData] = new(GameFileId.PresentData, 28, "nx/data/fixed_presentdata.bin"),
        [GameFileId.BgmSoundBank] = new(GameFileId.BgmSoundBank, 30829, ".fe3h-randomizer/audio/BGM.ktsl2asbin")
    };

    public GameFileDescriptor Get(GameFileId id) => Files.TryGetValue(id, out var descriptor)
        ? descriptor
        : throw new KeyNotFoundException($"No supported descriptor exists for {id}.");

    internal static IEnumerable<GameFileDescriptor> BattleMaps(int data0EntryCount, PatchMetadataStatus metadata)
    {
        // In this dump, the 86 legacy BAI files occupy every other DATA0 entry from 83 through 253.
        var indexes = Enumerable.Range(0, 86).Select(map => (ulong)(83 + map * 2))
            .Where(index => index < (ulong)data0EntryCount)
            .Concat(metadata.Replacements.Where(entry =>
                entry.RomPath.Contains("/common/scenario/bmap/", StringComparison.OrdinalIgnoreCase)
                && entry.RomPath.EndsWith(".bai", StringComparison.OrdinalIgnoreCase))
                .Select(entry => entry.Data0EntryIndex));
        return indexes.Distinct().Order().Select(index => new GameFileDescriptor(
            GameFileId.BattleMap, index, FormattableString.Invariant($".fe3h-randomizer/battle-maps/{index}.bai")));
    }
}
