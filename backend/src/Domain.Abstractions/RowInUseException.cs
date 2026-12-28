namespace ClutterStock.Domain.Abstractions;

/// <summary>
///     Thrown by <see cref="IAppDbContext.SaveChangesAsync" /> when a delete would leave a foreign key
///     pointing nowhere. The only key that does not cascade is the one from an item to the item it is
///     inside, so this means that an item to delete has contents. As with
///     <see cref="MissingReferenceException" />, the database is the authority.
/// </summary>
public sealed class RowInUseException(Exception innerException)
    : Exception("A row to delete is still referenced by another row.", innerException);
