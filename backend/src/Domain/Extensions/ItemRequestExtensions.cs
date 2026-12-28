using ClutterStock.Contracts.Items;
using ClutterStock.Domain.Features.Items;
using ContractItemStatus = ClutterStock.Contracts.Items.ItemStatus;
using ItemStatus = ClutterStock.Entities.ItemStatus;

namespace ClutterStock.Domain.Extensions;

/// <summary>Maps validated item requests to domain types.</summary>
internal static class ItemRequestExtensions
{
    /// <summary>Request validation has made sure that one of the ids is set.</summary>
    public static ItemPlacement GetPlacement(this AddItemRequest request) =>
        ToPlacement(request.RoomId, request.ParentItemId)
        ?? throw new InvalidOperationException("The request has no placement; it was not validated.");

    /// <summary>Null when the item is to stay where it is.</summary>
    public static ItemPlacement? GetPlacement(this UpdateItemRequest request) =>
        ToPlacement(request.RoomId, request.ParentItemId);

    public static ItemStatus ToEntity(this ContractItemStatus status) =>
        status switch
        {
            ContractItemStatus.InUse => ItemStatus.InUse,
            ContractItemStatus.Stored => ItemStatus.Stored,
            ContractItemStatus.Disposed => ItemStatus.Disposed,
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, null)
        };

    private static ItemPlacement? ToPlacement(int? roomId, int? parentItemId)
    {
        if (roomId is { } room)
            return new InRoom(room);

        return parentItemId is { } parent ? new InItem(parent) : null;
    }
}
