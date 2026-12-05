using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ClutterStock.Api.Tests.Infrastructure;
using ClutterStock.Contracts.Locations;
using ClutterStock.Entities;
using ClutterStock.Infrastructure.Database;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace ClutterStock.Api.Tests.Locations;

/// <summary>
///     The same race the Rooms suite covers, for locations: a request loads the row, another request
///     deletes it, and the save then affects 0 rows. EF Core reports that as a
///     <see cref="DbUpdateConcurrencyException" />, which the handlers turn into
///     <see cref="ClutterStock.Domain.Abstractions.EntityNotFound" /> — so the API answers 404
///     instead of 500.
/// </summary>
public sealed class ConcurrentDeleteTests : IClassFixture<ClutterStockApiFactory>, IAsyncLifetime
{
    private readonly ClutterStockApiFactory _factory;

    public ConcurrentDeleteTests(ClutterStockApiFactory factory) => _factory = factory;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await _factory.ResetDatabaseAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Put_LocationDeletedBeforeTheSave_Returns404()
    {
        var locationId = await SeedLocationAsync();

        using var racing = _factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
                                                                                                     services.ConfigureDbContext<ApplicationContext>(options =>
                                                                                                                                                         options.AddInterceptors(new DeleteLocationBeforeSaveInterceptor()))));

        var client = racing.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(TestAuthHandler.SchemeName);

        var response = await client.PutAsJsonAsync($"/api/v1/locations/{locationId}",
                                                   new UpdateLocationRequest("Renamed", null),
                                                   Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Delete_LocationDeletedBeforeTheSave_Returns404()
    {
        var locationId = await SeedLocationAsync();

        using var racing = _factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
                                                                                                     services.ConfigureDbContext<ApplicationContext>(options =>
                                                                                                                                                         options.AddInterceptors(new DeleteLocationBeforeSaveInterceptor()))));

        var client = racing.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(TestAuthHandler.SchemeName);

        var response = await client.DeleteAsync($"/api/v1/locations/{locationId}", Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private async Task<int> SeedLocationAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationContext>();
        var location = new Location
        {
            Name = "Home",
            CreatedAtUtc = DateTimeOffset.UtcNow
        };

        db.Locations.Add(location);
        await db.SaveChangesAsync(Ct);
        return location.Id;
    }

    /// <summary>Deletes every modified location from the database just before EF Core saves it.</summary>
    private sealed class DeleteLocationBeforeSaveInterceptor : SaveChangesInterceptor
    {
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
                                                                                    InterceptionResult<int> result,
                                                                                    CancellationToken cancellationToken = default)
        {
            var context = eventData.Context!;
            foreach (var entry in context.ChangeTracker.Entries<Location>()
                                         .Where(static e => e.State is EntityState.Modified or EntityState.Deleted))
            {
                await context.Database.ExecuteSqlAsync($"""DELETE FROM "Location" WHERE "Id" = {entry.Entity.Id}""",
                                                       cancellationToken);
            }

            return result;
        }
    }
}