using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Rebuilds the English TextBin section when generated helper text needs more bytes than its original line.</summary>
public sealed class TextBinQualityOfLifeRewriter
{
    private static readonly HashSet<int> ScriptCorrectAnswerLines = [20118, 20121, 20127, 20131, 20133, 20138, 20142, 20146, 20151, 20153, 20157, 20163, 20167, 20169, 20173, 20177, 20183, 20185, 20190, 20194, 20199, 20201, 20205, 20209, 20214, 20219, 20221, 20226, 20229, 20234, 20237, 20243, 20245, 20250, 20255, 20258, 20261, 20267, 20269, 20275, 20279, 20281, 20287, 20289, 20294, 20299, 20301, 20306, 20310, 20314, 20318, 20322, 20326, 20330, 20335, 20339, 20347, 20350, 20353, 20358, 20362, 20365, 20369, 20373, 20377];
    private static readonly IReadOnlyDictionary<int, string> Replacements = CreateMessageReplacements();
    internal static string GetHelperText(int line) => Replacements[line];

    private static Dictionary<int, string> CreateMessageReplacements()
    {
        var replacements = new Dictionary<int, string>
        {
        [1029] = "Growth Rates",
        [1230] = "\u001b%s1 really values the following stat:\n• \u001b%s2\nRequirement lowered by 20% for each Support rank.",
        [1231] = "\u001b%s1 really values the following stats:\n• \u001b%s2\n• \u001b%s3\nRequirement lowered by 20% for each Support rank.",
        [1260] = "Rating",
        [1261] = "Values",
        [2670] = "Physical: Atk = Str + Weapon's Mt.\nMagic: Atk = Mag + Spell's Mt.",
        [2671] = "Physical: Hit = Dex + Weapon's Hit.\nMagic: Hit = (Dex + Lck) / 2 + Spell's Hit.",
        [2672] = "Crit = Dex + Lck / 2.",
        [2673] = "AS = Spd + Str / 5 - Weapon or spell's Wt.",
        [2674] = "Physical Avoid = AS.\nMagic Avoid = (Spd + Lck) / 2.",
        [2675] = "Prt = Def.",
            [2676] = "Rsl = Res."
        };
        var crestDescriptions = new[]
        {
            "Holder acquires the Crest of Ernest, granting\n5% chance to prevent counters with weapons.", "Holder acquires the Crest of Macuil, granting\n5% chance to raise Mt by 5 during magic attacks.", "Holder acquires the Crest of Seiros, granting\n20% chance to raise Mt by 5 with combat arts.", "Holder acquires the Crest of Dominic, granting\n5% chance to conserve uses of attack magic.", "Holder acquires the Crest of Fraldarius, granting\n10% chance to raise Mt by 5 with weapons.", "Holder acquires the Crest of Noa, granting\n5% chance to conserve uses of attack magic.", "Holder acquires the Crest of Cethleann, granting\n15% chance to raise Mt by 5 with recovery magic.", "Holder acquires the Crest of Daphnel, granting\n20% chance to raise Mt by 5 with combat arts.", "Holder acquires the Crest of Blaiddyd, granting\n5% chance of 2x combat art Atk and weapon uses.", "Holder acquires the Crest of Gloucester, granting\n5% chance to raise Mt by 5 during magic attacks.", "Holder acquires the Crest of Goneril, granting\n15% chance to prevent counters with combat arts.", "Holder acquires the Crest of Cichol, granting\n15% chance to prevent counters with combat arts.", "Holder acquires the Crest of Aubin, granting\n5% chance to prevent counters with weapons.", "Holder acquires the Crest of Gautier, granting\n20% chance to raise Mt by 5 with combat arts.", "Holder acquires the Crest of Indech, granting\n5% chance to strike twice with weapons.", "Holder acquires the Crest of the Beast, granting\n10% chance to raise Mt by 5 with weapons.", "Holder acquires the Crest of Charon, granting\n20% chance to raise Mt by 5 with combat arts.", "Holder acquires the Crest of Timotheos, granting\n5% chance to conserve uses of recovery magic.", "Holder acquires the Crest of Riegan, granting\n15% chance to heal 30% of combat art damage.", "Holder acquires the Crest of Chevalier, granting\n15% chance to heal 30% of combat art damage.", "Holder acquires the Crest of Lamine, granting\n5% chance to conserve uses of recovery magic."
        };
        for (var index = 0; index < crestDescriptions.Length; index++) replacements[11888 + index] = crestDescriptions[index];
        var crestEffects = new[]
        {
            "20% chance to prevent counters with weapons.", "20% chance to raise Mt by 5 during magic attacks.", "70% chance to raise Mt by 5 with combat arts.", "20% chance to conserve uses of attack magic.", "40% chance to raise Mt by 5 with weapons.", "20% chance to conserve uses of attack magic.", "50% chance to raise Mt by 5 with recovery magic.", "70% chance to raise Mt by 5 with combat arts.", "20% chance of 2x combat art Atk and weapon uses.", "20% chance to raise Mt by 5 during magic attacks.", "50% chance to prevent counters with combat arts.", "50% chance to prevent counters with combat arts.", "20% chance to prevent counters with weapons.", "70% chance to raise Mt by 5 with combat arts.", "20% chance to strike twice with weapons.", "40% chance to raise Mt by 5 with weapons.", "70% chance to raise Mt by 5 with combat arts.", "20% chance to conserve uses of recovery magic.", "50% chance to heal 30% of combat art damage.", "50% chance to heal 30% of combat art damage.", "20% chance to conserve uses of recovery magic.", "20% chance to heal 30% of damage dealt.\n5% chance to also raise Mt by 5 and stop counters.", "10% chance to prevent counters with weapons.", "10% chance to raise Mt by 5 during magic attacks.", "40% chance to raise Mt by 5 with combat arts.", "10% chance to conserve uses of attack magic.", "20% chance to raise Mt by 5 with weapons.", "10% chance to conserve uses of attack magic.", "30% chance to raise Mt by 5 with recovery magic.", "40% chance to raise Mt by 5 with combat arts.", "10% chance of 2x combat art Atk and weapon uses.", "10% chance to raise Mt by 5 during magic attacks.", "30% chance to prevent counters with combat arts.", "30% chance to prevent counters with combat arts.", "10% chance to prevent counters with weapons.", "40% chance to raise Mt by 5 with combat arts.", "10% chance to strike twice with weapons.", "20% chance to raise Mt by 5 with weapons.", "40% chance to raise Mt by 5 with combat arts.", "10% chance to conserve uses of recovery magic.", "30% chance to heal 30% of combat art damage.", "30% chance to heal 30% of combat art damage.", "10% chance to conserve uses of recovery magic.", "10% chance to heal 30% of damage dealt.\n2.5% chance to also raise Mt by 5 and stop counters."
        };
        for (var index = 0; index < crestEffects.Length; index++) replacements[16583 + index] = crestEffects[index];
        foreach (var (offset, text) in new[] { "Insult", "Complain", "Ridicule", "Offend", "Ignore", "Boast", "Disturb", "Support", "Compliment", "Empathize" }.Select((text, offset) => (offset, text))) replacements[21837 + offset] = text;
        return replacements;
    }

