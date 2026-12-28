using ClutterStock.Domain.Abstractions;
using ClutterStock.Entities;

namespace ClutterStock.Domain.Features.Items.AddItem;

public interface IAddItemCommandHandler : ICommandHandler
{
    Task<AddOutcome<PlacedItem>> HandleAsync(Command command, CancellationToken cancellationToken = default);

    record Command(ItemPlacement Placement,
                   string Name,
                   string? Description,
                   string? Category,
                   string? Notes,
                   ItemStatus? Status = null,
                   int? Quantity = null,
                   IReadOnlyDictionary<string, string>? Attributes = null);
}

public class AddItemCommandHandler(IAppDbContext context, IItemChangeNotifier notifier) : IAddItemCommandHandler
{
    public async Task<AddOutcome<PlacedItem>> HandleAsync(IAddItemCommandHandler.Command command, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<Item> containers = [];
        if (command.Placement is InItem parent)
        {
            containers = await context.GetItemAndContainersAsync(parent.ParentItemId, cancellationToken);
            if (containers.Count == 0)
                return new MissingReference(nameof(Item.ParentItemId), nameof(Item));
        }

        var now = DateTime.UtcNow;
        var item = new Item
        {
            RoomId = (command.Placement as InRoom)?.RoomId,
            ParentItemId = (command.Placement as InItem)?.ParentItemId,
            Name = command.Name,
            Description = command.Description,
            Category = command.Category,
            Notes = command.Notes,
            Status = command.Status ?? ItemStatus.InUse,
            Quantity = command.Quantity ?? 1,
            Attributes = command.Attributes is null ? [] : new Dictionary<string, string>(command.Attributes),
            CreatedAtUtc = now
        };

        context.Items.Add(item);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (MissingReferenceException missing)
        {
            return new MissingReference(missing.Property, missing.Principal);
        }

        var placed = PlacedItem.Create(item, containers);
        await notifier.PublishAsync(new ItemCreated(item.Id, placed.EffectiveRoomId), cancellationToken);
        return placed;
    }
}