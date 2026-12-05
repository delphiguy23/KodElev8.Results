using System.Net;
using Microsoft.AspNetCore.Mvc;
using Results;
using Results.Builder;

// IR-9 MVC package consumer: verifies the ToActionResult mapping matrix pinned in
// docs/ir-6-guard-semantics.md for all three overloads across all eight statuses,
// plus the null-value success path. The package is referenced from the local feed
// (PackageReference, not ProjectReference). Any divergence prints FAIL lines and
// exits with a non-zero exit code.

const string First = "alpha";
const string Second = "beta";
var failures = new List<string>();

void Check(string label, string detail) => failures.Add($"{label}: {detail}");

IResults<int> Typed(ResultsStatus status, bool withMessages = true)
{
    var builder = new ResultsStatusBuilder<int>(status).WithValue(10);
    if (withMessages)
    {
        builder.WithMessage(First).WithMessage(Second);
    }
    return builder;
}

IResults Untyped(ResultsStatus status, bool withMessages = true)
{
    var builder = new ResultsStatusBuilder<object>(status).WithValue(10);
    if (withMessages)
    {
        builder.WithMessage(First).WithMessage(Second);
    }
    return builder;
}

void Verify(string label, ActionResult action, Type expectedType, int? expectedStatusCode, Func<ObjectResult, string?> payloadCheck)
{
    if (action.GetType() != expectedType)
    {
        Check(label, $"expected {expectedType.Name}, got {action.GetType().Name}");
        return;
    }
    var statusCode = action switch
    {
        StatusCodeResult statusResult => statusResult.StatusCode,
        ObjectResult objectResult => objectResult.StatusCode,
        _ => null
    };
    if (statusCode != expectedStatusCode)
    {
        Check(label, $"expected status code {expectedStatusCode?.ToString() ?? "null"}, got {statusCode?.ToString() ?? "null"}");
        return;
    }
    if (action is ObjectResult objectResultToCheck)
    {
        var problem = payloadCheck(objectResultToCheck);
        if (problem is not null)
        {
            Check(label, problem);
        }
    }
}

string? IsValue(object? value) => Equals(value, 10) ? null : $"expected payload 10, got {value?.ToString() ?? "null"}";
string? IsNullValue(object? value) => value is null ? null : $"expected null payload, got {value}";
string? IsFlattenedMessages(object? value) =>
    value is string body && body == $"{First}{Environment.NewLine}{Second}{Environment.NewLine}"
        ? null
        : $"expected flattened messages, got {value?.ToString() ?? "null"}";
string? IsNotFoundResponseWithMessages(object? value) =>
    value is HttpResponseMessage { StatusCode: HttpStatusCode.NotFound, ReasonPhrase: $"{First};{Second};" }
        ? null
        : $"expected HttpResponseMessage 404 with reason '{First};{Second};', got {Describe(value)}";
string? IsDefaultNotFoundResponse(object? value) =>
    value is HttpResponseMessage { StatusCode: HttpStatusCode.NotFound, ReasonPhrase: "Not Found" }
        ? null
        : $"expected HttpResponseMessage 404 with default reason, got {Describe(value)}";

static string Describe(object? value) =>
    value is HttpResponseMessage message
        ? $"HttpResponseMessage {(int)message.StatusCode} reason '{message.ReasonPhrase}'"
        : value?.ToString() ?? "null";

// ---------- Generic overload: ToActionResult<T>(this IResults<T>) ----------

Verify("generic/success", Typed(ResultsStatus.Success, withMessages: false).ToActionResult(),
    typeof(OkObjectResult), 200, o => IsValue(o.Value));
Verify("generic/success-null", ResultsTo.Success<string>(null!).ToActionResult(),
    typeof(OkResult), 200, _ => null);
Verify("generic/created", Typed(ResultsStatus.Created, withMessages: false).ToActionResult(),
    typeof(CreatedResult), 201,
    o => ((CreatedResult)o).Location != "" ? $"expected empty location, got '{((CreatedResult)o).Location}'" : IsValue(o.Value));
Verify("generic/updated", Typed(ResultsStatus.Updated, withMessages: false).ToActionResult(),
    typeof(AcceptedResult), 202, _ => null);
Verify("generic/deleted", Typed(ResultsStatus.Deleted, withMessages: false).ToActionResult(),
    typeof(NoContentResult), 204, _ => null);
Verify("generic/notfound-with-messages", Typed(ResultsStatus.NotFound).ToActionResult(),
    typeof(NotFoundObjectResult), 404, o => IsNotFoundResponseWithMessages(o.Value));
Verify("generic/notfound-without-messages", Typed(ResultsStatus.NotFound, withMessages: false).ToActionResult(),
    typeof(NotFoundObjectResult), 404, o => IsDefaultNotFoundResponse(o.Value));
