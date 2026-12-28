using ClutterStock.Contracts.Items;
using ClutterStock.Domain.Abstractions;
using ClutterStock.Domain.Extensions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace ClutterStock.Domain.Features.Items.AddItem;

[HttpMethod(HttpVerb.Post)]
[OpenApiDescription("Creates a new item.")]
public class AddItemEndpoint : IEndpoint
{
    public static string Route => "/items";

    public static Delegate Handler => (Func<AddItemRequest, IAddItemCommandHandler, CancellationToken, Task<Results<Created<ItemResponse>, ValidationProblem>>>) Handle;

    private static async Task<Results<Created<ItemResponse>, ValidationProblem>> Handle([FromBody] AddItemRequest request,
                                                                                        IAddItemCommandHandler handler,
                                                                                        CancellationToken cancellationToken)
    {
        var command = new IAddItemCommandHandler.Command(request.GetPlacement(),
                                                         request.Name,
                                                         request.Description,
                                                         request.Category,
                                                         request.Notes,
                                                         request.Status?.ToEntity(),
                                                         request.Quantity,
                                                         request.Attributes);
        var outcome = await handler.HandleAsync(command, cancellationToken);
        return outcome switch
        {
            PlacedItem placed => TypedResults.Created($"{ApiRoutePrefix.V1}/items/{placed.Item.Id}", placed.ToResponse()),
            MissingReference missing => missing.ToValidationProblem()
        };
    }
}