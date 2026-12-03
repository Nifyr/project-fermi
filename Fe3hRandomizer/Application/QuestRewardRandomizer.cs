using System.Buffers.Binary;
using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Randomizes quest currencies, battalions, and item rewards using the safe legacy reward pools.</summary>
public sealed class QuestRewardRandomizer(LobbyQuestFormat format)
{
    public LobbyQuestDocument Transform(LobbyQuestDocument source, int seed)
    {
        if (!format.ValidateRewardTables(source).IsValid) throw new InvalidOperationException("A validated quest reward table is required.");
        var bytes = (byte[])source.Bytes.Clone();
        var expandable = new ExpandableDataFormat();
        var itemRandom = RandomStreams.Create(seed, "quest.items");
        var battalionRandom = RandomStreams.Create(seed, "quest.battalions");
        var currencyRandom = RandomStreams.Create(seed, "quest.currencies");
        var questTable = expandable.ReadTable(bytes, LobbyQuestFormat.QuestTableIndex);
        var annaTable = expandable.ReadTable(bytes, LobbyQuestFormat.AnnaQuestTableIndex);
        RandomizeTable(questTable, 52, [0, 2]);
        RandomizeTable(annaTable, 10, [0]);
        ReplaceRewards(questTable, 52, [26, 28, 30], _ => LegacyBattalionPool.Pick(battalionRandom));
        ReplaceRewards(questTable, 52, [32, 34, 36, 38, 40], item => LegacyItemFunctionPool.Pick(item, itemRandom));
        ReplaceRewards(annaTable, 10, [4, 6, 8], item => LegacyItemFunctionPool.Pick(item, itemRandom));
        return source with { Bytes = bytes };

        void RandomizeTable(ExpandableTable table, int recordsToChange, IReadOnlyList<int> fields)
        {
            for (var index = 0; index < recordsToChange; index++)
            foreach (var field in fields)
            {
                var position = checked((int)(table.EntriesOffset + (index * table.EntryLength) + field));
                var value = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(position));
                BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(position), RandomizeCurrency(value, currencyRandom));
            }
        }

        void ReplaceRewards(ExpandableTable table, int recordsToChange, IReadOnlyList<int> fields, Func<ushort, ushort> pick)
        {
            for (var index = 0; index < recordsToChange; index++)
            foreach (var field in fields)
            {
                var position = checked((int)(table.EntriesOffset + (index * table.EntryLength) + field));
                var value = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(position));
                if (value == ushort.MaxValue) continue;
                BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(position), pick(value));
            }
        }
    }

    private static ushort RandomizeCurrency(ushort value, Random random)
    {
        var randomized = (int)Math.Round(value * Math.Pow(2, (2 * random.NextDouble()) - 1));
        randomized = (int)Math.Round(randomized / 100d) * 100;
        return (ushort)Math.Clamp(randomized, 0, ushort.MaxValue);
    }
}
