using ClutterStock.Entities;

namespace ClutterStock.Domain.Features.Items;

/// <summary>
///     An item with the room it is effectively in. The room of a nested item is derived on every read
///     and never stored on it, so moving a container can't leave its contents behind.
/// </summary>
public sealed record PlacedItem(Item Item, int EffectiveRoomId)
{
    /// <param name="item">The item.</param>
    /// <param name="containers">
    ///     What <see cref="Abstractions.IAppDbContext.GetItemAndContainersAsync" /> returned for the item or for its
    ///     parent. Only the outermost one is directly in a room.
    /// </param>
    public static PlacedItem Create(Item item, IReadOnlyList<Item> containers) =>
        new(item, item.RoomId ?? containers.Select(static container => container.RoomId).OfType<int>().Single());
}