    public byte[] Transform(byte[] source)
        => Transform(source, (index, text) => Replacements.TryGetValue(index, out var replacement) ? replacement : text);

    /// <summary>Applies the fixed helper text plus generated descriptions tied to randomized game data.</summary>
    public byte[] Transform(byte[] source, IReadOnlyDictionary<int, string> generatedReplacements, bool includeQualityOfLife = true)
    {
        ArgumentNullException.ThrowIfNull(generatedReplacements);
        return Transform(source, (index, text) => generatedReplacements.TryGetValue(index, out var generated)
            ? generated
            : includeQualityOfLife && Replacements.TryGetValue(index, out var replacement) ? replacement : text);
    }

    public static IReadOnlyDictionary<int, string> CreateTierRequirementText(ClassDataDocument classes, ClassTiers tiers = ClassTiers.Certification)
    {
        ArgumentNullException.ThrowIfNull(classes);
        var beginner = classes.Bytes[ClassDataLayout.TierRequirementPosition(1)];
        var intermediate = classes.Bytes[ClassDataLayout.TierRequirementPosition(2)];
        var advanced = classes.Bytes[ClassDataLayout.TierRequirementPosition(3)];
        var master = classes.Bytes[ClassDataLayout.TierRequirementPosition(4)];
        var replacements = new Dictionary<int, string>();
        Add(ClassTiers.Beginner,
            (2767, $"A beginner certification, which serves as the\nfoundation for other classes. These exams can\nbe taken at Level {beginner}."),
            (3486, $"This exam can be taken at Level {beginner} or higher."));
        Add(ClassTiers.Intermediate,
            (2768, $"An intermediate certification. These exams can\nbe taken at Level {intermediate}."),
            (3487, $"This exam can be taken at Level {intermediate} or higher."));
        Add(ClassTiers.Advanced,
            (2769, $"An advanced certification. These exams can be\ntaken at Level {advanced}."),
            (3488, $"This exam can be taken at Level {advanced} or higher."),
            (22419, $"A special certification. These exams can be\ntaken at Level {advanced}."));
        Add(ClassTiers.Master,
            (2770, $"A mastery certification which requires deep\nknowledge in multiple skills. These exams can\nbe taken at Level {master} or higher."),
            (3489, $"This exam can be taken at Level {master} or higher."),
            (3490, $"This exam can be taken at Lv. {master} or higher."));
        return replacements;

        void Add(ClassTiers tier, params (int Line, string Text)[] values)
        {
            if ((tiers & tier) == 0) return;
            foreach (var (line, text) in values) replacements.Add(line, text);
        }
    }

