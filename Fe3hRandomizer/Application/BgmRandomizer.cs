using Fe3hRandomizer.Formats;

namespace Fe3hRandomizer.Application;

public sealed class BgmRandomizer
{
    /// <summary>Returns an uncompressed sound bank when the shuffle changes any track references.</summary>
    public byte[]? Transform(byte[] source, int seed)
    {
        var bank = BgmSoundBankFormat.Decode(source);
        // These two 9.81-second loops peak at -63 dBFS in the supported BGM bank.
        var loopingTracks = BgmSoundBankFormat.ReadTracks(bank)
            .Where(track => track.Loops && track.LinkId is not (0xA8EC87B5 or 0x0EF2BAC0)).ToArray();
        var donors = loopingTracks.ToArray();
        RandomStreams.Shuffle(RandomStreams.Create(seed, "audio.battle-music"), donors.AsSpan());

        var output = (byte[])bank.Clone();
        for (var index = 0; index < loopingTracks.Length; index++)
            BgmSoundBankFormat.CopyPlaybackFields(bank, donors[index], output, loopingTracks[index]);
        return output.AsSpan().SequenceEqual(bank) ? null : output;
    }
}
