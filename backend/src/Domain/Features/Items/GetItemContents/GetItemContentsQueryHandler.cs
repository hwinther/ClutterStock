using ClutterStock.Domain.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace ClutterStock.Domain.Features.Items.GetItemContents;

public interface IGetItemContentsQueryHandler : IQueryHandler
{
    Task<Found<ItemContents>> HandleAsync(Query query, CancellationToken cancellationToken = default);

    record Query(int Id);
}

/// <summary>The items directly inside an item.</summary>
public sealed record ItemContents(IReadOnlyList<PlacedItem> Items);

public class GetItemContentsQueryHandler(IAppDbContext context) : IGetItemContentsQueryHandler
{
    public async Task<Found<ItemContents>> HandleAsync(IGetItemContentsQueryHandler.Query query, CancellationToken cancellationToken = default)
    {
        var chain = await context.GetItemAndContainersAsync(query.Id, cancellationToken);
        if (chain.Count == 0)
            return new EntityNotFound(query.Id);

        var contents = await context.Items
                                    .Where(i => i.ParentItemId == query.Id)
                                    .OrderBy(i => i.Id)
                                    .ToListAsync(cancellationToken);

        return new ItemContents(contents.Select(item => PlacedItem.Create(item, chain))
                                        .ToList());
    }
}
