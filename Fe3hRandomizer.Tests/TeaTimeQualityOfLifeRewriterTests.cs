using Fe3hRandomizer.Application;
using Fe3hRandomizer.Models;
using Xunit;

namespace Fe3hRandomizer.Tests;

public sealed class TeaTimeQualityOfLifeRewriterTests
{
    [Fact]
    public void NormalizesSupportedTeaTopicAndResponseFlagsOnly()
    {
        var source = new byte[LobbyCommonDocument.ExpectedLength];
        Array.Fill(source, (byte)9);

        var output = new TeaTimeQualityOfLifeRewriter().Transform(new(LobbyCommonDocument.ExpectedFileName, source));

        Assert.All(output.Bytes.AsSpan(TeaTimeQualityOfLifeRewriter.TopicStart, TeaTimeQualityOfLifeRewriter.TopicRecordLength).ToArray(), value => Assert.Equal((byte)0, value));
        Assert.All(output.Bytes.AsSpan(TeaTimeQualityOfLifeRewriter.TopicStart + 25 * TeaTimeQualityOfLifeRewriter.TopicRecordLength, TeaTimeQualityOfLifeRewriter.TopicRecordLength).ToArray(), value => Assert.Equal((byte)1, value));
        Assert.All(output.Bytes.AsSpan(TeaTimeQualityOfLifeRewriter.TopicStart + 66 * TeaTimeQualityOfLifeRewriter.TopicRecordLength, TeaTimeQualityOfLifeRewriter.TopicRecordLength).ToArray(), value => Assert.Equal((byte)9, value));
        var response = output.Bytes.AsSpan(TeaTimeQualityOfLifeRewriter.ResponseStart + 4, 10).ToArray();
        Assert.All(response[..7], value => Assert.Equal((byte)0, value));
        Assert.All(response[7..], value => Assert.Equal((byte)1, value));
        Assert.Equal((byte)9, output.Bytes[0]);
    }
}
