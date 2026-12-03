using Fe3hRandomizer.Models;
namespace Fe3hRandomizer.Application;
public sealed class PatchReplacementFactory
{
    public PatchReplacementEntry Create(PatchReplacementEntry existing, ReadOnlySpan<byte> replacementBytes, long? compressedPayloadDecodedSize = null)
    {
        if (replacementBytes.Length == 0) throw new InvalidDataException("A patch replacement cannot be empty.");
        if (compressedPayloadDecodedSize is long decodedSize)
        {
            if (decodedSize <= 0) throw new InvalidDataException("A compressed patch replacement must declare a positive decoded size.");
            return existing with { UncompressedSize = decodedSize, StoredSize = replacementBytes.Length, CompressionFlag = 1 };
        }
        if (existing.CompressionFlag != 0)
            throw new InvalidDataException($"Exporting changes to compressed patch payload '{existing.RomPath}' is unsupported.");
        return existing with { UncompressedSize = replacementBytes.Length, StoredSize = replacementBytes.Length };
    }
}
