using ClutterStock.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace ClutterStock.Domain.Abstractions;

public interface IAppDbContext
{
    DbSet<Location> Locations { get; }
    DbSet<Room> Rooms { get; }
    DbSet<Item> Items { get; }

    /// <summary>
    ///     The item followed by everything around it, outwards to the item that is directly in a room.
    ///     Read in one statement and not tracked; empty when the item does not exist.
    /// </summary>
    Task<IReadOnlyList<Item>> GetItemAndContainersAsync(int itemId, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Begins a transaction that waits for, and then blocks, every other item move until it ends.
    ///     Two moves that are fine on their own can form a cycle together; one at a time, the second
    ///     one sees the first.
    /// </summary>
    Task<IDbContextTransaction> BeginItemMoveAsync(CancellationToken cancellationToken = default);

    /// <summary>Saves the tracked changes.</summary>
    /// <exception cref="MissingReferenceException">A foreign key points at a row that does not exist.</exception>
    /// <exception cref="RowInUseException">A deleted row, or one its delete cascades to, is still referenced.</exception>
    /// <exception cref="DbUpdateConcurrencyException">
    ///     A row to update or delete is gone (another request deleted it after this one loaded it).
    ///     The entities have no concurrency tokens, so that is the only cause.
    /// </exception>
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}