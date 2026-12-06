using System.Globalization;
using System.Text.RegularExpressions;
using Fe3hRandomizer.Formats;

namespace Fe3hRandomizer.Application;

internal sealed partial class AbilityNumberRandomizer(int seed)
{
    private const int NameStart = 14142;
    private const int DescriptionStart = 14442;

    private readonly Random _amounts = RandomStreams.Create(seed, "skill.ability-amounts");
    private readonly Random _odds = RandomStreams.Create(seed, "skill.ability-odds");
    private readonly Random _statuses = RandomStreams.Create(seed, "skill.ability-statuses");

    public void Transform(byte[] skills, byte[] items, byte[] messages, Dictionary<int, string>? text)
    {
        var format = new SkillDataFormat();
        var abilities = format.ReadAbilities(skills);
        var statuses = format.ReadStatuses(items);
        var lines = TextBinDocument.Read(messages).GetSlots(1);
        if (lines.Length < DescriptionStart + SkillDataFormat.AbilityCount
            || lines[NameStart].Text != "Sword Prowess Lv 1" || lines[NameStart + 250].Text != "Duelist's Blow")
            throw new InvalidDataException("The game text does not contain the supported English ability descriptions.");

        var originalItems = (byte[])items.Clone();
        var rolledStatuses = new HashSet<int>();
        for (var id = 0; id < SkillDataFormat.AbilityCount; id++)
        {
            var start = SkillDataFormat.StartOf(abilities, id);
            var description = new DescriptionEdits(lines[DescriptionStart + id].Text);
            var name = lines[NameStart + id].Text;
            for (var slot = 0; slot < SkillDataFormat.PropertyCount; slot++)
            {
                var offset = start + slot;
                var type = skills[start + SkillDataFormat.PropertyTypeOffset + slot];
                var original = (sbyte)skills[offset];
                if (original == 0) continue;
                if (type is 41 or 42)
                {
                    if (id != 237) ApplyStatus(original, description);
                    continue;
                }

                var updated = RollProperty(id, type, original, description);
                if (updated is null) continue;
                skills[offset] = unchecked((byte)(sbyte)updated.Value);
                // Some descriptions show one amount for two properties, such as Hit/Avo +20.
                if (slot == 0 && SharesFirstAmount(id))
                {
                    skills[offset + 1] = skills[offset];
                    slot++;
                }
                name = UpdateName(name, original, updated.Value);
            }

            var threshold = skills[start + SkillDataFormat.ThresholdOffset];
            if (skills[start + SkillDataFormat.ConditionOffset] is 2 or 6 && threshold is > 0 and < 100
                && description.Find(threshold, percent: true) is { } hp)
            {
                var value = SkillNumberRolls.RollPercentInOddsSpace(threshold, _odds);
                skills[start + SkillDataFormat.ThresholdOffset] = (byte)value;
                description.Replace(hp, Number(value));
            }

            if (id == 237 && description.Text.Contains("Str/Def -6", StringComparison.Ordinal))
            {
                var strength = RollStatus(30);
                var defense = RollStatus(33);
                var label = strength == defense ? $"Str/Def {Signed(strength)}"
                    : $"Str {Signed(strength)} and Def {Signed(defense)}";
                description.ReplacePhrase("Str/Def -6", label);
            }
            if (id == 238 && description.Text.Contains("grants +5 to one of the following", StringComparison.Ordinal))
            {
                // Lucky Seven chooses from seven consecutive statuses. The stats and combat
                // modifiers have different rounding increments.
                var stat = RollAmount(5, 1);
                var combat = RollAmount(5, 5);
                for (var status = 80; status <= 86; status++)
                    items[SkillDataFormat.StartOf(statuses, status)] = (byte)(status <= 84 ? stat : combat);
                description.ReplacePhrase("grants +5 to one of the following\nstats: Str, Mag, Spd, Def, Res, Hit, or Avo.",
                    $"grants one bonus at random:\nStr, Mag, Spd, Def, or Res {Signed(stat)}, or Hit/Avo {Signed(combat)}.");
            }

            if (text is null) continue;
            if (name != lines[NameStart + id].Text) text[NameStart + id] = name;
            if (description.HasEdits) text[DescriptionStart + id] = description.Build();
        }

        void ApplyStatus(int status, DescriptionEdits description)
        {
            if (status is not (20 or 21 or 22 or 23 or 24 or 25 or 26 or 30 or 31 or 32 or 33 or 34 or 35
                or 72 or 73 or 74 or 76 or 77 or 87)) return;
            var original = (sbyte)originalItems[SkillDataFormat.StartOf(statuses, status)];
            if (description.Find(Math.Abs(original)) is { } match)
                description.Replace(match, Number(Math.Abs(RollStatus(status))));
        }

        int RollStatus(int status)
        {
            var position = SkillDataFormat.StartOf(statuses, status);
            // Several abilities share the same status. Preserve the reference and use one roll.
            if (rolledStatuses.Add(status))
            {
                var step = status is 76 or 77 ? 5 : 1;
                var value = SkillNumberRolls.Round((sbyte)originalItems[position] * SkillNumberRolls.Factor(_statuses, 1), step);
                items[position] = unchecked((byte)(sbyte)value);
            }
            return (sbyte)items[position];
        }
    }