    public static IReadOnlyDictionary<int, string> CreateScentText(IReadOnlyDictionary<int, string> names, int seed)
    {
        ArgumentNullException.ThrowIfNull(names);
        var replacements = new Dictionary<int, string>(); var random = RandomStreams.Create(seed, "text.lost-item-scents");
        var verbs = new[] { "has", "possesses", "bears", "carries", "retains", "emits", "gives off" };
        var adjectives = new[] { "the distinct", "a definite", "the unmistakable", "the recognizable", "a perceptible", "an apparent", "an obvious", "a noticeable", "the specific", "an evident", "the explicit", "the unambiguous" };
        var nouns = new[] { "smell", "scent", "fragrance", "aroma", "odor" };
        string Scent(string name) => $"Hm... It {verbs[random.Next(verbs.Length)]} {adjectives[random.Next(adjectives.Length)]} {nouns[random.Next(nouns.Length)]} of {name}...";
        void Add(int line, int character) { if (names.TryGetValue(character, out var name)) replacements[line] = Scent(name); }
        for (var index = 2; index < 35; index++) Add(17339 + index, index);
        Add(17375, 36);
        for (var index = 5; index < 35; index++) Add(17421 + index, index);
        for (var index = 5; index < 35; index++) Add(17451 + index, index);
        Add(17488, 36); Add(17489, 36);
        for (var index = 2; index < 5; index++) { Add(17511 + index, index); Add(17514 + index, index); }
        for (var index = 0; index < 3; index++) Add(17528 + index, 49);
        for (var index = 0; index < 3; index++) Add(17531 + index, 1046);
        for (var index = 0; index < 2; index++) { Add(17539 + index, 1040); Add(17541 + index, 1041); Add(17543 + index, 1042); Add(17545 + index, 1043); }
        return replacements;
    }

