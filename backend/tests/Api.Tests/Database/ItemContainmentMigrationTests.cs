using ClutterStock.Entities;
using ClutterStock.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace ClutterStock.Api.Tests.Database;

/// <summary>
///     The AddItemContainment migration on a database that already has items, the constraints it adds,
///     and that the previous release's inserts still work on the new schema.
/// </summary>
[Collection("ApplicationContext")]
public sealed class ItemContainmentMigrationTests : IAsyncLifetime
{
    private const string Before = "20260427212353_Init";
    private const string After = "20261228120000_AddItemContainment";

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
        await MigrateToAsync(Before);
        await ExecuteAsync("""
                           INSERT INTO "Location" ("Name", "CreatedAtUtc") VALUES ('Home', now());
                           INSERT INTO "Room" ("LocationId", "Name", "CreatedAtUtc") VALUES (1, 'Garage', now()), (1, 'Office', now());
                           INSERT INTO "Item" ("RoomId", "Name", "CreatedAtUtc") VALUES (1, 'Box', now()), (2, 'Lamp', now());
                           """);
    }

    public async ValueTask DisposeAsync()
    {
        await _context.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    [Fact]
    public async Task Up_ExistingItems_KeepTheirRoomAndGetTheDefaults()
    {
        await MigrateToAsync(After);

        // As the previous release inserts, while its pods still run.
        await ExecuteAsync("""INSERT INTO "Item" ("RoomId", "Name", "CreatedAtUtc") VALUES (1, 'Drill', now());""");

        var items = await _context.Items.OrderBy(static i => i.Id).ToListAsync(Ct);
        Assert.Equal([1, 2, 1], items.Select(static i => i.RoomId!.Value));
        Assert.All(items,
                   static item =>
                   {
                       Assert.Null(item.ParentItemId);
                       Assert.Equal(ItemStatus.InUse, item.Status);
                       Assert.Equal(1, item.Quantity);
                       Assert.Empty(item.Attributes);
                   });
    }

    [Fact]
    public async Task Down_NestedItems_EndUpInTheRoomTheyWereEffectivelyIn()
    {
        await MigrateToAsync(After);
        await ExecuteAsync("""
                           INSERT INTO "Item" ("ParentItemId", "Name", "CreatedAtUtc") VALUES (2, 'Tray', now());
                           INSERT INTO "Item" ("ParentItemId", "Name", "CreatedAtUtc") VALUES (3, 'Cable', now());
                           """);

        await MigrateToAsync(Before);

        var rooms = await _context.Database.SqlQuery<int>($"""SELECT "RoomId" AS "Value" FROM "Item" ORDER BY "Id" """).ToListAsync(Ct);
        Assert.Equal([1, 2, 2, 2], rooms);
    }

    [Theory]
    [InlineData("""UPDATE "Item" SET "ParentItemId" = 2 WHERE "Id" = 1""", "CK_Item_Placement")]
    [InlineData("""UPDATE "Item" SET "RoomId" = NULL WHERE "Id" = 1""", "CK_Item_Placement")]
    [InlineData("""UPDATE "Item" SET "RoomId" = NULL, "ParentItemId" = 1 WHERE "Id" = 1""", "CK_Item_NotInsideItself")]
    [InlineData("""UPDATE "Item" SET "Quantity" = 0 WHERE "Id" = 1""", "CK_Item_Quantity")]
    [InlineData("""UPDATE "Item" SET "RoomId" = NULL, "ParentItemId" = 99 WHERE "Id" = 1""", "FK_Item_Item_ParentItemId")]
    public async Task Database_RejectsWhatTheApiWouldNeverWrite(string sql, string constraint)
    {
        await MigrateToAsync(After);

        var exception = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(sql));

        Assert.Equal(constraint, exception.ConstraintName);
    }

    [Fact]
    public async Task Attributes_CanBeSearchedInTheDatabase()
    {
        await MigrateToAsync(After);
        var lamp = await _context.Items.SingleAsync(static i => i.Name == "Lamp", Ct);
        lamp.Attributes["socket"] = "E27";
        await _context.SaveChangesAsync(Ct);

        const string wanted = """{"socket":"E27"}""";
        var found = await _context.Items.FromSql($"""SELECT * FROM "Item" WHERE "Attributes" @> {wanted}::jsonb""").ToListAsync(Ct);

        Assert.Equal("Lamp", Assert.Single(found).Name);
    }

    private Task MigrateToAsync(string migration) =>
        _context.GetService<IMigrator>()
                .MigrateAsync(migration, Ct);

    private Task ExecuteAsync(string sql) => _context.Database.ExecuteSqlRawAsync(sql, Ct);
}
