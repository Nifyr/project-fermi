using Fe3hRandomizer.Application;
using Xunit;

namespace Fe3hRandomizer.Tests;

public sealed class PatchRomPathTests
{
    [Theory]
    [InlineData("rom:/patch1/common/gwscrdata.bin", "patch1", false)]
    [InlineData("ROM:/PATCH4/common/gwscrdata.bin", "PATCH4", true)]
    public void ParsePreservesSourceDirectoryAndCanonicalRelativePath(string romPath, string directory, bool isPatch4)
    {
        var path = PatchRomPath.Parse(romPath);
        Assert.Equal("common/gwscrdata.bin", path.RelativePath);
        Assert.Equal(isPatch4, path.IsPatch4);
        Assert.Equal(Path.Combine("romfs", directory, "common", "gwscrdata.bin"), path.ResolveSource("romfs"));
    }

    [Theory]
    [InlineData("rom:/patch5/common/file.bin")]
    [InlineData("rom:/patch4")]
    [InlineData("rom:/patch4/common/")]
    [InlineData("rom:/patch4/common//file.bin")]
    [InlineData("rom:/patch4/common/../file.bin")]
    [InlineData("rom:/patch4/common/./file.bin")]
    [InlineData("rom:/patch4/common/back\\slash.bin")]
    [InlineData("rom:/patch4/common/c:file.bin")]
    public void RejectsInvalidPatchPaths(string romPath)
    {
        Assert.False(PatchRomPath.TryParse(romPath, out _));
        Assert.Throws<InvalidDataException>(() => PatchRomPath.Parse(romPath));
    }
}