    public static IReadOnlyDictionary<int, string> CreateTeaTopicText(int seed)
    {
        var bad = new[] { "Bad", "Substandard", "Poor", "Inferior", "Second-rate", "Second-class", "Unsatisfactory", "Inadequate", "Unacceptable", "Deficient", "Imperfect", "Unpleasant", "Disagreeable", "Unwelcome", "Unfortunate", "Unfavourable", "Unlucky", "Adverse", "Nasty", "Terrible", "Dreadful", "Awful", "Grim", "Distressing", "Regrettable", "Atrocious", "Cheap", "Crummy", "Lousy", "Rough", "Sad", "Garbage", "Gross", "Abominable", "Cheesy", "Crappy", "Cruddy", "Defective", "Dissatisfactory", "Erroneous", "Faulty", "Grody", "Icky", "Incorrect", "Not good", "Hurtful", "Wrong", "Disastrous", "Painful", "Grave", "Discouraging", "Displeasing", "Troubling", "Unhappy" };
        var good = new[] { "Good", "Fine", "Quality", "Superior", "Satisfactory", "Acceptable", "Adequate", "Upright", "Upstanding", "Exemplary", "Excellent", "Exceptional", "Favorable", "Great", "Marvelous", "Positive", "Satisfying", "Superb", "Valuable", "Wonderful", "Choice", "Nice", "Pleasing", "Prime", "Sound", "Welcome", "Worthy", "Admirable", "Agreeable", "Commendable", "Congenial", "First-class", "First-rate", "Gratifying", "Honorable", "Neat", "Precious", "Reputable", "Splendid", "Stupendous", "Tip-top", "Respectable", "Innocent", "Right", "Charitable", "Estimable", "Ethical", "Pure", "Able", "Efficient", "Proper", "Suitable", "Useful", "Qualified", "Advantageous", "Appropriate", "Beneficial", "Decent", "Fruitful", "Helpful", "Fitting", "All right", "Apt", "Becoming", "Benignant", "Congruous", "Opportune", "Propitious", "Seemly", "Tolerable", "Wholesome", "Flawless", "Perfect", "Safe", "Solid", "Friendly", "Benevolent", "Considerate", "Gracious", "Kindhearted", "Legitimate", "Valid", "Genuine", "Polite", "Thoughtful", "Sufficient", "Worthwhile" };
        var random = RandomStreams.Create(seed, "text.tea-topics");
        var replacements = new Dictionary<int, string>();
        for (var index = 0; index < TeaTimeQualityOfLifeRewriter.TopicCount; index++)
        {
            if (!TeaTimeQualityOfLifeRewriter.IsSupportedTopic(index)) continue;
            var pool = index < 25 ? bad : good;
            replacements[21687 + index] = index >= 100 ? "Your specific smell..." : $"{pool[random.Next(pool.Length)]} topic...";
        }
        return replacements;
    }

    public static IReadOnlyDictionary<int, string> CreateClassGrowthText(ClassDataDocument classes, IEnumerable<int> classIndices)
    {
        ArgumentNullException.ThrowIfNull(classes);
        var statNames = new[] { "HP", "Str", "Mag", "Dex", "Spd", "Lck", "Def", "Res", "Cha", "Mv" };
        var replacements = new Dictionary<int, string>();
        foreach (var classIndex in classIndices)
        {
            var bonuses = ClassDataLayout.PlayerGrowthOffsets.Select((offset, index) => ((sbyte)classes.Bytes[ClassDataLayout.PlayerGrowthPosition(classIndex, offset)], statNames[index])).Where(value => value.Item1 != 0).ToArray();
            if (bonuses.Length == 0) continue;
            var lines = bonuses.Select(value => $"{(value.Item1 > 0 ? "+" : string.Empty)}{value.Item1}% {value.Item2}").Chunk(3).Select(group => string.Join(", ", group));
            replacements[10460 + classIndex] = $"Growth rate bonuses:\n{string.Join("\n", lines)}.";
        }
        return replacements;
    }

