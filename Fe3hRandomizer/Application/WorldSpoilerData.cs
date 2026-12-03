using System.Buffers.Binary;
using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

public sealed record WorldSpoilerData
{
    public IReadOnlyList<RecruitmentSpoiler> RecruitmentRequirements { get; init; } = [];
    public IReadOnlyList<ActivityRewardSpoiler> FishingRewards { get; init; } = [];
    public IReadOnlyList<ActivityRewardSpoiler> GardeningRewards { get; init; } = [];
    public IReadOnlyList<ProfessorLevelSpoiler> ProfessorLevels { get; init; } = [];
    public IReadOnlyList<GiftPreferenceSpoiler> GiftPreferences { get; init; } = [];
    public IReadOnlyList<GiftRecipientsSpoiler> GiftRecipients { get; init; } = [];
    public IReadOnlyList<StatueLevelSpoiler> SaintStatues { get; init; } = [];
    public IReadOnlyList<MapChestSpoiler> MapChests { get; init; } = [];
}

public sealed record RecruitmentSpoiler(int Row, int CharacterIndex, int? Stat, int? StatAmount, int? Skill, int? SkillRank);
public sealed record RewardSlotSpoiler(int Slot, int ItemId);
public sealed record ActivityRewardSpoiler(int Row, IReadOnlyList<RewardSlotSpoiler> Rewards);
public sealed record ProfessorLevelSpoiler(int Level, int LectureExperience, int ExperienceRequired, int MonthlyFunds,
    int LecturePoints, int BattlePoints, int Adjutants, int ActivityPoints, bool MasterClassesUnlocked);
public sealed record GiftPreferenceSpoiler(int CharacterIndex, int? FavoriteGiftId, IReadOnlyList<int> LikedGiftIds, IReadOnlyList<int> DislikedGiftIds);
public sealed record GiftRecipientsSpoiler(int GiftId, IReadOnlyList<int> LikedBy, IReadOnlyList<int> DislikedBy);
public sealed record StatueLevelSpoiler(int Statue, int Level, int RenownCost, int ExtraDivinePulses, int MasteryExperienceBonus,
    int ExperienceBonusPercentage, IReadOnlyList<int> StatCapIncreases, IReadOnlyList<int> SkillExperienceBonuses);
public sealed record MapChestSpoiler(ulong Data0Index, string RomPath, int Route, int Slot, int ItemId);

internal static class WorldSpoilerReader
{
    public static RecruitmentSpoiler[] ReadRecruitment(LobbyCommonDocument document) =>
        ReadRows(document.Bytes, LobbyCommonFormat.RecruitmentTableIndex, (row, entry) =>
        {
            var hasStat = entry[9] < 9;
            var hasSkill = entry[10] < 11;
            return new RecruitmentSpoiler(row, ReadUInt16(entry), hasStat ? entry[9] : null, hasStat ? entry[13] : null,
                hasSkill ? entry[10] : null, hasSkill ? entry[11] : null);
        }).Where(row => row.CharacterIndex <= 25 && (row.Stat is not null || row.Skill is not null)).ToArray();

    public static ActivityRewardSpoiler[] ReadActivityRewards(LobbyActivityDocument document, int tableIndex, int rowCount, int slotCount) =>
        ReadRows(document.Bytes, tableIndex, (row, entry) =>
        {
            var rewards = new List<RewardSlotSpoiler>();
            for (var slot = 0; slot < slotCount; slot++)
            {
                var id = ReadUInt16(entry[(slot * sizeof(ushort))..]);
                if (id != 0) rewards.Add(new(slot, id));
            }
            return new ActivityRewardSpoiler(row, rewards);
        }, rowCount).Where(row => row.Rewards.Count > 0).ToArray();

    public static ProfessorLevelSpoiler[] ReadProfessorLevels(LobbyActivityDocument document) =>
        ReadRows(document.Bytes, LobbyActivityFormat.ProfessorLevelTableIndex, (row, entry) => new ProfessorLevelSpoiler(
            row, ReadUInt16(entry), ReadUInt16(entry[2..]), ReadUInt16(entry[4..]),
            entry[6], entry[7], entry[9], entry[10], entry[11] != 0));

    public static GiftPreferenceSpoiler[] ReadGiftPreferences(PresentDataDocument document) =>
        ReadRows(document.Bytes, PresentDataFormat.GiftPreferenceTableIndex, (row, entry) => new GiftPreferenceSpoiler(
            CharacterPopulation.GetCharacterIndex(row), entry[0] == byte.MaxValue ? null : entry[0],
            ReadGiftIds(entry[7..12]), ReadGiftIds(entry[4..7])))
        .Where((_, row) => GiftPreferenceRandomizer.CanRandomizeRow(row))
        .ToArray();

    public static GiftRecipientsSpoiler[] ReadGiftRecipients(IReadOnlyList<GiftPreferenceSpoiler> preferences) =>
        MapChestRewardRandomizer.Pools[4].Where(gift => gift != GiftPreferenceRandomizer.OwlFeather)
            .Select(gift => new GiftRecipientsSpoiler(gift,
                preferences.Where(character => character.LikedGiftIds.Contains(gift)).Select(character => character.CharacterIndex).ToArray(),
                preferences.Where(character => character.DislikedGiftIds.Contains(gift)).Select(character => character.CharacterIndex).ToArray()))
            .ToArray();

    public static StatueLevelSpoiler[] ReadStatues(ShopDataDocument document) =>
        ReadRows(document.Bytes, ShopDataFormat.SaintStatueTableIndex, (row, entry) => new StatueLevelSpoiler(
            row / ShopDataFormat.SaintStatueLevelsPerStatue, row % ShopDataFormat.SaintStatueLevelsPerStatue,
            ReadUInt16(entry), entry[2], entry[5], entry[7], ReadValues(entry[12..21]), ReadValues(entry[21..32])))
        .Where(row => row.Level != 0)
        .ToArray();

    public static IEnumerable<MapChestSpoiler> ReadChests(MapBattleDocument document, ulong data0Index, MapBattleFormat format)
    {
        var routes = format.ReadRoutes(document).OrderBy(route => route.ItemTableOffset).ToArray();
        return format.ReadItems(document).Select(item =>
        {
            var route = routes.Last(route => route.ItemTableOffset <= item.Offset);
            var slot = (item.Offset - route.ItemTableOffset) / MapBattleFormat.ItemRecordLength;
            // BAI stores IDs plus one. Use the same general item IDs as the activity reward lists.
            return new MapChestSpoiler(data0Index, document.SourcePath, route.Index, slot, item.ItemId - 1);
        });
    }

    private static T[] ReadRows<T>(byte[] bytes, int index, Func<int, ReadOnlySpan<byte>, T> read, int? rowCount = null)
    {
        var format = new ExpandableDataFormat();
        var table = format.ReadTable(bytes, index);
        var result = new T[rowCount ?? checked((int)table.EntryCount)];
        for (var row = 0; row < result.Length; row++)
            result[row] = read(row, format.GetEntry(bytes, table, (uint)row));
        return result;
    }

    private static int ReadUInt16(ReadOnlySpan<byte> bytes) => BinaryPrimitives.ReadUInt16LittleEndian(bytes);

    private static int[] ReadGiftIds(ReadOnlySpan<byte> bytes) =>
        ReadValues(bytes).TakeWhile(id => id != byte.MaxValue).ToArray();

    private static int[] ReadValues(ReadOnlySpan<byte> bytes)
    {
        var values = new int[bytes.Length];
        for (var index = 0; index < bytes.Length; index++) values[index] = bytes[index];
        return values;
    }
}
