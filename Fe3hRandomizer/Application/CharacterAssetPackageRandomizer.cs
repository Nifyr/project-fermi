using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Shuffles complete legacy character appearance packages while keeping linked variants together.</summary>
public sealed class CharacterAssetPackageRandomizer
{
    private static readonly int[][] DefaultPackages =
    [
        [0], [1], [2, 99, 643], [3, 644], [4, 645], [5], [6], [7], [8], [9], [10], [11], [12], [13], [14], [15], [16], [17], [18], [19], [20], [21], [22], [23], [24], [25], [26], [27], [28], [29], [30, 86], [31], [32], [33], [34], [35], [36], [37, 679, 1005], [38], [39], [40], [41], [42], [43], [44], [45], [46], [47, 98], [49], [50], [51], [52, 565], [53], [54], [55], [56], [58], [70], [71], [72], [73, 559], [74], [75], [80], [81], [82], [83], [84, 85], [220], [646], [647], [681], [1040], [1041], [1042], [1043], [1044, 167, 1168], [1045], [1046, 48, 1038]
    ];
    private const int NameReferenceOffset = 18;
    private const int GenderOffset = 38;
    private static readonly int[] InfoOffsets = [22, 23, 24, 25, 27, 39, 42];
    private static readonly IReadOnlyDictionary<int, AppearanceGroup> DefaultGroups = CreateDefaultGroups();
    private readonly IReadOnlyList<AppearancePackage> _packages;

    public CharacterAssetPackageRandomizer(IReadOnlyList<int[]>? packages = null) => _packages = (packages ?? DefaultPackages)
        .Select(package => new AppearancePackage(package, packages is null ? DefaultGroups[package[0]] : AppearanceGroup.Custom))
        .ToArray();

    public PersonDataDocument Transform(PersonDataDocument source, RandomizerProfile profile) =>
        Transform(source, profile, out _);

    public PersonDataDocument Transform(PersonDataDocument source, RandomizerProfile profile, out IReadOnlyDictionary<int, int> donors)
    {
        var assignments = new Dictionary<int, int>();
        donors = assignments;
        if (!profile.Settings.RandomizeCharacterAssetPackages) return source;
        if (profile.Seed is null) throw new InvalidOperationException("Character asset package randomization requires a numeric seed.");
        if (_packages.Any(package => package.Indices.Length == 0 || package.Indices.Any(index => index is < 0 or >= PersonDataLayout.CharacterCount))) throw new InvalidOperationException("Character asset package layout contains an invalid character index.");
        var bytes = (byte[])source.Bytes.Clone();
        var random = RandomStreams.Create(profile.Seed.Value, "character.appearance-packages");
        var preserveNameReference = profile.Settings.RewriteTextQualityOfLife || profile.Settings.RandomizeMessageText
            || profile.Settings.RewriteBasicMessageText;
        foreach (var group in _packages.GroupBy(GroupKey))
        {
            var available = group.ToList();
            foreach (var targetPackage in group)
            {
                var primary = targetPackage.Indices[0];
                var donorPackage = PickDonor(available, primary);
                available.Remove(donorPackage);
                var donor = donorPackage.Indices[0];
                assignments.Add(primary, donor);
                var gender = ReadGender(donorPackage);
                var month = Read(donor, PersonDataLayout.BirthdayMonthOffset);
                var day = Read(donor, PersonDataLayout.BirthdayDayOffset);
                if (month is < 1 or > 12) month = (byte)random.Next(1, 13);
                if (day == 99) day = (byte)random.Next(1, 30);
                foreach (var target in targetPackage.Indices)
                {
                    CopyPackage(source.Bytes, bytes, donor, target, preserveNameReference);
                    bytes[PersonDataLayout.CharacterRecordPosition(target, GenderOffset)] = gender;
                    bytes[PersonDataLayout.CharacterRecordPosition(target, PersonDataLayout.BirthdayMonthOffset)] = month;
                    bytes[PersonDataLayout.CharacterRecordPosition(target, PersonDataLayout.BirthdayDayOffset)] = day;
                }
            }
        }
        return source with { Bytes = bytes };

        byte Read(int donor, int offset) => source.Bytes[PersonDataLayout.CharacterRecordPosition(donor, offset)];

        // Legacy packages supply their normalized gender. Custom packages use the source field.
        byte ReadGender(AppearancePackage package) => package.Group switch
        {
            AppearanceGroup.YoungMale or AppearanceGroup.AdultMale or AppearanceGroup.OlderMale => 0,
            AppearanceGroup.YoungFemale or AppearanceGroup.AdultFemale => 1,
            _ => Read(package.Indices[0], GenderOffset)
        };

        (byte? Gender, AgeGroup? Age) GroupKey(AppearancePackage package) =>
            (profile.Settings.MatchAppearanceGender ? ReadGender(package) : null,
             profile.Settings.MatchAppearanceAgeGroup ? GetAgeGroup(package.Group) : null);

        AppearancePackage PickDonor(List<AppearancePackage> available, int target)
        {
            if (target > 1) return available[random.Next(available.Count)];
            var compatible = available.Where(donor => ReadGender(donor) == target).ToArray();
            if (compatible.Length == 0) throw new InvalidDataException("No compatible appearance donor is available for Byleth.");
            return compatible[random.Next(compatible.Length)];
        }
    }

