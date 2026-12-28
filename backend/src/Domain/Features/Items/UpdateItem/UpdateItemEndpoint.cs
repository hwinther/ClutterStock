using System.ComponentModel.DataAnnotations;
using ClutterStock.Contracts.Items;
using ClutterStock.Domain.Abstractions;
using ClutterStock.Domain.Extensions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace ClutterStock.Domain.Features.Items.UpdateItem;

[HttpMethod(HttpVerb.Put)]
[OpenApiDescription("Updates an existing item by id. Placement, status, quantity and attributes keep their value when left out.")]
public class UpdateItemEndpoint : IEndpoint
{
    public static string Route => "/items/{id}";

    public static Delegate Handler => (Func<int, UpdateItemRequest, IUpdateItemCommandHandler, CancellationToken, Task<Results<Ok<ItemResponse>, NotFound, ValidationProblem>>>) Handle;

    private static async Task<Results<Ok<ItemResponse>, NotFound, ValidationProblem>> Handle([FromRoute] [Range(1, int.MaxValue)] int id,
                                                                                             [FromBody] UpdateItemRequest request,
                                                                                             IUpdateItemCommandHandler handler,
                                                                                             CancellationToken cancellationToken)
    {
        var command = new IUpdateItemCommandHandler.Command(id,
                                                            request.GetPlacement(),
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
            PlacedItem item => TypedResults.Ok(item.ToResponse()),
            EntityNotFound => TypedResults.NotFound(),
            MissingReference missing => missing.ToValidationProblem(),
            ContainmentCycle cycle => cycle.ToValidationProblem()
        };
    }
}