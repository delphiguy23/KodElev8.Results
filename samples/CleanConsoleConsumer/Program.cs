using Results;
using Results.Extension;

// IR-6 guard parity verification: fluent guards and conventional construction
// must agree on status, messages and exception details.
IResults<int> guardFailure = 9.ToResults().Validate(x => x < 10, "too small");
IResults<int> conventional = ResultsTo.Failure<int>().WithMessage("too small");
if (guardFailure.Status != conventional.Status ||
    !guardFailure.Messages.SequenceEqual(conventional.Messages))
{
    throw new InvalidOperationException("Fluent and conventional failure diverged.");
}

IResults<string> nullGuard = ResultsTo.Success<string>(null!).Is(x => x.Length > 0);
if (nullGuard.Status != ResultsStatus.Failure || nullGuard.Messages.Count != 1 ||
    nullGuard.Messages[0] != "Value is null")
{
    throw new InvalidOperationException($"Unexpected Is null-value guard outcome ({nullGuard.Status}).");
}

var exception = new InvalidOperationException("boom");
IResults<int> fromException = ResultsTo.Failure<int>().FromException(exception);
if (fromException.Messages.Count != 2 ||
    fromException.Messages[0] != exception.Message ||
    fromException.Messages[1] != exception.ToString())
{
    throw new InvalidOperationException("Unexpected FromException details.");
}

if (ResultsTo.Something<string>((string?)null).Status != ResultsStatus.NotFound)
{
    throw new InvalidOperationException("Something(null) did not map to NotFound.");
}

var result = 10.ToResults()
    .Validate(value => value >= 15, "Value must be less than 15")
    .Then(value => value * 2);

if (!result.IsSuccess() || result.Value != 20)
{
    throw new InvalidOperationException($"Unexpected result ({result.Status}): {result.Value}");
}

Console.WriteLine($"{AppContext.TargetFrameworkName} on .NET {Environment.Version}: {result.Status} ({result.Value}); guard parity, Is messages, exception details and null mapping verified");
