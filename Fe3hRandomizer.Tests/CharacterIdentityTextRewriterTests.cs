using Fe3hRandomizer.Application;
using Xunit;

namespace Fe3hRandomizer.Tests;

public sealed class CharacterIdentityTextRewriterTests
{
    [Theory]
    [InlineData(81, "Ladislava and Petra")]
    [InlineData(220, "Hegemon Edelgard and Petra")]
    public void MatchesHegemonEdelgardBeforeEdelgard(int hegemonDonor, string expected)
    {
        var rewriter = new CharacterIdentityTextRewriter();
        var displayed = rewriter.BuildDisplayedNames(new Dictionary<int, int> { [2] = 11, [220] = hegemonDonor });
        var substitute = CharacterIdentityTextRewriter.CreateNameSubstitution(rewriter.BuildNameReplacements(displayed));

        Assert.Equal(expected, substitute("Hegemon Edelgard and Edelgard"));
    }

    [Fact]
    public void DerivesNameReplacementsFromTheActualAppearancePackages()
    {
        var rewriter = new CharacterIdentityTextRewriter();
        var displayed = rewriter.BuildDisplayedNames(new Dictionary<int, int> { [4] = 1040, [1040] = 4, [74] = 1043 });
        var replacements = rewriter.BuildNameReplacements(displayed);

        Assert.Equal("Yuri", replacements["Claude"]);
        Assert.Equal("Claude", replacements["Yuri"]);
        Assert.Equal("Hapi", replacements["Fleche"]);
    }
}
