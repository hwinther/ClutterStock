using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ClutterStock.Api.Tests.Infrastructure;
using ClutterStock.Contracts.Locations;
using ClutterStock.Infrastructure.Database;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace ClutterStock.Api.Tests.Api;

/// <summary>
///     <see cref="ClutterStock.Api.ExceptionHandlers.PostgresInputExceptionHandler" /> is the safety
///     net behind the validation filter's NUL check: text Postgres refuses to store (<c>22021</c>)
///     must come back as a 400, never a 500. The filter rejects NUL before the database sees it, so
///     these tests reach the database through a <see cref="SaveChangesInterceptor" /> that writes the
///     offending value with raw SQL — the same escape sequence a buggy client would produce.
/// </summary>
public sealed class PostgresInputExceptionHandlerTests : IClassFixture<ClutterStockApiFactory>, IAsyncLifetime
{
    private readonly ClutterStockApiFactory _factory;

    public PostgresInputExceptionHandlerTests(ClutterStockApiFactory factory) => _factory = factory;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await _factory.ResetDatabaseAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Post_TextPostgresCannotStore_Returns400InsteadOf500()
    {
        using var racing = _factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
                                                                                                     services.ConfigureDbContext<ApplicationContext>(options =>
                                                                                                                                                         options.AddInterceptors(new WriteUnstorableTextInterceptor()))));

        var client = racing.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(TestAuthHandler.SchemeName);

        var response = await client.PostAsJsonAsync("/api/v1/locations",
                                                    new AddLocationRequest("Home", null),
                                                    Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync(Ct);
        Assert.Contains("Invalid text", body);
        Assert.Contains("can't be stored", body);
    }

    [Fact]
    public async Task Post_ADatabaseErrorThatIsNotTextRelated_StillReturns500()
    {
        // The handler only claims 22021/22P05. A not-null violation is a different bug and must not
        // be masked as a client error.
        using var racing = _factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
                                                                                                     services.ConfigureDbContext<ApplicationContext>(options =>
                                                                                                                                                         options.AddInterceptors(new WriteNullNameInterceptor()))));

        var client = racing.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(TestAuthHandler.SchemeName);

        var response = await client.PostAsJsonAsync("/api/v1/locations",
                                                    new AddLocationRequest("Home", null),
                                                    Ct);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
    }

    /// <summary>Writes a U+0000 with raw SQL, which Postgres rejects with SQLSTATE 22021.</summary>
    private sealed class WriteUnstorableTextInterceptor : SaveChangesInterceptor
    {
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
                                                                                    InterceptionResult<int> result,
                                                                                    CancellationToken cancellationToken = default)
        {
            await eventData.Context!.Database.ExecuteSqlAsync($"""
                                                               INSERT INTO "Location" ("Name", "CreatedAtUtc") VALUES (E'\000', now());
                                                               """,
                                                              cancellationToken);

            return result;
        }
    }

    /// <summary>Writes a NULL into a required column, which Postgres rejects with SQLSTATE 23502.</summary>
    private sealed class WriteNullNameInterceptor : SaveChangesInterceptor
    {
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
                                                                                    InterceptionResult<int> result,
                                                                                    CancellationToken cancellationToken = default)
        {
            await eventData.Context!.Database.ExecuteSqlAsync($"""
                                                               INSERT INTO "Location" ("Name", "CreatedAtUtc") VALUES (NULL, now());
                                                               """,
                                                              cancellationToken);

            return result;
        }
    }
}