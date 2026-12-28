using System.ComponentModel.DataAnnotations;
using ClutterStock.Contracts.Items;
using ClutterStock.Domain.Abstractions;
using ClutterStock.Domain.Extensions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace ClutterStock.Domain.Features.Items.GetItemContents;

[HttpMethod(HttpVerb.Get)]
[OpenApiDescription("Returns the items directly inside an item.")]
public class GetItemContentsEndpoint : IEndpoint
{
    public static string Route => "/items/{id}/contents";

    public static Delegate Handler => (Func<int, IGetItemContentsQueryHandler, CancellationToken, Task<Results<Ok<IReadOnlyList<ItemResponse>>, NotFound>>>) Handle;

    private static async Task<Results<Ok<IReadOnlyList<ItemResponse>>, NotFound>> Handle([FromRoute] [Range(1, int.MaxValue)] int id,
                                                                                         IGetItemContentsQueryHandler handler,
                                                                                         CancellationToken cancellationToken)
    {
        var outcome = await handler.HandleAsync(new IGetItemContentsQueryHandler.Query(id), cancellationToken);
        return outcome switch
        {
            ItemContents contents => TypedResults.Ok((IReadOnlyList<ItemResponse>) contents.Items.Select(i => i.ToResponse())
                                                                                           .ToList()),
            EntityNotFound => TypedResults.NotFound()
        };
    }
}
