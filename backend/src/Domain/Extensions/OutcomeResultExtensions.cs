using ClutterStock.Domain.Abstractions;
using ClutterStock.Domain.Features.Items.UpdateItem;
using ClutterStock.Entities;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace ClutterStock.Domain.Extensions;

public static class OutcomeResultExtensions
{
    /// <summary>
    ///     400 with a validation error on the key's property, in the same shape as the
    ///     DataAnnotations errors, e.g. <c>{"RoomId": ["The Rooms does not exist."]}</c>.
    /// </summary>
    public static ValidationProblem ToValidationProblem(this MissingReference missing) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]>
        {
            [missing.Property] = [$"The {missing.Principal} does not exist."]
        });

    /// <summary>400 with a validation error on <c>ParentItemId</c>.</summary>
    public static ValidationProblem ToValidationProblem(this ContainmentCycle _) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]>
        {
            [nameof(Item.ParentItemId)] = ["An item can't be inside itself or inside something it contains."]
        });
}
