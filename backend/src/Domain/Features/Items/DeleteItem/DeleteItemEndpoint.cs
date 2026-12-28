using System.ComponentModel.DataAnnotations;
using ClutterStock.Domain.Abstractions;
using ClutterStock.Domain.Extensions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace ClutterStock.Domain.Features.Items.DeleteItem;

[HttpMethod(HttpVerb.Delete)]
[OpenApiDescription("Deletes an item by id. An item with other items inside is not deleted (409).")]
public class DeleteItemEndpoint : IEndpoint
{
    public static string Route => "/items/{id}";

    public static Delegate Handler => (Func<int, IDeleteItemCommandHandler, CancellationToken, Task<Results<NoContent, NotFound, ConflictProblem>>>) Handle;

    private static async Task<Results<NoContent, NotFound, ConflictProblem>> Handle([FromRoute] [Range(1, int.MaxValue)] int id,
                                                                   IDeleteItemCommandHandler handler,
                                                                   CancellationToken cancellationToken)
    {
        var outcome = await handler.HandleAsync(new IDeleteItemCommandHandler.Command(id), cancellationToken);
        return outcome switch
        {
            Deleted => TypedResults.NoContent(),
            EntityNotFound => TypedResults.NotFound(),
            HasContents => new ConflictProblem("Not empty", "The item has other items inside. Move or delete them first.")
        };
    }
}