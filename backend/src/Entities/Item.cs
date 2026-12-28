namespace ClutterStock.Entities;

/// <summary>
///     Represents an individual item, placed either directly in a room or inside another item (a box, a drawer,
///     a computer). Exactly one of <see cref="RoomId" /> and <see cref="ParentItemId" /> is set.
/// </summary>
public class Item : ConcurrencyEntity
{
    /// <summary>The room the item is directly in; null when it is inside another item</summary>
    /// <example>100</example>
    public int? RoomId { get; set; }

    /// <summary>The item this item is inside; null when it is directly in a room</summary>
    public int? ParentItemId { get; set; }

    /// <example>Office</example>
    public required string Name { get; set; }

    /// <summary>Detailed description of the item</summary>
    public string? Description { get; set; }

    /// <example>Electronics</example>
    public string? Category { get; set; }

    /// <summary>Additional notes or remarks about the item</summary>
    public string? Notes { get; set; }

    /// <summary>What is happening with the item</summary>
    public ItemStatus Status { get; set; } = ItemStatus.InUse;

    /// <summary>How many there are</summary>
    /// <example>1</example>
    public int Quantity { get; set; } = 1;

    /// <summary>Free-form string pairs, such as socket=AM4</summary>
    public Dictionary<string, string> Attributes { get; set; } = [];

    /// <summary>UTC timestamp when the item was created</summary>
    /// <example>generate(DateTimeOffset)</example>
    public required DateTimeOffset CreatedAtUtc { get; set; }

    /// <summary>UTC timestamp when the item was last updated</summary>
    public DateTimeOffset? UpdatedAtUtc { get; set; }

    /// <summary>Navigation property to the room this item is directly in</summary>
    public Room? Room { get; set; }

    /// <summary>Navigation property to the item this item is inside</summary>
    public Item? ParentItem { get; set; }

    /// <summary>Collection of items directly inside this item</summary>
    public ICollection<Item> Contents { get; set; } = new List<Item>();
}