using System.ComponentModel.DataAnnotations;
using ClutterStock.Domain.Abstractions;
using ClutterStock.Domain.Extensions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace ClutterStock.Domain.Features.Locations.DeleteLocation;

[HttpMethod(HttpVerb.Delete)]
[OpenApiDescription("Deletes a location with its rooms and the items directly in them. If one of the items has other items inside, nothing is deleted (409).")]
public class DeleteLocationEndpoint : IEndpoint
{
    public static string Route => "/locations/{id}";

    public static Delegate Handler => (Func<int, IDeleteLocationCommandHandler, CancellationToken, Task<Results<NoContent, NotFound, ConflictProblem>>>) Handle;

    private static async Task<Results<NoContent, NotFound, ConflictProblem>> Handle([FromRoute] [Range(1, int.MaxValue)] int id,
                                                                   IDeleteLocationCommandHandler handler,
                                                                   CancellationToken cancellationToken)
    {
        var outcome = await handler.HandleAsync(new IDeleteLocationCommandHandler.Command(id), cancellationToken);
        return outcome switch
        {
            Deleted => TypedResults.NoContent(),
            EntityNotFound => TypedResults.NotFound(),
            HasContents => new ConflictProblem("Not empty", "An item in one of the rooms has other items inside. Move or delete those first.")
        };
    }
}