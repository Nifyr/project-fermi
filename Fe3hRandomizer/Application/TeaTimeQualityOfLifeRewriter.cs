using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Applies the fixed, legacy tea-time QoL flags without changing table layout.</summary>
public sealed class TeaTimeQualityOfLifeRewriter
{
    public const int TopicStart = 38_164, TopicRecordLength = 43, TopicCount = 150;
    public const int ResponseStart = 26_096, ResponseRecordLength = 14, ResponseCount = 392;

    internal static bool IsSupportedTopic(int index) => index is >= 0 and <= 65 or >= 100 and <= 142 and not (133 or 135 or 140);

    public LobbyCommonDocument Transform(LobbyCommonDocument source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.Bytes.Length != LobbyCommonDocument.ExpectedLength || TopicStart + TopicRecordLength * TopicCount > source.Bytes.Length || ResponseStart + ResponseRecordLength * ResponseCount > source.Bytes.Length)
            throw new InvalidDataException("The selected lobby-common data does not contain the supported tea-time tables.");
        var bytes = (byte[])source.Bytes.Clone();
        for (var index = 0; index < TopicCount; index++)
        {
            if (!IsSupportedTopic(index)) continue;
            bytes.AsSpan(TopicStart + index * TopicRecordLength, TopicRecordLength).Fill(index < 25 ? (byte)0 : (byte)1);
        }
        for (var index = 0; index < ResponseCount; index++)
            for (var field = 0; field < 10; field++) bytes[ResponseStart + index * ResponseRecordLength + 4 + field] = field < 7 ? (byte)0 : (byte)1;
        return source with { Bytes = bytes };
    }
}
