using ClutterStock.Domain.Abstractions;
using ClutterStock.Entities;
using ClutterStock.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace ClutterStock.Api.Tests.Database;

/// <summary>
///     <see cref="ApplicationContext.SaveChangesAsync" /> is the only place the database's
///     foreign-key error is translated into the domain's <see cref="MissingReferenceException" />,
///     so handlers never have to know about Postgres. These tests pin both halves of that: the
///     translation, and the fact that everything else stays a plain <see cref="DbUpdateException" />.
/// </summary>
[Collection("ApplicationContext")]
public sealed class MissingReferenceTranslationTests : IAsyncLifetime, IAsyncDisposable
{
    private ApplicationContext _context = null!;
    private PostgreSqlDefaultConfiguration _postgres = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _postgres = new PostgreSqlDefaultConfiguration();
        await _postgres.InitializeAsync();

        var options = new DbContextOptionsBuilder<ApplicationContext>()
                      .UseNpgsql(_postgres.PostgreSqlContainer.GetConnectionString())
                      .Options;

        _context = new ApplicationContext(options);
        await _context.Database.MigrateAsync(CancellationToken.None);
    }

    public async ValueTask DisposeAsync()
    {
        await _context.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    [Fact]
    public async Task SaveChangesAsync_ForeignKeyPointingNowhere_ThrowsMissingReference()
    {
        var room = await SeedRoomAsync();
        _context.ChangeTracker.Clear();

        // RoomId 999999 satisfies every DataAnnotations rule and every column constraint, so the
        // database is the only thing that can reject it.
        _context.Items.Add(new Item
        {
            RoomId = 999999,
            Name = "Screwdriver",
            CreatedAtUtc = DateTimeOffset.UtcNow
        });

        var exception = await Assert.ThrowsAsync<MissingReferenceException>(() => _context.SaveChangesAsync(Ct));

        Assert.Equal(nameof(Item.RoomId), exception.Property);
        Assert.Equal("Room", exception.Principal);
        Assert.Contains("points at a Room row that does not exist", exception.Message);
        Assert.NotNull(exception.InnerException);
    }

    [Fact]
    public async Task SaveChangesAsync_ForeignKeyWithAnUnexpectedName_StaysADbUpdateException()
    {
        // The translation only fires for the constraint name EF Core generates
        // (FK_{Dependent}_{Principal}_{Property}). Anything else is left alone rather than
        // guessed at, so a hand-written constraint keeps reporting as a DbUpdateException.
        await RenameItemRoomForeignKeyAsync("item_room_fk");
        try
        {
            _context.Items.Add(new Item
            {
                RoomId = 999999,
                Name = "Screwdriver",
                CreatedAtUtc = DateTimeOffset.UtcNow
            });

            await Assert.ThrowsAsync<DbUpdateException>(() => _context.SaveChangesAsync(Ct));
        }
        finally
        {
            await RenameItemRoomForeignKeyAsync("FK_Item_Room_RoomId");
        }
    }

    [Fact]
    public async Task SaveChangesAsync_OtherDatabaseError_StaysADbUpdateException()
    {
        // A not-null violation is a different bug: it must not be dressed up as a missing reference.
        _context.Locations.Add(new Location
        {
            Name = null!,
            CreatedAtUtc = DateTimeOffset.UtcNow
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => _context.SaveChangesAsync(Ct));
    }

    private async Task RenameItemRoomForeignKeyAsync(string constraintName)
    {
        // The constraint name has to be inlined: identifiers cannot be sent as parameters. Both
        // names are literals from this test, never user input.
        var sql = "ALTER TABLE \"Item\" DROP CONSTRAINT IF EXISTS \"item_room_fk\"; " +
                  "ALTER TABLE \"Item\" DROP CONSTRAINT IF EXISTS \"FK_Item_Room_RoomId\"; " +
                  $"ALTER TABLE \"Item\" ADD CONSTRAINT \"{constraintName}\" FOREIGN KEY (\"RoomId\") " +
                  "REFERENCES \"Room\"(\"Id\") ON DELETE CASCADE;";

        await _context.Database.ExecuteSqlRawAsync(sql, Ct);
    }

    private async Task<int> SeedRoomAsync()
    {
        var location = new Location
        {
            Name = "Home",
            CreatedAtUtc = DateTimeOffset.UtcNow
        };

        _context.Locations.Add(location);
        await _context.SaveChangesAsync(Ct);

        var room = new Room
        {
            LocationId = location.Id,
            Name = "Garage",
            CreatedAtUtc = DateTimeOffset.UtcNow
        };

        _context.Rooms.Add(room);
        await _context.SaveChangesAsync(Ct);

        return room.Id;
    }

}