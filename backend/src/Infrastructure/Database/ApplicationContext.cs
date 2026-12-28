using ClutterStock.Domain.Abstractions;
using ClutterStock.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace ClutterStock.Infrastructure.Database;

public class ApplicationContext(DbContextOptions<ApplicationContext> options) : DbContext(options), IAppDbContext
{
    /// <summary>Key of the advisory lock that item moves hold. Arbitrary; it only has to differ from other advisory locks in the database.</summary>
    private const long ItemMoveLock = 4_301_979;

    public DbSet<Location> Locations => Set<Location>();
    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<Item> Items => Set<Item>();

    /// <inheritdoc />
    public async Task<IReadOnlyList<Item>> GetItemAndContainersAsync(int itemId, CancellationToken cancellationToken = default) =>
        await Items.FromSql($"""
                             WITH RECURSIVE chain AS (
                                 SELECT * FROM "Item" WHERE "Id" = {itemId}
                                 UNION
                                 SELECT container.* FROM "Item" AS container JOIN chain ON container."Id" = chain."ParentItemId"
                             )
                             SELECT * FROM chain
                             """)
                   .AsNoTracking()
                   .ToListAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<IDbContextTransaction> BeginItemMoveAsync(CancellationToken cancellationToken = default)
    {
        var transaction = await Database.BeginTransactionAsync(cancellationToken);
        await Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({ItemMoveLock})", cancellationToken);
        return transaction;
    }

    /// <inheritdoc cref="IAppDbContext.SaveChangesAsync" />
    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        try
        {
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }
        catch (DbUpdateException exception) when (IsRowInUse(exception))
        {
            throw new RowInUseException(exception);
        }
        catch (DbUpdateException exception) when (ToMissingReference(exception) is { } missing)
        {
            throw missing;
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationContext).Assembly);
    }

    /// <summary>
    ///     EF Core names keys <c>FK_{Dependent}_{Principal}_{Property}</c>, and Postgres reports the
    ///     dependent table when an insert or update references a missing row. A delete that would
    ///     orphan rows is the same error, so <see cref="IsRowInUse" /> has to be ruled out first.
    /// </summary>
    private static MissingReferenceException? ToMissingReference(DbUpdateException exception)
    {
        var postgres = FindPostgresException(exception);
        if (postgres is not {SqlState: PostgresErrorCodes.ForeignKeyViolation})
            return null;

        var parts = postgres.ConstraintName?.Split('_');
        if (parts is not {Length: 4} || parts[0] != "FK" || postgres.TableName != parts[1])
            return null;

        return new MissingReferenceException(parts[3], parts[2], exception);
    }

    private static bool IsRowInUse(DbUpdateException exception) =>
        FindPostgresException(exception) is {SqlState: PostgresErrorCodes.ForeignKeyViolation}
        && exception.Entries.Any(static entry => entry.State == EntityState.Deleted);

    private static PostgresException? FindPostgresException(Exception exception)
    {
        for (var current = exception.InnerException; current is not null; current = current.InnerException)
        {
            if (current is PostgresException postgres)
                return postgres;
        }

        return null;
    }
}
