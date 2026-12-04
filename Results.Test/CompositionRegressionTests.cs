using Results.Builder;

namespace Results.Test;

/// <summary>
/// IR-9: regression coverage for composition semantics documented in
/// docs/ir-8-api-baseline.md: Then payload wrapping (null, result, task),
/// non-success normalization, callback exception propagation, null receivers,
/// Validate overload resolution and asynchronous composition expectations.
/// There is no Task-based composition API; callbacks run synchronously.
/// </summary>
public class CompositionRegressionTests
{
    // ---------- Then payload semantics ----------

    [Fact]
    public void Then_NullReturn_MapsToNotFound()
    {
        var mapped = ResultsTo.Something(10).Then<int, string>(x => null!);

        mapped.Status.Should().Be(ResultsStatus.NotFound);
        mapped.Value.Should().BeNull();
    }

    [Fact]
    public void Then_ResultReturn_StaysAsPayload()
    {
        var mapped = ResultsTo.Something(10).Then<int, IResults<int>>(x => ResultsTo.Something(x * 3));

        mapped.Status.Should().Be(ResultsStatus.Success);
        mapped.Value.Should().BeOfType<ResultsStatusBuilder<int>>();
        ((IResults<int>)mapped.Value).Value.Should().Be(30);
    }

    [Fact]
    public void Then_TaskReturn_IsNotAwaited()
    {
        var pending = new Task<int>(() => 99);

        var mapped = ResultsTo.Something(10).Then(x => pending);

        mapped.Status.Should().Be(ResultsStatus.Success);
        mapped.Value.Should().BeSameAs(pending);
        pending.IsCompleted.Should().BeFalse("Then wraps the task as a payload; it never awaits it");
    }

    [Theory]
    [InlineData(ResultsStatus.Created)]
    [InlineData(ResultsStatus.Updated)]
    [InlineData(ResultsStatus.Deleted)]
    [InlineData(ResultsStatus.NotFound)]
    [InlineData(ResultsStatus.UnAuthorized)]
    [InlineData(ResultsStatus.BadRequest)]
    public void Then_AnyNonSuccess_NormalizesToFailureWithMessages(ResultsStatus status)
    {
        var source = new ResultsStatusBuilder<int>(status).WithValue(10).WithMessage("m");

        var mapped = source.Then(x => x * 2);

        mapped.Status.Should().Be(ResultsStatus.Failure);
        mapped.Messages.Should().Equal("m");
        mapped.Value.Should().Be(10, "FromResults copies a compatible value while normalizing the status");
    }

    // ---------- Callback exception propagation ----------

    [Fact]
    public void Then_CallbackThrows_PropagatesToCaller()
    {
        var act = () => ResultsTo.Something(10).Then<int, int>(
            x => throw new InvalidOperationException("then boom"));

        act.Should().Throw<InvalidOperationException>().WithMessage("then boom");
    }

    [Fact]
    public void Is_PredicateThrows_PropagatesToCaller()
    {
        var act = () => ResultsTo.Something(10).Is<int>(
            x => throw new InvalidOperationException("is boom"));

        act.Should().Throw<InvalidOperationException>().WithMessage("is boom");
    }

    [Fact]
    public void Validate_PredicateThrows_PropagatesToCaller()
    {
        var act = () => ResultsTo.Something(10).Validate(
            (int x) => throw new InvalidOperationException("validate boom"), "msg");

        act.Should().Throw<InvalidOperationException>().WithMessage("validate boom");
    }

    // ---------- Condition evaluation on non-success receivers ----------

    [Fact]
    public void Is_ThenOnly_EvaluatesCondition_EvenOnNonSuccessReceiver()
    {
        var source = ResultsTo.Failure<int>("downstream");
        var conditionCalls = 0;

        source.Is<int, int>(
            x => { conditionCalls++; return x < 5; },
            x => ResultsTo.Something(x.Value * 2));

        conditionCalls.Should().Be(1, "the then-only Is evaluates its condition regardless of status");
    }

