using Results.Extension;
using Results.Formats;

namespace Results.Test;

/// <summary>
/// IR-9: regression coverage for the message formatting edge cases documented
/// in docs/ir-8-api-baseline.md: MultiLineFormatter delimiter rules,
/// MessageExtension.Containing/Flatten null and empty handling.
/// </summary>
public class FormatterRegressionTests
{
    [Fact]
    public void ToMultiLine_EmptyList_ReturnsEmptyString()
    {
        MultiLineFormatter.ToMultiLine(";", new List<string>()).Should().BeEmpty();
    }

    [Fact]
    public void ToMultiLine_NullList_Throws()
    {
        var act = () => MultiLineFormatter.ToMultiLine(";", null!);

        act.Should().Throw<NullReferenceException>();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t")]
    public void ToMultiLine_BlankDelimiter_JoinsWithSingleSpaces(string? delimiter)
    {
        var messages = new List<string> { "alpha", "beta" };

        MultiLineFormatter.ToMultiLine(delimiter!, messages).Should().Be("alpha beta");
    }

    [Fact]
    public void ToMultiLine_BlankDelimiter_ExistingSpacesAreNotDuplicated()
    {
        MultiLineFormatter.ToMultiLine("", new List<string> { "trailing ", "b" }).Should().Be("trailing b");
        MultiLineFormatter.ToMultiLine("", new List<string> { "a", " leading" }).Should().Be("a leading");
    }

    [Fact]
    public void ToMultiLine_SingleMessageWithBlankDelimiter_ReturnsMessage()
    {
        MultiLineFormatter.ToMultiLine("", new List<string> { "solo" }).Should().Be("solo");
    }

    [Fact]
    public void ToMultiLine_NonBlankDelimiter_AppendedAfterEveryMessageIncludingLast()
    {
        MultiLineFormatter.ToMultiLine(";", new List<string> { "a", "b" }).Should().Be("a;b;");
        MultiLineFormatter.ToMultiLine("-", new List<string> { "only" }).Should().Be("only-");
    }

    [Fact]
    public void Containing_IsCaseSensitiveSubstringMatch()
    {
        var messages = new List<string> { "Alpha beta" };

        messages.Containing("lph").Should().BeTrue();
        messages.Containing("alpha").Should().BeFalse();
        messages.Containing("beta").Should().BeTrue();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Containing_EmptyOrNullSource_ReturnsFalse(bool useNull)
    {
        List<string> source = useNull ? null! : new List<string>();

        source.Containing("anything").Should().BeFalse();
    }

    [Fact]
    public void Flatten_NullOrEmptyList_ReturnsEmptyString()
    {
        ((List<string>)null!).Flatten().Should().BeEmpty();
        new List<string>().Flatten().Should().BeEmpty();
    }

    [Fact]
    public void Flatten_AppendsPlatformNewlinePerMessage()
    {
        var messages = new List<string> { "alpha", "beta" };

        messages.Flatten().Should().Be($"alpha{Environment.NewLine}beta{Environment.NewLine}");
    }

    [Fact]
    public void Flatten_NullEntry_AppendsBlankLine()
    {
        var messages = new List<string> { "alpha", null! };

        messages.Flatten().Should().Be($"alpha{Environment.NewLine}{Environment.NewLine}");
    }

    [Fact]
    public void Flatten_PreservesEmbeddedCommas()
    {
        new List<string> { "a,b" }.Flatten().Should().Be($"a,b{Environment.NewLine}");
    }
}