    private static AgeGroup? GetAgeGroup(AppearanceGroup group) => group switch
    {
        AppearanceGroup.YoungMale or AppearanceGroup.YoungFemale => AgeGroup.Young,
        AppearanceGroup.AdultMale or AppearanceGroup.AdultFemale => AgeGroup.Adult,
        AppearanceGroup.OlderMale => AgeGroup.Older,
        _ => null
    };

    private static IReadOnlyDictionary<int, AppearanceGroup> CreateDefaultGroups()
    {
        var groups = new Dictionary<int, AppearanceGroup>();
        Add(AppearanceGroup.YoungMale, [0, 3, 4, 5, 6, 7, 8, 12, 13, 14, 15, 19, 20, 21, 34, 70, 1040]);
        Add(AppearanceGroup.YoungFemale, [1, 2, 9, 10, 11, 16, 17, 18, 22, 23, 24, 25, 27, 37, 38, 47, 53, 71, 74, 646, 1042, 1043]);
        Add(AppearanceGroup.AdultMale, [26, 31, 35, 40, 42, 43, 45, 46, 49, 50, 52, 54, 75, 80, 83, 84, 647, 1041, 1044, 1045]);
        Add(AppearanceGroup.AdultFemale, [29, 32, 33, 36, 41, 51, 58, 81, 220, 681, 1046]);
        Add(AppearanceGroup.OlderMale, [28, 30, 39, 44, 55, 56, 72, 73, 82]);
        return groups;

        void Add(AppearanceGroup group, IEnumerable<int> primaryIds)
        {
            foreach (var primaryId in primaryIds) groups.Add(primaryId, group);
        }
    }

    private static void CopyPackage(byte[] source, byte[] destination, int donor, int target, bool preserveNameReference)
    {
        var sourceStart = PersonDataLayout.CharacterRecordPosition(donor, 0);
        var targetStart = PersonDataLayout.CharacterRecordPosition(target, 0);
        source.AsSpan(sourceStart, 16).CopyTo(destination.AsSpan(targetStart, 16));
        if (!preserveNameReference)
            source.AsSpan(sourceStart + NameReferenceOffset, 2).CopyTo(destination.AsSpan(targetStart + NameReferenceOffset, 2));
        foreach (var offset in InfoOffsets)
            destination[PersonDataLayout.CharacterRecordPosition(target, offset)] = source[PersonDataLayout.CharacterRecordPosition(donor, offset)];
    }

    private sealed record AppearancePackage(int[] Indices, AppearanceGroup Group);
    private enum AppearanceGroup { YoungMale, YoungFemale, AdultMale, AdultFemale, OlderMale, Custom }
    private enum AgeGroup { Young, Adult, Older }
}