    [Theory]
    [InlineData(ResultsStatus.Created)]
    [InlineData(ResultsStatus.Updated)]
    [InlineData(ResultsStatus.Deleted)]
    [InlineData(ResultsStatus.NotFound)]
    [InlineData(ResultsStatus.UnAuthorized)]
    [InlineData(ResultsStatus.BadRequest)]
    public void Is_ThenElse_AnyNonSuccess_BecomesFailureSkippingCallbacks(ResultsStatus status)
    {
        var source = new ResultsStatusBuilder<int>(status).WithValue(10).WithMessage("m");
        var thenCalls = 0;
        var elseCalls = 0;

        var guarded = source.Is<int, int>(
            x => true,
            x => { thenCalls++; return ResultsTo.Something(x.Value + 1); },
            x => { elseCalls++; return ResultsTo.Something(x.Value - 1); });

        thenCalls.Should().Be(0);
        elseCalls.Should().Be(0);
        guarded.Status.Should().Be(ResultsStatus.Failure);
        guarded.Messages.Should().Equal("m");
        guarded.Value.Should().Be(10);
    }

    // ---------- Validate overload resolution and null payloads ----------

    [Fact]
    public void Validate_PassOnNullSuccessValue_PredicateReceivesNull()
    {
        IResults<string> result = ResultsTo.Success<string>(null!);
        var receivedNull = false;

        var guarded = result.Validate(
            (string x) => { receivedNull = x is null; return false; }, "msg");

        receivedNull.Should().BeTrue("Validate does not null-check the payload before the predicate");
        guarded.Status.Should().Be(ResultsStatus.Success);
        guarded.Value.Should().BeNull();
    }

    [Fact]
    public void Validate_BuilderReceiverWithUnusedLambda_BindsRawValueOverload()
    {
        var builder = ResultsTo.Success<string>("v");

        var guarded = builder.Validate(b => false, "never");

        guarded.IsSuccess().Should().BeTrue();
        guarded.Value.Should().BeSameAs(builder,
            "a null-tolerant lambda lets the raw-value overload bind with the builder itself as T");
    }

    // ---------- Null receivers (outside the declared contract) ----------

    [Fact]
    public void StatusPredicates_NullReceiver_AllReturnFalse()
    {
        IResults nullResult = null!;

        nullResult.IsSuccess().Should().BeFalse();
        nullResult.IsCreated().Should().BeFalse();
        nullResult.IsUpdated().Should().BeFalse();
        nullResult.IsDeleted().Should().BeFalse();
        nullResult.IsNotFound().Should().BeFalse();
        nullResult.IsFailure().Should().BeFalse();
        nullResult.IsBadRequest().Should().BeFalse();
        nullResult.IsNotFoundOrBadRequest().Should().BeFalse();
    }

    [Fact]
    public void Is_SinglePredicate_NullReceiver_ReturnsNull()
    {
        IResults<int> result = null!;

        result.Is(x => x > 0).Should().BeNull();
    }

    [Fact]
    public void OnNotFound_NullReceiver_ReturnsNullWithoutFallback()
    {
        IResults result = null!;
        var fallbackCalls = 0;

        var routed = result.OnNotFound(() => { fallbackCalls++; return ResultsTo.Success<object>(); });

        routed.Should().BeNull();
        fallbackCalls.Should().Be(0);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void ComposingExtensions_NullReceiver_ThrowNullReference(int overloadArity)
    {
        IResults<int> result = null!;

        Action act = overloadArity switch
        {
            1 => () => result.Then(x => x * 2),
            2 => () => result.Is<int, int>(x => true, x => ResultsTo.Something(x.Value)),
            _ => () => result.Is<int, int>(x => true, x => ResultsTo.Something(x.Value), x => ResultsTo.Something(x.Value))
        };

        act.Should().Throw<NullReferenceException>();
    }

    // ---------- Asynchronous composition (documented: no async API, callbacks synchronous) ----------

    [Fact]
    public async Task AsyncComposition_AwaitedResultSupportsSynchronousGuards()
    {
        var result = await FetchAsync(9);

        var guarded = result.Validate(x => x < 10, "too small").Then(x => x * 2);

        guarded.Status.Should().Be(ResultsStatus.Failure);
        guarded.Messages.Should().Equal("too small");
    }

    private static async Task<IResults<int>> FetchAsync(int value) =>
        await Task.FromResult(value.ToResults());
}