    public static IReadOnlyDictionary<int, string> CreateCharacterGrowthText(PersonDataDocument characters,
        bool includeAlliedMovementGrowth = false, bool includeEnemyMovementGrowth = false)
    {
        ArgumentNullException.ThrowIfNull(characters);
        var names = new[] { "HP", "Str", "Mag", "Dex", "Spd", "Lck", "Def", "Res", "Cha" };
        var minimums = new[] { 20, 15, 15, 25, 15, 15, 10, 10, 15 };
        var maximums = new[] { 65, 60, 60, 60, 65, 55, 50, 50, 60 };
        var replacements = new Dictionary<int, string>();
        foreach (var character in Enumerable.Range(0, 45).Concat(Enumerable.Range(1040, 7)))
        {
            var messageIndex = character >= 1045 ? character - 1045 + 44 : character >= 1040 ? character - 1040 + 40 : character;
            if (messageIndex >= 46) continue;
            var bands = new[] { new List<string>(), new List<string>(), new List<string>() }; // Great, Average, Bad.
            var movement = characters.Bytes[PersonDataLayout.CharacterMovementGrowthPosition(character)];
            var total = (int)movement;
            for (var index = 0; index < names.Length; index++)
            {
                var value = characters.Bytes[PersonDataLayout.CharacterGrowthPosition(character, PersonDataLayout.CharacterGrowthOffsets[index])]; total += value;
                var low = minimums[index] + (maximums[index] - minimums[index]) / 3.0;
                var high = maximums[index] - (maximums[index] - minimums[index]) / 3.0;
                bands[value < low ? 2 : value > high ? 0 : 1].Add($"{value} {names[index]}");
            }
            var includeMovement = CharacterPopulation.IsAlliedCharacter(character)
                ? includeAlliedMovementGrowth : includeEnemyMovementGrowth;
            if (includeMovement)
            {
                // At the legacy 10% roll chance, the band boundaries are 0.4 and 0.7.
                bands[movement == 0 ? 2 : 0].Add($"{movement} Mv");
            }
            var values = string.Join("\n", bands.Select(band => string.Join(", ", band))) + $"\nTotal: {total}";
            foreach (var baseLine in new[] { 19829, 19921, 20013, 20105 }) replacements[baseLine + messageIndex] = "Great\nAverage\nBad\n";
            foreach (var baseLine in new[] { 19875, 19967, 20059, 20151 }) replacements[baseLine + messageIndex] = values;
        }
        return replacements;
    }

    /// <summary>Marks the legacy tea-time correct-answer script lines without changing their control codes.</summary>
    public byte[] TransformScript(byte[] source)
        => Transform(source, (index, text) => ScriptCorrectAnswerLines.Contains(index) ? text + "+" : text);

    /// <summary>Rewrites English display names atomically, avoiding cascading replacements such as Ann/Anna.</summary>
    public byte[] ReplaceEnglishText(byte[] source, IReadOnlyDictionary<string, string> replacements)
    {
        ArgumentNullException.ThrowIfNull(replacements);
        if (replacements.Count == 0) return (byte[])source.Clone();
        var substitute = CharacterIdentityTextRewriter.CreateNameSubstitution(replacements);
        return Transform(source, (_, text) => LegacyTextPool.IsPlainTextEligible(text) ? substitute(text) : text, mirrorAmerican: false);
    }

    /// <summary>Uniformly shuffles valid English text across several TextBins and rebuilds each owning container.</summary>
    public IReadOnlyList<byte[]> ShuffleAcrossTextBins(IReadOnlyList<byte[]> sources, int seed)
    {
        ArgumentNullException.ThrowIfNull(sources);
        return TextBinRandomizer.ShuffleSources(sources, null, seed, combineSources: true);
    }

    private static byte[] Transform(byte[] source, Func<int, string, string> rewrite, bool mirrorAmerican = true)
    {
        ArgumentNullException.ThrowIfNull(source);
        var document = TextBinDocument.Read(source);
        var american = document.GetSlots(1);
        var european = document.GetSlots(2);
        for (var index = 0; index < american.Length; index++)
            american[index].Text = rewrite(index, american[index].Text);
        if (mirrorAmerican)
            LegacyTextPool.Mirror(american, european);
        else
            for (var index = 0; index < european.Length; index++)
                european[index].Text = rewrite(index, european[index].Text);
        return document.Write();
    }

}
