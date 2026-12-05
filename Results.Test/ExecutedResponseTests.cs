using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Results.Builder;

namespace Results.Test;

/// <summary>
/// IR-9: executes ToActionResult outputs through the real MVC pipeline
/// (Kestrel + controllers) and pins wire-level status codes, content types
/// and bodies. Complements HttpMappingTests, which pins the returned MVC
/// objects before execution, and the IR-6 note that executed responses
/// remained unverified.
/// </summary>
public class ExecutedResponseTests : IClassFixture<MvcServerFixture>
{
    private readonly MvcServerFixture _fixture;

    public ExecutedResponseTests(MvcServerFixture fixture) => _fixture = fixture;

    [Theory]
    [InlineData(ResultsStatus.Success, 200, "application/json", "10")]
    [InlineData(ResultsStatus.Created, 201, "application/json", "10")]
    [InlineData(ResultsStatus.Updated, 202, null, "")]
    [InlineData(ResultsStatus.Deleted, 204, null, "")]
    [InlineData(ResultsStatus.UnAuthorized, 200, null, "")]
    [InlineData(ResultsStatus.BadRequest, 400, "application/json", "10")]
    public async Task GenericOverload_Executed_MatchesPinnedWireContract(
        ResultsStatus status, int expectedCode, string? expectedMediaType, string expectedBody)
    {
        var response = await _fixture.Client.GetAsync($"wire/generic/{(int)status}");

        ((int)response.StatusCode).Should().Be(expectedCode);
        response.Content.Headers.ContentType?.MediaType.Should().Be(expectedMediaType);
        (await response.Content.ReadAsStringAsync()).Should().Be(expectedBody);
    }

    [Fact]
    public async Task GenericOverload_ExecutedSuccessWithNullValue_EmptyBody()
    {
        var response = await _fixture.Client.GetAsync("wire/generic/success-null");

        ((int)response.StatusCode).Should().Be(200);
        response.Content.Headers.ContentType.Should().BeNull();
        (await response.Content.ReadAsStringAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task GenericOverload_ExecutedNotFound_SerializesHttpResponseMessagePayload()
    {
        var response = await _fixture.Client.GetAsync("wire/generic/4");

        ((int)response.StatusCode).Should().Be(404);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/json");
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        document.RootElement.GetProperty("statusCode").GetInt32().Should().Be(404);
        document.RootElement.GetProperty("reasonPhrase").GetString().Should().Be("alpha;beta;");
    }

    [Fact]
    public async Task GenericOverload_ExecutedFailure_TextPlainFlattenedBody()
    {
        var response = await _fixture.Client.GetAsync("wire/generic/6");

        ((int)response.StatusCode).Should().Be(500);
        response.Content.Headers.ContentType?.MediaType.Should().Be("text/plain");
        (await response.Content.ReadAsStringAsync())
            .Should().Be($"alpha{Environment.NewLine}beta{Environment.NewLine}");
    }

    [Fact]
    public async Task NonGenericOverload_ExecutedSuccess_SerializesKeysDictionary()
    {
        var response = await _fixture.Client.GetAsync("wire/nongeneric/success");

        ((int)response.StatusCode).Should().Be(200);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/json");
        (await response.Content.ReadAsStringAsync()).Should().Be("{\"k\":\"v\"}");
    }

    [Fact]
    public async Task NonGenericOverload_ExecutedUnAuthorized_FallsThroughTo200()
    {
        var response = await _fixture.Client.GetAsync("wire/nongeneric/unauthorized");

        ((int)response.StatusCode).Should().Be(200);
        response.Content.Headers.ContentType.Should().BeNull();
        (await response.Content.ReadAsStringAsync()).Should().BeEmpty();
    }
}

public sealed class MvcServerFixture : IAsyncLifetime
{
    private WebApplication? _app;

    public HttpClient Client { get; } = new HttpClient();

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
        builder.Services.AddControllers().AddApplicationPart(typeof(WireController).Assembly);
        var app = builder.Build();
        app.MapControllers();
        await app.StartAsync();
        _app = app;
        Client.BaseAddress = new Uri(app.Urls.First());
    }

    public async Task DisposeAsync()
    {
        Client.Dispose();
        if (_app is not null)
        {
            await _app.DisposeAsync();
        }
    }
}

[Route("wire")]
public sealed class WireController : ControllerBase
{
    public const string First = "alpha";
    public const string Second = "beta";

    [HttpGet("generic/{status:int}")]
    public ActionResult Generic(ResultsStatus status) => Typed(status).ToActionResult();

    [HttpGet("generic/success-null")]
    public ActionResult GenericSuccessNull() => ResultsTo.Success<string>(null!).ToActionResult();

    [HttpGet("nongeneric/success")]
    public ActionResult NonGenericSuccess()
    {
        IResults result = Untyped(ResultsStatus.Success).WithKey("k", "v");
        return result.ToActionResult();
    }

    [HttpGet("nongeneric/unauthorized")]
    public ActionResult NonGenericUnAuthorized()
    {
        IResults result = Untyped(ResultsStatus.UnAuthorized);
        return result.ToActionResult();
    }

    private static IResults<int> Typed(ResultsStatus status) =>
        new ResultsStatusBuilder<int>(status).WithValue(10).WithMessage(First).WithMessage(Second);

    private static ResultsStatusBuilder<object> Untyped(ResultsStatus status) =>
        new ResultsStatusBuilder<object>(status).WithValue(10).WithMessage(First).WithMessage(Second);
}
