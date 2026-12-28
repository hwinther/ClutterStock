using System.ComponentModel.DataAnnotations;

namespace ClutterStock.Contracts.Items;

/// <summary>Request body for creating an item.</summary>
/// <param name="RoomId" example="1">Id of the room this item is directly in. Set either this or ParentItemId.</param>
/// <param name="Name" example="Vintage Lamp">Display name of the item.</param>
/// <param name="Description" example="Brass table lamp, 1980s">Optional longer description.</param>
/// <param name="Category" example="Electronics">Optional category (e.g. Electronics, Furniture).</param>
/// <param name="Notes" example="Needs new shade">Optional free-form notes.</param>
/// <param name="ParentItemId" example="7">Id of the item this item is inside, instead of RoomId.</param>
/// <param name="Status">Status; InUse when left out.</param>
/// <param name="Quantity" example="1">How many there are; 1 when left out.</param>
/// <param name="Attributes">Free-form string pairs, e.g. socket=AM4 (at most 50; names up to 100 and values up to 500 characters).</param>
public record AddItemRequest(
    [property: Range(1, int.MaxValue)] int? RoomId,
    [property: Required]
    [property: StringLength(200, MinimumLength = 1)]
    string Name,
    [property: StringLength(2000)] string? Description,
    [property: StringLength(100)] string? Category,
    [property: StringLength(2000)] string? Notes,
    [property: Range(1, int.MaxValue)] int? ParentItemId = null,
    [property: EnumDataType(typeof(ItemStatus))]
    ItemStatus? Status = null,
    [property: Range(1, int.MaxValue)] int? Quantity = null,
    IReadOnlyDictionary<string, string>? Attributes = null) : IValidatableObject
{
    /// <inheritdoc />
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext) =>
        ItemRequestValidation.ValidatePlacement(RoomId, ParentItemId, true)
                             .Concat(ItemRequestValidation.ValidateAttributes(Attributes));
}