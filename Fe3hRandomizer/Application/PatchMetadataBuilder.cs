using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;
namespace Fe3hRandomizer.Application;
public sealed class PatchMetadataBuilder(PatchInfoFormat format)
{
    public PatchMetadata Build(IReadOnlyList<PatchReplacementEntry> replacements, IReadOnlyList<PatchAdditionEntry> additions)
    {
        var info0 = replacements.SelectMany(format.CreateReplacementEntry).ToArray();
        var info1 = additions.SelectMany(format.CreateAdditionEntry).ToArray();
        var info2 = format.CreateHeader(new(replacements.Count, additions.Count));
        return new(info0, info1, info2);
    }
}
public sealed record PatchMetadata(byte[] Info0, byte[] Info1, byte[] Info2);
