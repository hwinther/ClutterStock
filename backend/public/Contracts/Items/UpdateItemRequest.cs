using System.ComponentModel.DataAnnotations;

namespace ClutterStock.Contracts.Items;

/// <summary>Request body for updating an item. Id is provided in the route.</summary>
/// <param name="RoomId" example="1">Id of the room to put this item directly in. Leave out both this and ParentItemId to keep the item where it is.</param>
/// <param name="Name" example="Vintage Lamp">Display name of the item.</param>
/// <param name="Description" example="Brass table lamp, 1980s">Optional longer description.</param>
/// <param name="Category" example="Electronics">Optional category (e.g. Electronics, Furniture).</param>
/// <param name="Notes" example="Needs new shade">Optional free-form notes.</param>
/// <param name="ParentItemId" example="7">Id of the item to put this item inside, instead of RoomId.</param>
/// <param name="Status">Status; unchanged when left out.</param>
/// <param name="Quantity" example="1">How many there are; unchanged when left out.</param>
/// <param name="Attributes">Free-form string pairs that replace all existing ones (at most 50; names up to 100 and values up to 500 characters); unchanged when left out.</param>
public record UpdateItemRequest(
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
        ItemRequestValidation.ValidatePlacement(RoomId, ParentItemId, false)
                             .Concat(ItemRequestValidation.ValidateAttributes(Attributes));
}