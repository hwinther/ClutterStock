using ClutterStock.Contracts.Items;
using ClutterStock.Contracts.Locations;
using ClutterStock.Contracts.Rooms;
using ClutterStock.Domain.Features.Items;
using ClutterStock.Entities;
using ContractItemStatus = ClutterStock.Contracts.Items.ItemStatus;
using ItemStatus = ClutterStock.Entities.ItemStatus;

namespace ClutterStock.Domain.Extensions;

/// <summary>Maps domain entities to API response DTOs.</summary>
internal static class EntityExtensions
{
    extension(PlacedItem placed)
    {
        public ItemResponse ToResponse() =>
            new(placed.Item.Id,
                placed.Item.RoomId,
                placed.Item.Name,
                placed.Item.Description,
                placed.Item.Category,
                placed.Item.Notes,
                placed.Item.CreatedAtUtc,
                placed.Item.UpdatedAtUtc,
                placed.Item.ParentItemId,
                placed.EffectiveRoomId,
                placed.Item.Status.ToContract(),
                placed.Item.Quantity,
                placed.Item.Attributes);
    }

    extension(ItemStatus status)
    {
        private ContractItemStatus ToContract() =>
            status switch
            {
                ItemStatus.InUse => ContractItemStatus.InUse,
                ItemStatus.Stored => ContractItemStatus.Stored,
                ItemStatus.Disposed => ContractItemStatus.Disposed,
                _ => throw new ArgumentOutOfRangeException(nameof(status), status, null)
            };
    }

    extension(Room entity)
    {
        public RoomResponse ToResponse() =>
            new(entity.Id,
                entity.LocationId,
                entity.Name,
                entity.Description,
                entity.CreatedAtUtc,
                entity.UpdatedAtUtc);
    }

    extension(Location entity)
    {
        public LocationResponse ToResponse() => new(entity.Id, entity.Name, entity.Description, entity.CreatedAtUtc, entity.UpdatedAtUtc);
    }
}