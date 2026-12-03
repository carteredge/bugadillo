using Bugadillo.Core.Search;

namespace Bugadillo.Core.Tests.Search;

public sealed class PreservedCaseTests
{
    [Theory]
    [InlineData("CAT", "dog", "DOG")]
    [InlineData("cat", "DOG", "dog")]
    [InlineData("Cat", "dog", "Dog")]
    [InlineData("C", "dog", "Dog")]
    [InlineData("c", "Dog", "dog")]
    [InlineData("Cat", "dOG", "DOG")]
    public void Apply_MatchedTextWithACasePattern_CopiesItToTheReplacement(string matched, string replacement, string expected) =>
        Assert.Equal(expected, PreservedCase.Apply(matched, replacement));

    [Theory]
    [InlineData("iPhone", "phone")]
    [InlineData("CaT", "dog")]
    [InlineData("123", "dog")]
    [InlineData("Cat", "")]
    public void Apply_NoCasePatternToCopy_LeavesTheReplacementUnchanged(string matched, string replacement) =>
        Assert.Equal(replacement, PreservedCase.Apply(matched, replacement));

    [Theory]
    [InlineData("'Cat'", "'dog'", "'Dog'")]
    [InlineData("Cat", "123", "123")]
    [InlineData("HOT DOG", "cold cat", "COLD CAT")]
    public void Apply_IgnoresCharactersThatAreNotLetters(string matched, string replacement, string expected) =>
        Assert.Equal(expected, PreservedCase.Apply(matched, replacement));

    [Fact]
    public void Apply_SeveralMatches_AdjustsEachReplacement() =>
        Assert.Equal(["DOG", "Dog", "dog"], PreservedCase.Apply(["CAT", "Cat", "cat"], ["dog", "dog", "dog"]));

    [Fact]
    public void Apply_MismatchedCounts_Throws() =>
        Assert.Throws<ArgumentException>(() => PreservedCase.Apply(["CAT"], []));
}
