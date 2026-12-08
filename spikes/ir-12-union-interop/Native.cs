using System.Net.Http;
using Microsoft.AspNetCore.Mvc;
using Results;

// These cases belong to the sample lookup operation.
internal sealed record Found<T>(T Value);
internal sealed record Missing<T>(IResults<T> Legacy);
internal sealed record Invalid<T>(IResults<T> Legacy);
internal union LookupOutcome<T>(Found<T>, Missing<T>, Invalid<T>);

internal static class NativeProof
{
    internal static void Run(IResults<int> success, IResults<int> missing, Action<bool, string> require)
    {
        LookupOutcome<int> nativeSuccess = FromLegacy(success);
        LookupOutcome<int> nativeMissing = FromLegacy(missing);
        LookupOutcome<int> nativeInvalid = FromLegacy(ResultsTo.BadRequest<int>("Internal diagnostic"));

        require(ToPublicAction(nativeSuccess) is OkObjectResult { Value: 20 }, "native success");
        require(ToPublicAction(nativeMissing) is ObjectResult
        {
            StatusCode: 404,
            ContentTypes: ["application/problem+json"],
            Value: ProblemDetails { Status: 404, Type: "urn:ir12:lookup:missing" }
        }, "typed missing to Problem Details");
        require(ToPublicAction(nativeInvalid) is ObjectResult
        {
            StatusCode: 400, Value: ProblemDetails { Status: 400, Detail: null }
        }, "typed invalid to Problem Details without a legacy message");

        if (nativeMissing is Missing<int> missingCase)
        {
            require(ReferenceEquals(missing, missingCase.Legacy) &&
                missingCase.Legacy.ToActionResult() is NotFoundObjectResult { Value: HttpResponseMessage },
                "original legacy MVC mapping remains available");
        }
        else
        {
            require(false, "legacy missing selects the Missing case");
        }

        require(RejectsUnsupportedStatus(), "lookup adapter rejects unmapped statuses");
        require(ToPublicAction<int>(default) is ObjectResult { StatusCode: 500 }, "default union fails closed");
        Console.WriteLine("Native union projection, matching, and MVC action objects passed.");
    }

    private static LookupOutcome<T> FromLegacy<T>(IResults<T> result) => result.Status switch
    {
        ResultsStatus.Success => new Found<T>(result.Value),
        ResultsStatus.NotFound => new Missing<T>(result),
        ResultsStatus.BadRequest => new Invalid<T>(result),
        _ => throw new ArgumentOutOfRangeException(nameof(result), result.Status, "Outside the lookup contract.")
    };

    private static ActionResult ToPublicAction<T>(LookupOutcome<T> outcome) => outcome switch
    {
        Found<T>(var value) => new OkObjectResult(value),
        Missing<T> => Problem(404, "urn:ir12:lookup:missing", "Item not found"),
#if !OMIT_CASE
        Invalid<T> => Problem(400, "urn:ir12:lookup:invalid", "Invalid lookup"),
#endif
        null => Problem(500, "about:blank", "Internal Server Error")
    };

    private static ObjectResult Problem(int status, string type, string title) =>
        new(new ProblemDetails { Status = status, Type = type, Title = title })
        {
            StatusCode = status,
            ContentTypes = { "application/problem+json" }
        };

    private static bool RejectsUnsupportedStatus()
    {
        try
        {
            FromLegacy(ResultsTo.UnAuthorized<int>());
            return false;
        }
        catch (ArgumentOutOfRangeException)
        {
            return true;
        }
    }
}
