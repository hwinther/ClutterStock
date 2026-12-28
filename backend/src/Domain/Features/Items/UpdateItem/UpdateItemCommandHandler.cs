using ClutterStock.Domain.Abstractions;
using ClutterStock.Entities;
using Microsoft.EntityFrameworkCore;

namespace ClutterStock.Domain.Features.Items.UpdateItem;

public interface IUpdateItemCommandHandler : ICommandHandler
{
    Task<UpdateItemOutcome> HandleAsync(Command command, CancellationToken cancellationToken = default);

    /// <summary>Null for <c>Placement</c>, <c>Status</c>, <c>Quantity</c> or <c>Attributes</c> leaves it as it is.</summary>
    record Command(int Id,
                   ItemPlacement? Placement,
                   string Name,
                   string? Description,
                   string? Category,
                   string? Notes,
                   ItemStatus? Status = null,
                   int? Quantity = null,
                   IReadOnlyDictionary<string, string>? Attributes = null);
}

public class UpdateItemCommandHandler(IAppDbContext context, IItemChangeNotifier notifier) : IUpdateItemCommandHandler
{
    public async Task<UpdateItemOutcome> HandleAsync(IUpdateItemCommandHandler.Command command, CancellationToken cancellationToken = default)
    {
        // Also when the placement does not change: the item's room is read below, and has to stay put until the save.
        await using var move = await context.BeginItemMoveAsync(cancellationToken);

        var item = await context.Items.FirstOrDefaultAsync(i => i.Id == command.Id, cancellationToken);
        if (item is null)
            return new EntityNotFound(command.Id);

        if (command.Placement is not null)
        {
            item.RoomId = (command.Placement as InRoom)?.RoomId;
            item.ParentItemId = (command.Placement as InItem)?.ParentItemId;
        }

        IReadOnlyList<Item> containers = [];
        if (item.ParentItemId is { } parentItemId)
        {
            containers = await context.GetItemAndContainersAsync(parentItemId, cancellationToken);
            if (containers.Count == 0)
                return new MissingReference(nameof(Item.ParentItemId), nameof(Item));

            if (containers.Any(container => container.Id == item.Id))
                return new ContainmentCycle(item.Id);
        }

        item.Name = command.Name;
        item.Description = command.Description;
        item.Category = command.Category;
        item.Notes = command.Notes;
        item.Status = command.Status ?? item.Status;
        item.Quantity = command.Quantity ?? item.Quantity;
        if (command.Attributes is not null)
            item.Attributes = new Dictionary<string, string>(command.Attributes);

        item.UpdatedAtUtc = DateTimeOffset.UtcNow;

        try
        {
            await context.SaveChangesAsync(cancellationToken);
            await move.CommitAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new EntityNotFound(command.Id);
        }
        catch (MissingReferenceException missing)
        {
            return new MissingReference(missing.Property, missing.Principal);
        }

        var placed = PlacedItem.Create(item, containers);
        await notifier.PublishAsync(new ItemUpdated(item.Id, placed.EffectiveRoomId), cancellationToken);
        return placed;
    }
}
