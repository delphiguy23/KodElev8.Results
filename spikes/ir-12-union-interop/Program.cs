using System.Runtime.InteropServices;
using Microsoft.AspNetCore.Mvc;
using Results;
using Results.Extension;

var fluent = 10.ToResults()
    .Validate(value => value >= 15, "Limit exceeded")
    .Then(value => value * 2);

Require(fluent is { Status: ResultsStatus.Success, Value: 20 }, "legacy fluent chain");
Require(fluent.ToActionResult() is OkObjectResult { Value: 20 }, "legacy MVC success");
Require(ResultsTo.UnAuthorized<int>().ToActionResult() is OkResult, "legacy unauthorized maps to 200");

var missing = ResultsTo.NotFound<int>().WithMessage("Missing item");
var callbackCalled = false;
var normalized = missing.Then(value =>
{
    callbackCalled = true;
    return value * 2;
});
Require(!callbackCalled && normalized.IsFailure() && normalized.Messages.SequenceEqual(missing.Messages),
    "legacy Then short-circuit and normalization");

Console.WriteLine($"Legacy fluent and MVC passed on {AppContext.TargetFrameworkName} ({RuntimeInformation.FrameworkDescription}).");

#if NATIVE_UNION
NativeProof.Run(fluent, missing, Require);
#endif

static void Require(bool condition, string scenario)
{
    if (!condition)
    {
        throw new InvalidOperationException($"Proof failed: {scenario}");
    }
}
