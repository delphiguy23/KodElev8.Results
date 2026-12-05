using System.Net;
using Microsoft.AspNetCore.Mvc;
using Results.Builder;

namespace Results.Test;

/// <summary>
/// IR-6: pins the ToActionResult mappings for all three overloads against the
/// IR-8 baseline table. Payloads and status codes asserted on the returned MVC
/// objects before execution.
/// </summary>
public class HttpMappingTests
{
    private const string First = "alpha";
    private const string Second = "beta";

    private static IResults<int> ResultWithStatus(ResultsStatus status, bool withMessages)
    {
        var builder = new ResultsStatusBuilder<int>(status).WithValue(10);
        return withMessages ? builder.WithMessage(First).WithMessage(Second) : builder;
    }

    private static IResults UntypedWithStatus(ResultsStatus status, bool withMessages)
    {
        var builder = new ResultsStatusBuilder<object>(status).WithValue(10);
        return withMessages ? builder.WithMessage(First).WithMessage(Second) : builder;
    }

    // ---------- Generic overload: ToActionResult<T>(this IResults<T>) ----------

    [Fact]
    public void Generic_SuccessWithValue_MapsToOkObjectResult()
    {
        var actionResult = ResultWithStatus(ResultsStatus.Success, withMessages: false).ToActionResult();

        actionResult.Should().BeOfType<OkObjectResult>();
        ((ObjectResult)actionResult).StatusCode.Should().Be(200);
        ((ObjectResult)actionResult).Value.Should().Be(10);
    }

    [Fact]
    public void Generic_SuccessWithNullValue_MapsToOkResult()
    {
        var actionResult = ResultsTo.Success<string>(null!).ToActionResult();

        actionResult.Should().BeOfType<OkResult>();
        ((StatusCodeResult)actionResult).StatusCode.Should().Be(200);
    }

    [Fact]
    public void Generic_Created_MapsToCreatedResult201()
    {
        var actionResult = ResultWithStatus(ResultsStatus.Created, withMessages: false).ToActionResult();

        actionResult.Should().BeOfType<CreatedResult>();
        var created = (CreatedResult)actionResult;
        created.StatusCode.Should().Be(201);
        created.Location.Should().Be("");
        created.Value.Should().Be(10);
    }

    [Fact]
    public void Generic_Updated_MapsToAcceptedResult202()
    {
        var actionResult = ResultWithStatus(ResultsStatus.Updated, withMessages: false).ToActionResult();

        actionResult.Should().BeOfType<AcceptedResult>();
        ((ObjectResult)actionResult).StatusCode.Should().Be(202);
    }

    [Fact]
    public void Generic_Deleted_MapsToNoContentResult204()
    {
        var actionResult = ResultWithStatus(ResultsStatus.Deleted, withMessages: false).ToActionResult();

        actionResult.Should().BeOfType<NoContentResult>();
        ((StatusCodeResult)actionResult).StatusCode.Should().Be(204);
    }

    [Fact]
    public void Generic_NotFound_MapsTo404WithHttpResponseMessagePayload()
    {
        var actionResult = ResultWithStatus(ResultsStatus.NotFound, withMessages: true).ToActionResult();

        actionResult.Should().BeOfType<NotFoundObjectResult>();
        var notFound = (NotFoundObjectResult)actionResult;
        notFound.StatusCode.Should().Be(404);
        notFound.Value.Should().BeOfType<HttpResponseMessage>()
            .Which.StatusCode.Should().Be(HttpStatusCode.NotFound);
        ((HttpResponseMessage)notFound.Value!).ReasonPhrase.Should().Be($"{First};{Second};");
    }

    [Fact]
    public void Generic_NotFoundWithoutMessages_HasDefaultReasonPhrase()
    {
        var actionResult = ResultWithStatus(ResultsStatus.NotFound, withMessages: false).ToActionResult();

        ((HttpResponseMessage)((NotFoundObjectResult)actionResult).Value!).ReasonPhrase.Should().Be("Not Found");
    }

    [Fact]
    public void Generic_Failure_MapsTo500WithFlattenedMessages()
    {
        var actionResult = ResultWithStatus(ResultsStatus.Failure, withMessages: true).ToActionResult();

        actionResult.Should().BeOfType<ObjectResult>();
        var serverError = (ObjectResult)actionResult;
        serverError.StatusCode.Should().Be(500);
        serverError.Value.Should().Be($"{First}{Environment.NewLine}{Second}{Environment.NewLine}");
    }

    [Fact]
    public void Generic_BadRequest_MapsTo400WithValuePayload()
    {
        var actionResult = ResultWithStatus(ResultsStatus.BadRequest, withMessages: true).ToActionResult();

        actionResult.Should().BeOfType<ObjectResult>();
        var badRequest = (ObjectResult)actionResult;
        badRequest.StatusCode.Should().Be(400);
        badRequest.Value.Should().Be(10);
    }

