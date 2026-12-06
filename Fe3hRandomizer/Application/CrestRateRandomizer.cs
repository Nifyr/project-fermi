using System.Globalization;
using Fe3hRandomizer.Formats;

namespace Fe3hRandomizer.Application;

internal static class CrestRateRandomizer
{
    private const int ItemDescriptionStart = 11888;
    private const int MajorDescriptionStart = 16583;

    public static void Transform(byte[] skills, int seed, Dictionary<int, string>? text)
    {
        var table = new SkillDataFormat().ReadCrests(skills);
        var random = RandomStreams.Create(seed, "skill.crest-rates");
        for (var id = 0; id < SkillDataFormat.CrestCount; id++)
        {
            var rates = skills.AsSpan(SkillDataFormat.StartOf(table, id) + SkillDataFormat.CrestRatesOffset,
                SkillDataFormat.CrestRateCount);
            for (var variant = 0; variant < rates.Length; variant++)
            {
                var value = SkillNumberRolls.RollPercentInOddsSpace(rates[variant], random);
                rates[variant] = checked((byte)value);
                if (text is null) continue;
                var line = DescriptionLine(id, variant);
                if (line is null) continue;
                var original = TextBinQualityOfLifeRewriter.GetHelperText(line.Value);
                var percent = original.IndexOf('%');
                var start = percent;
                while (start > 0 && char.IsAsciiDigit(original[start - 1])) start--;
                var description = original[..start] + value.ToString(CultureInfo.InvariantCulture) + original[percent..];
                // The base proc changes independently of the extra Crest of Flames effect.
                if (id == 21) description = description[..description.IndexOf('\n')] + "\nCan also raise Mt by 5 and stop counters.";
                text[line.Value] = description;
            }
        }
    }

    private static int? DescriptionLine(int crest, int variant) => variant switch
    {
        0 => MajorDescriptionStart + crest,
        1 => MajorDescriptionStart + SkillDataFormat.CrestCount + crest,
        2 when crest < SkillDataFormat.CrestCount - 1 => ItemDescriptionStart + crest,
        _ => null
    };
}
