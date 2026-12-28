using ClutterStock.Domain.Abstractions;
using ClutterStock.Entities;
using Microsoft.EntityFrameworkCore;

namespace ClutterStock.Domain.Features.Items.GetItems;

public interface IGetItemsQueryHandler : IQueryHandler
{
    Task<IReadOnlyList<PlacedItem>> HandleAsync(CancellationToken cancellationToken = default);
}

public class GetItemsQueryHandler(IAppDbContext context) : IGetItemsQueryHandler
{
    public async Task<IReadOnlyList<PlacedItem>> HandleAsync(CancellationToken cancellationToken = default)
    {
        var items = await context.Items
                                 .OrderBy(i => i.Id)
                                 .ToListAsync(cancellationToken);

        // Every container is in the list as well, so the rooms take no further queries.
        var byId = items.ToDictionary(static i => i.Id);
        return items.Select(item => new PlacedItem(item, FindRoomId(item, byId)))
                    .ToList();
    }

    private static int FindRoomId(Item item, Dictionary<int, Item> byId)
    {
        while (item is {RoomId: null, ParentItemId: { } parentItemId})
            item = byId[parentItemId];

        return item.RoomId ?? throw new InvalidOperationException($"Item {item.Id} has no placement.");
    }
}