Verify("generic/unauthorized", Typed(ResultsStatus.UnAuthorized, withMessages: false).ToActionResult(),
    typeof(OkResult), 200, _ => null);
Verify("generic/failure", Typed(ResultsStatus.Failure).ToActionResult(),
    typeof(ObjectResult), 500, o => IsFlattenedMessages(o.Value));
Verify("generic/badrequest", Typed(ResultsStatus.BadRequest).ToActionResult(),
    typeof(ObjectResult), 400, o => IsValue(o.Value));

// ---------- Non-generic overload: ToActionResult(this IResults) ----------

IResults untypedSuccess = Untyped(ResultsStatus.Success);
untypedSuccess.Keys["k"] = "v";
Verify("nongeneric/success", untypedSuccess.ToActionResult(),
    typeof(ObjectResult), null, o => ReferenceEquals(o.Value, untypedSuccess.Keys) ? null : $"expected keys payload, got {o.Value?.GetType().Name ?? "null"}");
Verify("nongeneric/created", Untyped(ResultsStatus.Created).ToActionResult(),
    typeof(ObjectResult), 201, o => IsNullValue(o.Value));
Verify("nongeneric/updated", Untyped(ResultsStatus.Updated).ToActionResult(),
    typeof(ObjectResult), 202, o => IsNullValue(o.Value));
Verify("nongeneric/deleted", Untyped(ResultsStatus.Deleted).ToActionResult(),
    typeof(ObjectResult), 204, o => IsNullValue(o.Value));
Verify("nongeneric/notfound", Untyped(ResultsStatus.NotFound).ToActionResult(),
    typeof(NotFoundObjectResult), 404, o => IsNotFoundResponseWithMessages(o.Value));
Verify("nongeneric/unauthorized", Untyped(ResultsStatus.UnAuthorized).ToActionResult(),
    typeof(OkResult), 200, _ => null);
Verify("nongeneric/failure", Untyped(ResultsStatus.Failure).ToActionResult(),
    typeof(ObjectResult), 500, o => IsFlattenedMessages(o.Value));
Verify("nongeneric/badrequest", Untyped(ResultsStatus.BadRequest).ToActionResult(),
    typeof(ObjectResult), 400, o => IsNullValue(o.Value));

// ---------- Explicit payload overload: ToActionResult<T, T1>(this IResults<T>, T1) ----------

IResults<int> explicitSource = Typed(ResultsStatus.Success, withMessages: false);
Verify("explicit/success", explicitSource.ToActionResult<int, string>("override"),
    typeof(OkObjectResult), 200, o => Equals(o.Value, "override") ? null : $"expected 'override', got {o.Value}");
Verify("explicit/success-null", explicitSource.ToActionResult<int, string>(null!),
    typeof(OkResult), 200, _ => null);
Verify("explicit/created", Typed(ResultsStatus.Created, withMessages: false).ToActionResult<int, string>("override"),
    typeof(ObjectResult), 201, o => IsNullValue(o.Value));
Verify("explicit/updated", Typed(ResultsStatus.Updated, withMessages: false).ToActionResult<int, string>("override"),
    typeof(ObjectResult), 202, o => IsNullValue(o.Value));
Verify("explicit/deleted", Typed(ResultsStatus.Deleted, withMessages: false).ToActionResult<int, string>("override"),
    typeof(ObjectResult), 204, o => IsNullValue(o.Value));
Verify("explicit/notfound", Typed(ResultsStatus.NotFound).ToActionResult<int, string>("override"),
    typeof(NotFoundObjectResult), 404, o => IsNotFoundResponseWithMessages(o.Value));
Verify("explicit/unauthorized", Typed(ResultsStatus.UnAuthorized, withMessages: false).ToActionResult<int, string>("override"),
    typeof(OkResult), 200, _ => null);
Verify("explicit/failure", Typed(ResultsStatus.Failure).ToActionResult<int, string>("override"),
    typeof(ObjectResult), 500, o => IsFlattenedMessages(o.Value));
Verify("explicit/badrequest", Typed(ResultsStatus.BadRequest).ToActionResult<int, string>("override"),
    typeof(ObjectResult), 400, o => IsNullValue(o.Value));

if (failures.Count > 0)
{
    foreach (var failure in failures)
    {
        Console.Error.WriteLine($"FAIL {failure}");
    }
    Console.Error.WriteLine($"{failures.Count} ToActionResult mapping check(s) failed");
    Environment.ExitCode = 1;
    return;
}

Console.WriteLine($"{AppContext.TargetFrameworkName} on .NET {Environment.Version}: ToActionResult matrix verified for all three overloads across all eight statuses");
