using System.ComponentModel.DataAnnotations;
using ClutterStock.Domain.Abstractions;
using ClutterStock.Domain.Extensions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace ClutterStock.Domain.Features.Rooms.DeleteRoom;

[HttpMethod(HttpVerb.Delete)]
[OpenApiDescription("Deletes a room and the items directly in it. If one of them has other items inside, nothing is deleted (409).")]
public class DeleteRoomEndpoint : IEndpoint
{
    public static string Route => "/rooms/{id}";

    public static Delegate Handler => (Func<int, IDeleteRoomCommandHandler, CancellationToken, Task<Results<NoContent, NotFound, ConflictProblem>>>) Handle;

    private static async Task<Results<NoContent, NotFound, ConflictProblem>> Handle([FromRoute] [Range(1, int.MaxValue)] int id,
                                                                   IDeleteRoomCommandHandler handler,
                                                                   CancellationToken cancellationToken)
    {
        var outcome = await handler.HandleAsync(new IDeleteRoomCommandHandler.Command(id), cancellationToken);
        return outcome switch
        {
            Deleted => TypedResults.NoContent(),
            EntityNotFound => TypedResults.NotFound(),
            HasContents => new ConflictProblem("Not empty", "An item in the room has other items inside. Move or delete those first.")
        };
    }
}