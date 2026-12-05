using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using ClutterStock.Api.Tests.Infrastructure;

namespace ClutterStock.Api.Tests.Api;

/// <summary>
///     The surface around the feature endpoints: the OpenAPI/Swagger documents the frontend's
///     generated client and the API docs site consume, the health probes Kubernetes runs, and the
///     cross-cutting middleware (CORS, status codes). All of it is part of the deployed contract,
///     so a regression here breaks something outside this repository.
/// </summary>
public sealed class ApiSurfaceTests : IClassFixture<ClutterStockApiFactory>, IAsyncLifetime
{
    private readonly ClutterStockApiFactory _factory;

    public ApiSurfaceTests(ClutterStockApiFactory factory) => _factory = factory;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await _factory.ResetDatabaseAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Get_SwaggerDocument_AdvertisesTheGlobalProblemResponses()
    {
        var response = await _factory.CreateClient().GetAsync("/swagger/v1/swagger.json", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        var responses = document.RootElement.GetProperty("paths")
                                     .GetProperty("/api/v1/items")
                                     .GetProperty("post")
                                     .GetProperty("responses");

        // 400/401/403/500 are not declared by the endpoint; GlobalResponsesOperationFilter adds them.
        foreach (var status in new[] { "400", "401", "403", "500" })
        {
            Assert.True(responses.TryGetProperty(status, out var problem),
                        $"expected a {status} response, got: [{string.Join(",", responses.EnumerateObject().Select(static e => e.Name))}]");
            Assert.Equal("application/problem+json", problem.GetProperty("content").EnumerateObject()
                                                                                 .Select(static entry => entry.Name)
                                                                                 .Single());
        }
    }

    [Fact]
    public async Task Get_SwaggerDocument_CarriesTheBuildMetadataAndTheOidcSecurityScheme()
    {
        var response = await _factory.CreateClient().GetAsync("/swagger/v1/swagger.json", Ct);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        var info = document.RootElement.GetProperty("info");

        Assert.Equal("ClutterStock API", info.GetProperty("title").GetString());
        Assert.Equal("v1", info.GetProperty("version").GetString());

        // ApiBuildMetadata appends the version and the git SHA to the introduction.
        var description = info.GetProperty("description").GetString();
        Assert.Contains("Home inventory", description);
        Assert.Contains("**Version:**", description);

        Assert.True(document.RootElement.GetProperty("components")
                             .GetProperty("securitySchemes")
                             .TryGetProperty("oidc", out _));
    }

    [Fact]
    public async Task Get_OpenApiDocument_IsServedAlongsideSwagger()
    {
        // Both generators are wired up: the Microsoft one at /openapi/v1.json and Swashbuckle's at
        // /swagger/v1/swagger.json. The operation filter belongs to the latter, so only assert here
        // that the former keeps describing the same routes.
        var response = await _factory.CreateClient().GetAsync("/openapi/v1.json", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        var paths = document.RootElement.GetProperty("paths");

        foreach (var route in new[] { "/api/v1/items", "/api/v1/rooms", "/api/v1/locations" })
            Assert.True(paths.TryGetProperty(route, out _), $"expected {route} in the OpenAPI document");
    }

    [Theory]
    [InlineData("/healthz")]
    [InlineData("/healthz/live")]
    public async Task Get_LivenessProbe_ReturnsHealthyWithoutTouchingTheDatabase(string route)
    {
        var response = await _factory.CreateClient().GetAsync(route, Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task Get_ReadinessProbe_ReturnsHealthyWhenTheDatabaseAnswers()
    {
        var response = await _factory.CreateClient().GetAsync("/healthz/ready", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task Get_TestEndpoint_ReturnsTheGreeting()
    {
        // The Test feature is a plain IEndpoint with no handler dependencies, so it exercises the
        // source-generated registration end to end: route, tag, auth and JSON result.
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(TestAuthHandler.SchemeName);

        var response = await client.GetAsync("/api/v1/test", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        // Results.Text, not JSON: the greeting comes back as a plain string body.
        Assert.Equal("Hello World!", await response.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task Get_UnknownRoute_ReturnsNotFound()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(TestAuthHandler.SchemeName);

        var response = await client.GetAsync("/api/v1/nope", Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Patch_UnsupportedMethod_Returns405()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(TestAuthHandler.SchemeName);

        var response = await client.PatchAsync("/api/v1/items", default, Ct);

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
    }

    [Fact]
    public async Task Options_ConfiguredOrigin_IsGrantedTheCorsPreflight()
    {
        using var configured = _factory.WithWebHostBuilder(builder => builder.UseSetting("Cors:AllowedOrigins:0", "https://app.example.com"));

        var response = await SendPreflightAsync(configured.CreateClient(), "https://app.example.com");

        Assert.Equal("https://app.example.com", Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
    }

    [Fact]
    public async Task Options_UnconfiguredOrigin_IsNotGrantedACorsHeader()
    {
        using var configured = _factory.WithWebHostBuilder(builder => builder.UseSetting("Cors:AllowedOrigins:0", "https://app.example.com"));

        var response = await SendPreflightAsync(configured.CreateClient(), "https://evil.example.com");

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task Options_WithoutConfiguredOrigins_IsNotGrantedACorsHeader()
    {
        // The default host configuration has no Cors:AllowedOrigins, so the default policy adds
        // no origins at all and every cross-origin request stays blocked.
        var response = await SendPreflightAsync(_factory.CreateClient(), "https://app.example.com");

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    private static async Task<HttpResponseMessage> SendPreflightAsync(HttpClient client, string origin)
    {
        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/v1/items");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "POST");

        return await client.SendAsync(request, Ct);
    }
}
