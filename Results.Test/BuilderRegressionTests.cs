using Results.Builder;
using System.Reflection;

namespace Results.Test;

/// <summary>
/// IR-9: regression coverage for builder merge and copy semantics documented in
/// docs/ir-8-api-baseline.md: key overwrite rules, value-copy reflection rules,
/// the GetValueOrDefault quirk, live collections and formatting failures.
/// </summary>
public class BuilderRegressionTests
{
    [Fact]
    public void WithKeysFrom_OverwritesDuplicateKeysAndKeepsOthers()
    {
        var source = ResultsTo.Success<object>().WithKey("shared", "new").WithKey("only-source", "s");
        var destination = ResultsTo.Failure<object>().WithKey("shared", "old").WithKey("only-dest", "d");

        destination.WithKeysFrom(source);

        destination.Keys["shared"].Should().Be("new");
        destination.Keys["only-source"].Should().Be("s");
        destination.Keys["only-dest"].Should().Be("d");
        source.Keys["shared"].Should().Be("new");
    }

    [Fact]
    public void WithKey_AddsOrOverwritesInLiveDictionary()
    {
        var result = ResultsTo.Success<object>().WithKey("k", "v1");

        result.WithKey("k", "v2");
        result.WithKey("k2", 2);

        result.Keys["k"].Should().Be("v2");
        result.Keys["k2"].Should().Be(2);
    }

    [Fact]
    public void MessagesAndKeys_AreLiveCollections()
    {
        var result = ResultsTo.Failure<int>();

        result.Messages.Add("appended");
        result.Keys["live"] = true;

        result.Messages.Should().Equal("appended");
        result.Keys["live"].Should().Be(true);
        result.ToMultiLine(";").Should().Be("appended;");
    }

    [Fact]
    public void WithMessage_EmptySequence_IsNoOp()
    {
        var result = ResultsTo.Failure<int>().WithMessage("kept");

        result.WithMessage(Enumerable.Empty<string>());

        result.Messages.Should().Equal("kept");
    }

    [Fact]
    public void WithMessage_NullSequence_ThrowsArgumentNullException()
    {
        var result = ResultsTo.Failure<int>();

        var act = () => result.WithMessage((IEnumerable<string>)null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void WithMessagesFrom_AppendsAllSourceMessages()
    {
        var source = ResultsTo.Failure<int>().WithMessage("a").WithMessage("b");
        var destination = ResultsTo.Failure<int>().WithMessage("own");

        destination.WithMessagesFrom(source);

        destination.Messages.Should().Equal("own", "a", "b");
        source.Messages.Should().Equal("a", "b");
    }

    [Fact]
    public void FromResults_CopiesMessagesAndKeysBeforeValueReflection()
    {
        var destination = ResultsTo.Failure<int>().WithMessage("prior");
        var source = new GenericThrowingValue<int> { Status = ResultsStatus.Success };
        source.Messages.Add("m0");

        var act = () => destination.FromResults(source);

        var exception = act.Should().Throw<TargetInvocationException>().Which;
        exception.InnerException.Should().BeOfType<InvalidOperationException>()
            .Which.Message.Should().Be("getter boom");
        destination.Messages.Should().Equal("prior", "m0");
    }

    [Fact]
    public void FromResults_NonGenericRuntimeType_SkipsValueCopy()
    {
        var custom = new NonGenericResults { Status = ResultsStatus.Success };
        custom.Messages.Add("m1");
        custom.Keys["k"] = "v";
        var destination = ResultsTo.Failure<int>().WithValue(42);

        destination.FromResults(custom);

        destination.Value.Should().Be(42);
        destination.Messages.Should().Equal("m1");
        destination.Keys["k"].Should().Be("v");
    }

    [Fact]
    public void FromResults_IncompatibleValue_LeavesDestinationValue()
    {
        var destination = ResultsTo.Failure<int>().WithValue(42);

        destination.FromResults(ResultsTo.Something("string-value"));

        destination.Value.Should().Be(42);
        destination.Messages.Should().BeEmpty();
    }

    [Fact]
    public void GetValueOrDefault_IgnoresFallbackForStrings()
    {
        var filled = ResultsTo.Something("value").GetValueOrDefault("fallback");
        var empty = ResultsTo.Success<string>(null!).GetValueOrDefault("fallback");

        filled.Value.Should().Be(string.Empty);
        filled.Status.Should().Be(ResultsStatus.Success);
        empty.Value.Should().Be(string.Empty);
    }

    [Fact]
    public void GetValueOrDefault_RetainsNonNullValueAndDefaultsNull()
    {
        var retained = ResultsTo.Something(42).GetValueOrDefault(99);
        var defaulted = ResultsTo.Success<int?>(null).GetValueOrDefault(99);

        retained.Value.Should().Be(42);
        defaulted.Value.Should().BeNull("the fallback argument is ignored; null becomes default");
    }

    [Fact]
    public void WithMessageFormat_BadFormatString_Throws()
    {
        var result = ResultsTo.Failure<int>();

        var act = () => result.WithMessageFormat("broken-{0-{1", 1, 2);

        act.Should().Throw<FormatException>();
    }

    private sealed class NonGenericResults : IResults
    {
        public ResultsStatus Status { get; set; }
        public List<string> Messages { get; } = new();
        public Dictionary<string, object> Keys { get; } = new();
        public string Value => "must not be copied";
        public string ToMultiLine(string delimiter = "") => string.Join(delimiter, Messages);
        public override string ToString() => ToMultiLine();
    }

    private sealed class GenericThrowingValue<T> : IResults<T>
    {
        public ResultsStatus Status { get; set; }
        public List<string> Messages { get; } = new();
        public Dictionary<string, object> Keys { get; } = new();
        public T Value => throw new InvalidOperationException("getter boom");
        public string ToMultiLine(string delimiter = "") => string.Join(delimiter, Messages);
        public override string ToString() => ToMultiLine();
    }
}
