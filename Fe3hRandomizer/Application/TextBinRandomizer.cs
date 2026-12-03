using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Shuffles eligible English strings across the tables of each selected TextBin.</summary>
public sealed class TextBinRandomizer
{
    public const string RelativePath = "patch4/common/common/msgdata.bin";
    public const string PrimaryScriptRelativePath = "patch4/common/common/scrdata.bin";
    private const string GroupWorkScriptRelativePath = "patch1/common/common/gwscrdata.bin";
    private const string TutorialScriptRelativePath = "patch4/common/common/tuscrdata.bin";
    private const string BattleScriptRelativePath = "patch4/common/common/btlscrdata.bin";
    public static IReadOnlyList<string> ScriptRelativePaths { get; } =
    [
        PrimaryScriptRelativePath, GroupWorkScriptRelativePath, TutorialScriptRelativePath, BattleScriptRelativePath
    ];

    public byte[] Transform(byte[] source, int seed, bool preserveStringLengths = false) =>
        ShuffleSources([source], null, seed, combineSources: false, preserveStringLengths)[0];

    internal static IEnumerable<string> SelectScripts(RandomizerSettings settings) =>
        ScriptRelativePaths.Where(path => path switch
        {
            PrimaryScriptRelativePath => settings.RandomizeScriptText,
            GroupWorkScriptRelativePath => settings.RandomizeGroupWorkScriptText,
            TutorialScriptRelativePath => settings.RandomizeTutorialScriptText,
            BattleScriptRelativePath => settings.RandomizeBattleScriptText,
            _ => false
        });

    public void Validate(byte[] source) => TextBinDocument.Read(source);

    internal static byte[][] ShuffleSources(
        IReadOnlyList<byte[]> sources, ArchiveTextOverlayRandomizer.Archive? archive, int seed, bool combineSources,
        bool preserveStringLengths = false, Func<string, string>? rewriteNames = null, IReadOnlyList<ulong>? sourceIndices = null)
    {
        var documents = sources.Select(TextBinDocument.Read).ToArray();
        var americanPools = documents.Select(document => GetEligibleSlots(document, 1)).ToArray();
        var pools = americanPools.AsEnumerable();
        if (archive is not null) pools = pools.Append(archive.AmericanSlots);
        if (combineSources)
            LegacyTextPool.Shuffle(pools.SelectMany(pool => pool).ToArray(), RandomStreams.Create(seed, "text.pooled"), preserveStringLengths);
        else
        {
            for (var index = 0; index < americanPools.Length; index++)
            {
                var scope = sourceIndices is null ? FormattableString.Invariant($"position:{index}")
                    : FormattableString.Invariant($"index:{sourceIndices[index]}");
                LegacyTextPool.Shuffle(americanPools[index], RandomStreams.Create(seed, "text.bin", scope), preserveStringLengths);
            }
            if (archive is not null)
                LegacyTextPool.Shuffle(archive.AmericanSlots, RandomStreams.Create(seed, "text.archive"), preserveStringLengths);
        }

        if (rewriteNames is not null)
            foreach (var slot in pools.SelectMany(pool => pool)) slot.Text = rewriteNames(slot.Text);

        for (var index = 0; index < documents.Length; index++)
            LegacyTextPool.Mirror(americanPools[index], GetEligibleSlots(documents[index], 2));
        return documents.Select(document => document.Write()).ToArray();
    }

    private static TextSlot[] GetEligibleSlots(TextBinDocument document, int language) =>
        document.GetSlots(language).Where(slot => LegacyTextPool.IsPlainTextEligible(slot.Text)).ToArray();
}

