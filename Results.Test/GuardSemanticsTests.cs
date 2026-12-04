using Results.Builder;

namespace Results.Test;

/// <summary>
/// IR-6: pins guard naming, overload binding, messages, exception details and
/// metadata propagation for the existing guard mechanisms (Validate, Is, OnNotFound).
/// Expected values come from docs/ir-8-api-baseline.md.
/// </summary>
public class GuardSemanticsTests
{
    private const string IsNullMessage = "Value is null";
    private const string IsPredicateMessage = "Predicate results to false";

    // ---------- Guard naming / overload binding ----------

    [Fact]
    public void Failure_StringArgument_BindsToMessageOverload()
    {
        var result = ResultsTo.Failure<string>("boom");

        result.Status.Should().Be(ResultsStatus.Failure);
        result.Messages.Should().Equal("boom");
        result.Value.Should().BeNull();
    }

    [Fact]
    public void Failure_ObjectArgument_BindsToValueOverload()
    {
        var result = ResultsTo.Failure((object)"payload");

        result.Status.Should().Be(ResultsStatus.Failure);
        result.Messages.Should().BeEmpty();
        result.Value.Should().Be("payload");
    }

    [Theory]
    [InlineData(true)]  // NotFound
    [InlineData(false)] // UnAuthorized path uses the same convention
    public void NotFound_StringArgument_BindsToMessageOverload(bool useNotFound)
    {
        var result = useNotFound
            ? ResultsTo.NotFound<int>("missing")
            : ResultsTo.UnAuthorized<int>("denied");

        result.Status.Should().Be(useNotFound ? ResultsStatus.NotFound : ResultsStatus.UnAuthorized);
        result.Messages.Should().Equal(useNotFound ? "missing" : "denied");
        result.Value.Should().Be(0);
    }

    [Fact]
    public void BadRequest_StringArgument_BindsToMessageOverload()
    {
        var result = ResultsTo.BadRequest<int>("bad input");

        result.Status.Should().Be(ResultsStatus.BadRequest);
        result.Messages.Should().Equal("bad input");
        result.Value.Should().Be(0);
    }

    // ---------- Is: single-predicate guard ----------

    [Fact]
    public void Is_PassingPredicate_ReturnsSameResultInstance()
    {
        var result = ResultsTo.Success(10).WithMessage("kept");

        var guarded = result.Is(x => x > 5);

        guarded.Should().BeSameAs(result);
        guarded.Messages.Should().Equal("kept");
    }

    [Fact]
    public void Is_NonSuccessReceiver_ReturnsSameResultInstance()
    {
        var result = ResultsTo.Failure<int>("prior");

        var guarded = result.Is(x => x > 5);

        guarded.Should().BeSameAs(result);
    }

    [Fact]
    public void Is_NullSuccessValue_FailsWithExactMessage()
    {
        var result = ResultsTo.Success<string>(null!);

        var guarded = result.Is(x => !string.IsNullOrEmpty(x));

        guarded.Status.Should().Be(ResultsStatus.Failure);
        guarded.Messages.Should().Equal(IsNullMessage);
    }

    [Fact]
    public void Is_RejectedPredicate_FailsWithExactMessage()
    {
        var result = ResultsTo.Success(10);

        var guarded = result.Is(x => x > 100);

        guarded.Status.Should().Be(ResultsStatus.Failure);
        guarded.Messages.Should().Equal(IsPredicateMessage);
    }

    // ---------- Is: conditional branching guards ----------

    [Fact]
    public void Is_ThenOnly_TrueCondition_EvaluatesThen()
    {
        var result = ResultsTo.Success(10);
        var thenCalls = 0;

        var guarded = result.Is<int, int>(
            x => x > 5,
            x =>
            {
                thenCalls++;
                return ResultsTo.Something(x.Value * 2);
            });

        thenCalls.Should().Be(1);
        guarded.IsSuccess().Should().BeTrue();
        guarded.Value.Should().Be(20);
    }

    [Fact]
    public void Is_ThenOnly_FalseCondition_ReturnsSuccessfulBoolean()
    {
        var result = ResultsTo.Success(10);

        var guarded = result.Is<int, bool>(x => x > 100, x => ResultsTo.Something(true));

        guarded.IsSuccess().Should().BeTrue();
        guarded.Value.Should().Be(false);
    }

    [Fact]
    public void Is_ThenOnly_FalseCondition_WithNonBooleanTarget_Throws()
    {
        var result = ResultsTo.Success(10);

        var act = () => result.Is<int, string>(x => x > 100, x => ResultsTo.Something("never"));

        act.Should().Throw<InvalidCastException>();
    }

