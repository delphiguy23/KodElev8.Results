using Results.Builder;

namespace Results.Test;

/// <summary>
/// IR-9: regression coverage for factory status propagation and string/object
/// overload binding documented in docs/ir-8-api-baseline.md, including the
/// parameterless Updated quirk and unknown-status handling in Something.
/// </summary>
public class FactoryRegressionTests
{
    [Fact]
    public void Updated_ParameterlessOverloads_ProduceDeleted()
    {
        ResultsTo.Updated().Status.Should().Be(ResultsStatus.Deleted);
        ResultsTo.Updated<int>().Status.Should().Be(ResultsStatus.Deleted);
        ResultsTo.Updated().Value.Should().BeNull();
        ResultsTo.Updated<int>().Value.Should().Be(0);
    }

    [Fact]
    public void Updated_ValueOverloads_ProduceUpdated()
    {
        ResultsTo.Updated((object)10).Status.Should().Be(ResultsStatus.Updated);
        ResultsTo.Updated(10).Status.Should().Be(ResultsStatus.Updated);
    }

    [Fact]
    public void Success_StringArgument_BindsToValueOverload()
    {
        var result = ResultsTo.Success("text");

        result.Status.Should().Be(ResultsStatus.Success);
        result.Value.Should().Be("text");
        result.Messages.Should().BeEmpty();
    }

    [Fact]
    public void Created_StringArgument_BindsToValueOverload()
    {
        var result = ResultsTo.Created("text");

        result.Status.Should().Be(ResultsStatus.Created);
        result.Value.Should().Be("text");
        result.Messages.Should().BeEmpty();
    }

    [Fact]
    public void Deleted_StringArgument_BindsToValueOverload()
    {
        var result = ResultsTo.Deleted("text");

        result.Status.Should().Be(ResultsStatus.Deleted);
        result.Value.Should().Be("text");
        result.Messages.Should().BeEmpty();
    }

    [Fact]
    public void ValueOverloads_ObjectAndGeneric_BothAssignPayload()
    {
        var objectOverload = ResultsTo.Success((object)"payload");
        var genericOverload = ResultsTo.Success<string>("payload");

        objectOverload.Status.Should().Be(ResultsStatus.Success);
        objectOverload.Value.Should().Be("payload");
        objectOverload.Messages.Should().BeEmpty();
        genericOverload.Value.Should().Be("payload");
        genericOverload.Messages.Should().BeEmpty();
    }

    [Fact]
    public void ParameterlessFactories_ProduceNamedStatusWithEmptyMetadata()
    {
        ResultsTo.Success<object>().Status.Should().Be(ResultsStatus.Success);
        ResultsTo.Created<object>().Status.Should().Be(ResultsStatus.Created);
        ResultsTo.Deleted<object>().Status.Should().Be(ResultsStatus.Deleted);
        ResultsTo.UnAuthorized<object>().Status.Should().Be(ResultsStatus.UnAuthorized);
        ResultsTo.Failure<object>().Status.Should().Be(ResultsStatus.Failure);
        ResultsTo.BadRequest<object>().Status.Should().Be(ResultsStatus.BadRequest);

        var result = ResultsTo.BadRequest<object>();
        result.Messages.Should().BeEmpty();
        result.Keys.Should().BeEmpty();
        result.Value.Should().BeNull();
    }

    [Fact]
    public void Factories_ReturnFreshInstances()
    {
        var first = ResultsTo.Failure<int>("same");
        var second = ResultsTo.Failure<int>("same");

        first.Should().NotBeSameAs(second);
        first.Messages.Add("mutated");
        second.Messages.Should().Equal("same");
    }

    [Fact]
    public void NotFound_ParameterlessNonGeneric_ReturnsNotFoundResult()
    {
        IResults result = ResultsTo.NotFound();

        result.Status.Should().Be(ResultsStatus.NotFound);
        result.Messages.Should().BeEmpty();
    }

    [Fact]
    public void Something_ResultWithUndefinedStatus_BecomesSuccess()
    {
        var source = new ResultsStatusBuilder<int>((ResultsStatus)99).WithValue(5).WithMessage("m");

        var result = ResultsTo.Something<int>(source);

        result.Status.Should().Be(ResultsStatus.Success);
        result.Value.Should().Be(5);
        result.Messages.Should().Equal("m");
    }

    [Fact]
    public void ToResults_OfNullValue_IsNotFound()
    {
        string? missing = null;

        var result = missing.ToResults();

        result.Status.Should().Be(ResultsStatus.NotFound);
        result.Value.Should().BeNull();
    }
}