    [Fact]
    public void Generic_UnAuthorized_FallsThroughToOkResult200()
    {
        var actionResult = ResultWithStatus(ResultsStatus.UnAuthorized, withMessages: false).ToActionResult();

        actionResult.Should().BeOfType<OkResult>();
        ((StatusCodeResult)actionResult).StatusCode.Should().Be(200);
    }

    // ---------- Non-generic overload: ToActionResult(this IResults) ----------

    [Fact]
    public void NonGeneric_SuccessWithKeys_MapsToKeysObjectResult()
    {
        var result = UntypedWithStatus(ResultsStatus.Success, withMessages: false);

        var actionResult = result.ToActionResult();

        actionResult.Should().BeOfType<ObjectResult>();
        var objectResult = (ObjectResult)actionResult;
        objectResult.StatusCode.Should().BeNull();
        ReferenceEquals(objectResult.Value, result.Keys).Should().BeTrue();
    }

    [Fact]
    public void NonGeneric_SuccessWithNullKeys_MapsToOkHttpResponseMessage()
    {
        var result = new NullKeysResults { Status = ResultsStatus.Success };

        var actionResult = result.ToActionResult();

        actionResult.Should().BeOfType<ObjectResult>();
        var objectResult = (ObjectResult)actionResult;
        objectResult.StatusCode.Should().BeNull();
        objectResult.Value.Should().BeOfType<HttpResponseMessage>()
            .Which.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public void NonGeneric_Created_MapsTo201NullBody()
    {
        var actionResult = UntypedWithStatus(ResultsStatus.Created, withMessages: false).ToActionResult();

        actionResult.Should().BeOfType<ObjectResult>();
        var objectResult = (ObjectResult)actionResult;
        objectResult.StatusCode.Should().Be(201);
        objectResult.Value.Should().BeNull();
    }

    [Fact]
    public void NonGeneric_Updated_MapsTo202NullBody()
    {
        var actionResult = UntypedWithStatus(ResultsStatus.Updated, withMessages: false).ToActionResult();

        actionResult.Should().BeOfType<ObjectResult>();
        var objectResult = (ObjectResult)actionResult;
        objectResult.StatusCode.Should().Be(202);
        objectResult.Value.Should().BeNull();
    }

    [Fact]
    public void NonGeneric_Deleted_MapsTo204NullBody()
    {
        var actionResult = UntypedWithStatus(ResultsStatus.Deleted, withMessages: false).ToActionResult();

        actionResult.Should().BeOfType<ObjectResult>();
        var objectResult = (ObjectResult)actionResult;
        objectResult.StatusCode.Should().Be(204);
        objectResult.Value.Should().BeNull();
    }

    [Fact]
    public void NonGeneric_NotFound_MapsTo404WithHttpResponseMessagePayload()
    {
        var actionResult = UntypedWithStatus(ResultsStatus.NotFound, withMessages: true).ToActionResult();

        actionResult.Should().BeOfType<NotFoundObjectResult>();
        var notFound = (NotFoundObjectResult)actionResult;
        notFound.StatusCode.Should().Be(404);
        var payload = notFound.Value.Should().BeOfType<HttpResponseMessage>().Which;
        payload.StatusCode.Should().Be(HttpStatusCode.NotFound);
        payload.ReasonPhrase.Should().Be($"{First};{Second};");
    }

    [Fact]
    public void NonGeneric_Failure_MapsTo500WithFlattenedMessages()
    {
        var actionResult = UntypedWithStatus(ResultsStatus.Failure, withMessages: true).ToActionResult();

        actionResult.Should().BeOfType<ObjectResult>();
        var serverError = (ObjectResult)actionResult;
        serverError.StatusCode.Should().Be(500);
        serverError.Value.Should().Be($"{First}{Environment.NewLine}{Second}{Environment.NewLine}");
    }

    [Fact]
    public void NonGeneric_BadRequest_MapsTo400NullBody()
    {
        var actionResult = UntypedWithStatus(ResultsStatus.BadRequest, withMessages: true).ToActionResult();

        actionResult.Should().BeOfType<ObjectResult>();
        var badRequest = (ObjectResult)actionResult;
        badRequest.StatusCode.Should().Be(400);
        badRequest.Value.Should().BeNull();
    }

    [Fact]
    public void NonGeneric_UnAuthorized_FallsThroughToOkResult200()
    {
        var actionResult = UntypedWithStatus(ResultsStatus.UnAuthorized, withMessages: false).ToActionResult();

        actionResult.Should().BeOfType<OkResult>();
        ((StatusCodeResult)actionResult).StatusCode.Should().Be(200);
    }

    // ---------- Explicit payload overload: ToActionResult<T, T1>(this IResults<T>, T1) ----------

    [Fact]
    public void ExplicitPayload_SuccessWithValue_MapsToOkObjectResult()
    {
        var actionResult = ResultWithStatus(ResultsStatus.Success, withMessages: false)
            .ToActionResult<int, string>("override");

        actionResult.Should().BeOfType<OkObjectResult>();
        var ok = (ObjectResult)actionResult;
        ok.StatusCode.Should().Be(200);
        ok.Value.Should().Be("override");
    }

    [Fact]
    public void ExplicitPayload_SuccessWithNullValue_MapsToOkResult()
    {
        var actionResult = ResultWithStatus(ResultsStatus.Success, withMessages: false)
            .ToActionResult<int, string>(null!);

        actionResult.Should().BeOfType<OkResult>();
        ((StatusCodeResult)actionResult).StatusCode.Should().Be(200);
    }

    [Fact]
    public void ExplicitPayload_Created_MapsTo201NullBodyNotCreatedResult()
    {
        var actionResult = ResultWithStatus(ResultsStatus.Created, withMessages: false)
            .ToActionResult<int, string>("override");

        actionResult.Should().BeOfType<ObjectResult>();
        var objectResult = (ObjectResult)actionResult;
        objectResult.StatusCode.Should().Be(201);
        objectResult.Value.Should().BeNull();
    }

    [Fact]
    public void ExplicitPayload_Updated_MapsTo202NullBody()
    {
        var actionResult = ResultWithStatus(ResultsStatus.Updated, withMessages: false)
            .ToActionResult<int, string>("override");

        actionResult.Should().BeOfType<ObjectResult>();
        var objectResult = (ObjectResult)actionResult;
        objectResult.StatusCode.Should().Be(202);
        objectResult.Value.Should().BeNull();
    }

    [Fact]
    public void ExplicitPayload_Deleted_MapsTo204NullBody()
    {
        var actionResult = ResultWithStatus(ResultsStatus.Deleted, withMessages: false)
            .ToActionResult<int, string>("override");

        actionResult.Should().BeOfType<ObjectResult>();
        var objectResult = (ObjectResult)actionResult;
        objectResult.StatusCode.Should().Be(204);
        objectResult.Value.Should().BeNull();
    }

    [Fact]
    public void ExplicitPayload_NotFound_MapsTo404WithHttpResponseMessagePayload()
    {
        var actionResult = ResultWithStatus(ResultsStatus.NotFound, withMessages: true)
            .ToActionResult<int, string>("override");

        actionResult.Should().BeOfType<NotFoundObjectResult>();
        var notFound = (NotFoundObjectResult)actionResult;
        notFound.StatusCode.Should().Be(404);
        var payload = notFound.Value.Should().BeOfType<HttpResponseMessage>().Which;
        payload.StatusCode.Should().Be(HttpStatusCode.NotFound);
        payload.ReasonPhrase.Should().Be($"{First};{Second};");
    }

    [Fact]
    public void ExplicitPayload_Failure_MapsTo500WithFlattenedMessages()
    {
        var actionResult = ResultWithStatus(ResultsStatus.Failure, withMessages: true)
            .ToActionResult<int, string>("override");

        actionResult.Should().BeOfType<ObjectResult>();
        var serverError = (ObjectResult)actionResult;
        serverError.StatusCode.Should().Be(500);
        serverError.Value.Should().Be($"{First}{Environment.NewLine}{Second}{Environment.NewLine}");
    }

    [Fact]
    public void ExplicitPayload_BadRequest_MapsTo400NullBody()
    {
        var actionResult = ResultWithStatus(ResultsStatus.BadRequest, withMessages: true)
            .ToActionResult<int, string>("override");

        actionResult.Should().BeOfType<ObjectResult>();
        var badRequest = (ObjectResult)actionResult;
        badRequest.StatusCode.Should().Be(400);
        badRequest.Value.Should().BeNull();
    }

    [Fact]
    public void ExplicitPayload_UnAuthorized_FallsThroughToOkResult200()
    {
        var actionResult = ResultWithStatus(ResultsStatus.UnAuthorized, withMessages: false)
            .ToActionResult<int, string>("override");

        actionResult.Should().BeOfType<OkResult>();
        ((StatusCodeResult)actionResult).StatusCode.Should().Be(200);
    }

    private sealed class NullKeysResults : IResults
    {
        public ResultsStatus Status { get; init; }
        public List<string> Messages { get; } = new();
        public Dictionary<string, object> Keys => null!;
        public string ToMultiLine(string delimiter = "") => string.Join(delimiter, Messages);
        public override string ToString() => ToMultiLine();
    }
}
