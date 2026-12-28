using ClutterStock.Domain.Abstractions;

namespace ClutterStock.Domain.Features.Items.GetItem;

public interface IGetItemQueryHandler : IQueryHandler
{
    Task<Found<PlacedItem>> HandleAsync(Query query, CancellationToken cancellationToken = default);

    record Query(int Id);
}

public class GetItemQueryHandler(IAppDbContext context) : IGetItemQueryHandler
{
    public async Task<Found<PlacedItem>> HandleAsync(IGetItemQueryHandler.Query query, CancellationToken cancellationToken = default)
    {
        var chain = await context.GetItemAndContainersAsync(query.Id, cancellationToken);
        var item = chain.FirstOrDefault(i => i.Id == query.Id);
        if (item is null)
            return new EntityNotFound(query.Id);

        return PlacedItem.Create(item, chain);
    }
}