    private int? RollProperty(int id, byte type, int original, DescriptionEdits description)
    {
        // These effect handlers already read a Dexterity coefficient in hundredths.
        if (type is 51 or 52 or 53)
        {
            var legacy = type == 51 ? "0.25×Dex" : "Dex stat";
            var value = Math.Clamp(SkillNumberRolls.Round(original * SkillNumberRolls.Factor(_odds, 3), 5), 5, 125);
            return description.ReplacePhrase($"Trigger % = {legacy}.",
                $"Trigger % = {Number(value / 100d)} × Dex.") ? value : null;
        }

        if (type is 55 or 56 or 57 or 94)
            return RollBonusMultiplier(original, description);
        if (type is 77 or 78 or 79)
        {
            var phrase = original == 2 ? "Doubles" : "Quadruples";
            var school = type switch { 77 => "black magic", 78 => "dark magic", _ => "white magic" };
            // The engine stores spell-use factors as whole numbers in this field.
            var value = Math.Max(1, SkillNumberRolls.Round(
                SkillNumberRolls.ScaleMultiplier(original, SkillNumberRolls.Factor(_amounts, 1)), 1));
            return description.ReplacePhrase($"{phrase} the number of uses for {school}.",
                $"Multiplies {school} uses by {Number(value)}.") ? value : null;
        }
        if (type is 76 or 95)
        {
            if (id is not (128 or 182)) return null;
            var multiplier = SkillNumberRolls.ScaleMultiplier(0.5, SkillNumberRolls.Factor(_amounts, 1));
            var newTaken = SkillNumberRolls.Round(multiplier * 100, 10);
            return id == 128
                ? description.ReplacePhrase("takes half damage", $"takes {Number(newTaken / 100d)}× damage") ? newTaken : null
                : description.ReplacePhrase("halves\ndamage from enemy gambits",
                    $"reduces damage from enemy gambits to {Number(newTaken / 100d)}×") ? 100 - newTaken : null;
        }
        if (type == 49 && id == 139 && description.Text.Contains("the same amount of HP", StringComparison.Ordinal))
        {
            var value = RollAmount(original, 5, 0, 125);
            description.ReplacePhrase("the same amount of HP", $"HP equal to {value}% of HP restored");
            return value;
        }

        var percent = type is 29 or 30 or 48 or 50 or 58;
        var step = percent || type is 14 or 15 or 16 or 20 or 67 or 90 ? 5 : 1;
        if (!percent && type is not (>= 3 and <= 16 or >= 18 and <= 27 or 32 or 37 or 67 or 69 or 70 or 71 or 90 or 104))
            return null;
        if (description.Find(Math.Abs(original), percent) is not { } match)
            return null;
        var updated = RollAmount(original, step, percent ? 0 : -128, percent && type != 58 ? 100 : 127);
        description.Replace(match, Number(Math.Abs(updated)));
        if (id == 243 && description.Find(Math.Abs(original)) is { } other)
            description.Replace(other, Number(Math.Abs(updated)));
        return updated;
    }

    private int? RollBonusMultiplier(int original, DescriptionEdits description)
    {
        var multiplier = 1 + original / 100d;
        var value = Math.Clamp(SkillNumberRolls.Round(
            (SkillNumberRolls.ScaleMultiplier(multiplier, SkillNumberRolls.Factor(_amounts, 1)) - 1) * 100, 10), -90, 120);
        var display = Number(1 + value / 100d);
        if (description.Find(multiplier) is { } match)
            description.Replace(match, display);
        else
        {
            const string doubles = "Doubles ";
            if (original != 100 || !description.Text.StartsWith(doubles, StringComparison.Ordinal)) return null;
            var subject = description.Text[doubles.Length..].TrimEnd('.');
            description.ReplacePhrase(description.Text, $"Multiplies {subject} by {display}.");
        }
        return value;
    }

    private int RollAmount(int original, int step, int min = -128, int max = 127) =>
        Math.Clamp(SkillNumberRolls.Round(original * SkillNumberRolls.Factor(_amounts, 1), step),
            (int)Math.Ceiling(min / (double)step) * step, max / step * step);

    private static bool SharesFirstAmount(int id) =>
        id is 69 or >= 121 and <= 126 or 164 or 165 or 179 or 212 or 242;

    private static string UpdateName(string name, int original, int updated)
    {
        var number = Number(Math.Abs(original));
        return Regex.Replace(name, $@"(?<=[+x-]){number}(?!\d)", Number(Math.Abs(updated)),
            RegexOptions.CultureInvariant);
    }

    private static string Signed(int value) => value.ToString("+0;-0;0", CultureInfo.InvariantCulture);
    private static string Number(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    [GeneratedRegex(@"\d+(?:\.\d+)?", RegexOptions.CultureInvariant)]
    private static partial Regex NumericTokens();

    private sealed class DescriptionEdits(string text)
    {
        private readonly SortedDictionary<int, (int Length, string Value)> _edits = new();
        public string Text { get; } = text;
        public bool HasEdits => _edits.Count != 0;

        public Match? Find(double value, bool percent = false) => NumericTokens().Matches(Text).FirstOrDefault(match =>
            !_edits.ContainsKey(match.Index) && match.Value == Number(value)
            && (match.Index + match.Length < Text.Length && Text[match.Index + match.Length] == '%') == percent);

        public void Replace(Match match, string value) => _edits.Add(match.Index, (match.Length, value));

        public bool ReplacePhrase(string phrase, string replacement)
        {
            var index = Text.IndexOf(phrase, StringComparison.Ordinal);
            return index >= 0 && _edits.TryAdd(index, (phrase.Length, replacement));
        }

        public string Build()
        {
            var output = new System.Text.StringBuilder(Text);
            foreach (var (index, (length, value)) in _edits.Reverse())
                output.Remove(index, length).Insert(index, value);
            return output.ToString();
        }
    }
}
