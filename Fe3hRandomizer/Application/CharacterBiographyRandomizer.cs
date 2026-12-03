using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Randomizes character age, birthday, and height using fixed legacy defaults.</summary>
public sealed class CharacterBiographyRandomizer
{
    public PersonDataDocument Transform(PersonDataDocument source, RandomizerProfile profile)
    {
        var options = profile.Settings.RandomizeCharacterBiography
            ? CharacterBiographyRandomization.All
            : new CharacterBiographyRandomization(
                profile.Settings.RandomizeCharacterAges,
                profile.Settings.RandomizeCharacterBirthdays,
                profile.Settings.RandomizeCharacterHeights);
        if (!options.AnyEnabled) return source;
        if (profile.Seed is null) throw new InvalidOperationException("Character biography randomization requires a numeric seed.");
        var bytes = (byte[])source.Bytes.Clone();
        var ageRandom = RandomStreams.Create(profile.Seed.Value, "character.age");
        var birthdayRandom = RandomStreams.Create(profile.Seed.Value, "character.birthday");
        var heightRandom = RandomStreams.Create(profile.Seed.Value, "character.height");
        foreach (var index in Enumerable.Range(0, PersonDataLayout.CharacterCount))
        {
            if (options.Ages)
                bytes[PersonDataLayout.CharacterRecordPosition(index, PersonDataLayout.AgeOffset)] = (byte)ageRandom.Next(9, 74);
            var birthdayDayPosition = PersonDataLayout.CharacterRecordPosition(index, PersonDataLayout.BirthdayDayOffset);
            if (options.Birthdays && bytes[birthdayDayPosition] < 50)
            {
                var month = birthdayRandom.Next(1, 13); bytes[PersonDataLayout.CharacterRecordPosition(index, PersonDataLayout.BirthdayMonthOffset)] = (byte)month;
                bytes[birthdayDayPosition] = (byte)birthdayRandom.Next(1, DaysInMonth(month) + 1);
            }
            if (options.Heights)
            {
                var preHeight = (byte)heightRandom.Next(135, 205); bytes[PersonDataLayout.CharacterRecordPosition(index, PersonDataLayout.PreTimeSkipHeightOffset)] = preHeight;
                bytes[PersonDataLayout.CharacterRecordPosition(index, PersonDataLayout.PostTimeSkipHeightOffset)] = (byte)Math.Clamp(heightRandom.Next(135, preHeight + 31), preHeight, 204);
            }
        }
        return source with { Bytes = bytes };
    }

    private static int DaysInMonth(int month) => month switch { 2 => 29, 4 or 6 or 9 or 11 => 30, _ => 31 };
}

public sealed record CharacterBiographyRandomization(bool Ages, bool Birthdays, bool Heights)
{
    public static CharacterBiographyRandomization All { get; } = new(true, true, true);
    public bool AnyEnabled => Ages || Birthdays || Heights;
}
