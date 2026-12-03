using System.Text.RegularExpressions;

namespace Fe3hRandomizer.Application;

/// <summary>Derives visible-name substitutions from the same complete appearance packages used by the asset randomizer.</summary>
public sealed class CharacterIdentityTextRewriter
{
    private static readonly IReadOnlyDictionary<int, string> Names = new Dictionary<int, string>
    {
        [0] = "Byleth", [1] = "Byleth", [2] = "Edelgard", [3] = "Dimitri", [4] = "Claude", [5] = "Hubert", [6] = "Ferdinand", [7] = "Linhardt", [8] = "Caspar", [9] = "Bernadetta", [10] = "Dorothea", [11] = "Petra", [12] = "Dedue", [13] = "Felix", [14] = "Ashe", [15] = "Sylvain", [16] = "Mercedes", [17] = "Annette", [18] = "Ingrid", [19] = "Lorenz", [20] = "Raphael", [21] = "Ignatz", [22] = "Lysithea", [23] = "Marianne", [24] = "Hilda", [25] = "Leonie", [26] = "Seteth", [27] = "Flayn", [28] = "Hanneman", [29] = "Manuela", [30] = "Gilbert", [31] = "Alois", [32] = "Catherine", [33] = "Shamir", [34] = "Cyril", [35] = "Jeralt", [36] = "Rhea", [37] = "Sothis", [38] = "Kronya", [39] = "Solon", [40] = "Thales", [41] = "Cornelia", [42] = "Death Knight", [43] = "Kostas", [44] = "Lonato", [45] = "Miklan", [46] = "Randolph", [47] = "Flame Emperor", [49] = "Jeritza", [50] = "Rodrigue", [51] = "Judith", [52] = "Nader", [53] = "Monica", [54] = "Arundel", [55] = "Tomas", [56] = "Nemesis", [58] = "Seiros",
        [70] = "Dimitri", [71] = "Edelgard", [72] = "Ionius", [73] = "Duke Aegir", [74] = "Fleche", [75] = "Lambert",
        [80] = "Metodey", [81] = "Ladislava", [82] = "Gwendal", [83] = "Acheron", [84] = "Pallardó",
        [220] = "Hegemon Edelgard", [646] = "Maiden", [647] = "Gatekeeper", [681] = "Rhea",
        [1040] = "Yuri", [1041] = "Balthus", [1042] = "Constance", [1043] = "Hapi", [1044] = "Aelfric", [1045] = "Jeritza", [1046] = "Anna"
    };
    public static IReadOnlyDictionary<int, string> KnownNames => Names;

    public IReadOnlyDictionary<string, string> BuildNameReplacements(IReadOnlyDictionary<int, string> displayed)
    {
        var replacements = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (target, oldName) in Names.OrderBy(pair => pair.Key))
        {
            // Shared text labels belong to the first character ID in the legacy name list.
            replacements.TryAdd(oldName, displayed.GetValueOrDefault(target, oldName));
        }
        return replacements.Where(pair => pair.Key != pair.Value)
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
    }

    public IReadOnlyDictionary<int, string> BuildDisplayedNames(IReadOnlyDictionary<int, int> donors)
    {
        var displayed = new Dictionary<int, string>();
        foreach (var (target, donor) in donors)
            if (Names.TryGetValue(donor, out var newName)) displayed[target] = newName;
        return displayed;
    }

    internal static Func<string, string> CreateNameSubstitution(IReadOnlyDictionary<string, string> replacements)
    {
        if (!replacements.Any(pair => pair.Key != pair.Value)) return text => text;
        // Even unchanged full labels can contain a shorter name that has a replacement.
        var names = replacements.Keys.Concat(Names.Values).Distinct(StringComparer.Ordinal)
            .OrderByDescending(name => name.Length).Select(Regex.Escape);
        var pattern = new Regex(string.Join('|', names), RegexOptions.CultureInvariant);
        return text => pattern.Replace(text, match => replacements.GetValueOrDefault(match.Value, match.Value));
    }
}
