using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

internal sealed record TextExportInput(PatchReplacementEntry Entry, byte[] Bytes, bool IsMessage, bool Shuffle, bool RewriteQualityOfLife)
{
    public static async Task<IReadOnlyList<TextExportInput>> LoadAsync(
        string romfsDirectory, PatchMetadataStatus metadata, RandomizerSettings settings,
        ExportOptions options, CancellationToken cancellationToken)
    {
        var validator = new TextBinRandomizer();
        var inputs = new List<TextExportInput>();
        if (options.WriteMessageText)
        {
            var path = TextBinRandomizer.RelativePath;
            inputs.Add(await LoadInputAsync(path, true, settings.RandomizeMessageText, settings.RewriteTextQualityOfLife));
        }
        foreach (var path in TextBinRandomizer.ScriptRelativePaths)
        {
            var shuffle = options.SelectedScripts.Contains(path);
            var primary = path == TextBinRandomizer.PrimaryScriptRelativePath;
            var qualityOfLife = settings.RewriteTextQualityOfLife;
            if (shuffle || (qualityOfLife && (settings.RandomizeCharacterAssetPackages || primary)))
                inputs.Add(await LoadInputAsync(path, false, shuffle, qualityOfLife && primary));
        }
        return inputs;

        async Task<TextExportInput> LoadInputAsync(string sourceRelativePath,
            bool isMessage, bool shuffle, bool rewriteQualityOfLife)
        {
            var source = Path.Combine(romfsDirectory, sourceRelativePath.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(source))
                throw new FileNotFoundException(isMessage
                    ? "The supported msgdata.bin file was not found in the selected romfs folder."
                    : "A supported script TextBin was not found in the selected romfs folder.", source);
            var bytes = await File.ReadAllBytesAsync(source, cancellationToken);
            validator.Validate(bytes);
            var romPath = $"rom:/{sourceRelativePath}";
            var matches = metadata.Replacements.Where(entry => string.Equals(entry.RomPath, romPath, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (matches.Length != 1)
                throw new InvalidDataException($"The selected dump does not contain a unique INFO0 entry for '{sourceRelativePath}'.");
            return new(matches[0], bytes, isMessage, shuffle, rewriteQualityOfLife);
        }
    }
}
