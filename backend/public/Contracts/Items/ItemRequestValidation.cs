using System.ComponentModel.DataAnnotations;

namespace ClutterStock.Contracts.Items;

/// <summary>The rules <see cref="AddItemRequest" /> and <see cref="UpdateItemRequest" /> share that no single attribute can express.</summary>
internal static class ItemRequestValidation
{
    private const int MaxAttributes = 50;
    private const int MaxAttributeNameLength = 100;
    private const int MaxAttributeValueLength = 500;

    public static IEnumerable<ValidationResult> ValidatePlacement(int? roomId, int? parentItemId, bool required)
    {
        if (roomId is not null && parentItemId is not null)
            yield return new ValidationResult("Set either RoomId or ParentItemId, not both.", ["RoomId", "ParentItemId"]);

        if (required && roomId is null && parentItemId is null)
            yield return new ValidationResult("Set either RoomId or ParentItemId.", ["RoomId", "ParentItemId"]);
    }

    public static IEnumerable<ValidationResult> ValidateAttributes(IReadOnlyDictionary<string, string>? attributes)
    {
        if (attributes is null)
            yield break;

        if (attributes.Count > MaxAttributes)
            yield return new ValidationResult($"At most {MaxAttributes} attributes are allowed.", ["Attributes"]);

        if (attributes.Keys.Any(static name => string.IsNullOrWhiteSpace(name) || name.Length > MaxAttributeNameLength))
            yield return new ValidationResult($"Attribute names must have 1 to {MaxAttributeNameLength} characters and not be blank.", ["Attributes"]);

        // JSON can carry a null value although the type says string.
        if (attributes.Values.Any(static value => (string?) value is null || value.Length > MaxAttributeValueLength))
            yield return new ValidationResult($"Attribute values must be strings of at most {MaxAttributeValueLength} characters.", ["Attributes"]);

        if (attributes.Any(static pair => pair.Key.Contains('\0') || ((string?) pair.Value)?.Contains('\0') == true))
            yield return new ValidationResult("Attributes must not contain NUL characters.", ["Attributes"]);
    }
}