    [Fact]
    public void Is_ThenElse_NonSuccess_SkipsCallbacksAndCondition()
    {
        var source = ResultsTo.Failure<int>("downstream");
        var conditionCalls = 0;
        var thenCalls = 0;
        var elseCalls = 0;

        var guarded = source.Is<int, int>(
            x => { conditionCalls++; return true; },
            x => { thenCalls++; return ResultsTo.Something(x.Value); },
            x => { elseCalls++; return ResultsTo.Something(x.Value); });

        conditionCalls.Should().Be(0);
        thenCalls.Should().Be(0);
        elseCalls.Should().Be(0);
        guarded.Status.Should().Be(ResultsStatus.Failure);
        guarded.Messages.Should().Equal("downstream");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Is_ThenElse_Success_EvaluatesExactlyOneBranch(bool condition)
    {
        var result = ResultsTo.Success(10);
        var thenCalls = 0;
        var elseCalls = 0;

        var guarded = result.Is<int, int>(
            x => condition,
            x => { thenCalls++; return ResultsTo.Something(x.Value + 1); },
            x => { elseCalls++; return ResultsTo.Something(x.Value - 1); });

        thenCalls.Should().Be(condition ? 1 : 0);
        elseCalls.Should().Be(condition ? 0 : 1);
        guarded.Value.Should().Be(condition ? 11 : 9);
    }

    // ---------- Validate guards ----------

    [Fact]
    public void Validate_ResultReceiver_Violation_FailsWithMessageOnly()
    {
        var result = ResultsTo.Success(9).WithMessage("prior").WithKey("k", "v");

        var guarded = result.Validate(x => x < 10, "too small");

        guarded.Status.Should().Be(ResultsStatus.Failure);
        guarded.Messages.Should().Equal("too small");
        guarded.Value.Should().Be(0);
        guarded.Keys.Should().BeEmpty();
    }

    [Fact]
    public void Validate_ResultReceiver_Pass_FreshSuccessDropsMetadata()
    {
        var result = ResultsTo.Success(10).WithMessage("prior").WithKey("k", "v");

        var guarded = result.Validate(x => x > 100, "never");

        guarded.Should().NotBeSameAs(result);
        guarded.Status.Should().Be(ResultsStatus.Success);
        guarded.Value.Should().Be(10);
        guarded.Messages.Should().BeEmpty();
        guarded.Keys.Should().BeEmpty();
    }

    [Fact]
    public void Validate_ResultReceiver_NonSuccess_ReturnsSameInstance()
    {
        var result = ResultsTo.NotFound<int>("missing");

        var guarded = result.Validate(x => x < 10, "too small");

        guarded.Should().BeSameAs(result);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Validate_RawValueOverload_MatchesResultOverload(bool violation)
    {
        var raw = 9.Validate(x => x < 10, "too small");
        var wrapped = 9.ToResults().Validate(x => x < 10, "too small");
        var rawPass = 99.Validate(x => x < 10, "too small");
        var wrappedPass = 99.ToResults().Validate(x => x < 10, "too small");

        (violation ? raw : rawPass).Status.Should().Be(violation ? ResultsStatus.Failure : ResultsStatus.Success);
        raw.Status.Should().Be(wrapped.Status);
        raw.Messages.Should().Equal(wrapped.Messages);
        rawPass.Status.Should().Be(wrappedPass.Status);
        rawPass.Value.Should().Be(wrappedPass.Value);
    }

    [Fact]
    public void Validate_Chain_OnlyFirstViolationIsRecorded()
    {
        var guarded = 10
            .Validate(x => x <= 10, "first")
            .Validate(x => x <= 20, "second");

        guarded.Status.Should().Be(ResultsStatus.Failure);
        guarded.Messages.Should().Equal("first");
    }

    // ---------- Status predicates (conventional checks) ----------

    [Theory]
    [InlineData(ResultsStatus.Success, false)]
    [InlineData(ResultsStatus.Created, false)]
    [InlineData(ResultsStatus.Updated, false)]
    [InlineData(ResultsStatus.Deleted, false)]
    [InlineData(ResultsStatus.NotFound, true)]
    [InlineData(ResultsStatus.UnAuthorized, false)]
    [InlineData(ResultsStatus.Failure, true)]
    [InlineData(ResultsStatus.BadRequest, true)]
    public void IsNotFoundOrBadRequest_MatchesDocumentedStatuses(ResultsStatus status, bool expected)
    {
        var result = new ResultsStatusBuilder<object>(status);

        result.IsNotFoundOrBadRequest().Should().Be(expected);
    }

    [Fact]
    public void StatusPredicates_ReturnFalseForUnAuthorized()
    {
        var result = ResultsTo.UnAuthorized<object>();

        result.IsSuccess().Should().BeFalse();
        result.IsCreated().Should().BeFalse();
        result.IsUpdated().Should().BeFalse();
        result.IsDeleted().Should().BeFalse();
        result.IsNotFound().Should().BeFalse();
        result.IsFailure().Should().BeFalse();
        result.IsBadRequest().Should().BeFalse();
    }

    // ---------- Messages and formatting ----------

    [Fact]
    public void BuilderMessageOperations_AppendInOrder()
    {
        var result = ResultsTo.Failure<int>()
            .WithMessage("a")
            .WithMessageFormat("b-{0}", 1)
            .WithMessage(new[] { "c", "d" })
            .PrependMessage("start");

        result.Messages.Should().Equal("start", "a", "b-1", "c", "d");
    }

    [Fact]
    public void GuardFailure_ToMultiLine_And_ToString_UseMessageList()
    {
        var result = ResultsTo.Failure<int>().WithMessage("alpha").WithMessage("beta");

        result.ToMultiLine(";").Should().Be("alpha;beta;");
        result.ToString().Should().Be("alpha beta");
    }

    [Fact]
    public void GuardFailure_Flatten_AppendsPlatformNewlines()
    {
        var result = ResultsTo.Failure<int>().WithMessage("alpha").WithMessage("beta");

        result.Messages.Flatten().Should().Be($"alpha{Environment.NewLine}beta{Environment.NewLine}");
    }

    // ---------- Exception details ----------

    [Fact]
    public void FromException_RecordsMessageThenToString_InOrder()
    {
        var exception = new InvalidOperationException("boom");
        var result = ResultsTo.Failure<int>().FromException(exception);

        result.Status.Should().Be(ResultsStatus.Failure);
        result.Messages.Should().Equal(exception.Message, exception.ToString());
    }

    [Fact]
    public void FromException_PreservesStatusAndValue()
    {
        var exception = new InvalidOperationException("boom");
        var result = ResultsTo.Success(10).FromException(exception);

        result.Status.Should().Be(ResultsStatus.Success);
        result.Value.Should().Be(10);
        result.Messages.Should().Equal(exception.Message, exception.ToString());
    }

    [Fact]
    public void FromException_EquivalentToConsecutiveWithMessage()
    {
        var exception = new DivideByZeroException("divide");
        var fromException = ResultsTo.Failure<int>().FromException(exception);
        var conventional = ResultsTo.Failure<int>()
            .WithMessage(exception.Message)
            .WithMessage(exception.ToString());

        fromException.Status.Should().Be(conventional.Status);
        fromException.Messages.Should().Equal(conventional.Messages);
    }

    // ---------- Payload and metadata propagation ----------

    [Fact]
    public void FromResults_CopiesMessagesKeysAndCompatibleValue()
    {
        var source = ResultsTo.Success(10).WithMessage("m").WithKey("k", "v");
        var destination = ResultsTo.Failure<int>();

        var result = destination.FromResults(source);

        result.Status.Should().Be(ResultsStatus.Failure);
        result.Messages.Should().Equal("m");
        result.Keys["k"].Should().Be("v");
        result.Value.Should().Be(10);
    }

    [Theory]
    [InlineData(ResultsStatus.Success, ResultsStatus.Success)]
    [InlineData(ResultsStatus.Created, ResultsStatus.Created)]
    [InlineData(ResultsStatus.Updated, ResultsStatus.Updated)]
    [InlineData(ResultsStatus.Deleted, ResultsStatus.Deleted)]
    [InlineData(ResultsStatus.NotFound, ResultsStatus.NotFound)]
    [InlineData(ResultsStatus.BadRequest, ResultsStatus.BadRequest)]
    [InlineData(ResultsStatus.Failure, ResultsStatus.Failure)]
    [InlineData(ResultsStatus.UnAuthorized, ResultsStatus.Success)]
    public void Something_FromResult_PreservesStatusExceptUnAuthorized(ResultsStatus input, ResultsStatus expected)
    {
        var source = new ResultsStatusBuilder<int>(input).WithValue(10);

        var result = ResultsTo.Something<int>(source);

        result.Status.Should().Be(expected);
        result.Value.Should().Be(10);
    }

    [Theory]
    [InlineData(null, ResultsStatus.NotFound)]
    [InlineData(false, ResultsStatus.Success)]
    [InlineData(0, ResultsStatus.Success)]
    [InlineData("", ResultsStatus.Success)]
    public void Something_RawValue_NullIsNotFoundEverythingElseIsSuccess(object? value, ResultsStatus expected)
    {
        IResults result = value switch
        {
            null => ResultsTo.Something<string>((string?)null),
            false => ResultsTo.Something<bool>(false),
            0 => ResultsTo.Something<int>(0),
            "" => ResultsTo.Something<string>(""),
            _ => throw new InvalidOperationException()
        };

        result.Status.Should().Be(expected);
    }

    [Fact]
    public void Then_NonSuccess_PropagatesMessagesAsFailure()
    {
        var source = ResultsTo.NotFound<int>("missing");

        var mapped = source.Then(x => x * 2);

        mapped.Status.Should().Be(ResultsStatus.Failure);
        mapped.Messages.Should().Equal("missing");
    }
}
