using Microsoft.AspNetCore.Mvc;
using System.Net;

namespace Results.Test;

/// <summary>
/// IR-6: fluent guard failures and conventionally built results must produce
/// the same status, messages, exception details and ToActionResult payloads.
/// </summary>
public class GuardParityTests
{
    // ---------- Fluent vs conventional result state ----------

    public static TheoryData<IResults, IResults> GuardFailureCases => new()
    {
        // Validate violation vs conventional failure with the same message.
        {
            9.ToResults().Validate(x => x < 10, "too small"),
            ResultsTo.Failure<int>().WithMessage("too small")
        },
        // Is null-value guard vs conventional failure with the documented message.
        {
            ResultsTo.Success<string>(null!).Is(x => x.Length > 0),
            ResultsTo.Failure<string>().WithMessage("Value is null")
        },
        // Is predicate rejection vs conventional failure with the documented message.
        {
            ResultsTo.Success(10).Is(x => x > 100),
            ResultsTo.Failure<int>().WithMessage("Predicate results to false")
        },
        // Chained Validate vs conventional failure with only the first violation.
        {
            10.Validate(x => x <= 10, "first").Validate(x => x <= 20, "second"),
            ResultsTo.Failure<int>().WithMessage("first")
        },
    };

    [Theory]
    [MemberData(nameof(GuardFailureCases))]
    public void GuardFailure_MatchesConventionalResultState(
        IResults fluent, IResults conventional)
    {
        fluent.Status.Should().Be(conventional.Status);
        fluent.Messages.Should().Equal(conventional.Messages);
        fluent.ToString().Should().Be(conventional.ToString());
        fluent.ToMultiLine(";").Should().Be(conventional.ToMultiLine(";"));
    }

    [Theory]
    [MemberData(nameof(GuardFailureCases))]
    public void GuardFailure_MapsToSameActionResultAsConventional(
        IResults fluent, IResults conventional)
    {
        var fluentAction = fluent.ToActionResult();
        var conventionalAction = conventional.ToActionResult();

        fluentAction.GetType().Should().Be(conventionalAction.GetType());
        StatusCodeOf(fluentAction).Should().Be(StatusCodeOf(conventionalAction));
        ValueOf(fluentAction).Should().Be(ValueOf(conventionalAction));
    }

    [Fact]
    public void FromException_MatchesConventionalFailureAndHttpBody()
    {
        var exception = new InvalidOperationException("boom");
        var fluent = ResultsTo.Failure<int>().FromException(exception);
        var conventional = ResultsTo.Failure<int>()
            .WithMessage(exception.Message)
            .WithMessage(exception.ToString());

        fluent.Messages.Should().Equal(conventional.Messages);

        var fluentAction = fluent.ToActionResult();
        var conventionalAction = conventional.ToActionResult();

        fluentAction.Should().BeOfType<ObjectResult>();
        StatusCodeOf(fluentAction).Should().Be(500);
        StatusCodeOf(conventionalAction).Should().Be(500);
        ValueOf(fluentAction).Should().Be(ValueOf(conventionalAction));
    }

    [Fact]
    public void NullGuardToNotFound_MatchesConventionalNotFoundHttpMapping()
    {
        var fluent = ResultsTo.Something<string>((string?)null);
        var conventional = ResultsTo.NotFound<string>();

        fluent.Status.Should().Be(conventional.Status);

        var fluentAction = fluent.ToActionResult();
        var conventionalAction = conventional.ToActionResult();

        fluentAction.Should().BeOfType<NotFoundObjectResult>();
        fluentAction.GetType().Should().Be(conventionalAction.GetType());
        StatusCodeOf(fluentAction).Should().Be(404);
        var fluentPayload = (HttpResponseMessage)ValueOf(fluentAction)!;
        var conventionalPayload = (HttpResponseMessage)ValueOf(conventionalAction)!;
        fluentPayload.StatusCode.Should().Be(conventionalPayload.StatusCode);
        fluentPayload.ReasonPhrase.Should().Be(conventionalPayload.ReasonPhrase);
    }

    [Fact]
    public void Then_NonSuccess_MatchesConventionalFailureFromResults()
    {
        var source = ResultsTo.NotFound<int>("missing");

        var fluent = source.Then(x => x * 2);
        var conventional = ResultsTo.Failure<int>().FromResults(source);

        fluent.Status.Should().Be(conventional.Status);
        fluent.Messages.Should().Equal(conventional.Messages);
    }

    [Fact]
    public void OnNotFound_FallbackResult_MapsLikeDirectUse()
    {
        IResults source = ResultsTo.NotFound<int>();
        var fallback = ResultsTo.Failure<object>().WithMessage("recovered");

        var routed = source.OnNotFound(() => fallback);

        routed.Should().BeSameAs(fallback);
        routed.ToActionResult().Should().BeOfType<ObjectResult>();
        StatusCodeOf(routed.ToActionResult()).Should().Be(StatusCodeOf(fallback.ToActionResult()));
    }

    [Fact]
    public void ConventionalStatusChecks_MatchFluentGuardOutcomes()
    {
        var wrapped = 9.ToResults().Validate(x => x < 10, "too small");
        var conventional = ResultsTo.Failure<int>().WithMessage("too small");

        wrapped.IsFailure().Should().BeTrue();
        conventional.IsFailure().Should().BeTrue();
        wrapped.IsSuccess().Should().Be(conventional.IsSuccess());
        wrapped.IsNotFoundOrBadRequest().Should().Be(conventional.IsNotFoundOrBadRequest());
    }

    // ---------- Helpers ----------

    private static int? StatusCodeOf(ActionResult actionResult) => actionResult switch
    {
        StatusCodeResult statusCodeResult => statusCodeResult.StatusCode,
        ObjectResult objectResult => objectResult.StatusCode,
        _ => null
    };

    private static object? ValueOf(ActionResult actionResult) => actionResult switch
    {
        ObjectResult objectResult => objectResult.Value,
        _ => null
    };
}
