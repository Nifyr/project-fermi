using System.Buffers.Binary;
using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Randomizes characterized character-model scale fields using fixed legacy limits.</summary>
public sealed class CharacterModelDataRandomizer
{
    public PersonDataDocument Transform(PersonDataDocument source, RandomizerProfile profile)
    {
        if (!profile.Settings.RandomizeCharacterModelData) return source;
        if (profile.Seed is null) throw new InvalidOperationException("Character model-data randomization requires a numeric seed.");
        var bytes = (byte[])source.Bytes.Clone();
        var random = RandomStreams.Create(profile.Seed.Value, "character.model-data");
        foreach (var index in Enumerable.Range(0, PersonDataLayout.CharacterCount))
        {
            var scalePre = NextSingle(0.9f, 1.1f); var chestPre = NextSingle(0.1f, 2.4f); var scalePost = NextSingle(0.95f, 1.05f); var chestPost = Math.Max(chestPre, NextSingle(0.1f, 2.4f));
            Write(PersonDataLayout.ModelScalePreTimeSkipOffset, scalePre); Write(PersonDataLayout.ModelChestPreTimeSkipOffset, chestPre); Write(PersonDataLayout.ModelScalePostTimeSkipOffset, scalePost); Write(PersonDataLayout.ModelChestPostTimeSkipOffset, chestPost);
            void Write(int offset, float value) => BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(PersonDataLayout.CharacterRecordPosition(index, offset), 4), BitConverter.SingleToInt32Bits(value));
        }
        return source with { Bytes = bytes };

        float NextSingle(float minimum, float maximum) => minimum + ((float)random.NextDouble() * (maximum - minimum));
    }
}
