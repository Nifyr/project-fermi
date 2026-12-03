using System.Buffers.Binary;
using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Randomizes professor-level rewards with the fixed legacy progression rules.</summary>
public sealed class ProfessorLevelRandomizer(LobbyActivityFormat format)
{
    public LobbyActivityDocument UnlockMasterClasses(LobbyActivityDocument source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!format.ValidateProfessorLevelTable(source).IsValid) throw new InvalidOperationException("A validated professor level table is required.");
        var bytes = (byte[])source.Bytes.Clone();
        var table = new ExpandableDataFormat().ReadTable(bytes, LobbyActivityFormat.ProfessorLevelTableIndex);
        for (uint index = 0; index < table.EntryCount; index++)
            bytes[checked((int)table.EntriesOffset + ((int)index * (int)table.EntryLength) + 11)] = 1;
        return source with { Bytes = bytes };
    }

    public LobbyActivityDocument Transform(LobbyActivityDocument source, int seed)
        => Transform(source, seed, ProfessorLevelRandomization.All);

    public LobbyActivityDocument Transform(LobbyActivityDocument source, int seed, ProfessorLevelRandomization options)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(options);
        if (!options.AnyEnabled) return source;
        if (!format.ValidateProfessorLevelTable(source).IsValid) throw new InvalidOperationException("A validated professor level table is required.");
        var bytes = (byte[])source.Bytes.Clone();
        var table = new ExpandableDataFormat().ReadTable(bytes, LobbyActivityFormat.ProfessorLevelTableIndex);
        var random = RandomStreams.Create(seed, "monastery.professor-levels");
        var lectureExp = new ushort[10]; var requiredExperience = new ushort[10]; var funds = new ushort[10];
        var lectures = new byte[10]; var battles = new byte[10]; var adjutants = new byte[10]; var activities = new byte[10];
        lectureExp[0] = 100; funds[0] = 1000; lectures[0] = 3; battles[0] = 1; activities[0] = 1;
        for (var index = 1; index < 10; index++)
        {
            lectureExp[index] = (ushort)(lectureExp[index - 1] + (random.Next(0, 6) * 50));
            var increment = (20 + (random.NextDouble() * 160)) * ((index * index) + (4 * index));
            var rolledExperience = Math.Round(requiredExperience[index - 1] + increment);
            requiredExperience[index] = (ushort)Math.Clamp(Math.Round(rolledExperience / 100.0) * 100, 0, 65_000);
            funds[index] = (ushort)(funds[index - 1] + (random.Next(0, 2) * 1000));
            lectures[index] = (byte)(lectures[index - 1] + random.Next(0, 2));
            battles[index] = (byte)(battles[index - 1] + (random.Next(100) < 25 ? 1 : 0));
            adjutants[index] = (byte)(adjutants[index - 1] + (random.Next(100) < 33 ? 1 : 0));
            activities[index] = (byte)(activities[index - 1] + random.Next(0, 3));
        }
        for (uint index = 0; index < table.EntryCount; index++)
        {
            var level = (int)index;
            var position = checked((int)table.EntriesOffset + ((int)index * (int)table.EntryLength));
            if (options.LectureExperience) BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(position, 2), lectureExp[level]);
            if (options.ExperienceRequirements) BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(position + 2, 2), requiredExperience[level]);
            if (options.MonthlyFunds) BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(position + 4, 2), funds[level]);
            if (options.LecturePoints) bytes[position + 6] = lectures[level];
            if (options.BattlePoints) bytes[position + 7] = battles[level];
            if (options.AdjutantCounts) bytes[position + 9] = adjutants[level];
            if (options.ActivityPoints) bytes[position + 10] = activities[level];
        }
        return source with { Bytes = bytes };
    }
}
