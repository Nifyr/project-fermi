using Fe3hRandomizer.Application;
using Fe3hRandomizer.Models;
using Xunit;

namespace Fe3hRandomizer.Tests;

public sealed class RandomStreamsTests
{
    [Fact]
    public void VersionOneProducesStableBytesForSignedSeeds()
    {
        Assert.Equal(1, RandomStreams.Version);
        Assert.Equal("5665EFECBE95A920020F955E5AA83D781018E7C70E4E8842",
            ReadStream(RandomStreams.Create(-123, "test.version-vector", "index:42")));
        Assert.NotEqual(
            ReadStream(RandomStreams.Create(-123, "test.version-vector", "index:42")),
            ReadStream(RandomStreams.Create(123, "test.version-vector", "index:42")));
    }

    [Fact]
    public void FeatureAndScopeSeparateStreamsRegardlessOfCreationOrder()
    {
        var expected = ReadStream(RandomStreams.Create(42, "map.items", "index:100"));
        var otherFeature = ReadStream(RandomStreams.Create(42, "map.weapons", "index:100"));
        var otherScope = ReadStream(RandomStreams.Create(42, "map.items", "index:101"));

        Assert.NotEqual(expected, otherFeature);
        Assert.NotEqual(expected, otherScope);
        Assert.Equal(expected, ReadStream(RandomStreams.Create(42, "map.items", "index:100")));
    }

    [Fact]
    public void MapStreamUsesData0IdentityAcrossDifferentPaths()
    {
        var map = new MapBattleDocument("patch4/nx/data/original", []) { Data0Index = 42 };
        var alias = map with { SourcePath = "another/path" };
        var otherMap = map with { Data0Index = 43 };

        var expected = ReadStream(RandomStreams.ForMap(123, "map.items", map));
        Assert.Equal(expected, ReadStream(RandomStreams.ForMap(123, "map.items", alias)));
        Assert.NotEqual(expected, ReadStream(RandomStreams.ForMap(123, "map.items", otherMap)));
    }

    private static string ReadStream(Random random)
    {
        Span<byte> bytes = stackalloc byte[24];
        random.NextBytes(bytes);
        return Convert.ToHexString(bytes);
    }
}
